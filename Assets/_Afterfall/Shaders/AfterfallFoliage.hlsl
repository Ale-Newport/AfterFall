#ifndef AFTERFALL_FOLIAGE_INCLUDED
#define AFTERFALL_FOLIAGE_INCLUDED

// Shared by every pass of Afterfall/Foliage, on the constants and the wind of Afterfall/Surface: a trunk
// and its crown must bend together, in the picture and in its shadow.
#include "AfterfallSurfaceInput.hlsl"
#include "AfterfallClearView.hlsl"

// Leaves tremble a little on top of the sway of the whole tree, most at the tip of a spray.
float3 FoliageWorld(float3 positionOS, float2 uv)
{
    float3 positionWS = AfterfallApplyWind(TransformObjectToWorld(positionOS));
    float tip = frac(uv.y * 3.0), t = _Time.y;
    float3 phase = positionWS * float3(2.1, 1.7, 2.6);
    positionWS += float3(sin(t * 3.1 + phase.x + phase.y), sin(t * 4.3 + phase.z) * 0.6, sin(t * 3.7 + phase.y + phase.z)) * (tip * 0.11 * _WindStrength);
    return positionWS;
}

// A spray's turn to give way to the camera, from where it grows. Both triangles of a card begin at that corner
// (MeshFactory.Sprays), so without interpolation it is one number for the whole card.
half FoliageTurn(float3 positionOS)
{
    return AfterfallClearViewTurn(dot(positionOS, float3(12.99, 78.23, 37.72)));
}

// Seen from its edge a card is a bundle of streaks, so it dissolves before it gets there.
half FoliageFacing(float3 positionWS)
{
    float3 face = cross(ddy(positionWS), ddx(positionWS)), view = _WorldSpaceCameraPos - positionWS;
    return saturate(abs(dot(face, view)) / max(1e-9, length(face) * length(view)) * 3.0 - 0.15);
}

#endif
