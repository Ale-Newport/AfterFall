// Trunks and limbs of the forest: the sheet of barks (BarkSheet: slope, light between cracks and ridges, second
// growth) laid around the stem by its UVs, one slice for each kind. Vertex colour varies the bark's own colours and
// holds in alpha how open the spot lies to the sky.
Shader "Afterfall/Woods Bark"
{
    Properties
    {
        _BarkMap("Barks (slope, tone, second growth)", 2DArray) = "gray" {}
        _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha cutoff", Range(0, 1)) = 0.42
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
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

            #include "AfterfallWoodsBark.hlsl"
            #include "AfterfallWoodsLight.hlsl"

            TEXTURE2D_ARRAY(_BarkMap);
            SAMPLER(sampler_BarkMap);
            float4 _AfterfallBarkDeep[8], _AfterfallBarkRidge[8], _AfterfallBarkSecond[8];
            float _AfterfallBarkTall; // metres of trunk one height of the sheet covers

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float3 uv : TEXCOORD3;
                half4 fogFactorAndVertexLight : TEXCOORD4;
                nointerpolation half2 share : TEXCOORD5;
                half bough : TEXCOORD6;
            };

            Varyings ColourVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                BarkPoint(input, output.positionWS, output.positionCS, output.share);
                output.bough = BarkBough(input);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = float3(input.uv.x, input.uv.y / max(0.1, _AfterfallBarkTall), input.uv.z);
                output.color = half4(input.color.rgb * lerp(half3(1.0h, 1.0h, 1.0h), WoodsTint(AfterfallObjectPivotWS(), 1.0h).ggg, 0.7h), input.color.a);
                output.fogFactorAndVertexLight.x = ComputeFogFactor(output.positionCS.z);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight.yzw = VertexLighting(output.positionWS, output.normalWS);
            #endif
                return output;
            }

            half4 ColourFragment(Varyings input) : SV_Target0
            {
                WoodsDissolve(input.share, input.positionCS.xy);
                AfterfallClearView(input.positionWS, input.positionCS.xy, input.bough);
                int kind = (int)(input.uv.z + 0.5);
                half4 bark = SAMPLE_TEXTURE2D_ARRAY(_BarkMap, sampler_BarkMap, input.uv.xy, kind);
                half3 stem = normalize(input.normalWS);
                // The directions around and along the stem, from how the sheet lies on it.
                float3 dpx = ddx(input.positionWS), dpy = ddy(input.positionWS);
                float2 dux = ddx(input.uv.xy), duy = ddy(input.uv.xy);
                float3 across = cross(dpy, stem), down = cross(stem, dpx);
                float3 around = across * dux.x + down * duy.x, along = across * dux.y + down * duy.y;
                float scale = rsqrt(max(max(dot(around, around), dot(along, along)), 1e-20));
                half2 slope = (bark.rg * 2.0h - 1.0h) * 1.5h;
                half3 normalWS = normalize(stem + half3(around * scale) * slope.x + half3(along * scale) * slope.y);

                half3 albedo = lerp(lerp(_AfterfallBarkDeep[kind].rgb, _AfterfallBarkRidge[kind].rgb, bark.b), _AfterfallBarkSecond[kind].rgb, bark.a) * input.color.rgb * _BaseColor.rgb;
                half open = input.color.a * lerp(0.55h, 1.0h, saturate(bark.b * 2.0h));
                half smoothness = 0.18h;
                // Rain runs down the side of a trunk and darkens it in streaks.
                AfterfallWetSurface(input.positionWS, half3(0.0h, 0.42h + 0.3h * bark.b, 0.0h), 0.5h, albedo, smoothness);
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 colour = WoodsBark(inputData, albedo, open, smoothness, input.fogFactorAndVertexLight.yzw);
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
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "AfterfallWoodsBark.hlsl"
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
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
            }

            float4 ShadowVertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS;
                float4 positionCS;
                half2 share;
                BarkPoint(input, positionWS, positionCS, share);
                return share.x < 0.5h || share.y >= 0.5h ? WOODS_NOWHERE : LampClip(positionWS, TransformObjectToWorldNormal(input.normalOS));
            }

            half4 ShadowFragment() : SV_TARGET
            {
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
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            #include "AfterfallWoodsBark.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                nointerpolation half2 share : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half bough : TEXCOORD2;
            };

            Varyings DepthVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                BarkPoint(input, output.positionWS, output.positionCS, output.share);
                output.bough = BarkBough(input);
                return output;
            }

            half DepthFragment(Varyings input) : SV_TARGET
            {
                WoodsDissolve(input.share, input.positionCS.xy);
                AfterfallClearView(input.positionWS, input.positionCS.xy, input.bough);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
