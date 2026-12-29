// Crowns of broadleaved trees: two-sided cards cut out by a generated sheet of leaf sprays (LeafAtlas: tone,
// slope, cover). Every leaf shades with the rounded normal of its crown, bent by its own slope, lets some of the
// sun through from behind and sways with the same wind as the trunk below it. Vertex colour is the leaf's
// colour (linear) and, in alpha, how open it lies to the sky; each tree shifts it a little by where it stands.
Shader "Afterfall/Foliage"
{
    Properties
    {
        _BaseMap("Leaf sprays (tone, slope, cover)", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _WindStrength("Wind sway", Range(0, 2)) = 0.24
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
            #pragma vertex FoliageVertex
            #pragma fragment FoliageFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "AfterfallFoliage.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AfterfallWet.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 fogFactorAndVertexLight : TEXCOORD4;
                nointerpolation half turn : TEXCOORD5;
            };

            Varyings FoliageVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = FoliageWorld(input.positionOS.xyz, input.uv);
                output.turn = FoliageTurn(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                // No two trees of a street are quite the same green.
                float2 stands = floor((AfterfallObjectPivotWS().xz + _AfterfallOrigin.xz) * 4.0 + 0.5);
                half age = AfterfallHash(int2(stands)), light = AfterfallHash(int2(stands) + int2(17, 5));
                output.color = half4(input.color.rgb * half3(0.84h + 0.44h * age, 0.93h + 0.14h * age, 1.12h - 0.3h * age) * (0.86h + 0.28h * light), input.color.a);
                output.fogFactorAndVertexLight.x = ComputeFogFactor(output.positionCS.z);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight.yzw = VertexLighting(output.positionWS, output.normalWS);
            #endif
                return output;
            }

            // Light on a leaf: soft around the edge of the crown, and through the leaf when the sun stands behind it.
            half3 FoliageLight(Light light, half3 normalWS, half3 viewWS, half open)
            {
                half facing = dot(normalWS, light.direction);
                half front = saturate(facing * 0.8h + 0.2h);
                half behind = pow(saturate(-dot(viewWS, normalize(light.direction + normalWS * 0.35h))), 3.0h) * 0.9h + saturate(-facing) * 0.22h;
                half3 through = half3(0.95h, 1.15h, 0.45h) * (behind * open);
                return light.color * (light.distanceAttenuation * light.shadowAttenuation) * (front * lerp(0.55h, 1.0h, open) + through);
            }

            half4 FoliageFragment(Varyings input) : SV_Target0
            {
                half4 leaf = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                clip(leaf.a * FoliageFacing(input.positionWS) - _Cutoff);
                AfterfallClearView(input.positionWS, input.turn, 1.0h);
                half3 crown = normalize(input.normalWS);
                half3 across = normalize(cross(crown, half3(0.12h, 1.0h, 0.07h)));
                half2 slope = leaf.gb * 2.0h - 1.0h;
                half3 normalWS = normalize(crown + (across * slope.x + cross(across, crown) * slope.y) * 0.75h);
                half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half open = input.color.a;

                half3 albedo = _BaseColor.rgb * input.color.rgb * (leaf.r * 1.6h);
                half smoothness = 0.3h;
                AfterfallWetSurface(input.positionWS, half3(0.0h, saturate(normalWS.y + 0.4h), 0.0h), 0.6h, albedo, smoothness);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                half4 mask = half4(1.0h, 1.0h, 1.0h, 1.0h);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, mask);
                half3 lit = FoliageLight(sun, normalWS, viewWS, open) + AfterfallStreetAmbient(SampleSH(normalWS), input.positionWS, half3(0.0h, 1.0h, 0.0h), normalWS) * open;
                // The waxy side of a leaf turned to the sky glints.
                half3 halfway = normalize(sun.direction + viewWS);
                half gloss = smoothness * smoothness * 1.4h;
                half3 glint = sun.color * (sun.shadowAttenuation * gloss * pow(saturate(dot(normalWS, halfway)), 6.0h + smoothness * 40.0h) * open * 0.35h);

            #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    lit += FoliageLight(GetAdditionalLight(lightIndex, input.positionWS, mask), normalWS, viewWS, open);
                LIGHT_LOOP_END
            #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                lit += input.fogFactorAndVertexLight.yzw;
            #endif

                half3 colour = albedo * lit + glint;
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

            #include "AfterfallFoliage.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings ShadowVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = FoliageWorld(input.positionOS.xyz, input.uv);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                // Cards have no thickness and rounded normals, so the bias goes along the light alone.
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, lightDirectionWS, lightDirectionWS)));
                output.uv = input.uv;
                return output;
            }

            half4 ShadowFragment(Varyings input) : SV_TARGET
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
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

            #include "AfterfallFoliage.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                nointerpolation half turn : TEXCOORD2;
            };

            Varyings DepthVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = FoliageWorld(input.positionOS.xyz, input.uv);
                output.turn = FoliageTurn(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            half DepthFragment(Varyings input) : SV_TARGET
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * FoliageFacing(input.positionWS) - _Cutoff);
                AfterfallClearView(input.positionWS, input.turn, 1.0h);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
