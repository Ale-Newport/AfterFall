// The air between the eye and the world (AirLight.cs), laid over the solid picture before anything transparent:
// the sun's beams between buildings, trees and window frames, followed through the shadow map at half size; haze
// that pales the distance into the colour of the sky behind it; and mist on the low ground.
Shader "Hidden/Afterfall/AirLight"
{
    HLSLINCLUDE
    #pragma target 3.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
    #include "AfterfallAir.hlsl"
    #include "AfterfallContactResolve.hlsl"

    float4 _AirBeams; // dust per metre outside and in the room, share scattered evenly to all sides, how far beams are followed
    float4 _AirHalf;  // xy: half picture size, z: resolve the contact texture

    bool IsSky(float raw)
    {
    #if UNITY_REVERSED_Z
        return raw <= 0.0;
    #else
        return raw >= 1.0;
    #endif
    }

    float RawDepth(int2 pixel)
    {
        return LOAD_TEXTURE2D_X(_CameraDepthTexture, clamp(pixel, 0, (int2)_CameraDepthTexture_TexelSize.zw - 1)).r;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass
        {
            Name "Beams"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Beams
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #define STEPS 10

            float2 Beams(Varyings input) : SV_Target
            {
                int2 at = (int2)input.positionCS.xy;
                float raw = RawDepth(at * 2);
                float2 uv = (at * 2 + 0.5) * _CameraDepthTexture_TexelSize.xy;
                float3 ray = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
                float away = length(ray);
                float3 dir = ray / max(away, 1e-3);
                float reach = min(away, _AirBeams.w);
            #if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                // Every sample on a short indoor ray is in cascade zero if
                // both ends are strictly inside its sphere. Keep an inset for
                // roundoff and let URP handle rays near or across any split.
                float3 start = _WorldSpaceCameraPos - _CascadeShadowSplitSpheres0.xyz;
                float3 finish = start + dir * reach;
                bool first = max(dot(start, start), dot(finish, finish)) < _CascadeShadowSplitSphereRadii.x * 0.999;
            #endif

                // The steps lie closer together near the eye. One of 16 offsets, the same every fourth pixel.
                float shift = (((at.x + at.y * 2) & 3) * 4 + ((at.x * 3 + at.y) & 3) + 0.5) / 16.0;
                float sum = 0.0;
                for (int i = 0; i < STEPS; i++)
                {
                    float u = (i + shift) / STEPS, t = reach * u * sqrt(u);
                    float3 p = _WorldSpaceCameraPos + dir * t;
                    float lit = 1.0;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    float3 place;
                #if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    UNITY_BRANCH
                    if (first) place = mul(_MainLightWorldToShadow[0], float4(p, 1.0)).xyz;
                    else
                #endif
                        place = TransformWorldToShadowCoord(p).xyz;
                    if (place.z > 0.0 && place.z < 1.0) lit = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, place.xyz);
                    lit = lerp(1.0, lit, _MainLightShadowParams.x); // under cloud the shadows fade, and the beams dissolve
                #endif
                    float dust = _AirBeams.x * saturate(2.0 - 2.0 * t / _AirBeams.w) + _AirBeams.y * exp(-t * 0.2);
                    sum += lit * dust * sqrt(u);
                }
                sum *= reach * 1.5 / STEPS;
                float toward = saturate(dot(dir, _MainLightPosition.xyz));
                float scattered = lerp(pow(toward, 5.0), 1.0, _AirBeams.z);
                return float2(min(sum * scattered, 4.0), LinearEyeDepth(raw, _ZBufferParams));
            }
            ENDHLSL
        }

        Pass
        {
            Name "Smooth"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Smooth

            float2 Lit(int2 pixel) { return LOAD_TEXTURE2D_X(_BlitTexture, clamp(pixel, 0, (int2)_AirHalf.xy - 1)).xy; }

            // The pattern repeats every four pixels: five with half the ends take all of it out.
            float2 Smooth(Varyings input) : SV_Target
            {
                int2 at = (int2)input.positionCS.xy;
                float2 mid = Lit(at);
                float sum = 0.0, weight = 0.0;
                [unroll]
                for (int y = -2; y <= 2; y++)
                {
                    [unroll]
                    for (int x = -2; x <= 2; x++)
                    {
                        float2 s = Lit(at + int2(x, y));
                        // Positive eye depths. Scale both sides by the nearer
                        // depth to evaluate the same weight with one divide.
                        float z = min(s.y, mid.y);
                        float k = z / (0.04 * z + abs(s.y - mid.y)) * (abs(x) == 2 ? 0.5 : 1.0) * (abs(y) == 2 ? 0.5 : 1.0);
                        sum += s.x * k;
                        weight += k;
                    }
                }
                return float2(sum / weight, mid.y);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Lay over"
            // The colour is the air's own light, alpha what it lets through of the world behind.
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Over

            float4 Over(Varyings input) : SV_Target
            {
                int2 at = (int2)input.positionCS.xy;
                float raw = RawDepth(at), eye = LinearEyeDepth(raw, _ZBufferParams);
                float2 uv = (at + 0.5) * _CameraDepthTexture_TexelSize.xy;
                float3 ray = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
                float away = length(ray);
                float3 dir = ray / max(away, 1e-3), glow = AfterfallGlowUpTo(dir, away);

                float4 over = float4(0.0, 0.0, 0.0, 1.0);
                if (!IsSky(raw))
                {
                    // What the pipeline's fog has already hidden of it, as URP works it out (exponential squared).
                    float fog = unity_FogParams.x * max(eye - _ProjectionParams.y, 0.0);
                    over = AfterfallAirOver(_WorldSpaceCameraPos, dir, away, 1.0 - saturate(exp2(-fog * fog)), glow);
                }
                float4 mist = AfterfallMist(_WorldSpaceCameraPos, dir, away, glow);
                over = float4(over.rgb * mist.a + mist.rgb, over.a * mist.a);
                // Every tap has zero weight if both ends of the ray lie beyond
                // the same edge of the light field. Keep all taps at crossings.
                float2 start = (_WorldSpaceCameraPos.xz + _AfterfallOrigin.xz - _AfterfallStreetArea.xy) * _AfterfallStreetArea.z;
                float2 end = start + dir.xz * (min(away, 90.0) * _AfterfallStreetArea.z);
                UNITY_BRANCH
                if (_AfterfallCity.z != 0.0 && _AfterfallNightAir.y > 0.0 && all(max(start, end) >= 0.0) && all(min(start, end) <= 1.0))
                    over.rgb += AfterfallLitAir(_WorldSpaceCameraPos, dir, away);

                if (_AfterfallBeamsDrawn > 0.0)
                {
                    int2 low = at >> 1;
                    float2 f = (at & 1) * 0.5;
                    float sum = 0.0, weight = 1e-5;
                    [unroll]
                    for (int i = 0; i < 4; i++)
                    {
                        int2 c = int2(i & 1, i >> 1);
                        float2 s = LOAD_TEXTURE2D_X(_AfterfallBeams, min(low + c, (int2)_AirHalf.xy - 1)).xy;
                        float z = min(s.y, eye);
                        float k = ((c.x ? f.x : 1.0 - f.x) * (c.y ? f.y : 1.0 - f.y) + 0.01) * z / (0.02 * z + abs(s.y - eye));
                        sum += s.x * k;
                        weight += k;
                    }
                    over.rgb += _MainLightColor.rgb * (sum / weight);
                }
                // Contact darkens the scene behind the air. Blend One SrcAlpha
                // applies the same product once and leaves the air light intact.
                if (_AirHalf.z > 0.0 && !IsSky(raw))
                    over.a *= ContactOpen(at, raw, (int2)_AirHalf.xy);
                return over;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Keep"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Keep

            // The solid picture with its depth, for the mirrors of the next frame (AfterfallSeen.hlsl).
            float4 Keep(Varyings input) : SV_Target
            {
                float raw = RawDepth((int2)input.positionCS.xy * 2);
                float3 colour = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, input.texcoord, 0).rgb;
                return float4(colour, IsSky(raw) ? 0.0 : LinearEyeDepth(raw, _ZBufferParams));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
