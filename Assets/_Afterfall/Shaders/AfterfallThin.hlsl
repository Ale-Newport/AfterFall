#ifndef AFTERFALL_THIN_INCLUDED
#define AFTERFALL_THIN_INCLUDED

// What is finer than a pixel a few metres away: the shut lines of vehicles, aerials, fence wire, guy lines. The game draws one
// sample per pixel, so such a thing falls between the samples and breaks up into dots, which no smoothing afterwards puts
// together again. It gets a least width on the screen instead, in the vertex stage.
// Include after the pipeline's Core.hlsl.

// Metres that a pixel covers at a point of the world.
float AfterfallPixel(float3 positionWS)
{
    float depth = max(0.01, -TransformWorldToView(positionWS).z);
    return 2.0 * (unity_OrthoParams.w > 0.5 ? 1.0 : depth) / (abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y);
}

// Keeps a round thread a pixel wide. normalWS: from its middle outwards, of length 1; radius: in metres. It is lit as a whole then,
// from where the eye and the sky are, or its few pixels would flicker between its bright and its dark side: wholly so by the time it
// is widened. Where it would have to be ten times as thick as it is, it ends: there nobody sees a wire any more.
// Returns how much of the width it is drawn with is its own: 1 near by.
half AfterfallThread(float radius, inout float3 positionWS, inout float3 normalWS)
{
    float wide = 0.72 * AfterfallPixel(positionWS);
    float3 outwards = normalWS, lit = SafeNormalize(GetWorldSpaceNormalizeViewDir(positionWS) + float3(0.0, 0.5, 0.0));
    normalWS = SafeNormalize(lerp(normalWS, lit, saturate(2.0 * wide / radius - 1.0)));
    if (wide <= radius) return 1.0h;
    positionWS += outwards * ((wide > radius * 10.0 ? 0.0 : wide) - radius);
    return half(radius / wide);
}

#endif
