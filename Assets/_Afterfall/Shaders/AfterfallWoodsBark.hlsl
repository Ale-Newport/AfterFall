#ifndef AFTERFALL_WOODS_BARK_INCLUDED
#define AFTERFALL_WOODS_BARK_INCLUDED

#include "AfterfallWoods.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    half4 color : COLOR;
    float3 uv : TEXCOORD0;
    float2 sway : TEXCOORD1;
    float4 foot : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// Boughs swing and give way to the camera (AfterfallClearView.hlsl), the trunk does neither. share: how much of this level has come
// and gone (WoodsShare). seen: in the picture and its depth, where a bough draws back into its own middle, ring by ring, so that it
// ends in a point and not in a cut; its shadow stays whole.
void BarkPoint(Attributes input, bool seen, out float3 positionWS, out float4 positionCS, out half2 share)
{
    float3 pivot = WoodsPivot();
    share = WoodsShare(pivot, _WoodFade);
    positionWS = TransformObjectToWorld(input.positionOS.xyz);
    if (seen && input.sway.x > 0.0)
    {
        float3 middleWS = TransformObjectToWorld(input.foot.xyz);
        float size = length(mul((float3x3)GetObjectToWorldMatrix(), float3(1.0, 0.0, 0.0)));
        positionWS = lerp(middleWS, positionWS, AfterfallClearViewLeft(middleWS, input.foot.w * size, AfterfallClearViewTurn(input.sway.y)));
    }
    positionWS = WoodsMove(positionWS, pivot, input.sway, 0.0);
    positionCS = WoodsHidden(share) ? AFTERFALL_OUTSIDE_CLIP : TransformWorldToHClip(positionWS);
}

#endif
