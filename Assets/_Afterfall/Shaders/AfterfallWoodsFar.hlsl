#ifndef AFTERFALL_WOODS_FAR_INCLUDED
#define AFTERFALL_WOODS_FAR_INCLUDED

#include "AfterfallWoods.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;   // the foot of the tree
    float4 card : TEXCOORD0;        // corner (-1 or 1, 0 or 1), half the width, the height
    half4 kind : COLOR;             // shape and turn (whole numbers out of 255), where in the picture it begins, 0 for a bush
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

float4 _AfterfallStandLeaf[32], _AfterfallStandWood[32], _AfterfallWoodsLow;

// Each tree goes at a distance of its own, over the last fifth of the way: an even edge of the woods would be a line on the hills.
float StandLeaves(float3 foot, float4 range)
{
    if (_AfterfallWoodsEye.w <= 0.0) return 0.0;
    float2 at = floor((foot.xz + _AfterfallOrigin.xz) * 4.0 + 0.5);
    float own = frac(sin(dot(frac(at * 0.0173), float2(269.5, 183.3))) * 437.5), way = range.w - range.z;
    return saturate((WoodsAway(foot) - lerp(range.z, range.w - way * 0.2, own)) / max(0.01, way * 0.2));
}

void StandPoint(Attributes input, out float3 positionWS, out float4 positionCS, out half2 share, out float2 uv, out half3 facing, out int shape)
{
    float3 foot = TransformObjectToWorld(input.positionOS.xyz), toEye = _WorldSpaceCameraPos - foot;
    float4 range = input.kind.a < 0.5h ? _AfterfallWoodsLow : _AfterfallWoodsFar;
    // So far away it gets smaller until nothing is left of it; dissolved in dots like a near one it would flicker on the skyline.
    float left = 1.0 - StandLeaves(foot, range);
    share = half2(WoodsShare(foot, float4(range.xy, 1e6, 1e6 + 1.0)).x, left > 0.02 ? 0.0h : 1.0h);
    float2 flat = normalize(toEye.xz + float2(1e-4, 0.0));
    facing = half3(flat.x, 0.0, flat.y);
    float3 right = float3(-flat.y, 0.0, flat.x);
    // Seen from above it leans back, so that it does not shrink to a line.
    float lean = 0.55 * saturate(toEye.y / max(1.0, length(toEye)));
    positionWS = foot + right * (input.card.x * input.card.z * left) + (float3(0.0, 1.0, 0.0) - float3(flat.x, 0.0, flat.y) * lean) * (input.card.y * input.card.w * left);
    shape = (int)(input.kind.r * 255.0 + 0.5);
    // The nearest of four pictures taken around the tree.
    float turn = atan2(flat.x, flat.y) / 6.2831853 + 1.0 - input.kind.g * 255.0 / 256.0;
    int cell = shape * 4 + (int)(frac(turn + 1.125) * 4.0);
    uv = (float2(cell & 15, cell >> 4) + float2(input.card.x * 0.494 + 0.5, lerp(input.kind.b, 1.0, input.card.y) * 0.996 + 0.002)) / float2(16.0, 4.0);
    positionCS = WoodsHidden(share) ? AFTERFALL_OUTSIDE_CLIP : TransformWorldToHClip(positionWS);
}

#endif
