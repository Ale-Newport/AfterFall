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
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// share: how much of this level has come and gone (WoodsShare), and the spray's turn to give way to the camera.
void CrownPoint(Attributes input, out float3 positionWS, out float4 positionCS, out half3 share)
{
    float3 pivot = AfterfallObjectPivotWS();
    share = half3(WoodsShare(pivot, _WoodFade), AfterfallClearViewTurn(input.sway.y));
    positionWS = WoodsMove(TransformObjectToWorld(input.positionOS.xyz), pivot, input.sway, max(0.0, input.uv.z));
    positionCS = WoodsHidden(share.xy) ? WOODS_NOWHERE : TransformWorldToHClip(positionWS);
}

// Cuts the spray out of its card. Seen from its edge a card is a bundle of streaks, so it dissolves before it gets there.
half4 CrownCut(float3 uv, float3 positionWS, half3 share, float2 pixel, bool edges)
{
    half4 leaf = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv.xy);
    float3 face = cross(ddy(positionWS), ddx(positionWS)), view = _WorldSpaceCameraPos - positionWS;
    half facing = edges ? saturate(abs(dot(face, view)) / max(1e-9, length(face) * length(view)) * 3.0 - 0.15) : 1.0h;
    // A piece of trunk has no holes.
    bool wood = uv.z < 0.0;
    clip(min(WoodsDissolve(share.xy, pixel), wood ? 1.0h : min(leaf.a * facing - _Cutoff, AfterfallClearView(positionWS, share.z, 1.0h))));
    return wood ? half4(0.6h, 0.5h, 0.5h, 1.0h) : leaf;
}

#endif
