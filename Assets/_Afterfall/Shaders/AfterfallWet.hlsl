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

#ifndef AFTERFALL_SURFACE_INPUT_INCLUDED
float4 _AfterfallOrigin;      // the world point at Unity's origin
#endif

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

// How much of the sky a mirror on the ground sees past the walls around it: steps along the
// reflected ray over the roof map, wider and wider apart, with every wall's edge a metre soft.
half AfterfallSkyInMirror(float3 positionWS, float3 ray)
{
    if (_AfterfallRoofRect.w < 1.0) return 1.0h;
    ray.y = max(ray.y, 0.02);
    float2 corner = _AfterfallOrigin.xz - _AfterfallRoofRect.xy - 0.5;
    half open = 1.0h;
    float t = 0.9;
    for (int i = 0; i < 12 && open > 0.02h; i++, t *= 1.42)
    {
        float3 at = positionWS + ray * t;
        float2 p = at.xz + corner;
        if (any(p < 0.0) || any(p >= _AfterfallRoofRect.w - 1.0)) break;
        int2 c = int2(p);
        float2 f = p - c;
        float4 above = float4(LOAD_TEXTURE2D(_AfterfallRoofMap, c).r, LOAD_TEXTURE2D(_AfterfallRoofMap, c + int2(1, 0)).r,
            LOAD_TEXTURE2D(_AfterfallRoofMap, c + int2(0, 1)).r, LOAD_TEXTURE2D(_AfterfallRoofMap, c + int2(1, 1)).r) - at.y;
        above = saturate(above * 2.0 / (1.0 + 0.1 * t));
        open = min(open, 1.0h - half(lerp(lerp(above.x, above.y, f.x), lerp(above.z, above.w, f.x), f.y)));
    }
    return open;
}

// The light a plastered wall sends back, whichever way it faces.
half3 AfterfallWallLight(half3 facing)
{
    Light sun = GetMainLight();
    return half3(0.5h, 0.47h, 0.42h) * (SampleSH(facing) + sun.color * (0.6h * saturate(dot(facing, sun.direction))));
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

// Any surface: call once with the finished albedo, smoothness and occlusion.
void AfterfallWetSurface(float3 positionWS, half3 surfaceNormal, inout half3 albedo, inout half smoothness)
{
    UNITY_BRANCH
    if (_AfterfallWet > 0.002 && surfaceNormal.y > 0.3h)
    {
        half wet = _AfterfallWet * saturate((surfaceNormal.y - 0.3h) * 3.3h) * AfterfallExposure(positionWS);
        float3 seat = positionWS - _AfterfallCabin.xyz;
        seat.xz = float2(seat.x * _AfterfallCabin.w - seat.z * _AfterfallCabinSize.w, seat.x * _AfterfallCabinSize.w + seat.z * _AfterfallCabin.w);
        if (all(abs(seat) < _AfterfallCabinSize.xyz)) wet = 0.0h;
        // Paint and glass keep their colour under a film of water; cloth, wood and stone soak it up.
        albedo *= lerp(1.0h, lerp(0.62h, 1.0h, saturate(smoothness * 1.7h)), wet);
        smoothness = lerp(smoothness, max(smoothness, 0.72h), wet);
    }
}

// The ground. sealedness is 1 for asphalt and paving, which hold puddles, and 0 for earth.
void AfterfallWetGround(float3 positionWS, half3 groundNormal, half sealedness,
    inout half3 normalWS, inout half3 albedo, inout half smoothness, inout half occlusion, inout half3 emission)
{
    UNITY_BRANCH
    if (_AfterfallWet > 0.002)
    {
        half wet = _AfterfallWet * AfterfallExposure(positionWS);
        albedo *= lerp(1.0h, lerp(0.7h, 0.62h, sealedness), wet);
        smoothness = lerp(smoothness, max(smoothness, lerp(0.3h, 0.6h, sealedness)), wet);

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
                half wall = shine * (1.0h - AfterfallSkyInMirror(positionWS, ray));
                half mirrored = lerp(0.04h, smoothness, Pow4(1.0h - saturate(dot(normalWS, view))));
                half3 facing = half3(SafeNormalize(float3(-ray.x, 0.0, -ray.z)));
                emission += wall * (mirrored * AfterfallWallLight(facing) + albedo * occlusion * SampleSH(normalWS));
                occlusion *= 1.0h - wall;
            }
        }
    }
}

#endif
