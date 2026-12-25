// The edge of the sea: waves that break where it grows shallow (the water shader draws them by its depth) and run up
// the sand (the ground shader draws that part, by the height over the sea). Both keep the same time.
#ifndef AFTERFALL_SURF_INCLUDED
#define AFTERFALL_SURF_INCLUDED

#include "AfterfallWet.hlsl"

float4 _AfterfallSurf; // the sea's level; 1 where there is a sea (WorldBuilder.BuildWater)

// When the waves arrive at a stretch of the coast, in waves: every seven seconds, not everywhere at once.
float AfterfallWaves(float2 world)
{
    return _Time.y * 0.143 + AfterfallNoise(world * 0.019) * 1.6 + AfterfallNoise(world * 0.0063 + 5.1) * 2.3;
}

// Waves break in stretches of the shore, not along the whole of it at once; the stretches wander.
float AfterfallBreak(float2 world)
{
    return smoothstep(0.3, 0.68, AfterfallNoise(world * 0.031 + float2(_Time.y * 0.021, _Time.y * -0.013)));
}

// Foam torn into lace: 0 none, 1 closed.
float AfterfallFoam(float2 world, float amount)
{
    float2 drift = float2(_Time.y * 0.11, _Time.y * -0.07);
    float torn = AfterfallNoise(world * 1.7 + drift) * 0.5 + AfterfallNoise(world * 4.3 - drift * 1.9) * 0.32 + AfterfallNoise(world * 9.7 + drift) * 0.18;
    return smoothstep(0.86 - amount * 0.7, 1.3 - amount * 0.7, torn + 0.12);
}

// Breaking waves over a bed this far below the surface.
float AfterfallBreakers(float2 world, float depth)
{
    float since = frac(depth * 0.62 + AfterfallWaves(world)); // 0 as the crest passes
    float crest = (1.0 - smoothstep(0.0, 0.5, since)) * smoothstep(2.9, 0.9, depth);
    return AfterfallFoam(world, saturate(crest * (0.35 + 0.65 * AfterfallBreak(world)) + 0.4 * smoothstep(0.35, 0.0, depth)));
}

// The wash on the sand at a height above the sea. x: how wet the sand is, y: water standing on it now, z: foam.
float3 AfterfallWash(float2 world, float above)
{
    float since = frac(AfterfallWaves(world)); // runs up fast and drains slowly
    float up = smoothstep(0.0, 0.3, since) * (1.0 - smoothstep(0.34, 1.0, since));
    float reach = 0.05 + (0.3 + 0.22 * AfterfallNoise(world * 0.13 + 2.7)) * up + (AfterfallNoise(world * 0.9) - 0.5) * 0.06;
    float wet = 1.0 - smoothstep(0.42, 0.7, above + (AfterfallNoise(world * 0.31) - 0.5) * 0.2);
    float film = 1.0 - smoothstep(reach - 0.05, reach, above);
    float edge = film * smoothstep(reach - 0.2, reach - 0.02, above);
    return float3(wet, film, film * AfterfallFoam(world, 0.15 + edge * (0.25 + 0.45 * AfterfallBreak(world))));
}

#endif
