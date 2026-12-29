// The street surface: kerb stones (opaque) and everything flat on the ground (blended), from one
// generated sheet (StreetAtlas): colour with cover in alpha; normal xy, smoothness, occlusion.
// Vertex colour: r 1 for road paint, whose alpha is how long a spot lasts instead of cover;
// g the distance in units of 512 m at which it has faded away; b how well water stands on it; a strength.
Shader "Afterfall/Street"
{
    Properties
    {
        _MainTex("Colour and cover", 2D) = "white" {}
        _DetailTex("Normal xy, smoothness, occlusion", 2D) = "bump" {}
        _Lift("Lift above the ground per metre of distance", Float) = 0.0014
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Source blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination blend", Float) = 10
        [Toggle] _ZWrite("Write depth", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], Zero One
            ZWrite [_ZWrite]
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StreetVertex
            #pragma fragment StreetFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AfterfallWet.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_DetailTex);
            SAMPLER(sampler_DetailTex);

            CBUFFER_START(UnityPerMaterial)
                float _Lift;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                half4 color : TEXCOORD3; // g: what the distance leaves of it
                float2 uv : TEXCOORD4;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4 fogFactorAndVertexLight : TEXCOORD5;
            #else
                half fogFactor : TEXCOORD5;
            #endif
            };

            Varyings StreetVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float away = distance(positionWS, _WorldSpaceCameraPos), limit = input.color.g * 512.0;
                // The ground is drawn with ever coarser triangles in the distance; rise a little to stay on top.
                positionWS.y += away * _Lift;
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                // Nothing is left to see beyond the limit. The slack keeps every corner of a mark on one side of this test.
                if (away > limit + 10.0) output.positionCS = float4(0.0, 0.0, -2.0, 1.0);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w);
                output.color = input.color;
                output.color.g = saturate((limit - away) / max(1.0, limit * 0.25));
                output.uv = input.uv;
                half fogFactor = ComputeFogFactor(output.positionCS.z);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight = half4(fogFactor, VertexLighting(positionWS, output.normalWS));
            #else
                output.fogFactor = fogFactor;
            #endif
                return output;
            }

            half4 StreetFragment(Varyings input) : SV_Target0
            {
                half4 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 detail = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, input.uv);
                half alpha = lerp(colour.a * input.color.a, saturate((colour.a + input.color.a - 1.0h) * 3.5h), input.color.r) * input.color.g;

                half3 ground = normalize(input.normalWS);
                half2 slope = detail.rg * 2.0h - 1.0h;
                half3 normalTS = half3(slope, sqrt(saturate(1.0h - dot(slope, slope))));
                half3 bitangent = cross(ground, input.tangentWS.xyz) * input.tangentWS.w;
                half3 normalWS = normalize(input.tangentWS.xyz * normalTS.x + bitangent * normalTS.y + ground * normalTS.z);

                half3 albedo = colour.rgb;
                half3 emission = 0.0h;
                half smoothness = detail.b, occlusion = detail.a;
                // The kerb is the lowest row of the sheet. Where its face, a hand's breadth high, is hardly a line in the picture any more,
                // pale top and dark face would take turns from pixel to pixel: there all of it takes one mean tone, lit like the ground.
                // From the street that is mostly the face, from above the stones and the mortar behind them.
                if (input.uv.y < 0.1875)
                {
                    float lines = 0.074 * 0.5 * abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y / max(distance(input.positionWS, _WorldSpaceCameraPos), 0.1);
                    half far = 1.0h - (half)smoothstep(1.1, 2.4, lines);
                    half above = saturate(GetWorldSpaceNormalizeViewDir(input.positionWS).y * 2.5h);
                    albedo = lerp(albedo, lerp(half3(0.175h, 0.17h, 0.155h), half3(0.217h, 0.207h, 0.181h), above), far);
                    occlusion = lerp(occlusion, 1.0h, far);
                    smoothness = lerp(smoothness, 0.16h, far);
                    normalWS = normalize(lerp(normalWS, half3(0.0h, 1.0h, 0.0h), far));
                }
                AfterfallWetGround(input.positionWS, ground, input.color.b, normalWS, albedo, smoothness, occlusion, emission);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.alpha = alpha;
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.occlusion = occlusion;
                surfaceData.emission = emission;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
                inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
            #else
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
            #endif
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.bakedGI = AfterfallStreetAmbient(SampleSH(inputData.normalWS), input.positionWS, ground, normalWS);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                half4 lit = UniversalFragmentPBR(inputData, surfaceData);
                return half4(AfterfallMixFog(lit.rgb, input.positionWS, inputData.fogCoord), alpha);
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
