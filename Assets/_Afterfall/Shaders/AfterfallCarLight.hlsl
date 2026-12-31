#ifndef AFTERFALL_CAR_LIGHT_INCLUDED
#define AFTERFALL_CAR_LIGHT_INCLUDED

// What paint, chrome and glass mirror, and the light on all of a vehicle. Include after AfterfallCar.hlsl.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "AfterfallWet.hlsl"
#include "AfterfallRooms.hlsl"
#include "AfterfallGlare.hlsl"

// What the lamps and shops of the street throw on the ground here.
half3 CarStreet(float3 positionWS)
{
    half3 street = half3(0.0h, 0.0h, 0.0h);
    UNITY_BRANCH
    if (_AfterfallStreetBurning.x > 0.0 && _AfterfallStreetArea.w > 0.0)
    {
        street = AfterfallStreetAt(positionWS.xz + _AfterfallOrigin.xz).rgb * AfterfallMains(positionWS);
    }
    return street;
}

// The street a car stands on, as its lower half mirrors it. above: the light that falls on it from the sky and the lamps. steep: how far down the ray looks; close by lies the car's own shade.
half3 CarGround(half steep, half3 above)
{
    Light sun = GetMainLight();
    half3 light = above + sun.color * (0.8h * saturate(sun.direction.y));
    return light * half3(0.125h, 0.12h, 0.112h) * lerp(1.0h, 0.35h, saturate(steep * 1.3h));
}

// The surroundings along a ray from the car: the street below, houses and trees along the horizon, the sky above; close
// to the eye also the walls the roof map knows, and whatever the picture of the frame before shows there. Glass and mirrors show
// both sharply. Paint and chrome bend them into shreds: they show the light of a wall without its windows, and a soft picture.
half3 CarMirror(float3 positionWS, half3 normalWS, half3 viewWS, half roughness, float away, float2 screen)
{
    half3 ray = reflect(-viewWS, normalWS);
    half3 above = SampleSH(half3(0.0h, 1.0h, 0.0h)) + CarStreet(positionWS);
    half3 sky = GlossyEnvironmentReflection(normalize(half3(ray.x, max(ray.y, 0.03h), ray.z)), positionWS, roughness, 1.0h, screen);
    half soft = 0.02h + roughness * 0.6h;
    half3 ground = CarGround(-ray.y, above);
    bool sharp = roughness < 0.04h;
    // Whatever stands far off: a dark, uneven band above the horizon.
    float around = atan2(ray.x, ray.z);
    half crest = 0.045h + 0.07h * half(AfterfallNoise(float2(around * 5.0 + 40.0, 3.0)));
    half3 shown = lerp(sky, above * half3(0.16h, 0.165h, 0.15h), smoothstep(crest + soft, crest - soft, ray.y) * 0.8h);
    UNITY_BRANCH
    if (away < 45.0 && ray.y > -0.02h && ray.y < 0.85h && roughness < 0.5h)
    {
        float stands;
        half hidden = (1.0h - AfterfallSkyInMirror(positionWS, ray, sharp ? 6 : 3, stands)) * half(saturate(3.0 - away / 15.0));
        UNITY_BRANCH
        if (hidden > 0.01h)
        {
            half3 facing = half3(SafeNormalize(float3(-ray.x, 0.0, -ray.z)));
            float3 at = ray * stands + float3(positionWS.x + _AfterfallOrigin.x, 0.0, positionWS.z + _AfterfallOrigin.z);
            shown = lerp(shown, AfterfallWallLight(facing, at, sharp ? half(saturate(1.5 - away / 20.0)) : 0.0h, AfterfallLampsOnWall(positionWS + ray * stands, facing)), hidden);
        }
    }
    shown = lerp(shown, ground, smoothstep(soft, -soft, ray.y));
    UNITY_BRANCH
    if (away < 40.0 && roughness < 0.3h)
    {
        half aside = 1.0h - saturate(dot(normalWS, viewWS));
        UNITY_BRANCH
        if (aside > 0.3h)
        {
            half4 seen;
            UNITY_BRANCH
            if (sharp) seen = AfterfallSeenAlong(positionWS + normalWS * 0.04, ray);
            else
            {
                // Never quite alone on paint: among leaves a ray finds one and misses the next, and black beside sky would be an edge.
                // After dark a lit sign burns a hundred times brighter than its wall, and no more of it than of a lit window is let in.
                seen = AfterfallSeenSoftly(positionWS + normalWS * 0.04, ray, 1.0, lerp(8.0h, 0.6h, (half)_AfterfallCity.x), true);
                seen.a *= 0.7h;
            }
            shown = lerp(shown, seen.rgb, seen.a * smoothstep(0.3h, 0.5h, aside) * half(saturate(3.0 - away / 13.0)));
        }
    }
    return shown;
}

// Far off a round edge turns within a pixel: its mirror widens instead of sparkling.
half CarSoftened(half smoothness, half3 normalWS)
{
    half3 x = ddx(normalWS), y = ddy(normalWS);
    half rough = 1.0h - smoothness;
    rough *= rough;
    half turn = min(0.18h, 0.25h * (dot(x, x) + dot(y, y)));
    return 1.0h - sqrt(sqrt(saturate(rough * rough + turn)));
}

// Adds a lamp of the street, a torch or a headlight: falls is the light it throws on the spot, glow what the spot makes of it.
void CarLampOn(Light lamp, BRDFData base, BRDFData coat, half3 normalWS, half3 viewWS, half coated, bool mirror, inout half3 falls, inout half3 glow)
{
    // Less than an arm's length from a headlight there is more light than a half can hold, and what overflows turns black.
    lamp.distanceAttenuation = min(lamp.distanceAttenuation, 1000.0 / max(1.0, max(max(lamp.color.r, lamp.color.g), lamp.color.b)));
    half3 shown = min(LightingPhysicallyBased(base, coat, lamp, normalWS, viewWS, coated, false), 1000.0h);
    // A mirror shows the lamp itself and nothing around it. The highlight of the pipeline has a wide foot, in which the whole glass would glow.
    if (mirror) shown = min(shown * smoothstep(0.99h, 0.999h, dot(reflect(-viewWS, normalWS), lamp.direction)), 8.0h);
    glow += shown;
    falls += lamp.color * (lamp.distanceAttenuation * lamp.shadowAttenuation * saturate(dot(normalWS, lamp.direction)));
}

// All the light on a surface, as the pipeline would do it, but with the mirror above, and with lamps that do not burn it out.
half3 CarLit(InputData inputData, SurfaceData surface, float away, bool mirror)
{
    BRDFData base;
    InitializeBRDFData(surface, base);
    BRDFData coat = CreateClearCoatBRDFData(surface, base);
    half4 mask = half4(1.0h, 1.0h, 1.0h, 1.0h);
    AmbientOcclusionFactor shade;
    shade.directAmbientOcclusion = 1.0h;
    shade.indirectAmbientOcclusion = surface.occlusion;
    half3 normalWS = inputData.normalWS, viewWS = inputData.viewDirectionWS;
    half facing = saturate(dot(normalWS, viewWS)), fresnel = Pow4(1.0h - facing);

    half3 own = 0.0h, over = 0.0h;
    bool polished = surface.smoothness > 0.7h;
    UNITY_BRANCH
    if (surface.clearCoatMask > 0.01h || polished)
        over = CarMirror(inputData.positionWS, normalWS, viewWS, polished ? base.perceptualRoughness : coat.perceptualRoughness, away, inputData.normalizedScreenSpaceUV);
    if (polished) own = over;
    else
    {
        half3 ray = reflect(-viewWS, normalWS);
        own = GlossyEnvironmentReflection(normalize(half3(ray.x, max(ray.y, 0.05h), ray.z)), inputData.positionWS, base.perceptualRoughness, 1.0h, inputData.normalizedScreenSpaceUV);
        own = lerp(own, CarGround(-ray.y, SampleSH(half3(0.0h, 1.0h, 0.0h)) + CarStreet(inputData.positionWS)), smoothstep(0.35h, -0.35h, ray.y));
    }
    half3 lit = EnvironmentBRDF(base, inputData.bakedGI, own, fresnel);
    half under = kDielectricSpec.x + kDielectricSpec.a * fresnel;
    lit = (lit * (1.0h - under * surface.clearCoatMask) + EnvironmentBRDFClearCoat(coat, surface.clearCoatMask, over, fresnel)) * surface.occlusion;

    Light sun = GetMainLight(inputData, mask, shade);
    lit += LightingPhysicallyBased(base, coat, sun, normalWS, viewWS, surface.clearCoatMask, false);
    half3 falls = 0.0h, glow = 0.0h;
#if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
#if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        CarLampOn(GetAdditionalLight(lightIndex, inputData, mask, shade), base, coat, normalWS, viewWS, surface.clearCoatMask, mirror, falls, glow);
    }
#endif
    LIGHT_LOOP_BEGIN(count)
        CarLampOn(GetAdditionalLight(lightIndex, inputData, mask, shade), base, coat, normalWS, viewWS, surface.clearCoatMask, mirror, falls, glow);
    LIGHT_LOOP_END
#elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    falls = inputData.vertexLighting;
    glow = falls * base.diffuse;
#endif
    // Seats and trim in a beam are as bright as whoever sits on them (AfterfallGlare.hlsl). Paint, chrome and glass keep the glint.
    half3 spared = AfterfallEased(falls, inputData.bakedGI) / max(0.001h, falls), body = min(glow, base.diffuse * falls);
    lit += body * spared + (glow - body) * lerp(1.0h, spared, (1.0h - surface.clearCoatMask) * (1.0h - surface.metallic));
    return lit + surface.emission;
}

InputData CarInput(float3 positionWS, float4 positionCS, half3 normalWS)
{
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.positionCS = positionCS;
    inputData.normalWS = normalWS;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
#if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
#endif
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    inputData.bakedGI = SampleSH(normalWS);
    inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);
    return inputData;
}

// The plane a spot is seen in from its main side, for patterns laid on it.
void CarPlane(float3 p, half3 n, out float2 at, out half3 right, out half3 up)
{
    half3 a = abs(n);
    if (a.y > 0.62h)
    {
        at = p.xz;
        right = half3(1.0h, 0.0h, 0.0h);
        up = half3(0.0h, 0.0h, 1.0h);
    }
    else if (a.x > a.z)
    {
        at = p.zy;
        right = half3(0.0h, 0.0h, 1.0h);
        up = half3(0.0h, 1.0h, 0.0h);
    }
    else
    {
        at = p.xy;
        right = half3(1.0h, 0.0h, 0.0h);
        up = half3(0.0h, 1.0h, 0.0h);
    }
}

// Rain standing on a polished surface in beads, which run down where it is steep. Returns how much of the spot is covered;
// bend is how the bead turns the normal.
half CarBeads(float2 at, half steep, half amount, out half2 bend)
{
    bend = half2(0.0h, 0.0h);
    half covered = 0.0h;
    for (int i = 0; i < 2; i++)
    {
        float2 p = at * 62.0;
        // The small ones on a lattice turned against that of the large ones, so that neither shows.
        if (i == 1) p = float2(p.x * 1.65 + p.y * 1.24, p.y * 1.65 - p.x * 1.24) + 17.7;
        // Some of them let go and run, a whole lane at one pace: were it to change with the slope or the rain, the way run
        // since the game began would tear the lane apart. When it stops raining they dry up.
        float lane = floor(p.x);
        float run = CarHash(int3((int)lane, i, 5));
        half there = amount;
        if (i == 0 && run > 0.72 && steep > 0.38h)
        {
            p.y += frac(_Time.y * (3.0 + 9.0 * run) / 512.0) * 512.0;
            there *= half(saturate(_AfterfallPuddles.y * 2.0));
        }
        int2 cell = int2(floor(p));
        cell.y &= 511;
        float a = CarHash(int3(cell, 11 + i)), b = CarHash(int3(cell, 23 + i)), c = CarHash(int3(cell, 37 + i));
        float2 middle = 0.5 + 0.3 * (float2(a, b) - 0.5);
        float size = 0.46 * sqrt(c) * step(1.0 - there * (i == 0 ? 0.75 : 0.9), CarHash(int3(cell, 53 + i)));
        float2 d = frac(p) - middle;
        if (i == 0) d.y *= 1.0 - 0.35 * steep;
        float r = length(d);
        half in_ = half(smoothstep(size, size * 0.72, r)) * step(0.05h, half(size));
        if (i == 1) d = float2(d.x * 0.8 - d.y * 0.6, d.y * 0.8 + d.x * 0.6);
        bend = lerp(bend, half2(d / max(size, 1e-3)) * 0.85h, in_);
        covered = max(covered, in_);
    }
    return covered;
}

#endif
