#ifndef AFTERFALL_WOODS_CROWN_INCLUDED
#define AFTERFALL_WOODS_CROWN_INCLUDED

#include "AfterfallWoods.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    half4 color : COLOR;
    float3 uv : TEXCOORD0;
    float2 sway : TEXCOORD1;
    float4 foot : TEXCOORD2;
    half4 way : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// share: how much of this level has come and gone (WoodsShare). seen: in the picture and its depth, where sprays give way to the
// camera; their shadows do not.
void CrownPoint(Attributes input, bool seen, out float3 positionWS, out float4 positionCS, out half2 share)
{
    float3 pivot = WoodsPivot();
    share = WoodsShare(pivot, _WoodFade);
    positionWS = TransformObjectToWorld(input.positionOS.xyz);
    // A piece of trunk or a stalk stays.
    float left = seen && input.uv.z >= 0.0 ? AfterfallGiveWay(input.foot, input.way.xyz, AfterfallClearViewTurn(input.sway.y), positionWS) : 1.0;
    positionWS = WoodsMove(positionWS, pivot, input.sway, max(0.0, input.uv.z));
    positionCS = WoodsHidden(share) || left <= 0.0 ? AFTERFALL_OUTSIDE_CLIP : TransformWorldToHClip(positionWS);
}

// Cuts the spray out of its card. Seen from its edge a card is a bundle of streaks, so it dissolves before it gets there.
half4 CrownCut(float3 uv, float3 positionWS, half2 share, float2 pixel, bool edges)
{
    half4 leaf = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv.xy);
    float3 face = cross(ddy(positionWS), ddx(positionWS)), view = _WorldSpaceCameraPos - positionWS;
    half facing = edges ? saturate(abs(dot(face, view)) / max(1e-9, length(face) * length(view)) * 3.0 - 0.15) : 1.0h;
    // A piece of trunk has no holes.
    bool wood = uv.z < 0.0;
    clip(min(WoodsDissolve(share, pixel), wood ? 1.0h : leaf.a * facing - _Cutoff));
    return wood ? half4(0.6h, 0.5h, 0.5h, 1.0h) : leaf;
}

#endif
