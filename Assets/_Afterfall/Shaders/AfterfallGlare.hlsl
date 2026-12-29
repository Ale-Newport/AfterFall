#ifndef AFTERFALL_GLARE_INCLUDED
#define AFTERFALL_GLARE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// People in the beam of a lamp. One exposure cannot show the way ahead and a face three metres before the lamp, so the light on
// a body is taken as it is up to half of _AfterfallGlare, and beyond it ever more slowly: ten times the light is not twice as
// bright, but it is brighter, so that the near side of a body still stands out from the far one. Beyond twice _AfterfallGlare, two
// metres before a torch, it rises no more. Each colour of the light is eased for itself: a fire is all red, and measured by the
// blue of an overall it would pass for a weak light and burn the cloth out to cream. What somebody carries, the post of a lamp, a
// hand's breadth from its light (_HoldsLamp of Afterfall/Surface), and all of a vehicle but its glints are spared the same way.
// DayNightCycle sets it: low by night, out of reach by day. 0: no limit.
float _AfterfallGlare;

// light: what falls on a spot; around: the light of the sky or the room, which is no glare.
half3 AfterfallEased(half3 light, half3 around)
{
    half bears = (half)_AfterfallGlare;
    if (bears <= 0.0h) return light;
    light = min(light, 1000.0h);
    half soft = bears * 0.3h;
    half3 over = max(0.0h, light - bears * 0.5h - max(max(around.r, around.g), around.b));
    half3 held = light - over + min(soft * log(1.0h + over / soft), bears * 1.5h);
    // A lamp keeps some of its colour, though: beside a fire everything is a little red.
    half most = max(max(light.r, light.g), light.b);
    return lerp(held, light * (max(max(held.r, held.g), held.b) / max(0.001h, most)), 0.35h);
}

// How straight the lamps shine on a spot: 1 where it faces them, 0 where they only graze it. The one that gives it the most light
// counts most. Their shadows are left out: where they lie, there is little light to hold back.
half AfterfallStraight(InputData inputData)
{
    float given = 1e-4, straight = 1e-4;
#if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        Light lamp = GetAdditionalLight(lightIndex, inputData.positionWS);
        float faces = saturate(dot(inputData.normalWS, lamp.direction)), falls = min(lamp.distanceAttenuation * max(max(lamp.color.r, lamp.color.g), lamp.color.b), 1000.0) * faces;
        given += falls;
        straight += falls * faces;
    LIGHT_LOOP_END
#endif
    return half(straight / given);
}

// lit: the body's shaded colour, without its own light; albedo: what it is shaded from. A light held back is held back on brow and
// cheek alike, and the face is a white disc. So what turns away from the lamp gets darker again, in the measure in which its light was
// held back: from the lamp and not from the eye, or the side towards a fire would be the darker one.
half3 AfterfallGlare(half3 lit, half3 albedo, InputData inputData)
{
    // Dark cloth and paint count as a little lighter than they are, or their glint would pass for a glaring light: as a whole, for
    // each colour by itself all of them would come out as the same grey, as the green post of a lamp did.
    half3 own = max(0.02h, albedo * max(1.0h, 0.04h / max(0.001h, max(max(albedo.r, albedo.g), albedo.b))));
    half3 light = min(lit / own, 1000.0h), held = AfterfallEased(light, inputData.bakedGI);
    half most = max(max(light.r, light.g), light.b), lost = (most - max(max(held.r, held.g), held.b)) / max(0.001h, most);
    // Most people stand in no such light.
    UNITY_BRANCH
    if (lost > 0.02h) held *= 1.0h - 0.9h * lost * (1.0h - AfterfallStraight(inputData));
    return held * own;
}

#endif
