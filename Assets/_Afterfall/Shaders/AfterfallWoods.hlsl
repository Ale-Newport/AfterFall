#ifndef AFTERFALL_WOODS_INCLUDED
#define AFTERFALL_WOODS_INCLUDED

// Shared by the trunks, crowns and distant stand-ins of the forest (Woods.cs): one wind for a tree and its shadow,
// and one way from each level of detail into the next. On the constants of Afterfall/Surface.
#include "AfterfallSurfaceInput.hlsl"
#include "AfterfallClearView.hlsl"

float _AfterfallGust;       // wind: about 0.3 on a calm day, 2 in a storm
float4 _AfterfallWoodsEye;  // where the levels are measured from, w: how much a long lens brings closer (0: one level is all there is)
float4 _WoodFade;           // w below zero: x of it has come and y of it has gone, for a tree on its way from one level into another
float4 _WoodStood;          // from where a felled tree's foot is on its way down to where the tree stood; zero for all that stand
float4 _AfterfallWoodsFar;  // the stand-ins far away, in metres from the eye: they come in from x to y and go one by one from z to w

// All corners of what is not drawn meet in one point outside the picture.
#define WOODS_NOWHERE float4(2.0, 2.0, 2.0, 1.0)

// The place a tree is known by: its green, its sway and its distance go by it.
float3 WoodsPivot()
{
    return AfterfallObjectPivotWS() + _WoodStood.xyz;
}

float WoodsAway(float3 pivot)
{
    return distance(pivot, _AfterfallWoodsEye.xyz) * _AfterfallWoodsEye.w;
}

// How much of this level has come (x) and how much is gone (y).
half2 WoodsShare(float3 pivot, float4 fade)
{
    if (fade.w < 0.0) return half2(fade.xy);
    if (fade.w <= 0.0 || _AfterfallWoodsEye.w <= 0.0) return half2(1.0h, 0.0h);
    float away = WoodsAway(pivot);
    return half2(fade.y > 0.0 ? saturate((away - fade.x) / max(0.01, fade.y - fade.x)) : 1.0, saturate((away - fade.z) / max(0.01, fade.w - fade.z)));
}

bool WoodsHidden(half2 share)
{
    return share.x <= 0.0h || share.y >= 1.0h;
}

// Two neighbouring levels share out the pixels of a tree between them, so nothing pops and nothing doubles. Below zero: not this one's.
// Whatever cuts pixels out here goes into ONE clip of the fragment: with three of them before a branch, Apple's compiler for Metal took
// the crowns for solid, and the picture showed what lay in the memory where a leaf is cut out (only in the built game, not in the editor).
half WoodsDissolve(half2 share, float2 pixel)
{
    half grain = frac(52.9829189 * frac(dot(floor(pixel), float2(0.06711056, 0.00583715))));
    // What is all there keeps every pixel, also those where the grain is almost one.
    return min(share.x >= 1.0h ? 1.0h : share.x - grain - 0.002h, grain - share.y + 0.001h);
}

// The trunk gives a little, more the higher; boughs swing (sway: metres in a fresh wind, the bough's phase), and the
// tips of the sprays tremble. Gusts roll across the forest.
float3 WoodsMove(float3 positionWS, float3 pivot, float2 sway, float tip)
{
    float gust = _AfterfallGust, t = _Time.y, height = max(0.0, positionWS.y - pivot.y);
    float2 at = pivot.xz + _AfterfallOrigin.xz;
    float roll = t * 0.5 - dot(at, float2(0.042, 0.029)), blow = 0.5 + 0.35 * sin(roll) + 0.15 * sin(roll * 2.7 + 1.3), own = dot(frac(at * 0.137), float2(6.0, 9.0));
    float lean = height * height * 0.0011 * (blow + 0.22 * sin(t * 1.45 + own));
    float along = sway.x * (0.6 * blow + 0.55 * sin(t * 1.35 + sway.y * 2.1 + own)), up = sway.x * (0.6 * sin(t * 1.9 + sway.y + own) + 0.3 * sin(t * 3.4 + sway.y * 1.7));
    float3 trembles = float3(sin(t * 5.3 + sway.y * 3.0 + positionWS.y * 2.1), sin(t * 6.1 + sway.y * 5.0) * 0.6, sin(t * 4.7 + sway.y * 4.0 + positionWS.x)) * (tip * 0.018);
    positionWS.xz += float2(0.82, 0.57) * ((lean + along) * gust);
    positionWS.y += up * gust;
    return positionWS + trembles * min(gust, 1.6);
}

// No two trees are quite the same green.
half3 WoodsTint(float3 pivot, half amount)
{
    float2 at = floor((pivot.xz + _AfterfallOrigin.xz) * 4.0 + 0.5);
    half2 h = frac(sin(half2(dot(frac(at * 0.0131), float2(127.1, 311.7)), dot(frac(at * 0.0117), float2(269.5, 183.3)))) * 437.5);
    return lerp(half3(1.0h, 1.0h, 1.0h), half3(0.86h + 0.34h * h.x, 0.93h + 0.14h * h.x, 1.1h - 0.26h * h.x) * (0.84h + 0.32h * h.y), amount);
}

#endif
