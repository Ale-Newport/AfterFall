// What fire looks like, for everything that burns (Flames.shader): a tongue on a card that turns to the camera, the embers
// that fly up, the bed of coals under it and the flames behind the glass of a stove. `noise` is the cube of noise of
// CloudNoise.cs. Lengths are in metres and speeds in metres a second, so a stove's flames are small and quick beside those
// of a burning patch, not the same ones scaled down.
#ifndef AFTERFALL_FLAMES_INCLUDED
#define AFTERFALL_FLAMES_INCLUDED

// How much of one tongue burns: they come up one after the other and go out the same way, the first of them last.
float AfterfallShare(float strength, float rank)
{
    return saturate(strength * 1.7 - rank * 0.75) * lerp(0.75, 1.0, saturate(strength)) + max(strength - 1.0, 0.0) * 0.6;
}

// A corner of a card that stands on `foot` and turns to the camera about the upright.
float3 AfterfallTongueCorner(float3 foot, float2 corner, float2 size, float3 eye)
{
    float3 to = eye - foot;
    float2 side = normalize(float2(to.z, -to.x) + float2(1e-4, 0.0));
    return foot + float3(side.x * corner.x * size.x, corner.y * size.y, side.y * corner.x * size.x);
}

// How hot a point of a tongue is, 0 to about 1.5. `at`: across the card -1..1 and up it 0..1; `size`: half its width and its height.
float AfterfallTongue(TEXTURE3D_PARAM(noise, smp), float2 at, float2 size, float seed, float now, float lean)
{
    float2 m = at * size;
    float up = at.y;
    // The whole tongue snakes, more towards its tip, and the wind leans it.
    float snake = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(seed * 3.7, m.y * 0.5 - now * 0.62, now * 0.11 + seed), 0.0).a - 0.5;
    float x = m.x - (snake * 0.75 + lean) * up * size.y * 0.5;
    float rise = 1.15 + 0.55 * size.y;
    float3 q = float3(x * 2.3 + seed * 11.3, m.y * 0.72 - now * rise * 0.72, seed * 5.1 + now * 0.17);
    float4 broad = SAMPLE_TEXTURE3D_LOD(noise, smp, q * 0.6, 0.0);
    q.xy += (broad.ba - 0.5) * float2(0.34, 0.16);
    float n = SAMPLE_TEXTURE3D_LOD(noise, smp, q, 0.0).b;
    float fine = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(q.x * 2.1, q.y * 1.7 - now * 0.35, q.z + 0.37), 0.0).b;
    n = n * 0.68 + fine * 0.32;
    // A bud at the foot that narrows to a tip; the tip comes and goes.
    float reach = 0.62 + 0.38 * broad.a + snake * 0.25;
    float y = up / max(reach, 0.3);
    float wide = size.x * 0.72 * sqrt(saturate(y * 7.0 + 0.12)) * pow(saturate(1.0 - y * 0.86), 0.62);
    float body = 1.0 - abs(x) / max(wide, 0.004);
    // Low down it is one body; higher up the billows cut through it, so that pieces tear off and burn out.
    float torn = lerp(0.35, 2.3, saturate(y * 1.15));
    float heat = body * 0.95 + (n - 0.52) * torn - max(y - 0.55, 0.0) * 0.75;
    // It licks up out of what burns, from no straight line, and nothing reaches the edge of the card.
    float foot = 1.0 - smoothstep(0.0, 0.05 + 0.16 * at.x * at.x + 0.09 * broad.a, m.y / (0.35 + 0.65 * size.y));
    return heat - foot * 1.1 - smoothstep(0.86, 1.0, abs(at.x)) * 2.0 - smoothstep(0.88, 1.0, up) * 2.0;
}

// The light of that heat (linear): red and thin at the rims, yellow within.
float3 AfterfallFlameColour(float heat)
{
    float3 colour = lerp(float3(0.42, 0.035, 0.002), float3(1.25, 0.30, 0.022), smoothstep(0.02, 0.45, heat));
    colour = lerp(colour, float3(2.3, 0.92, 0.14), smoothstep(0.4, 0.95, heat));
    return lerp(colour, float3(3.0, 1.75, 0.48), smoothstep(0.95, 1.5, heat));
}

// Flames behind an opening of `size` metres (from its middle and up from its foot): a low wall of them that never quite fills it.
float AfterfallHearth(TEXTURE3D_PARAM(noise, smp), float2 at, float2 size, float seed, float now, float strength)
{
    float2 m = at * size;
    float3 q = float3(m.x * 2.6 + seed * 7.1, m.y * 1.5 - now * 1.25, seed * 3.3 + now * 0.2);
    float4 broad = SAMPLE_TEXTURE3D_LOD(noise, smp, q * 0.55, 0.0);
    q.xy += (broad.ba - 0.5) * float2(0.4, 0.2);
    float n = SAMPLE_TEXTURE3D_LOD(noise, smp, q, 0.0).b * 0.65 + SAMPLE_TEXTURE3D_LOD(noise, smp, q * float3(2.2, 1.9, 1.0) + 0.3, 0.0).b * 0.35;
    return n * 1.5 + strength * 0.62 - 0.28 - at.y * (1.15 + 0.5 * at.x * at.x);
}

// Where an ember is on its way up (offset in metres) and how bright it still is (w).
float4 AfterfallEmber(float seed, float rise, float now, float2 lean)
{
    float life = 1.1 + frac(seed * 7.31) * 1.3;
    float turn = now / life + seed * 3.17, age = frac(turn), again = floor(turn);
    float a = seed * 47.0 + again * 2.4, b = frac(sin(again * 12.99 + seed * 78.2) * 437.58);
    float up = age * (1.35 - 0.35 * age) * rise * (0.45 + 0.75 * b);
    float spin = now * (2.0 + b * 3.0) + a;
    float2 drift = float2(cos(a), sin(a)) * (0.05 + 0.3 * age * b) * rise * 0.45 + lean * up * 0.8 + float2(sin(spin), cos(spin * 1.31)) * 0.05 * age * rise;
    // Not every one is there every time, and each goes out in its own height.
    float bright = smoothstep(0.0, 0.06, age) * (1.0 - smoothstep(0.35 + 0.5 * b, 0.55 + 0.45 * b, age)) * step(0.22, frac(b * 5.7));
    return float4(drift.x, up, drift.y, bright);
}

// A bed of coals seen from above: x how brightly this point glows, y how much of the bed is here at all.
float2 AfterfallCoals(TEXTURE3D_PARAM(noise, smp), float2 at, float radius, float seed, float now)
{
    float2 m = at * radius;
    float4 cells = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(m * 1.55, seed), 0.0);
    float breath = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(m * 0.5 + now * 0.045, now * 0.06 + seed), 0.0).a;
    float here = 1.0 - smoothstep(0.55, 1.0, length(at) + (cells.r - 0.5) * 0.55);
    float glow = smoothstep(0.62, 0.12, cells.g + (0.5 - breath) * 0.55) * (1.0 - length(at) * 0.55);
    return float2(max(glow, 0.0), here);
}

float3 AfterfallCoalColour(float glow)
{
    return lerp(float3(0.28, 0.018, 0.001), float3(2.1, 0.52, 0.05), saturate(glow)) * glow;
}

// Burnt ground (Scorch.shader), `at` -1..1 over the mark: rgb is what still glows in it, w what it leaves of the colour under it.
float4 AfterfallScorch(TEXTURE3D_PARAM(noise, smp), float2 at, float radius, float seed, float now, float strength, float heat, float rays)
{
    float r = length(at), a = atan2(at.y, at.x);
    float2 m = at * radius;
    float4 cells = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(m * 0.42, seed), 0.0);
    float4 fine = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(m * 1.6, seed + 0.5), 0.0);
    // Rays run out from the middle of a blast, thrown there in the first instant.
    float ray = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(cos(a) * 1.3, sin(a) * 1.3, seed + r * 0.1), 0.0).b;
    float edge = r + (cells.b - 0.5) * 0.4 + (ray - 0.5) * rays + (fine.b - 0.5) * 0.18;
    float burnt = (1.0 - smoothstep(0.28, 0.92, edge)) * (1.0 - smoothstep(0.88, 1.0, r)) * strength;
    float glow = 0.0;
    if (heat > 0.0)
    {
        float breath = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(m * 0.6 + now * 0.08, now * 0.16 + seed), 0.0).b;
        glow = smoothstep(0.78, 0.05, fine.g * 0.7 + cells.r * 0.25 + (0.6 - breath) * 0.8) * heat * (1.0 - smoothstep(0.35, 0.8, edge));
    }
    return float4(AfterfallCoalColour(glow), lerp(1.0, 0.13 + 0.12 * fine.r, burnt));
}

#endif
