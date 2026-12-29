// One puff of smoke, dust or powder (Puffs.shader): where it has got to, and how much of it a point of its card shows.
#ifndef AFTERFALL_PUFFS_INCLUDED
#define AFTERFALL_PUFFS_INCLUDED

// How far a puff has come after `age` seconds: the push it was given is soon spent, then the air carries it.
float3 AfterfallPuffWay(float3 push, float drag, float rise, float3 wind, float share, float age)
{
    float given = (1.0 - exp(-drag * age)) / max(drag, 1e-3);
    float carried = age - (1.0 - exp(-1.4 * age)) / 1.4;
    return push * given + wind * (share * carried) + float3(0.0, rise * (age * 0.75 + given * 0.25), 0.0);
}

// Opacity 0..1 of a point of the card (corner -1..1) of a puff that grows `wide` (m); `slope` is how its surface turns there, for the light.
float AfterfallPuffBody(TEXTURE3D_PARAM(noise, smp), float2 corner, float wide, float seed, float age, float gone, out float2 slope)
{
    // What is large has more billows, not larger ones.
    float r = length(corner), finer = saturate((wide - 0.9) * 0.6);
    // Each looks at the noise turned its own way, or the cells of it would give all of them the same upright edges.
    float turn = seed * 41.0, c = cos(turn), s = sin(turn);
    float2 lies = corner * lerp(0.27, 0.41, finer) - float2(0.0, age * 0.05);
    float3 q = float3(lies.x * c - lies.y * s, lies.x * s + lies.y * c, seed * 3.1 + age * 0.045) + float3(seed * 1.7, seed * 0.9, 0.0);
    float4 broad = SAMPLE_TEXTURE3D_LOD(noise, smp, q, 0.0);
    float4 small = SAMPLE_TEXTURE3D_LOD(noise, smp, q * lerp(2.3, 2.7, finer) + float3(0.0, 0.0, broad.a * 0.12), 0.0);
    float billow = broad.r * 0.6 + small.r * 0.28 + small.g * 0.12;
    // It is thickest in its middle, and what is thin goes first as it gets old.
    float body = (1.0 - r) * 1.5 + (billow - 0.5) * lerp(1.35, 1.75, finer) - gone * 0.55;
    slope = corner * 0.85 + (float2(small.a, small.b) - 0.5) * 0.9 + (broad.ab - 0.5) * 0.7;
    return smoothstep(0.05, 0.85, body) * (1.0 - smoothstep(0.85, 1.0, r));
}

#endif
