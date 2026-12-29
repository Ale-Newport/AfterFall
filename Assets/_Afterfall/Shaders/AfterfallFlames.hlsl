// What fire looks like, for everything that burns (Flames.shader): a tongue on a card that turns to the camera, the embers
// that fly up, the bed of coals under it and the flames behind the glass of a stove. `noise` is the cube of noise of
// CloudNoise.cs. Lengths are in metres and speeds in metres a second, so a stove's flames are small and quick beside those
// of a burning patch, not the same ones scaled down.
#ifndef AFTERFALL_FLAMES_INCLUDED
#define AFTERFALL_FLAMES_INCLUDED

// The grading of the night takes colour out of the picture; what burns gets `more` of it beforehand (FireMaterials.cs).
float3 AfterfallFireHue(float3 colour, float more)
{
    float grey = dot(colour, float3(0.2126, 0.7152, 0.0722));
    // Blue cannot go below nothing, so what the grading adds of it is answered with green, or an orange fire turns pink.
    return max(grey + (colour - grey) * max(more, 1.0), 0.0) * float3(1.0, 1.0 + 0.6 * max(more - 1.0, 0.0), 1.0);
}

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

// How hot a point of a tongue is, 0 to about 1.5. `at`: across the card -1..1 and up it 0..1; `size`: half its width and its
// height; `spilt`: 1 for fuel burning on the ground, whose tongues have no foot of their own but run into each other.
float AfterfallTongue(TEXTURE3D_PARAM(noise, smp), float2 at, float2 size, float seed, float now, float lean, float spilt)
{
    float2 m = at * size;
    float up = at.y;
    // The whole tongue snakes, more towards its tip, and the wind leans it. A high one bends in one long sweep, not in kinks.
    float bends = 0.5 / (0.6 + 1.1 * size.y);
    float snake = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(seed * 3.7, (m.y - now * 1.3) * bends, now * 0.13 + seed), 0.0).a - 0.5;
    float x = m.x - (snake * 0.75 + lean) * up * size.y * 0.5;
    float rise = 1.15 + 0.55 * size.y;
    float3 q = float3(x * lerp(2.3, 3.1, spilt) + seed * 11.3, m.y * 0.72 - now * rise * 0.72, seed * 5.1 + now * 0.17);
    float4 broad = SAMPLE_TEXTURE3D_LOD(noise, smp, q * 0.6, 0.0);
    q.xy += (broad.ba - 0.5) * float2(0.34, 0.16);
    float n = SAMPLE_TEXTURE3D_LOD(noise, smp, q, 0.0).b;
    float fine = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(q.x * 2.1, q.y * 1.7 - now * 0.35, q.z + 0.37), 0.0).b;
    n = n * 0.68 + fine * 0.32;
    // A bud at the foot that narrows to a tip; the tip comes and goes.
    float reach = 0.62 + 0.38 * broad.a + snake * 0.25;
    float y = up / max(reach, 0.3);
    float wide = size.x * 0.72 * lerp(sqrt(saturate(y * 7.0 + 0.12)), 1.22 - 0.5 * saturate(y * 2.2), spilt) * pow(saturate(1.0 - y * 0.86), 0.62);
    float body = 1.0 - abs(x) / max(wide, 0.004);
    // Low down it is one body; higher up the billows cut through it, so that pieces tear off and burn out.
    float low = spilt * saturate(1.7 - size.y * 1.7);
    float torn = lerp(lerp(0.35, 1.7, spilt), lerp(2.3, 2.9, spilt), saturate(y * 1.15));
    float heat = body * lerp(0.95, 0.72, spilt) + (n - 0.52) * torn - max(y - lerp(0.55, 0.3, low), 0.0) * lerp(0.75, 1.35, low);
    // Over spilt fuel the vapour is hardly alight yet.
    heat *= lerp(1.0, 0.3 + 0.7 * saturate(m.y / 0.16), spilt);
    // It licks up out of what burns, from no straight line, and nothing reaches the edge of the card.
    float foot = 1.0 - smoothstep(0.0, 0.05 + 0.16 * at.x * at.x + 0.09 * broad.a, m.y / (0.35 + 0.65 * size.y));
    return heat - foot * lerp(1.1, 0.6, spilt) - smoothstep(0.86, 1.0, abs(at.x)) * 2.0 - smoothstep(0.88, 1.0, up) * 2.0;
}

// The light of that heat (linear): red and thin at the rims, yellow within.
float3 AfterfallFlameColour(float heat)
{
    float3 colour = lerp(float3(0.42, 0.035, 0.002), float3(1.25, 0.30, 0.022), smoothstep(0.02, 0.45, heat));
    colour = lerp(colour, float3(2.2, 0.80, 0.095), smoothstep(0.4, 1.0, heat));
    return lerp(colour, float3(2.9, 1.52, 0.33), smoothstep(1.0, 1.65, heat));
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

// Fire under a black crust: it shows in the cracks, and where the air gets at it the crust itself glows a dull red.
float AfterfallCracks(TEXTURE3D_PARAM(noise, smp), float2 m, float seed, float now)
{
    float2 bend = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(m * 1.1, seed + 0.31), 0.0).ba - 0.5;
    float4 crust = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(m * 2.1 + bend * 0.12, seed), 0.0);
    float breath = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(m * 0.5 + now * 0.045, now * 0.06 + seed), 0.0).a;
    float crack = saturate(1.0 - abs(crust.b - 0.5) * 7.0), fine = saturate(1.0 - abs(crust.a - 0.5) * 9.0);
    crack = max(crack * crack, fine * fine * 0.6);
    return crack * (0.12 + 0.85 * breath) * (0.45 + 0.9 * crust.r) + smoothstep(0.35, 0.8, breath + (crust.g - 0.5) * 0.35) * (1.0 - crust.g * 0.8) * 0.5;
}

// A bed of coals seen from above: x how brightly this point glows, y how much of the bed is here at all.
float2 AfterfallCoals(TEXTURE3D_PARAM(noise, smp), float2 at, float radius, float seed, float now)
{
    float2 m = at * radius;
    float4 cells = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(m * 1.55, seed), 0.0);
    float here = 1.0 - smoothstep(0.55, 1.0, length(at) + (cells.r - 0.5) * 0.55);
    return float2(AfterfallCracks(TEXTURE3D_ARGS(noise, smp), m, seed, now) * (1.0 - length(at) * 0.6), here);
}

float3 AfterfallCoalColour(float glow)
{
    return lerp(float3(0.5, 0.03, 0.001), float3(2.6, 0.62, 0.05), saturate(glow)) * glow;
}

// One look at the noise on level ground, blurred where a pixel covers more than its grain; `turn`: which way it lies, in radians.
float4 AfterfallBurntNoise(TEXTURE3D_PARAM(noise, smp), float2 m, float turn, float often, float slice, float pixel)
{
    float s, c;
    sincos(turn, s, c);
    float2 q = float2(m.x * c - m.y * s, m.x * s + m.y * c) * often;
    return SAMPLE_TEXTURE3D_LOD(noise, smp, float3(q, slice), log2(max(pixel * often * 64.0, 1.0)));
}

// Burnt ground (Scorch.shader): what of it is seen instead of the ground under it.
struct AfterfallBurnt
{
    float3 albedo; // of char, ash, torn earth and singed grass
    float cover;   // how much of the ground under it they hide
    float3 glow;   // what still burns in it
    float2 slope;  // of its relief, along x and z
};

// `at` -1..1 over the mark, `pixel` the metres a pixel covers there. `soft`: 1 for grass and earth, 0 for what is hard and only
// gets sooty; `torn`: 1 for a blast, which digs itself in, 0 for fuel, which leaves ash.
AfterfallBurnt AfterfallScorch(TEXTURE3D_PARAM(noise, smp), float2 at, float radius, float pixel, float seed, float now, float strength, float heat, float rays, float soft, float torn)
{
    AfterfallBurnt burnt;
    float r = length(at), way = seed * 2.4;
    float2 m = at * radius, round = at / max(r, 1e-4);
    // Each look lies another way, and a slow drift bends them, or their cells and repeats would line up like a weave.
    float4 broad = AfterfallBurntNoise(TEXTURE3D_ARGS(noise, smp), m, way, 0.23, seed, max(pixel, 0.6));
    float2 bent = m + (broad.ba - 0.5) * 0.5;
    float4 cells = AfterfallBurntNoise(TEXTURE3D_ARGS(noise, smp), bent, way + 0.9, 0.41, seed + 0.37, pixel);
    float4 fine = AfterfallBurntNoise(TEXTURE3D_ARGS(noise, smp), bent, way + 2.3, 1.3, seed + 0.71, pixel);
    float4 grit = AfterfallBurntNoise(TEXTURE3D_ARGS(noise, smp), bent, way + 3.8, 4.7, seed + 0.13, pixel);
    // Thrown out from the middle of a blast in the first instant: a few broad tongues and thinner streaks between them.
    float ray = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(round * 0.42, seed + r * 0.1), 0.0).b * 0.6 + SAMPLE_TEXTURE3D_LOD(noise, smp, float3(round * 1.3, seed + 0.5 + r * 0.1), 0.0).b * 0.4;
    float edge = r + (broad.b - 0.5) * 0.25 + (cells.b - 0.5) * 0.34 + (fine.b - 0.5) * 0.14 + (ray - 0.5) * rays;
    float blades = edge + (grit.g - 0.5) * 0.16 + (grit.b - 0.5) * 0.1;

    // Soot on what is hard: densest in the middle, thinner outwards, with the joints and the grain of the ground in it.
    float soot = 1.0 - smoothstep(0.24, 0.94, edge + (grit.r - 0.5) * 0.08);
    float3 hard = lerp(float3(0.034, 0.031, 0.028), float3(0.013, 0.0125, 0.012), saturate(soot * 1.5 - 0.2)) * (0.75 + 0.5 * grit.r);
    // On grass the char ends in a frayed line, and beyond it a hand's breadth is singed the colour of straw.
    float charred = 1.0 - smoothstep(0.52, 0.64, blades), singed = 1.0 - smoothstep(0.64, 0.9, blades);
    float3 straw = lerp(float3(0.085, 0.052, 0.023), float3(0.19, 0.13, 0.058), saturate(grit.g * 0.7 + fine.r * 0.5 - 0.1));
    float3 black = float3(0.02, 0.0165, 0.014) * (0.3 + 0.8 * grit.g + 0.6 * fine.r);
    // A blast lays the earth bare in the middle and throws it over the grass around.
    float bare = torn * (1.0 - smoothstep(0.16, 0.4, edge)), flung = torn * (1.0 - smoothstep(0.55, 0.98, r)) * smoothstep(0.62, 0.74, fine.g * 0.45 + grit.g * 0.55);
    float3 earth = lerp(float3(0.026, 0.018, 0.012), float3(0.115, 0.077, 0.045), saturate(grit.g * 0.75 + fine.r * 0.6 - 0.3));
    float3 grown = lerp(lerp(straw, black, charred), earth, max(bare * 0.85, flung * 0.75));

    // Ash lies as dust where it burnt longest.
    float ash = smoothstep(0.42, 0.78, cells.r * 0.5 + fine.r * 0.25 + grit.g * 0.35 - 0.05) * (1.0 - smoothstep(0.3, 0.6, edge)) * lerp(0.75, 0.35, torn) * lerp(0.3, 1.0, soft);
    burnt.albedo = lerp(lerp(hard, grown, soft), float3(0.21, 0.2, 0.185) * (0.55 + 0.7 * grit.g), ash);
    burnt.cover = lerp(soot * 0.92, max(max(charred * 0.96, singed * 0.75), flung * 0.85), soft) * (1.0 - smoothstep(0.88, 1.0, r)) * strength;
    // The bowl a blast leaves, its rim, and the clods.
    float bowl = torn * (smoothstep(0.0, 0.25, r) * (1.0 - smoothstep(0.25, 0.42, r)) - 0.5 * smoothstep(0.38, 0.5, r) * (1.0 - smoothstep(0.5, 0.7, r)));
    burnt.slope = (round * (0.6 * bowl) + (fine.ba - 0.5) * 0.5 + (grit.ba - 0.5) * 0.9) * (soft * saturate(burnt.cover * 1.5));

    float glow = 0.0;
    if (heat > 0.0)
    {
        // In specks, where something is left to burn.
        float breath = SAMPLE_TEXTURE3D_LOD(noise, smp, float3(bent * 0.6 + now * 0.08, now * 0.16 + seed), 0.0).b;
        glow = AfterfallCracks(TEXTURE3D_ARGS(noise, smp), bent * 0.8, seed, now) * smoothstep(0.42, 0.72, breath + (fine.g - 0.5) * 0.3) * heat * (1.0 - smoothstep(0.35, 0.7, edge));
    }
    burnt.glow = AfterfallCoalColour(glow);
    return burnt;
}

#endif
