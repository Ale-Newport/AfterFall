// Soft shadow where surfaces meet (ContactShade.cs): how much of the open space over each point the
// geometry around it hides, found from the depth texture by searching for the horizon in two directions a pixel
// (ground-truth ambient occlusion, Jimenez et al. 2016). Half size, freed of its 4 x 4 pattern of
// directions, then laid over the solid world without crossing an edge.
Shader "Hidden/Afterfall/Contact"
{
    HLSLINCLUDE
    #pragma target 3.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

    float4 _ContactView;   // xy: metres across half the picture a metre away, zw: size of the half picture
    float4 _ContactShape;  // radius in metres, how dark, where it fades out (start and 1 / length)

    float RawDepth(int2 pixel, int2 last)
    {
        return LOAD_TEXTURE2D_X(_CameraDepthTexture, clamp(pixel, 0, last)).r;
    }

    bool IsSky(float raw)
    {
    #if UNITY_REVERSED_Z
        return raw <= 0.0;
    #else
        return raw >= 1.0;
    #endif
    }

    #include "AfterfallContactResolve.hlsl"
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "Horizon"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Horizon

            #define STEPS 4

            float3 Place(float2 half_, float z)
            {
                return float3((half_ / _ContactView.zw * 2.0 - 1.0) * _ContactView.xy * z, z);
            }

            float4 Horizon(Varyings input) : SV_Target
            {
                int2 last = (int2)_CameraDepthTexture_TexelSize.zw - 1;
                int2 at = (int2)input.positionCS.xy, full = at * 2;
                float raw = RawDepth(full, last);
                if (IsSky(raw)) return float4(1.0, 60000.0, 0.0, 0.0);
                float z = LinearEyeDepth(raw, _ZBufferParams);
                float fade = saturate((z - _ContactShape.z) * _ContactShape.w);
                float reach = _ContactShape.x * _ContactView.w / (z * _ContactView.y * 2.0); // the radius, in pixels of the half picture
                if (fade >= 1.0 || reach < 1.2) return float4(1.0, z, 0.0, 0.0);

                // The surface's own direction, from the more even side of each pair of neighbours.
                float4 across = float4(RawDepth(full - int2(2, 0), last), RawDepth(full - int2(1, 0), last), RawDepth(full + int2(1, 0), last), RawDepth(full + int2(2, 0), last));
                float4 along = float4(RawDepth(full - int2(0, 2), last), RawDepth(full - int2(0, 1), last), RawDepth(full + int2(0, 1), last), RawDepth(full + int2(0, 2), last));
                float dx = abs(2.0 * across.y - across.x - raw) < abs(2.0 * across.z - across.w - raw) ? raw - across.y : across.z - raw;
                float dy = abs(2.0 * along.y - along.x - raw) < abs(2.0 * along.z - along.w - raw) ? raw - along.y : along.z - raw;
                float2 here = (float2)at + 0.25; // the middle of the full pixel read, in pixels of the half picture
                float3 P = Place(here, z);
                float3 px = Place(here + float2(0.5, 0.0), LinearEyeDepth(raw + dx, _ZBufferParams)) - P;
                float3 py = Place(here + float2(0.0, 0.5), LinearEyeDepth(raw + dy, _ZBufferParams)) - P;
                float3 V = normalize(-P), N = normalize(cross(px, py));
                N = dot(N, V) < 0.0 ? -N : N;
                P *= 0.9992; // rounding must not shade a wall by itself

                // One of 16 directions and 4 offsets, the same every fourth pixel.
                float turn = (((at.x + at.y) & 3) * 4 + (at.x & 3)) / 16.0, shift = ((at.y - at.x) & 3) * 0.25 + 0.125;
                reach = min(reach, 0.32 * _ContactView.w);
                float open = 0.0;
                // Two perpendicular slices share one rotation and the same step
                // pattern. Keep all four samples in each direction on both sides.
                float2 first;
                sincos(turn * HALF_PI, first.y, first.x);
                [unroll]
                for (int s = 0; s < 2; s++)
                {
                    float2 way = s == 0 ? first : float2(-first.y, first.x);
                    float3 D = float3(way, 0.0);
                    float3 axis = normalize(cross(D, V)), flat_ = N - axis * dot(N, axis);
                    float size = max(length(flat_), 1e-4);
                    float cosN = saturate(dot(flat_, V) / size);
                    // Work in the projected basis. cos(n +/- pi/2) is -/+ sin(n).
                    float side = sign(dot(D - V * dot(D, V), flat_));
                    float sinN = side * sqrt(saturate(1.0 - cosN * cosN));
                    float2 low = float2(-sinN, sinN), top = low;
                    for (int j = 0; j < STEPS; j++)
                    {
                        float t = (j + shift) / STEPS;
                        float2 off = way * max(t * t * reach, 1.0 + j);
                        // The center is an even integer in full-size pixels.
                        // Rounding the offset once preserves nearest-even ties.
                        int2 offset = (int2)round(off * 2.0);
                        int2 a = full + offset, b = full - offset;
                        float3 da = Place((a + 0.5) * 0.5, LinearEyeDepth(RawDepth(a, last), _ZBufferParams)) - P;
                        float3 db = Place((b + 0.5) * 0.5, LinearEyeDepth(RawDepth(b, last), _ZBufferParams)) - P;
                        float2 squared = float2(dot(da, da), dot(db, db));
                        float2 inverse = rsqrt(max(squared, 1e-20));
                        // What stands farther off than the radius counts less and less.
                        float2 near = saturate(2.2 - squared * inverse * (2.2 / _ContactShape.x));
                        top = max(top, lerp(low, float2(dot(da, V), dot(db, V)) * inverse, near));
                    }
                    // top already holds cos(h). Expand cos(2h - n) with the
                    // signed sine of each horizon. Only their angular span
                    // needs inverse trigonometry. Clamp grazing roundoff.
                    top = clamp(top, -1.0, 1.0);
                    float2 sinH = float2(1.0, -1.0) * sqrt(saturate(1.0 - top * top));
                    float span = acos(top.x) - acos(top.y);
                    float projected = side == 0.0 ? 1.0 : cosN;
                    float lobes = (dot(top, top) - 1.0) * projected + dot(top, sinH) * sinN;
                    open += size * 0.5 * (cosN + span * sinN - lobes);
                }
                open = saturate(open * 0.5);
                // Light bounces between the surfaces of a corner: a mid grey one is not half dark (the same paper).
                open = max(open, ((0.38 * open - 1.04) * open + 1.66) * open);
                return float4(lerp(1.0, open, _ContactShape.y * (1.0 - fade)), z, 0.0, 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Smooth"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Smooth

            float2 Shade(int2 pixel) { return LOAD_TEXTURE2D_X(_BlitTexture, clamp(pixel, 0, (int2)_ContactView.zw - 1)).xy; }

            // The pattern repeats every four pixels: five with half the ends take all of it out.
            float4 Smooth(Varyings input) : SV_Target
            {
                int2 at = (int2)input.positionCS.xy;
                float2 mid = Shade(at);
                if (mid.x >= 1.0 && mid.y > 50000.0) return float4(mid, 0.0, 0.0);
                float w = 1.0 / mid.y;
                float2 slope = float2(Slope(w, 1.0 / Shade(at - int2(1, 0)).y, 1.0 / Shade(at + int2(1, 0)).y), Slope(w, 1.0 / Shade(at - int2(0, 1)).y, 1.0 / Shade(at + int2(0, 1)).y));
                float sum = mid.x, weight = 1.0;
                // Make the four slope taps common with the same taps in the
                // bilateral filter. The remaining taps keep their original order.
                [unroll]
                for (int y = -2; y <= 2; y++)
                {
                    [unroll]
                    for (int x = -2; x <= 2; x++)
                    {
                        if (x == 0 && y == 0) continue;
                        float2 s = Shade(at + int2(x, y));
                        float off = abs(1.0 / s.y - w - dot(slope, float2(x, y))) / w;
                        float k = saturate(1.0 - off * 40.0) * (abs(x) == 2 ? 0.5 : 1.0) * (abs(y) == 2 ? 0.5 : 1.0);
                        sum += s.x * k;
                        weight += k;
                    }
                }
                return float4(sum / weight, mid.y, 0.0, 0.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Lay over"
            Blend Zero SrcColor, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Over

            float4 Over(Varyings input) : SV_Target
            {
                int2 last = (int2)_CameraDepthTexture_TexelSize.zw - 1, at = (int2)input.positionCS.xy;
                float raw = RawDepth(at, last);
                if (IsSky(raw)) return 1.0;
                float open = ContactOpen(at, raw, (int2)_ContactView.zw);
                return float4(open.xxx, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
