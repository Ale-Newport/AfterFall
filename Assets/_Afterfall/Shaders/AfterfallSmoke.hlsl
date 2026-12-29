// The body of a large cloud (SmokeCloud.shader): how thick it is at a point, what a ray through it gathers, and how far the
// survivor sees who stands in it. `field` is the plan of where the smoke gets to (SmokeField.cs): metres from the middle, open
// or walled off, floor and ceiling over the middle's height. Positions are metres from the middle of the cloud.
#ifndef AFTERFALL_SMOKE_INCLUDED
#define AFTERFALL_SMOKE_INCLUDED

#define AFTERFALL_SMOKE_SPAN 16.0 // metres the plan covers (SmokeField.Side * SmokeField.Cell)
#define AFTERFALL_SMOKE_CONTRAST 0.34 // minimum contrast for a visible figure, capped by sight through the cloud
#define AFTERFALL_SMOKE_THICK 1.0 // hidden per metre of the first thick smoke
#define AFTERFALL_SMOKE_CLOSE 0.09 // and how fast it closes after that: half the light gets through 0.7 m of it, a ninth through AFTERFALL_SMOKE_HIDES, nothing through 2.2 m
#define AFTERFALL_SMOKE_HIDES 1.5 // metres of thick smoke that hide somebody in the simulation (SmokeField.HidesAfter)
#define AFTERFALL_SMOKE_SHARED 1.453 // hidden per metre where there are several clouds: what each lets through is multiplied, so only this way as much hides in two of them as in one
#define AFTERFALL_SMOKE_MEAN 0.43 // of the billows

struct AfterfallCloud
{
    float reach;     // metres it has spread
    float thickness; // 1 while it pours, then less
    float height;    // where no ceiling is lower
    float age;       // seconds
    float seed;
    float3 drift;    // metres the wind has carried its billows
    float3 sun;      // direction to the sun or the moon
    float3 who;      // where the survivor stands
    float clear;     // metres round their middle that they fill themselves (more at the wheel)
    float within;    // how deep they stand in the smoke, 0..1
    float veil;      // how much of the smoke between them and the eye is taken away, 0..1
    float follows;   // 1 when the eye looks after them at all, 0 from the strategic view or in flight
    float light;     // share of its height that is only there for the eye above the survivor
    float several;   // 1 when there are others, 0 when it is the only one
};

// What gets through so many metres of thick smoke. Somebody is in sight in the simulation or is not, while real smoke would have
// swallowed them long before the line is crossed: here they are plain to see up to it, and lost right behind it.
float AfterfallSmokeLeft(float metres, float several)
{
    metres = min(metres, 4.0);
    float squared = metres * metres;
    return exp(-metres * lerp(AFTERFALL_SMOKE_THICK + AFTERFALL_SMOKE_CLOSE * squared * squared, AFTERFALL_SMOKE_SHARED, several));
}

// The billows give the smoke its look, but not the say over who is seen through it. `plain`: metres of thick smoke without them,
// as the simulation counts them; `body`: 1 for what is as high over the floor as somebody who stands there, 0 for the ground and the sky.
float AfterfallSmokeFair(float left, float plain, float body, float several)
{
    // The steps of the march may miss the simulation's count by some centimetres: in doubt somebody is seen rather than lost.
    float counted = AfterfallSmokeLeft(max(plain - 0.05, 0.0), 0.0);
    float most = max(counted, saturate((AFTERFALL_SMOKE_HIDES - 0.05 - plain) / 0.6)), least = min(counted, AFTERFALL_SMOKE_CONTRAST);
    // One cloud does not know how much the others hide: here the billows of each may only be some centimetres more or less.
    float fewer = exp(-AFTERFALL_SMOKE_SHARED * max(plain - 0.12, 0.0)), more = exp(-AFTERFALL_SMOKE_SHARED * (plain + 0.1 * saturate(plain * 2.0)));
    return lerp(left, clamp(left, lerp(least, more, several), lerp(most, fewer, several)), body);
}

// How thick the smoke is but for its billows, as SmokeField.Thick has it (0..1): what hides somebody in the simulation is
// thick in the picture. `side` and `above` come out for the billows, `up` is over the floor.
float AfterfallCloudShape(float4 plan, AfterfallCloud cloud, float height, out float up, out float top)
{
    float front = cloud.reach + 0.55, share = saturate(plan.x / front);
    up = height - plan.z;
    // It stands highest in its middle and lies low at its rim, or fills the room up to the ceiling.
    float dome = cloud.height * sqrt(1.0 - share * share * 0.8) * (0.45 + 0.55 * saturate(cloud.reach / 4.0));
    float room = plan.w - plan.z;
    top = min(dome, room);
    float side = (front - plan.x) / (0.5 + front * 0.28);
    // A ceiling flattens it: there it is as thick as anywhere, and over it there is none.
    float above = dome < room ? (top - up) / (0.35 + top * 0.42) : up > top + 0.3 ? -1.0 : max((top - up) * 20.0, 0.0);
    return min(min(side, above), 1.0);
}

float AfterfallCloudOpen(float4 plan, float up)
{
    return smoothstep(0.42, 0.58, plan.y) * step(-0.4, up);
}

// x: how thick (0..1); y: how deep under the open air above it (m); z: height over the floor (m); w: how thick without the billows.
float4 AfterfallCloudAt(TEXTURE3D_PARAM(noise, smp), TEXTURE2D_PARAM(field, clampSmp), AfterfallCloud cloud, float3 p, float detail)
{
    float up, top;
    float4 plan = SAMPLE_TEXTURE2D_LOD(field, clampSmp, p.xz / AFTERFALL_SMOKE_SPAN + 0.5, 0.0);
    float shape = AfterfallCloudShape(plan, cloud, p.y, up, top);
    if (shape <= -0.42) return float4(0.0, 0.0, up, 0.0);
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
    billow -= AFTERFALL_SMOKE_MEAN;
    float open = AfterfallCloudOpen(plan, up);
    // They bite into it more than they stand out over the edge the simulation knows, or they would hide who stands before it.
    float rolls = billow * 1.9 * (1.25 - 0.65 * saturate(shape)) * (billow > 0.0 ? lerp(0.8, 1.0, saturate(shape * 3.0)) : 1.0);
    float body = saturate(shape * 1.75 + rolls) * open;
    // No billow stands out farther than the box that is drawn round it.
    body *= saturate((shape + 0.42) * 6.0);
    // Thinning, it falls apart: the thin places open first. On the whole it is as thin as the simulation has it.
    body *= cloud.thickness * saturate(1.0 + billow * 3.2 * (1.0 - cloud.thickness));
    return float4(body, max(top - up, 0.0) * cloud.light, up, saturate(shape * 1.75) * open * cloud.thickness);
}

// How far the survivor themself sees: the light that gets to them from `at` through the smoke round them. From the eye behind
// and above them it may be another matter, but what they cannot see their player is not shown.
float AfterfallSmokeSight(TEXTURE2D_PARAM(field, clampSmp), AfterfallCloud cloud, float3 at)
{
    float3 from = cloud.who + float3(0.0, clamp(at.y - cloud.who.y, 0.4, 1.25), 0.0), way = at - from;
    float away = length(way);
    way /= max(away, 1e-3);
    // A sum of steps that get longer; their own arms and what they hold are not in it.
    float span = min(away - cloud.clear, 3.4 / max(cloud.thickness, 0.2)), smoke = 0.0;
    if (span <= 0.0) return 1.0;
    for (float i = 0.5; i < 7.0; i += 1.0)
    {
        float u = i / 7.0, up, top;
        float3 p = from + way * (cloud.clear + span * u * u);
        float4 plan = SAMPLE_TEXTURE2D_LOD(field, clampSmp, p.xz / AFTERFALL_SMOKE_SPAN + 0.5, 0.0);
        smoke += saturate(AfterfallCloudShape(plan, cloud, p.y, up, top) * 1.75) * AfterfallCloudOpen(plan, up) * u;
    }
    // The half metre they fill counts in the simulation.
    return AfterfallSmokeLeft(smoke * (span * 2.0 / 7.0) * cloud.thickness * (AFTERFALL_SMOKE_HIDES / (AFTERFALL_SMOKE_HIDES - 0.5 * cloud.thickness)), cloud.several);
}

// What a ray gathers from `near` to `far` (m), where the solid world begins at `solid`: rgb is a weight for the light from
// above, from the sun and from around; w what gets through. `where`: how far away the smoke is that is seen, and how deep (m).
float4 AfterfallCloudRay(TEXTURE3D_PARAM(noise, smp), TEXTURE2D_PARAM(field, clampSmp), AfterfallCloud cloud, float3 eye, float3 ray, float near, float far, float solid, float steps, float dither, out float2 where)
{
    float through = 1.0, left = 1.0, pace = 0.12, ends = min(far, solid);
    float metres = 0.0, plain = 0.0; // of thick smoke so far, with its billows and without
    float3 gathered = float3(0.0, 0.0, 0.0), seen = gathered;
    float2 behind = 0.0, seenAt = 0.0; // how far away, as a sum
    // Of the smoke before the survivor only a veil is left, or they would be lost in it to their own player.
    float3 middle = cloud.who + float3(0.0, 1.0, 0.0);
    float passes = dot(middle - eye, ray);
    float3 off = eye + ray * passes - middle;
    off.y = max(abs(off.y) - 0.8, 0.0);
    float veil = max(cloud.veil, 1.0 - smoothstep(cloud.clear * 1.1, cloud.clear * 1.1 + 1.1, length(off))) * cloud.follows * step(0.0, passes);
    float stands = eye.y + ray.y * solid; // how high it is, what is seen there
    float upright = smoothstep(0.1, 0.35, stands) * (1.0 - smoothstep(1.9, 2.3, stands));
    float veiled = 0.28 / (AFTERFALL_SMOKE_THICK * max(passes, 2.0)); // three quarters of the light get through
    float begins = clamp(passes - 0.3, near, max(ends, near));
    // The way to the survivor, that to the solid world, and once they stand in it that beyond.
    for (int part = 0; part < 3; part++)
    {
        float from = part == 0 ? near : part == 1 ? (veil >= 0.98 ? begins : near) : max(ends, near), to = part == 0 ? begins : part == 1 ? ends : far;
        if (to <= from || (part == 0 && (veil < 0.98 || begins <= near + 0.05)) || (part == 2 && cloud.within <= 0.0)) continue;
        // Close steps first: that is where the eye can tell. The veil takes only a few.
        float count = part == 0 ? 5.0 : part == 1 ? steps : 8.0, step_ = max((to - from) / count, 0.12), first = part == 1 ? step_ * 0.45 : step_, grow = 2.0 * (step_ - first) / max(count - 1.0, 1.0);
        pace = first;
        for (float i = 0.0; i < count; i += 1.0)
        {
            // What the simulation counts is added up to the end, or a thick billow before thin smoke would pass for all of it.
            if (from >= to || (through < 0.012 && (part == 2 || plain > 2.2))) break;
            // Each step is looked at somewhere else in its length by each of four pixels, or the steps would show as bands.
            float wide = min(pace, to - from), t = from + wide * dither;
            float3 p = eye + ray * t;
            float4 here = AfterfallCloudAt(TEXTURE3D_ARGS(noise, smp), TEXTURE2D_ARGS(field, clampSmp), cloud, p, part == 1 ? 1.0 : 0.0);
            float share = lerp(1.0, lerp(veiled, 1.0, smoothstep(passes - 0.3, passes + 1.1, t)), veil) * saturate((t + 0.1) / 0.9) * wide;
            plain += here.w * share;
            if (here.x > 0.004 && through >= 0.012)
            {
                metres += here.x * share;
                float rest = AfterfallSmokeLeft(metres, cloud.several), gone = through - rest;
                // The side to the sun is bright: how much smoke lies between here and it, looked for once.
                float beyond = AfterfallCloudAt(TEXTURE3D_ARGS(noise, smp), TEXTURE2D_ARGS(field, clampSmp), cloud, p + cloud.sun * 0.65, 0.0).x;
                float sunward = exp(-(here.x * 0.35 + beyond * 1.25) * min(here.y / max(cloud.sun.y, 0.3), 2.4) * 0.8);
                float sky = exp(-here.x * here.y * 0.36) * 0.7 + 0.3;
                float powder = 0.55 + 0.45 * saturate(here.x * 2.2);
                gathered += gone * float3(sky, sunward * powder, 1.0);
                behind += gone * float2(t, t * t);
                through = rest;
            }
            from += pace;
            pace += grow;
        }
        if (part == 1 || part == 0)
        {
            // Keep the sight limit through head height. Above it the billows define the outline.
            left = part == 1 ? AfterfallSmokeFair(through, plain, upright, cloud.several) : through;
            float scaled = (1.0 - left) / max(1.0 - through, 0.05);
            seen = gathered * scaled;
            seenAt = behind * scaled;
        }
    }
    if (cloud.within > 0.0)
    {
        float sight = AfterfallSmokeSight(TEXTURE2D_ARGS(field, clampSmp), cloud, eye + ray * min(solid, 60.0));
        float sees = lerp(1.0, sight, cloud.within), more = max(left - sees, 0.0);
        // What closes in is the smoke a step or two from them.
        float3 round = eye + ray * (max(passes, 0.0) + 1.2) - middle;
        round = middle + round * min(1.0, 2.2 / max(length(round), 1e-3));
        float4 here = AfterfallCloudAt(TEXTURE3D_ARGS(noise, smp), TEXTURE2D_ARGS(field, clampSmp), cloud, round, 0.0);
        float turns = SAMPLE_TEXTURE3D_LOD(noise, smp, round * 0.13 - cloud.drift * 0.1 + float3(cloud.seed, -cloud.age * 0.02, cloud.age * 0.012), 0.0).r - AFTERFALL_SMOKE_MEAN;
        float3 closes = float3(exp(-here.y * 0.36) * 0.7 + 0.3, exp(-1.28 * min(here.y / max(cloud.sun.y, 0.3), 2.4)), 1.0) * (0.98 + 0.26 * turns);
        float there = max(passes, 0.0) + 1.0;
        float2 closesAt = float2(there, there * there + 0.2);
        // The shoulder camera can look through more smoke than the survivor, especially off to one side.
        // Keep the same minimum contrast as SmokeFair at body height, bounded by the survivor's own sight.
        float floorLight = min(sight, AFTERFALL_SMOKE_CONTRAST) * cloud.within * upright * (1.0 - cloud.several);
        left = max(left - more, floorLight);
        // It is as bright before what is lost in it as beside that, or a dark shape would give away what nobody there can see.
        seen = lerp(seen + closes * more, (gathered + closes * through) * (1.0 - left), cloud.within);
        seenAt = lerp(seenAt + closesAt * more, (behind + closesAt * through) * (1.0 - left), cloud.within);
    }
    float hidden = 1.0 - left;
    where = hidden > 1e-4 ? seenAt / hidden : float2(near, near * near);
    where.y = sqrt(max(where.y - where.x * where.x, 0.0));
    return float4(seen, left);
}

#endif
