#ifndef AFTERFALL_SURFACE_INPUT_INCLUDED
#define AFTERFALL_SURFACE_INPUT_INCLUDED

// Shared by every pass of Afterfall/Surface so the material constant buffer is identical
// (SRP Batcher) and wind moves the shadow and depth passes exactly like the colour pass.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap);
SAMPLER(sampler_BumpMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _EmissionColor;
    half _Smoothness;
    half _Metallic;
    half _BumpScale;
    half _OcclusionStrength;
    half _TriplanarSharpness;
    half _ObjectSpace;
    half _WindStrength;
    half _Cutoff;
    half _HoldsLamp;
    half _Threads;
    half _Ribs;
CBUFFER_END

#include "AfterfallThin.hlsl"

// Wires and lines among other parts of a mesh (MeshBuilder.Thread): their radius comes in the mapping coordinate, which nothing else
// drawn with such a material has. True for a corner of one.
bool AfterfallThreads(float2 uv, inout float3 positionWS, inout float3 normalWS)
{
    bool thread = _Threads > 0.5h && uv.x > 0.0;
    UNITY_BRANCH
    if (thread) AfterfallThread(uv.x, positionWS, normalWS);
    return thread;
}

// World position of the object's pivot (the base of a tree crown, a grass tuft...).
float3 AfterfallObjectPivotWS()
{
    return float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
}

// Gentle sway that grows with height above the pivot. Strength 0 leaves the vertex untouched.
// The world point at Unity's origin (the basin's floating origin; zero elsewhere).
float4 _AfterfallOrigin;

float3 AfterfallApplyWind(float3 positionWS)
{
    float3 result = positionWS;
    UNITY_BRANCH
    if (_WindStrength > 0.0001)
    {
        float3 pivot = AfterfallObjectPivotWS();
        float height = max(0.0, positionWS.y - pivot.y);
        float phase = dot(pivot.xz, float2(0.173, 0.131));
        float t = _Time.y;
        float sway = sin(t * 1.15 + phase) * 0.65 + sin(t * 2.35 + phase * 1.7) * 0.35;
        float flutter = sin(t * 6.3 + dot(positionWS, float3(1.7, 0.9, 1.3))) * 0.18;
        float bend = height * height * 0.012 + height * 0.02;
        result.xz += float2(0.82, 0.57) * (sway + flutter) * bend * _WindStrength;
    }
    return result;
}

// Mapping coordinates: world space for static scenery, scaled object space for anything that moves.
void AfterfallMappingSpace(float3 positionOS, float3 normalOS, float3 positionWS, float3 normalWS, out float3 mapPos, out half3 mapNormal)
{
    UNITY_BRANCH
    if (_ObjectSpace > 0.5)
    {
        float3 scale = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
        mapPos = positionOS * scale;
        mapNormal = normalize(normalOS / max(scale, 1e-4));
    }
    else
    {
        mapPos = positionWS + _AfterfallOrigin.xyz; // world-space mapping survives a floating-origin shift
        mapNormal = normalWS;
    }
}

half3 AfterfallDecodeNormal(half4 packed, half strength)
{
    half2 xy = (packed.rg * 2.0h - 1.0h) * strength;
    return half3(xy, sqrt(saturate(1.0h - dot(xy, xy))));
}

// How much still shows of the ribs of corrugated sheet: from fewer than about four pixels a rib on they would beat with the
// pixels of the picture, and wide arcs that are not there would cross the wall.
half AfterfallRibs(float2 dx, float2 dy)
{
    float across = _Ribs > 0.0h ? max(abs(dx.x), abs(dy.x)) : max(abs(dx.y), abs(dy.y));
    return 1.0h - (half)smoothstep(0.2, 0.42, across * abs(_Ribs));
}

// Their cavities and slopes, which are all that makes them.
half4 AfterfallFlatten(half4 packed, float2 dx, float2 dy)
{
    half shown = AfterfallRibs(dx, dy);
    if (_Ribs > 0.0h) packed.r = lerp(0.5h, packed.r, shown);
    else packed.g = lerp(0.5h, packed.g, shown);
    packed.b = lerp(0.99h, packed.b, shown); // what they come to on the whole sheet
    return packed;
}

// Triplanar sampling with whiteout-blended normals (sign-corrected for back faces).
// Returns albedo (rgb, a = smoothness multiplier), the normal in mapping space and the cavity term.
void AfterfallSampleTriplanar(float3 pos, half3 nrm, out half4 albedo, out half3 normalOut, out half cavity)
{
    float2 uvX = pos.zy * _BaseMap_ST.xy + _BaseMap_ST.zw;
    float2 uvY = pos.xz * _BaseMap_ST.xy + _BaseMap_ST.zw;
    float2 uvZ = pos.xy * _BaseMap_ST.xy + _BaseMap_ST.zw;
    half3 axisSign = half3(nrm.x < 0 ? -1.0h : 1.0h, nrm.y < 0 ? -1.0h : 1.0h, nrm.z < 0 ? -1.0h : 1.0h);
    uvX.x *= axisSign.x;
    uvY.x *= axisSign.y;
    uvZ.x *= -axisSign.z;

    // Level ground and flat box faces have just one non-zero projection.
    // Compute derivatives before the per-pixel branch to keep mip selection
    // valid even when a smoothly shaded triangle spans the branch boundary.
    float2 dxX = ddx(uvX), dyX = ddy(uvX);
    float2 dxY = ddx(uvY), dyY = ddy(uvY);
    float2 dxZ = ddx(uvZ), dyZ = ddy(uvZ);
    bool xOnly = nrm.y == 0 && nrm.z == 0;
    bool yOnly = nrm.x == 0 && nrm.z == 0;
    bool zOnly = nrm.x == 0 && nrm.y == 0;
    UNITY_BRANCH
    if (xOnly || yOnly || zOnly)
    {
        float2 uv = xOnly ? uvX : yOnly ? uvY : uvZ;
        float2 dx = xOnly ? dxX : yOnly ? dxY : dxZ;
        float2 dy = xOnly ? dyX : yOnly ? dyY : dyZ;
        albedo = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv, dx, dy);
        half4 packed = SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uv, dx, dy);
        if (_Ribs != 0.0h) packed = AfterfallFlatten(packed, dx, dy);
        cavity = packed.b;
        half3 t = AfterfallDecodeNormal(packed, _BumpScale);
        half signN = xOnly ? nrm.x : yOnly ? nrm.y : nrm.z;
        t.x *= zOnly ? -signN : signN;
        t.z *= signN;
        normalOut = xOnly ? t.zyx : yOnly ? t.xzy : t.xyz;
    }
    else
    {
        half3 blend = pow(abs(nrm), _TriplanarSharpness);
        blend /= max(dot(blend, half3(1.0h, 1.0h, 1.0h)), 1e-4h);
        half4 aX = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvX, dxX, dyX);
        half4 aY = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvY, dxY, dyY);
        half4 aZ = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvZ, dxZ, dyZ);
        albedo = aX * blend.x + aY * blend.y + aZ * blend.z;

        half4 bX = SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvX, dxX, dyX);
        half4 bY = SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvY, dxY, dyY);
        half4 bZ = SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvZ, dxZ, dyZ);
        if (_Ribs != 0.0h)
        {
            bX = AfterfallFlatten(bX, dxX, dyX);
            bY = AfterfallFlatten(bY, dxY, dyY);
            bZ = AfterfallFlatten(bZ, dxZ, dyZ);
        }
        half3 tX = AfterfallDecodeNormal(bX, _BumpScale);
        half3 tY = AfterfallDecodeNormal(bY, _BumpScale);
        half3 tZ = AfterfallDecodeNormal(bZ, _BumpScale);
        tX.x *= axisSign.x;
        tY.x *= axisSign.y;
        tZ.x *= -axisSign.z;
        tX = half3(tX.xy + nrm.zy, abs(tX.z) * nrm.x);
        tY = half3(tY.xy + nrm.xz, abs(tY.z) * nrm.y);
        tZ = half3(tZ.xy + nrm.xy, abs(tZ.z) * nrm.z);
        normalOut = normalize(tX.zyx * blend.x + tY.xzy * blend.y + tZ.xyz * blend.z);
        cavity = bX.b * blend.x + bY.b * blend.y + bZ.b * blend.z;
    }
}

#endif
