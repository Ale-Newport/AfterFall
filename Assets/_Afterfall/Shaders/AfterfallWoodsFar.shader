// Trees far away: one upright card each, turned to the eye, with a picture of the tree it stands for (StandInSheet:
// tone, slope across, wood, cover). Merged by the hundred into still meshes; the vertex shader sets each card up and
// leaves out those that are still near enough for the real tree.
Shader "Afterfall/Woods Far"
{
    Properties
    {
        _BaseMap("Pictures of trees (tone, slope, wood, cover)", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha cutoff", Range(0, 1)) = 0.42
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ColourVertex
            #pragma fragment ColourFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "AfterfallWoodsFar.hlsl"
            #include "AfterfallWoodsLight.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 facing : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 fogFactorAndVertexLight : TEXCOORD3;
                nointerpolation half2 share : TEXCOORD4;
                nointerpolation half3 leaf : TEXCOORD5;
                nointerpolation half3 wood : TEXCOORD6;
            };

            Varyings ColourVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                int shape;
                StandPoint(input, output.positionWS, output.positionCS, output.share, output.uv, output.facing, shape);
                output.leaf = _AfterfallStandLeaf[shape].rgb * WoodsTint(TransformObjectToWorld(input.positionOS.xyz), 1.0h);
                output.wood = _AfterfallStandWood[shape].rgb;
                output.fogFactorAndVertexLight.x = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 ColourFragment(Varyings input) : SV_Target0
            {
                WoodsDissolve(input.share, input.positionCS.xy);
                half4 seen = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                clip(seen.a - _Cutoff);
                half across = seen.g * 2.0h - 1.0h;
                half3 facing = normalize(input.facing), right = half3(-facing.z, 0.0h, facing.x);
                half3 normalWS = normalize(right * across + facing * sqrt(saturate(1.0h - across * across)) * 0.8h + half3(0.0h, 0.45h, 0.0h));
                half3 albedo = lerp(input.leaf, input.wood, seen.b) * _BaseColor.rgb * (seen.r * 2.0h);
                half open = saturate(seen.r * 1.7h);
                half smoothness = 0.25h;
                AfterfallWetSurface(input.positionWS, half3(0.0h, 0.8h, 0.0h), 0.5h, albedo, smoothness);
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 colour = WoodsLeaves(inputData, albedo, open, smoothness, half3(0.95h, 1.12h, 0.45h) * ((1.0h - seen.b) * 0.8h), half3(0.0h, 0.0h, 0.0h));
                return half4(AfterfallMixFog(colour, input.positionWS, InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x)), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            #include "AfterfallWoodsFar.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation half2 share : TEXCOORD1;
            };

            Varyings DepthVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS;
                half3 facing;
                int shape;
                StandPoint(input, positionWS, output.positionCS, output.share, output.uv, facing, shape);
                return output;
            }

            half DepthFragment(Varyings input) : SV_TARGET
            {
                WoodsDissolve(input.share, input.positionCS.xy);
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
