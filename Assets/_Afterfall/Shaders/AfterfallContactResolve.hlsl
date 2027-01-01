#ifndef AFTERFALL_CONTACT_RESOLVE_INCLUDED
#define AFTERFALL_CONTACT_RESOLVE_INCLUDED

// Along a flat surface one over the distance changes evenly across the picture. Of the two sides take the one
// that goes on more evenly, so the slope at an edge is that of the surface the pixel lies on.
float Slope(float here, float back, float ahead)
{
    float a = here - back, b = ahead - here;
    return abs(a) < abs(b) ? a : b;
}

// For perspective cameras the reciprocal of linear eye depth is affine in
// raw depth. Take it directly for each neighbor of the full-size pixel.
float ContactZ(int2 at, int2 last)
{
    float raw = LOAD_TEXTURE2D_X(_CameraDepthTexture, clamp(at, 0, last)).r;
    return raw * _ZBufferParams.z + _ZBufferParams.w;
}

// _BlitTexture is the filtered half-resolution horizon and depth.
float ContactOpen(int2 at, float raw, int2 halfSize)
{
    int2 last = (int2)_CameraDepthTexture_TexelSize.zw - 1;
    float w = raw * _ZBufferParams.z + _ZBufferParams.w;
    float2 slope = float2(
        Slope(w, ContactZ(at - int2(1, 0), last), ContactZ(at + int2(1, 0), last)),
        Slope(w, ContactZ(at - int2(0, 1), last), ContactZ(at + int2(0, 1), last)));
    int2 low = at >> 1;
    float2 f = (at & 1) * 0.5;
    float sum = 0.0, weight = 1e-4, nearest = 1e9, fallback = 1.0;
    [unroll]
    for (int i = 0; i < 4; i++)
    {
        int2 c = int2(i & 1, i >> 1);
        float2 s = LOAD_TEXTURE2D_X(_BlitTexture, min(low + c, halfSize - 1)).xy;
        float off = abs(1.0 / s.y - w - dot(slope, (float2)((low + c) * 2 - at))) / w;
        float k = saturate(1.0 - off * 30.0) * (c.x ? f.x : 1.0 - f.x) * (c.y ? f.y : 1.0 - f.y);
        sum += s.x * k;
        weight += k;
        if (off < nearest)
        {
            nearest = off;
            fallback = s.x;
        }
    }
    float open = weight > 0.02 ? sum / weight : fallback;
    return open;
}
#endif
