// The fireball of an explosion and the black smoke it turns into (SmokeCloud.shader): nine billows thrown out from the
// middle, which cool within a second, rise, lean in the wind and thin out (SmokeClouds.Billows moves them). Positions are
// metres from the middle, on the ground. AfterfallSmoke.hlsl and AfterfallFlames.hlsl come first.
#ifndef AFTERFALL_BLAST_INCLUDED
#define AFTERFALL_BLAST_INCLUDED

#define AFTERFALL_BILLOWS 9

struct AfterfallBlast
{
    float age;     // seconds
    float size;    // 1 for a radius of 6 m
    float seed;
    float ceiling; // metres over the ground, or a large number
    float3 wind;   // metres a second
    float3 sun;    // direction to the sun or the moon
    float4 who;    // the survivor's middle; w: how much of the smoke between them and the eye is taken away, 0..1
    float4 billows[AFTERFALL_BILLOWS]; // middle, radius
};

// Seconds until the last of the smoke is gone.
float AfterfallBlastLasts(float size)
{
    return 8.0 + 5.0 * size;
}

// x: how thick (0..1), y: how near the middle of a billow (0..1).
float2 AfterfallBlastAt(TEXTURE3D_PARAM(noise, smp), TEXTURE2D_PARAM(field, clampSmp), AfterfallBlast blast, float3 p, float detail, out float cracks)
{
    float core = 0.0, sum = 0.0;
    for (int i = 0; i < AFTERFALL_BILLOWS; i++)
    {
        float3 d = p - blast.billows[i].xyz;
        float v = 1.0 - dot(d, d) / (blast.billows[i].w * blast.billows[i].w);
        v = max(v, 0.0);
        core = max(core, v);
        sum += v;
    }
    cracks = 0.0;
    if (sum <= 0.0) return float2(0.0, 0.0);
    float t = blast.age, wide = 0.34 / (blast.size * (1.0 + 0.5 * sqrt(t)));
    float3 q = (p - blast.wind * t * 0.35) * wide + float3(blast.seed, -t * 0.16 - 0.25 * (1.0 - exp(-t * 6.0)), blast.seed * 0.7);
    float4 broad = SAMPLE_TEXTURE3D_LOD(noise, smp, q, 0.0);
    float billow = broad.r;
    if (detail > 0.0)
    {
        float4 small = SAMPLE_TEXTURE3D_LOD(noise, smp, q * 2.9 + (broad.wzw - 0.5) * 0.2, 0.0);
        billow = billow * 0.58 + (small.r * 0.5 + small.g * 0.5) * 0.42;
        cracks = small.b;
    }
    // It bursts out in tongues and lumps and closes up as it slows.
    float body = saturate(min(sum, 1.0) * 1.7 + (billow - 0.64) * lerp(4.4, 3.0, saturate(t * 1.5)));
    float4 plan = SAMPLE_TEXTURE2D_LOD(field, clampSmp, p.xz / AFTERFALL_SMOKE_SPAN + 0.5, 0.0);
    // Nothing of it ends where a billow's ball does.
    // Along the ground it goes where the plan says; behind a wall it cannot get over it shows from the top of that upwards.
    float open_ = max(smoothstep(0.42, 0.58, plan.y), smoothstep(plan.w - 0.2, plan.w + 0.7, p.y));
    body *= saturate(sum * 6.0) * open_ * saturate((blast.ceiling - p.y) * 20.0) * step(-0.5, p.y - min(plan.z, 0.0));
    return float2(body, core);
}

// rgb: light that comes out of it (its own and what `sky`, `lamps` and `sunlight` give), w: what gets through. `where`: how far away and how deep (m).
float4 AfterfallBlastRay(TEXTURE3D_PARAM(noise, smp), TEXTURE2D_PARAM(field, clampSmp), AfterfallBlast blast, float3 eye, float3 ray, float near, float far, float steps, float dither,
    float3 sky, float3 lamps, float3 sunlight, float glow, float more, out float2 where)
{
    float t = blast.age, lasts = AfterfallBlastLasts(blast.size), old = saturate(t / lasts);
    // Hot for an instant; the last fire is seen through the smoke that closes over it.
    float heat = 1.2 * exp(-t / 0.38) * smoothstep(1.7, 0.5, t);
    float thick = lerp(3.4, 0.7, saturate(t / 6.0)) * pow(1.0 - old, 1.2) / blast.size;
    // Held in by a room it thins as it runs along the ceiling and into the next one.
    if (blast.ceiling < 50.0) thick *= lerp(1.0, 0.42, saturate(t / 2.0));
    float3 soot = lerp(float3(0.066, 0.061, 0.056), float3(0.23, 0.22, 0.21), saturate(t / 7.0));
    // Its lumps are lit from where most of the light comes: from the sun, and in the shade of a house from above. Light is thrown
    // about in it until little of its colour is left, or by night it would be a blue ghost. That of a fire stays that of a fire.
    float grey = dot(sky, float3(0.33, 0.34, 0.33)), fires = dot(lamps, float3(0.33, 0.34, 0.33)), shines = dot(sunlight, float3(0.33, 0.34, 0.33));
    float3 from = normalize(lerp(float3(0.3, 1.0, 0.15), blast.sun, shines / max(shines + grey + fires, 1e-4)));
    sky = lerp(float3(grey, grey, grey), sky, 0.3) + lerp(float3(fires, fires, fires), lamps, 0.7);
    sunlight = lerp(float3(shines, shines, shines), sunlight, 0.6);
    float bright = lerp(2.7, 1.3, saturate((t - 2.0) / 5.0)); // grown thin it is no brighter than what is round it
    float through = 1.0, weight = 0.0, pace = (far - near) / steps, at = near + pace * dither;
    float3 gathered = float3(0.0, 0.0, 0.0);
    where = 0.0;
    // Once the fire is out only a veil of it is left before the survivor, as with the smoke of a bomb.
    float passes = dot(blast.who.xyz - eye, ray);
    float3 off = eye + ray * passes - blast.who.xyz;
    off.y = max(abs(off.y) - 0.8, 0.0);
    float veil = (1.0 - smoothstep(0.7, 2.2, length(off))) * blast.who.w * step(0.0, passes) * smoothstep(0.7, 1.6, t);
    for (float i = 0.0; i < steps; i += 1.0)
    {
        if (at >= far || through < 0.02) break;
        float3 p = eye + ray * at;
        float cracks, unused;
        float2 here = AfterfallBlastAt(TEXTURE3D_ARGS(noise, smp), TEXTURE2D_ARGS(field, clampSmp), blast, p, 1.0, cracks);
        if (here.x > 0.004)
        {
            float gone = 1.0 - exp(-here.x * thick * pace * saturate((at - 0.3) / 1.2) * lerp(1.0, smoothstep(passes - 0.3, passes + 1.0, at) * 0.9 + 0.1, veil));
            float hot = heat * (0.55 + 0.75 * here.y) + (cracks - 0.62) * (0.35 + heat * 1.1) - (1.0 - here.y) * 0.32 * saturate(t * 3.0);
            float3 fire = AfterfallFireHue(AfterfallFlameColour(max(hot, 0.0) * 1.3) * smoothstep(0.05, 0.4, hot), more) * (1.0 + 5.0 * exp(-t / 0.08));
            float beyond = AfterfallBlastAt(TEXTURE3D_ARGS(noise, smp), TEXTURE2D_ARGS(field, clampSmp), blast, p + from * 0.7 * blast.size, 0.0, unused).x;
            float lit = exp(-(beyond * 1.5 + here.x * 0.4) * thick * 0.75);
            float open_ = 0.35 + 0.65 * exp(-here.y * 1.7);
            // Also where no sun gets to, its lumps stand out from the hollows between them.
            float3 own = soot * (sky * (open_ * (0.35 + bright * lit)) + sunlight * lit);
            gathered += through * gone * (own + fire * glow);
            weight += through * gone;
            where += through * gone * float2(at, at * at);
            through *= 1.0 - gone;
        }
        at += pace;
    }
    where = weight > 1e-4 ? where / weight : float2(near, near * near);
    where.y = sqrt(max(where.y - where.x * where.x, 0.0));
    return float4(gathered, through);
}

#endif
