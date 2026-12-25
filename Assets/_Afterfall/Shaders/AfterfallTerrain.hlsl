#ifndef AFTERFALL_TERRAIN_INCLUDED
#define AFTERFALL_TERRAIN_INCLUDED

// URP's terrain lighting with our own ground response in front of it. The three terrain shaders
// (first four layers, further layers, baked distance colour) all include this file, which wraps
// the one lighting call of TerrainLitPasses.hlsl and leaves the rest of the package code as it is.
//
// No ground of ours is metal, so a terrain layer's metallic value says how sealed it is instead:
// 1 for asphalt, paving and road paint, 0 for everything that grows, crumbles or soaks.

#define _NORMALMAP 1

#include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "AfterfallWet.hlsl"

half4 AfterfallTerrainPBR(InputData inputData, half3 albedo, half sealedness, half3 specular, half smoothness,
    half occlusion, half3 emission, half alpha)
{
    half3 ground = normalize(inputData.tangentToWorld[2]);
    UNITY_BRANCH
    if (sealedness > 0.05h)
    {
        // Traffic, repairs and years of weather: broad tones that hide the texture's repeat.
        float2 p = inputData.positionWS.xz + _AfterfallOrigin.xz;
        half tone = (AfterfallNoise(p * 0.045) - 0.5) * 0.18 + (AfterfallNoise(p * 0.21 + 7.3) - 0.5) * 0.1;
        albedo *= 1.0h + tone * sealedness;
    }
    AfterfallWetGround(inputData.positionWS, ground, sealedness, inputData.normalWS, albedo, smoothness, occlusion, emission);
    return UniversalFragmentPBR(inputData, albedo, 0.0h, specular, smoothness, occlusion, emission, alpha);
}

#define UniversalFragmentPBR AfterfallTerrainPBR
#include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"
#undef UniversalFragmentPBR

#endif
