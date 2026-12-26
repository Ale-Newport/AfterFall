// The body of a large cloud (SmokeCloud.shader): how thick it is at a point, and what a ray through it gathers. `field` is
// the plan of where the smoke gets to (SmokeField.cs): metres from the middle, open or walled off, floor and ceiling over
// the middle's height. Positions are metres from the middle of the cloud.
#ifndef AFTERFALL_SMOKE_INCLUDED
#define AFTERFALL_SMOKE_INCLUDED

#define AFTERFALL_SMOKE_SPAN 16.0 // metres the plan covers (SmokeField.Side * SmokeField.Cell)

struct AfterfallCloud
{
    float reach;     // metres it has spread
    float thickness; // 1 while it pours, then less
    float height;    // where no ceiling is lower
    float age;       // seconds
    float seed;
    float3 drift;    // metres the wind has carried its billows
    float3 sun;      // direction to the sun or the moon
};

// x: how thick (0..1); y: how deep under the open air above it (m); z: height over the floor (m).
float3 AfterfallCloudAt(TEXTURE3D_PARAM(noise, smp), TEXTURE2D_PARAM(field, clampSmp), AfterfallCloud cloud, float3 p, float detail)
{
    float4 plan = SAMPLE_TEXTURE2D_LOD(field, clampSmp, p.xz / AFTERFALL_SMOKE_SPAN + 0.5, 0.0);
    float front = cloud.reach + 0.55;
    float in01 = saturate(plan.x / front);
    float up = p.y - plan.z;
    // It stands highest in its middle and lies low at its rim, or fills the room up to the ceiling.
    float dome = cloud.height * sqrt(saturate(1.0 - in01 * in01 * 0.8)) * (0.45 + 0.55 * saturate(cloud.reach / 4.0));
    float room = plan.w - plan.z;
    float top = min(dome, room);
    // The billows roll outward with the front while it spreads and then only turn over slowly.
    float swell = 4.6 / (cloud.reach + 1.2);
    float3 q = float3(p.x * swell, up * lerp(swell, 1.0, 0.5), p.z * swell) * 0.21 - cloud.drift * 0.1;
    q += float3(cloud.seed * 0.37, cloud.seed * 0.61 - cloud.age * 0.022, cloud.seed * 0.17 + cloud.age * 0.012);
    float4 broad = SAMPLE_TEXTURE3D_LOD(noise, smp, q, 0.0);
    float billow = broad.r;
    if (detail > 0.0)
    {
        float4 small = SAMPLE_TEXTURE3D_LOD(noise, smp, q * 2.7 + (broad.wzw - 0.5) * 0.22 + float3(0.0, -cloud.age * 0.03, 0.0), 0.0);
        billow = billow * 0.66 + (small.r * 0.55 + small.g * 0.45) * 0.34;
    }
    float side = (front - plan.x) / (0.5 + front * 0.28);
    // A ceiling flattens it: there it is as thick as anywhere.
    float above = dome < room ? (top - up) / (0.35 + top * 0.42) : max((top - up) * 20.0, 0.0);
    float shape = min(min(side, above), 1.0);
    float body = saturate(shape * 1.75 + (billow - 0.62) * 1.9 * (1.25 - 0.65 * saturate(shape)));
    body *= smoothstep(0.42, 0.58, plan.y) * step(-0.4, up);
    // Thinning, it falls apart: the thin places open first.
    body = saturate(body - (1.0 - cloud.thickness) * (1.05 - billow)) * lerp(1.0, cloud.thickness, 0.85);
    return float3(body, max(top - up, 0.0), up);
}

// What a ray gathers from `near` to `far` (m): rgb is a weight for the light from above, from the sun and from around;
// w what gets through. `where` is the distance from which most of it comes.
float4 AfterfallCloudRay(TEXTURE3D_PARAM(noise, smp), TEXTURE2D_PARAM(field, clampSmp), AfterfallCloud cloud, float3 eye, float3 ray, float near, float far, float steps, float dither, out float where)
{
    const float thick = 1.75; // hidden per metre in the middle of it
    float through = 1.0, weight = 0.0;
    float3 gathered = float3(0.0, 0.0, 0.0);
    where = 0.0;
    // Close steps first: that is where the eye can tell.
    float t = near, span = far - near, step_ = max(span / steps, 0.12);
    float first = step_ * 0.55, grow = 2.0 * (step_ - first) / max(steps - 1.0, 1.0);
    t += first * dither;
    float pace = first;
    for (float i = 0.0; i < steps; i += 1.0)
    {
        if (t >= far || through < 0.015) break;
        float3 p = eye + ray * t;
        float3 here = AfterfallCloudAt(TEXTURE3D_ARGS(noise, smp), TEXTURE2D_ARGS(field, clampSmp), cloud, p, 1.0);
        if (here.x > 0.004)
        {
            // Close to the eye it is thinner, or the survivor before it would be lost in it.
            float density = here.x * thick * lerp(0.24, 1.0, smoothstep(2.6, 5.4, t)) * saturate(t / 1.2);
            float gone = 1.0 - exp(-density * min(pace, far - t));
            // The side to the sun is bright: how much smoke lies between here and it, looked for once.
            float beyond = AfterfallCloudAt(TEXTURE3D_ARGS(noise, smp), TEXTURE2D_ARGS(field, clampSmp), cloud, p + cloud.sun * 0.65, 0.0).x;
            float sunward = exp(-(here.x * 0.35 + beyond * 1.25) * min(here.y / max(cloud.sun.y, 0.3), 2.4) * 0.8);
            float sky = exp(-here.x * here.y * 0.36) * 0.7 + 0.3;
            float powder = 0.55 + 0.45 * saturate(here.x * 2.2);
            gathered += through * gone * float3(sky, sunward * powder, 1.0);
            weight += through * gone;
            where += through * gone * t;
            through *= 1.0 - gone;
        }
        t += pace;
        pace += grow;
    }
    where = weight > 1e-4 ? where / weight : near;
    return float4(gathered, through);
}

#endif
