// Crowns of the forest: folded cards cut out by the sheet of sprays (LeafAtlas: tone, slope, cover), needles and
// leaves alike. Vertex colour is the leaf's own (linear) and, in alpha, how open it lies to the sky; the second UV is
// how its bough swings. Where the first UV's z is negative a card is a piece of trunk, for trees far away.
Shader "Afterfall/Woods Crown"
{
    Properties
    {
        _BaseMap("Sprays (tone, slope, cover)", 2D) = "white" {}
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

            #include "AfterfallWoodsCrown.hlsl"
            #include "AfterfallWoodsLight.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float3 uv : TEXCOORD3;
                half4 fogFactorAndVertexLight : TEXCOORD4;
                nointerpolation half2 share : TEXCOORD5;
            };

            Varyings ColourVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                CrownPoint(input, true, output.positionWS, output.positionCS, output.share);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = half4(input.color.rgb * WoodsTint(WoodsPivot(), input.uv.z < 0.0 ? 0.2h : 1.0h), input.color.a);
                output.fogFactorAndVertexLight.x = ComputeFogFactor(output.positionCS.z);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight.yzw = VertexLighting(output.positionWS, output.normalWS);
            #endif
                return output;
            }

            half4 ColourFragment(Varyings input) : SV_Target0
            {
                half4 leaf = CrownCut(input.uv, input.positionWS, input.share, input.positionCS.xy, true);
                half3 crown = normalize(input.normalWS);
                half3 across = normalize(cross(crown, half3(0.12h, 1.0h, 0.07h)));
                half2 slope = leaf.gb * 2.0h - 1.0h;
                half3 normalWS = normalize(crown + (across * slope.x + cross(across, crown) * slope.y) * 0.75h);
                half open = input.color.a;
                half3 albedo = _BaseColor.rgb * input.color.rgb * (leaf.r * 1.6h);
                half smoothness = 0.28h;
                AfterfallWetSurface(input.positionWS, half3(0.0h, saturate(normalWS.y + 0.4h), 0.0h), 0.55h, albedo, smoothness);
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 through = input.uv.z < 0.0 ? half3(0.0h, 0.0h, 0.0h) : half3(0.95h, 1.12h, 0.45h);
                half3 colour = WoodsLeaves(inputData, albedo, open, smoothness, through, input.fogFactorAndVertexLight.yzw);
                return half4(AfterfallMixFog(colour, input.positionWS, InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x)), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "AfterfallWoodsCrown.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 LampClip(float3 positionWS, float3 normalWS)
            {
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                // Cards have no thickness and rounded normals, so the bias goes along the light alone.
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, lightDirectionWS, lightDirectionWS)));
            }

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;
            };

            Varyings ShadowVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS;
                half2 share;
                CrownPoint(input, false, positionWS, output.positionCS, share);
                // One level at a time throws the shadow: it changes hands halfway.
                output.positionCS = share.x < 0.5h || share.y >= 0.5h ? AFTERFALL_OUTSIDE_CLIP : LampClip(positionWS, float3(0.0, 1.0, 0.0));
                output.uv = input.uv;
                return output;
            }

            half4 ShadowFragment(Varyings input) : SV_TARGET
            {
                if (input.uv.z >= 0.0) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv.xy).a - _Cutoff);
                return 0;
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

            #include "AfterfallWoodsCrown.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                nointerpolation half2 share : TEXCOORD2;
            };

            Varyings DepthVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                CrownPoint(input, true, output.positionWS, output.positionCS, output.share);
                output.uv = input.uv;
                return output;
            }

            half DepthFragment(Varyings input) : SV_TARGET
            {
                CrownCut(input.uv, input.positionWS, input.share, input.positionCS.xy, true);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
