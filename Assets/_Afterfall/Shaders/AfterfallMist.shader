// Mist that lies on the low ground, thickest at the bottom and thinning out with height: one triangle over
// the picture, blended between the solid world and everything transparent, with the depth texture telling
// how far each ray runs through it. GroundMist.cs places it and leaves it out while the air is clear.
Shader "Afterfall/Mist"
{
    Properties
    {
        _Layer("Ground height, 1 / depth, thickness per metre, most hidden", Vector) = (0, 0.05, 0, 0.88)
        _Glow("Drift (xy), scattered sunlight (z)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Mist"
            Tags { "LightMode" = "UniversalForward" }
            // The colour is the mist's own light, alpha what it lets through of the world behind.
            Blend One SrcAlpha, Zero One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MistVertex
            #pragma fragment MistFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "AfterfallWet.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Layer; // height of the ground it lies on, 1 / its depth, thickness per metre there, most it hides
                float4 _Glow;  // drift of its billows in metres (xy), share of the sun's light it scatters
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings MistVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = float4(input.positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1.0);
                return output;
            }

            half4 MistFragment(Varyings input) : SV_Target0
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 hit = ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP);
                float3 ray = hit - _WorldSpaceCameraPos;
                float away = length(ray);
                float3 dir = ray / max(away, 1e-3);
                // The sky and the far land end at the same distance, so the horizon shows no edge.
                away = min(away, 2600.0);

                // Billows: slow, broad and patchier close by, where the eye can tell.
                float2 at = _WorldSpaceCameraPos.xz + _AfterfallOrigin.xz + dir.xz * min(away, 160.0) + _Glow.xy;
                float billow = AfterfallNoise(at * 0.021) * 0.7 + AfterfallNoise(at * 0.06 + 7.3) * 0.3;

                // Optical depth of a layer that thins out exponentially with height, along the ray.
                float below = clamp((_WorldSpaceCameraPos.y - _Layer.x) * _Layer.y, -1.2, 60.0);
                float climb = clamp(dir.y * away * _Layer.y, -60.0, 60.0);
                float run = abs(climb) > 1e-3 ? (1.0 - exp(-climb)) / climb : 1.0;
                float depth = _Layer.z * exp(-below) * away * run * lerp(1.0, 0.45 + billow * 1.1, saturate(1.6 - below));
                half hidden = _Layer.w * (1.0 - exp(-depth));

                half toward = saturate(dot(dir, _MainLightPosition.xyz));
                half3 light = unity_FogColor.rgb + _MainLightColor.rgb * (_Glow.z * (0.12h + 0.88h * pow(toward, 9.0h)));
                return half4(light * hidden, 1.0h - hidden);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
