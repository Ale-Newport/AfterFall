// What the clouds with a body (SmokeCloud.shader) hide of what is drawn after them: flames, puffs, sparks, the haloes of
// lamps. Those stand before, in or behind a cloud, so each takes off its own light what the smoke before it swallows.
#ifndef AFTERFALL_CLOUDS_INCLUDED
#define AFTERFALL_CLOUDS_INCLUDED

float _AfterfallCloudsThere;          // 1 while the camera that draws has clouds in view
TEXTURE2D_X(_AfterfallCloudsFar);     // at half size: how far their smoke lies on the whole and how deep it is (m), both times w; w: how much they hide
float4 _AfterfallCloudsFar_TexelSize;

// The share of the light that gets to the eye from a point `positionCS` (SV_POSITION) of something see-through.
float AfterfallPastClouds(float4 positionCS)
{
    float gets = 1.0;
    UNITY_BRANCH
    if (_AfterfallCloudsThere > 0.5)
    {
        // Four pixels share the work of the steps: only together are they smooth.
        float2 corner = floor(positionCS.xy * 0.5 - 0.5) + 1.0;
        float4 far = SAMPLE_TEXTURE2D_X_LOD(_AfterfallCloudsFar, sampler_LinearClamp, corner * _AfterfallCloudsFar_TexelSize.xy, 0.0);
        float2 lies = far.xy / max(far.w, 0.004);
        gets -= saturate(far.w) * step(0.004, far.w) * smoothstep(-1.3, 1.3, (positionCS.w - lies.x) / max(lies.y, 0.15));
    }
    return gets;
}

#endif
