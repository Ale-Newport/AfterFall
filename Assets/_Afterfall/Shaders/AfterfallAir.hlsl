// The colour of the air far away: the sky just above the horizon in that direction. What lies far off fades into
// exactly the sky behind it, brighter towards a low sun, instead of into one flat fog colour. The sky itself
// (AfterfallSky.shader), the air laid over the land (AfterfallAirLight.shader) and the water use the same functions.
// Include it after Lighting.hlsl.
#ifndef AFTERFALL_AIR_INCLUDED
#define AFTERFALL_AIR_INCLUDED

#include "AfterfallWet.hlsl" // the world point at Unity's origin, and noise

// Set by GroundMist each frame; all zero while nothing lays the air over the picture (the lowest quality, menus).
float4 _AfterfallAirHorizon; // the sky's colours; w: 1 while the air is drawn
float4 _AfterfallAirZenith;  // w: haze per metre at the height of the land around
float4 _AfterfallAirGlow;    // w: that height
float4 _AfterfallAirHalo;    // w: 1 / metres until the haze is a third as thick
float4 _AfterfallAirSun;     // direction towards the sun; w: how blue thin air looks
float4 _AfterfallMistLayer;  // mist: height of the ground it lies on, 1 / its depth, thickness per metre there, most it hides
float4 _AfterfallMistGlow;   // drift of its billows in metres (xy), share of the sun's light it scatters; w: 1 / metres to where the air closes
float _AfterfallBeamsDrawn;  // 1 while the sun's beams are in the texture (AirLight.cs)
TEXTURE2D_X(_AfterfallBeams);

// A hazy band at the horizon that deepens quickly towards the zenith, and the twilight band that hugs the
// horizon, strongest towards the sun's azimuth (both sides of the line, so what lies below it stays seamless).
float3 AfterfallSkyBare(float3 d, float3 sun, float3 zenith, float3 horizon, float3 glow)
{
    float3 col = lerp(horizon, zenith, (1.0 - exp(-saturate(d.y) * 4.0)) / 0.9817);
    float2 dh = d.xz / max(length(d.xz), 1e-4);
    float2 sh = sun.xz / max(length(sun.xz), 1e-4);
    float az = dot(dh, sh) * 0.5 + 0.5;
    return col + glow * exp(-abs(d.y) * 6.0) * (az * az * az * 0.85 + 0.15);
}

// The same at night with the glow of the city on it.
float3 AfterfallSkyBand(float3 d, float3 sun, float3 zenith, float3 horizon, float3 glow)
{
    return AfterfallSkyBare(d, sun, zenith, horizon, glow) + AfterfallSkyGlowAt(d);
}

// The wide part of the glow round the sun (forward scattering).
float AfterfallSkyHalo(float cs)
{
    return pow(saturate(cs), 6.0) * 0.22 + pow(saturate(cs), 48.0) * 0.5;
}

float AfterfallSkyAbove(float up)
{
    return smoothstep(-0.03, 0.02, up);
}

// Without the glow of the city.
float3 AfterfallAirBare(float3 dir)
{
    float3 d = float3(dir.x, max(dir.y, 0.0), dir.z);
    float cs = dot(d, _AfterfallAirSun.xyz);
    return AfterfallSkyBare(d, _AfterfallAirSun.xyz, _AfterfallAirZenith.rgb, _AfterfallAirHorizon.rgb, _AfterfallAirGlow.rgb)
        + _AfterfallAirHalo.rgb * (AfterfallSkyHalo(cs) * AfterfallSkyAbove(d.y));
}

float3 AfterfallAirColor(float3 dir)
{
    return AfterfallAirBare(dir) + AfterfallSkyGlowAt(float3(dir.x, max(dir.y, 0.0), dir.z));
}

// The glow of the city in the haze and the mist up to so far away. It hangs over the city: at the end of the land it is all of
// the sky's, so that nothing shows where one ends and the other begins, and before one's feet hardly any, unless the city is all around.
float3 AfterfallGlowUpTo(float3 dir, float away)
{
    float reach = away * _AfterfallMistGlow.w, here = 0.4 * saturate(_AfterfallSkyGlowMore.x);
    return AfterfallSkyGlowAt(float3(dir.x, max(dir.y, 0.0), dir.z)) * (1.0 - (1.0 - here) * exp(-4.0 * reach * reach));
}

// How much of the light gets through a layer that thins out exponentially with height, over a stretch of a ray.
float AfterfallLayerDepth(float eyeHeight, float climbPerMetre, float away, float perMetre, float inverseDepth)
{
    float below = clamp(eyeHeight * inverseDepth, -1.2, 60.0);
    float climb = clamp(climbPerMetre * away * inverseDepth, -60.0, 60.0);
    float run = abs(climb) > 1e-3 ? (1.0 - exp(-climb)) / climb : 1.0;
    return perMetre * exp(-below) * away * run;
}

// What to do with a colour that already has the pipeline's own fog in it (it hides `fogged` of the surface):
// multiply by a, then add rgb. The flat fog colour is exchanged for the sky's, then the haze comes on top.
// glow: AfterfallGlowUpTo there.
float4 AfterfallAirOver(float3 eye, float3 dir, float away, float fogged, float3 glow)
{
    float3 air = AfterfallAirBare(dir) + glow, flat_ = max(unity_FogColor.rgb, 1e-4);
    float3 share = air / flat_;
    float keep = min(1.0, min(share.r, min(share.g, share.b))); // never subtract: the picture has no negative colours
    float4 over = float4((air - keep * flat_) * fogged, lerp(1.0, keep, fogged));
    float depth = AfterfallLayerDepth(eye.y - _AfterfallAirGlow.w, dir.y, away, _AfterfallAirZenith.w, _AfterfallAirHalo.w);
    // Clear for a good way, then closed before the land ends (AirModel.Edge).
    float end = away * _AfterfallMistGlow.w;
    end *= end;
    float through = exp(-depth - end * end);
    // Thin air scatters blue: hills in the middle distance are cooler than those that have almost gone.
    float3 thin = lerp(float3(1.0, 1.0, 1.0), float3(0.84, 0.96, 1.13), _AfterfallAirSun.w * through);
    return float4(over.rgb * through + air * thin * (1.0 - through), over.a * through);
}

// Mist on the low ground: rgb is its own light, alpha what it lets through of the world behind. It lies before the sky too, so it
// has the city's glow like the sky, or a dark strip would lie along the horizon.
float4 AfterfallMist(float3 eye, float3 dir, float away, float3 glow)
{
    if (_AfterfallMistLayer.z <= 0.0) return float4(0.0, 0.0, 0.0, 1.0);
    // The sky and the far land end at the same distance, so the horizon shows no edge.
    away = min(away, 2600.0);
    // Billows: slow, broad and patchier close by, where the eye can tell.
    float2 at = eye.xz + _AfterfallOrigin.xz + dir.xz * min(away, 160.0) + _AfterfallMistGlow.xy;
    float billow = AfterfallNoise(at * 0.021) * 0.7 + AfterfallNoise(at * 0.06 + 7.3) * 0.3;
    float height = eye.y - _AfterfallMistLayer.x;
    float depth = AfterfallLayerDepth(height, dir.y, away, _AfterfallMistLayer.z, _AfterfallMistLayer.y);
    depth *= lerp(1.0, 0.45 + billow * 1.1, saturate(1.6 - clamp(height * _AfterfallMistLayer.y, -1.2, 60.0)));
    float hidden = _AfterfallMistLayer.w * (1.0 - exp(-depth));
    float toward = saturate(dot(dir, _MainLightPosition.xyz));
    float3 light = unity_FogColor.rgb + glow + _MainLightColor.rgb * (_AfterfallMistGlow.z * (0.12 + 0.88 * pow(toward, 9.0)));
    return float4(light * hidden, 1.0 - hidden);
}

// The same for a surface drawn after the air was laid over the picture, in place of MixFog. Without the sun's beams.
float3 AfterfallThroughHaze(float3 color, float3 positionWS, float fogFactor)
{
    color = AfterfallMixFog(color, positionWS, fogFactor);
    if (_AfterfallAirHorizon.w <= 0.0) return color;
    float3 ray = positionWS - _WorldSpaceCameraPos;
    float away = length(ray);
    float3 dir = ray / max(away, 1e-3), glow = AfterfallGlowUpTo(dir, away);
    float4 over = AfterfallAirOver(_WorldSpaceCameraPos, dir, away, 1.0 - ComputeFogIntensity(fogFactor), glow);
    color = color * over.a + over.rgb;
    float4 mist = AfterfallMist(_WorldSpaceCameraPos, dir, away, glow);
    return color * mist.a + mist.rgb;
}

// A colour of the solid picture, before the air was laid over it, that something nearer lets through: with the air from there on. The air
// before the nearer thing comes over both of them later. far: how many times as far away the colour is, 0 for the sky.
float3 AfterfallAirBehind(float3 color, float3 positionWS, float far)
{
    if (_AfterfallAirHorizon.w <= 0.0) return color;
    float3 ray = positionWS - _WorldSpaceCameraPos;
    float near = length(ray), away = far > 0.0 ? near * far : 60000.0;
    float3 dir = ray / max(near, 1e-3), glow = AfterfallGlowUpTo(dir, away);
    if (far > 0.0)
    {
        float fog = unity_FogParams.x * max(TransformWorldToHClip(positionWS).w * far - _ProjectionParams.y, 0.0);
        float4 over = AfterfallAirOver(positionWS, dir, away - near, 1.0 - saturate(exp2(-fog * fog)), glow);
        color = color * over.a + over.rgb;
    }
    float4 mist = AfterfallMist(positionWS, dir, away - near, glow);
    return color * mist.a + mist.rgb;
}

// The sun's beams in the air before the solid world at a pixel.
float3 AfterfallBeamsAt(float2 pixel)
{
    float3 beams = float3(0.0, 0.0, 0.0);
    if (_AfterfallBeamsDrawn > 0.0) beams = _MainLightColor.rgb * LOAD_TEXTURE2D_X(_AfterfallBeams, int2(pixel) >> 1).r;
    return beams;
}

float3 AfterfallThroughAir(float3 color, float3 positionWS, float fogFactor, float2 pixel)
{
    color = AfterfallThroughHaze(color, positionWS, fogFactor);
    if (_AfterfallAirHorizon.w > 0.0) color += AfterfallBeamsAt(pixel);
    return color;
}

#endif
