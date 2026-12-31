#ifndef AFTERFALL_WET_INCLUDED
#define AFTERFALL_WET_INCLUDED

// Rain on the world: a dark, smooth film on everything that faces the open sky and, on sealed
// ground, puddles in the hollows of a world-space noise with rings while it rains. Self-contained:
// include it after Lighting.hlsl and call one function. WetStreets.cs publishes the globals; they are
// all zero (and everything here returns at once) in a dry world.

float _AfterfallWet;          // 0 dry .. 1 soaked
float4 _AfterfallPuddles;     // x: how full the hollows are, y: rain falling now, z: metres of ring detail around the camera
float4 _AfterfallRoofRect;    // xy: world corner of the roof map, z: cells per metre, w: cells a side (0: no map)
TEXTURE2D_FLOAT(_AfterfallRoofMap); // the height of whatever covers each square metre near the camera
float4 _AfterfallCabin;       // the inside of the car at whose wheel the survivor sits: middle, cosine of its heading
float4 _AfterfallCabinSize;   // half its width, height and length, sine of its heading (all zero on foot)

#include "AfterfallSeen.hlsl"
#include "AfterfallMains.hlsl" // the world point at Unity's origin, and the city's lamps for the mirrors
#include "AfterfallStreetLight.hlsl"

float AfterfallHash(int2 cell)
{
    uint2 q = uint2(cell) * uint2(1597334677u, 3812015801u);
    uint n = (q.x ^ q.y) * 1597334677u;
    n ^= n >> 15;
    return float(n & 0xffffffu) * (1.0 / 16777215.0);
}

// Smooth value noise, 0..1. Integer cells keep it stable 64 km from the corner of the world.
float AfterfallNoise(float2 p)
{
    float2 cell = floor(p), f = p - cell;
    f = f * f * (3.0 - 2.0 * f);
    int2 c = int2(cell);
    float lo = lerp(AfterfallHash(c), AfterfallHash(c + int2(1, 0)), f.x);
    float hi = lerp(AfterfallHash(c + int2(0, 1)), AfterfallHash(c + int2(1, 1)), f.x);
    return lerp(lo, hi, f.y);
}

float AfterfallCovered(int2 cell, float height)
{
    return LOAD_TEXTURE2D(_AfterfallRoofMap, cell).r > height + 0.9 ? 1.0 : 0.0;
}

// 1 under the open sky, 0 below a roof. A cell counts as covered well before its middle, so a
// floor stays dry right up to the wall and the ground along the wall outside does too.
half AfterfallExposure(float3 positionWS)
{
    float2 p = (positionWS.xz + _AfterfallOrigin.xz - _AfterfallRoofRect.xy) * _AfterfallRoofRect.z - 0.5;
    if (_AfterfallRoofRect.w < 1.0 || any(p < 0.0) || any(p >= _AfterfallRoofRect.w - 1.0)) return 1.0h;
    int2 c = int2(p);
    float2 f = p - c;
    float lo = lerp(AfterfallCovered(c, positionWS.y), AfterfallCovered(c + int2(1, 0), positionWS.y), f.x);
    float hi = lerp(AfterfallCovered(c + int2(0, 1), positionWS.y), AfterfallCovered(c + int2(1, 1), positionWS.y), f.x);
    return 1.0h - saturate(lerp(lo, hi, f.y) * 4.0);
}

// 0 in the open, 1 within a building: the roof map around a point, its edges a metre soft and softer with distance.
float AfterfallInside(float3 at, float away)
{
    float2 p = (at.xz + _AfterfallOrigin.xz - _AfterfallRoofRect.xy) * _AfterfallRoofRect.z - 0.5;
    if (any(p < 0.0) || any(p >= _AfterfallRoofRect.w - 1.0)) return 0.0;
    int2 c = int2(p);
    float2 f = p - c;
    float4 above = float4(LOAD_TEXTURE2D(_AfterfallRoofMap, c).r, LOAD_TEXTURE2D(_AfterfallRoofMap, c + int2(1, 0)).r,
        LOAD_TEXTURE2D(_AfterfallRoofMap, c + int2(0, 1)).r, LOAD_TEXTURE2D(_AfterfallRoofMap, c + int2(1, 1)).r) - at.y;
    above = saturate(above * 2.0 / (1.0 + 0.1 * away));
    return lerp(lerp(above.x, above.y, f.x), lerp(above.z, above.w, f.x), f.y);
}

// How much of the sky a mirror on the ground sees past the walls around it, and how far along the
// reflected ray the first wall stands: steps wider and wider apart, then halved around the hit. Three times is enough for the wall
// alone; its windows would be torn into scales.
half AfterfallSkyInMirror(float3 positionWS, float3 ray, int halvings, out float wall)
{
    wall = 0.0;
    if (_AfterfallRoofRect.w < 1.0) return 1.0h;
    float inside = 0.0, t = 0.9;
    for (int i = 0; i < 12 && inside < 0.98; i++, t *= 1.42)
    {
        float here = AfterfallInside(positionWS + ray * t, t);
        if (here > 0.5 && wall == 0.0) wall = t;
        inside = max(inside, here);
    }
    float open = wall / 1.42;
    for (int k = 0; k < halvings; k++)
    {
        float middle = 0.5 * (open + wall);
        if (AfterfallInside(positionWS + ray * middle, middle) > 0.5) wall = middle;
        else open = middle;
    }
    return half(1.0 - inside);
}

// The lamps' light on a wall somewhere before a mirror: of the street before it, and an even share of what shines from its windows.
// Which of them are lit nobody knows here, so none is drawn: only the picture of the frame before shows real ones.
half3 AfterfallLampsOnWall(float3 wallWS, half3 facing)
{
    half3 lamps = half3(0.0h, 0.0h, 0.0h);
    UNITY_BRANCH
    if (_AfterfallCity.x > 0.0)
    {
        lamps = AfterfallStreetLight(wallWS, facing, facing) * 0.5h + half3(1.0h, 0.64h, 0.36h) * (0.1h * _AfterfallCity.x * _AfterfallCity.w * AfterfallMains(wallWS));
    }
    return lamps;
}

// The light a plastered wall sends back, whichever way it faces, by day with rows of dark windows. at: a point on it, its height
// counted from the street. clear: how sharp the mirror is. lamps: AfterfallLampsOnWall.
half3 AfterfallWallLight(half3 facing, float3 at, half clear, half3 lamps)
{
    Light sun = GetMainLight();
    half3 light = SampleSH(facing) + sun.color * (0.6h * saturate(dot(facing, sun.direction)));
    light = lerp(dot(light, half3(0.3h, 0.59h, 0.11h)), light, 0.45h);
    float2 pane = abs(frac(float2((at.x + at.z) / 2.9, at.y / 3.1)) - float2(0.5, 0.55));
    // After dark a window is lit or it is not, and here nobody knows.
    half window = smoothstep(0.31h, 0.21h, half(pane.x)) * smoothstep(0.29h, 0.2h, half(pane.y)) * clear * (1.0h - (half)_AfterfallCity.x);
    return light * lerp(0.56h, 0.15h, window) + lamps;
}

// Slope of the rings drops leave on standing water.
float2 AfterfallRings(float2 p, int seed)
{
    float2 cell = floor(p), f = p - cell;
    int2 c = int2(cell);
    float phase = AfterfallHash(c + int2(seed, 7));
    float t = frac(_Time.y * 1.35 + phase);
    float2 centre = 0.5 + 0.22 * (float2(AfterfallHash(c + int2(31, seed)), AfterfallHash(c + int2(seed, 53))) - 0.5);
    float2 d = f - centre;
    float r = length(d) + 1e-4;
    float ring = r - t * 0.42;
    float wave = sin(ring * 62.0) * smoothstep(0.055, 0.0, abs(ring)) * (1.0 - t) * (1.0 - t);
    return d / r * wave;
}

// Any surface: call once with the finished albedo and smoothness. shine is how smooth the wettest of
// its kind gets: rain films over paint and glass, but sinks into tiles and cloth and runs off leaves.
void AfterfallWetSurface(float3 positionWS, half3 surfaceNormal, half shine, inout half3 albedo, inout half smoothness)
{
    UNITY_BRANCH
    if (_AfterfallWet > 0.002 && surfaceNormal.y > 0.3h)
    {
        half wet = _AfterfallWet * saturate((surfaceNormal.y - 0.3h) * 3.3h) * AfterfallExposure(positionWS);
        float3 seat = positionWS - _AfterfallCabin.xyz;
        seat.xz = float2(seat.x * _AfterfallCabin.w - seat.z * _AfterfallCabinSize.w, seat.x * _AfterfallCabinSize.w + seat.z * _AfterfallCabin.w);
        if (all(abs(seat) < _AfterfallCabinSize.xyz)) wet = 0.0h;
        // Paint and glass keep their colour under a film of water; cloth, wood and stone soak it up.
        half sealed = saturate(smoothness * 1.7h);
        albedo *= lerp(1.0h, lerp(0.62h, 1.0h, sealed), wet);
        smoothness = lerp(smoothness, max(smoothness, shine * lerp(0.45h, 1.0h, sealed)), wet);
    }
}

// How surely a mirror in the open looks at a wall or, tilted down, at the ground, by the roof map: the reflection probe holds
// nothing but sky, which would stand bright beside whatever of the street was in the picture.
half AfterfallWallAhead(float3 from, float3 ray)
{
    float inside = saturate(-ray.y * 14.0);
    if (_AfterfallRoofRect.w >= 1.0)
        for (float t = 1.5; t < 45.0 && inside < 0.98; t *= 1.6) inside = max(inside, AfterfallInside(from + ray * t, t));
    return half(inside);
}

// Panes and polished metal seen from the side mirror the street along them (AfterfallSeen.hlsl), not the sky alone. seeks: 0 for
// what is not to look for it in the picture of the frame before, and shows the even light of a wall there.
void AfterfallPolishedBy(half seeks, float3 positionWS, half3 normalWS, half3 albedo, half metallic, half smoothness, inout half3 emission, inout half occlusion)
{
    UNITY_BRANCH
    if (smoothness > 0.85h)
    {
        float3 from = _WorldSpaceCameraPos - positionWS;
        float away = length(from);
        half3 view = half3(from / max(away, 1e-3));
        half aside = 1.0h - saturate(dot(normalWS, view));
        UNITY_BRANCH
        if (aside > 0.35h && away < 70.0)
        {
            half3 ray = reflect(-view, normalWS);
            // Softly: the picture is coarse, and what it shows of the sidewalk along the wall would end in steps.
            half4 seen = half4(0.0h, 0.0h, 0.0h, 0.0h);
            UNITY_BRANCH
            if (seeks > 0.0h) seen = AfterfallSeenSoftly(positionWS + normalWS * 0.04, ray, 0.5);
            half counts = smoothstep(0.35h, 0.55h, aside) * half(saturate(3.5 - away / 20.0));
            seen.a *= counts;
            half3 mirrored = seen.rgb * seen.a;
            half3 lost = half3(0.0h, 0.0h, 0.0h);
            UNITY_BRANCH
            if (seen.a < 0.98h)
            {
                // Clear of its own wall. In a room the occlusion has dimmed the sky to the room's own light.
                float3 before = positionWS + normalWS * 1.2;
                half hidden = AfterfallWallAhead(before, ray) * AfterfallExposure(before) * (counts - seen.a);
                half3 facing = half3(SafeNormalize(float3(-ray.x, 0.02, -ray.z)));
                mirrored += hidden * occlusion * lerp(AfterfallWallLight(facing, before, 0.0h, half3(0.0h, 0.0h, 0.0h)), SampleSH(half3(0.0h, 1.0h, 0.0h)) * 0.3h, saturate(-ray.y * 14.0h));
                lost = hidden * albedo * (1.0h - metallic) * occlusion * SampleSH(normalWS);
                seen.a += hidden;
            }
            half3 base = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metallic);
            emission += mirrored * (base + (1.0h - base) * Pow4(aside) * aside) + lost;
            occlusion *= 1.0h - seen.a;
        }
    }
}

void AfterfallPolished(float3 positionWS, half3 normalWS, half3 albedo, half metallic, half smoothness, inout half3 emission, inout half occlusion)
{
    AfterfallPolishedBy(1.0h, positionWS, normalWS, albedo, metallic, smoothness, emission, occlusion);
}

// The ground. sealedness is 1 for asphalt and paving, which hold puddles, and 0 for earth.
void AfterfallWetGround(float3 positionWS, half3 groundNormal, half sealedness,
    inout half3 normalWS, inout half3 albedo, inout half smoothness, inout half occlusion, inout half3 emission)
{
    // Worn asphalt throws the light of the street ahead back at a flat angle, and more of it when it is wet.
    UNITY_BRANCH
    if (sealedness > 0.03h && _AfterfallStreetBurning.x > 0.0)
        emission += AfterfallStreetSheen(positionWS, normalize(lerp(normalWS, groundNormal, 0.6h)), normalize(_WorldSpaceCameraPos - positionWS)) * (sealedness * (0.7h + 0.3h * (half)_AfterfallWet));

    UNITY_BRANCH
    if (_AfterfallWet > 0.002)
    {
        half wet = _AfterfallWet * AfterfallExposure(positionWS);
        albedo *= lerp(1.0h, lerp(0.7h, 0.62h, sealedness), wet);
        half dry = smoothness;
        smoothness = lerp(smoothness, max(smoothness, lerp(0.3h, 0.6h, sealedness)), wet);
        // The film fills the grain and levels the edges of cracks, which would sparkle otherwise.
        normalWS = normalize(lerp(normalWS, groundNormal, 0.5h * sealedness * wet));

        // After dark the film mirrors the lamps of the street as long streaks.
        UNITY_BRANCH
        if (_AfterfallMirrorCount > 0 && sealedness * wet > 0.03h)
        {
            float3 eye = normalize(_WorldSpaceCameraPos - positionWS), film = normalize(lerp(normalWS, groundNormal, 0.45h));
            half shop;
            emission += AfterfallWetStreaks(positionWS, film, eye, lerp(0.18, 0.1, wet), shop) * (sealedness * wet);
            // The real lamp of a shop is a point, though, and would shine in the film once more as a spot brighter than all its windows.
            smoothness = lerp(smoothness, dry, shop);
        }

        UNITY_BRANCH
        if (sealedness > 0.05h && _AfterfallPuddles.x > 0.0)
        {
            float2 p = positionWS.xz + _AfterfallOrigin.xz;
            float hollow = AfterfallNoise(p * 0.23) * 0.54 + AfterfallNoise(p * 0.61 + 19.7) * 0.34 + AfterfallNoise(p * 2.1 + 3.1) * 0.12;
            // Water does not stand on a slope.
            half level = smoothstep(0.984h, 0.9975h, groundNormal.y);
            float edge = lerp(0.86, 0.6, _AfterfallPuddles.x);
            half damp = smoothstep(edge - 0.09, edge, hollow) * level * sealedness * wet;
            half water = smoothstep(edge, edge + 0.035, hollow) * level * sealedness * wet;
            albedo *= 1.0h - 0.22h * damp - 0.3h * water;
            smoothness = lerp(smoothness, 0.78h, damp);
            smoothness = lerp(smoothness, 0.96h, water);
            half3 mirror = half3(0.0h, 1.0h, 0.0h);
            half rings = saturate(1.0 - length(positionWS - _WorldSpaceCameraPos) / max(1.0, _AfterfallPuddles.z)) * _AfterfallPuddles.y;
            UNITY_BRANCH
            if (rings > 0.01h && water > 0.01h)
            {
                float2 slope = AfterfallRings(p * 2.3, 3) + AfterfallRings(p * 3.7 + 0.37, 11);
                mirror = normalize(half3(slope.x * 0.34 * rings, 1.0h, slope.y * 0.34 * rings));
            }
            normalWS = normalize(lerp(normalWS, mirror, max(damp * 0.5h, water)));
            // The reflection probe holds nothing but sky. Where a wall stands in the way the mirror
            // shows that wall instead: the sky goes, and the wall's own light comes in its place.
            half shine = max(damp * 0.7h, water);
            UNITY_BRANCH
            if (shine > 0.02h)
            {
                half3 view = half3(normalize(_WorldSpaceCameraPos - positionWS));
                float3 ray = reflect(-view, normalWS);
                ray.y = max(ray.y, 0.02);
                half mirrored = lerp(0.04h, smoothness, Pow4(1.0h - saturate(dot(normalWS, view))));
                // The street itself where it was in the picture, else the wall the roof map knows, else the sky. Only standing water is
                // so smooth: on the damp rim around it the grain of the asphalt would send the ray of each pixel elsewhere, and a lit
                // sign would lie on the road as a cloud of glittering specks.
                half still = smoothstep(0.3h, 0.9h, water);
                half4 seen = half4(0.0h, 0.0h, 0.0h, 0.0h);
                UNITY_BRANCH
                if (still > 0.01h) seen = AfterfallSeenAlong(positionWS, ray);
                seen.a *= still;
                half3 mirror_ = seen.rgb * seen.a;
                half wall = seen.a;
                UNITY_BRANCH
                if (seen.a < 0.98h)
                {
                    float stands;
                    half hidden = (1.0h - AfterfallSkyInMirror(positionWS, ray, 6, stands)) * (1.0h - seen.a);
                    half3 facing = half3(SafeNormalize(float3(-ray.x, 0.0, -ray.z)));
                    float3 at = ray * stands + float3(p.x, 0.0, p.y);
                    half clear = water * saturate(1.6 - length(positionWS - _WorldSpaceCameraPos) / 35.0);
                    mirror_ += hidden * AfterfallWallLight(facing, at, clear, AfterfallLampsOnWall(positionWS + ray * stands, facing));
                    wall += hidden;
                }
                emission += shine * (mirrored * mirror_ + wall * albedo * occlusion * SampleSH(normalWS));
                occlusion *= 1.0h - shine * wall;
            }
        }
    }
}

#endif
