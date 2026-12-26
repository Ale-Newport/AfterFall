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
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// Boughs swing and give way to the camera, the trunk does neither (AfterfallClearView.hlsl).
half BarkBough(Attributes input)
{
    return half(saturate(input.sway.x * 1000.0));
}

void BarkPoint(Attributes input, out float3 positionWS, out float4 positionCS, out half2 share)
{
    float3 pivot = AfterfallObjectPivotWS();
    share = WoodsShare(pivot, _WoodFade);
    positionWS = WoodsMove(TransformObjectToWorld(input.positionOS.xyz), pivot, input.sway, 0.0);
    positionCS = WoodsHidden(share) ? WOODS_NOWHERE : TransformWorldToHClip(positionWS);
}

#endif
