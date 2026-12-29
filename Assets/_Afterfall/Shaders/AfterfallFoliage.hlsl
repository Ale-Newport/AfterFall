#ifndef AFTERFALL_FOLIAGE_INCLUDED
#define AFTERFALL_FOLIAGE_INCLUDED

// Shared by every pass of Afterfall/Foliage, on the constants and the wind of Afterfall/Surface: a trunk
// and its crown must bend together, in the picture and in its shadow.
#include "AfterfallSurfaceInput.hlsl"
#include "AfterfallClearView.hlsl"

// Leaves tremble a little on top of the sway of the whole tree, most at the tip of a spray.
float3 FoliageWorld(float3 positionWS, float2 uv)
{
    positionWS = AfterfallApplyWind(positionWS);
    float tip = frac(uv.y * 3.0), t = _Time.y;
    float3 phase = positionWS * float3(2.1, 1.7, 2.6);
    positionWS += float3(sin(t * 3.1 + phase.x + phase.y), sin(t * 4.3 + phase.z) * 0.6, sin(t * 3.7 + phase.y + phase.z)) * (tip * 0.11 * _WindStrength);
    return positionWS;
}

// A corner in the picture and in its depth, where sprays give way to the camera (AfterfallClearView.hlsl); a spray's turn comes from
// where it grows. foot, way: MeshFactory.Sprays.
void FoliagePoint(float3 positionOS, float2 uv, float4 foot, float3 way, out float3 positionWS, out float4 positionCS)
{
    positionWS = TransformObjectToWorld(positionOS);
    float left = AfterfallGiveWay(foot, way, AfterfallClearViewTurn(dot(foot.xyz, float3(12.99, 78.23, 37.72))), positionWS);
    positionWS = FoliageWorld(positionWS, uv);
    positionCS = left <= 0.0 ? AFTERFALL_OUTSIDE_CLIP : TransformWorldToHClip(positionWS);
}

// Seen from its edge a card is a bundle of streaks, so it dissolves before it gets there.
half FoliageFacing(float3 positionWS)
{
    float3 face = cross(ddy(positionWS), ddx(positionWS)), view = _WorldSpaceCameraPos - positionWS;
    return saturate(abs(dot(face, view)) / max(1e-9, length(face) * length(view)) * 3.0 - 0.15);
}

#endif
