#ifndef AFTERFALL_WOODS_LIGHT_INCLUDED
#define AFTERFALL_WOODS_LIGHT_INCLUDED

// Light on needles, leaves and bark. Include after AfterfallWoods.hlsl.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "AfterfallWet.hlsl"

// Soft around the edge of the crown, and through the leaf when the sun stands behind it.
half3 WoodsLeafLight(Light light, half3 normalWS, half3 viewWS, half open, half3 through)
{
    half facing = dot(normalWS, light.direction);
    half front = saturate(facing * 0.8h + 0.2h);
    half behind = pow(saturate(-dot(viewWS, normalize(light.direction + normalWS * 0.35h))), 3.0h) * 0.9h + saturate(-facing) * 0.22h;
    return light.color * (light.distanceAttenuation * light.shadowAttenuation) * (front * lerp(0.5h, 1.0h, open) + through * (behind * open));
}

half3 WoodsLeaves(InputData inputData, half3 albedo, half open, half smoothness, half3 through, half3 vertexLight)
{
    half4 mask = half4(1.0h, 1.0h, 1.0h, 1.0h);
    half3 normalWS = inputData.normalWS, viewWS = inputData.viewDirectionWS;
    // Light comes through green leaves, not through dead twigs, straw or fruit.
    through *= saturate((albedo.g - albedo.r * 0.92h) / max(0.004h, albedo.g) * 12.0h);
    Light sun = GetMainLight(TransformWorldToShadowCoord(inputData.positionWS), inputData.positionWS, mask);
    // The inside of a crown is dim, not black: what falls on the leaves above comes through them, turned green.
    half3 lit = WoodsLeafLight(sun, normalWS, viewWS, open, through) + (SampleSH(normalWS) + AfterfallStreetLight(inputData.positionWS, half3(0.0h, 1.0h, 0.0h), normalWS)) * lerp(0.42h, 1.0h, open) + SampleSH(half3(0.0h, 1.0h, 0.0h)) * through * (0.1h + 0.1h * open);
    // The waxy side turned to the sky glints.
    half gloss = smoothness * smoothness * 1.4h;
    half3 glint = sun.color * (sun.shadowAttenuation * gloss * pow(saturate(dot(normalWS, normalize(sun.direction + viewWS))), 6.0h + smoothness * 40.0h) * open * 0.3h);
#if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        lit += WoodsLeafLight(GetAdditionalLight(lightIndex, inputData.positionWS, mask), normalWS, viewWS, open, through);
    LIGHT_LOOP_END
#elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    lit += vertexLight;
#endif
    return albedo * lit + glint;
}

half3 WoodsWoodLight(Light light, half3 normalWS, half3 viewWS, half3 albedo, half smoothness)
{
    half facing = saturate(dot(normalWS, light.direction));
    half shine = pow(saturate(dot(normalWS, normalize(light.direction + viewWS))), 4.0h + smoothness * smoothness * 160.0h) * smoothness * smoothness * 0.9h;
    return light.color * (light.distanceAttenuation * light.shadowAttenuation * facing) * (albedo + shine);
}

half3 WoodsBark(InputData inputData, half3 albedo, half open, half smoothness, half3 vertexLight)
{
    half4 mask = half4(1.0h, 1.0h, 1.0h, 1.0h);
    half3 normalWS = inputData.normalWS, viewWS = inputData.viewDirectionWS;
    half3 lit = WoodsWoodLight(GetMainLight(TransformWorldToShadowCoord(inputData.positionWS), inputData.positionWS, mask), normalWS, viewWS, albedo, smoothness) + (SampleSH(normalWS) + AfterfallStreetLight(inputData.positionWS, half3(0.0h, 1.0h, 0.0h), normalWS)) * albedo * lerp(0.32h, 1.0h, open);
#if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        lit += WoodsWoodLight(GetAdditionalLight(lightIndex, inputData.positionWS, mask), normalWS, viewWS, albedo, smoothness);
    LIGHT_LOOP_END
#elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    lit += vertexLight * albedo;
#endif
    return lit;
}

#endif
