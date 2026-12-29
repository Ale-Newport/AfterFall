// AFTERFALL surface shader: URP physically based lighting with triplanar-mapped procedural
// detail textures, so code-built meshes need no UVs and keep a constant texel density at any
// scale. Vertex colour tints the albedo and its alpha carries baked ambient occlusion.
// Textures are generated at runtime by ProceduralTextures (albedo; normal.rg + cavity.b).
Shader "Afterfall/Surface"
{
    Properties
    {
        _BaseMap("Detail albedo (A: smoothness multiplier)", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _BumpMap("Detail normal (RG) and cavity (B)", 2D) = "white" {}
        _BumpScale("Normal strength", Range(0, 2)) = 1
        _OcclusionStrength("Cavity strength", Range(0, 1)) = 1
        _Smoothness("Smoothness", Range(0, 1)) = 0.2
        _Metallic("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        _TriplanarSharpness("Triplanar blend sharpness", Range(1, 16)) = 6
        // 0 world, 1 object space (moving objects), 2 wall finishes by UV; 3-8 the city (AfterfallFacade.hlsl)
        _ObjectSpace("Mapping", Float) = 0
        _WindStrength("Wind sway", Range(0, 2)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        _Cutoff("Unused alpha cutoff", Range(0, 1)) = 0.5
        _HoldsLamp("1: beside a lamp (its post or housing, or what somebody carries); -1: cloth at a window", Float) = 0
        _Threads("Has wires that must not break up from afar", Float) = 0
        _Ribs("Ribs of a corrugated sheet in one repeat (below 0: level ones)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment SurfaceFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "AfterfallSurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AfterfallFacade.hlsl"
            #include "AfterfallWet.hlsl"
            #include "AfterfallRooms.hlsl"
            #include "AfterfallGlare.hlsl"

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
                float3 mapPos : TEXCOORD2;
                half3 mapNormal : TEXCOORD3;
                half4 color : TEXCOORD4;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4 fogFactorAndVertexLight : TEXCOORD5;
            #else
                half fogFactor : TEXCOORD5;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings SurfaceVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 restWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionWS = AfterfallApplyWind(restWS);
                // Facade mode: the mesh's UVs (metres along and up the wall) place the texture, so a
                // building's window grid starts at its own corner whatever its position and turn.
                if (_ObjectSpace > 1.5)
                {
                    // The city's modes carry the mains power of the place in z.
                    output.mapPos = float3(input.uv, 0.0);
                    output.mapNormal = half3(0.0h, 0.0h, 1.0h);
                    UNITY_BRANCH
                    if (_ObjectSpace > 2.5)
                    {
                        output.mapPos.z = AfterfallMains(restWS);
                        // _OcclusionStrength is the share of a lamp's light that needs the mains (none for a car's).
                        if (_ObjectSpace > 7.5) output.mapPos = float3(0.0, 0.0, 0.0);
                        // What burns by itself (7.25) shows at any hour.
                        else if (_ObjectSpace > 7.1) output.mapPos = float3(input.color.a, 0.0, 0.0);
                        else if (_ObjectSpace > 6.5) output.mapPos = float3(AfterfallLampLight(input.color.a, lerp(1.0h, output.mapPos.z, _OcclusionStrength)), 0.0, 0.0);
                    }
                }
                else AfterfallMappingSpace(input.positionOS.xyz, input.normalOS, restWS, normalWS, output.mapPos, output.mapNormal);

                // The pixels are lit by the normal of the mapping, so a wire that is lit as a whole needs its own there too.
                if (AfterfallThreads(input.uv, positionWS, normalWS)) output.mapNormal = half3(_ObjectSpace > 0.5 ? TransformWorldToObjectNormal(normalWS) : normalWS);
                output.positionWS = positionWS;
                output.normalWS = half3(normalWS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.color = input.color;
                half fogFactor = ComputeFogFactor(output.positionCS.z);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight = half4(fogFactor, VertexLighting(positionWS, normalWS));
            #else
                output.fogFactor = fogFactor;
            #endif
                return output;
            }

            void SurfaceFragment(Varyings input, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 detail;
                half3 mappedNormal;
                half cavity;
                half2 relief = half2(0.0h, 0.0h);
                half3 normalWS;
                UNITY_BRANCH
                if (_ObjectSpace > 1.5)
                {
                    // FacadeQuad always projects onto +Z and uses the geometric wall normal.
                    // Preserve the projection's mirrored U including its tiling offset.
                    float2 uv = (input.mapPos.xy * _BaseMap_ST.xy + _BaseMap_ST.zw) * float2(-1, 1);
                    detail = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                    half4 packed = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv);
                    cavity = packed.b;
                    relief = (packed.rg * 2.0h - 1.0h) * _BumpScale;
                    normalWS = input.normalWS;
                }
                else
                {
                    AfterfallSampleTriplanar(input.mapPos, normalize(input.mapNormal), detail, mappedNormal, cavity);
                    normalWS = _ObjectSpace > 0.5 ? TransformObjectToWorldNormal(mappedNormal) : mappedNormal;
                }

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = _BaseColor.rgb * detail.rgb * input.color.rgb;
                surfaceData.alpha = 1.0h;
                surfaceData.metallic = _Metallic;
                surfaceData.smoothness = saturate(_Smoothness * detail.a);
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.occlusion = lerp(1.0h, cavity, _OcclusionStrength) * input.color.a;
                surfaceData.emission = _EmissionColor.rgb;
                UNITY_BRANCH
                if (_ObjectSpace > 7.5)
                {
                    // A room's lamp, lit with the room. Off, its glass is the grey of an empty shade and not the lightest thing in the dark.
                    half glow;
                    surfaceData.occlusion = 1.0h;
                    surfaceData.emission = AfterfallRoomLampGlow(input.positionWS, glow);
                    surfaceData.albedo *= lerp(0.45h, 1.0h, glow);
                }
                else if (_ObjectSpace > 6.5)
                {
                    // A lamp's lens or a lit sign: painted by day, its own light by night.
                    surfaceData.occlusion = 1.0h;
                    surfaceData.emission = _EmissionColor.rgb * input.color.rgb * (half)input.mapPos.x;
                }
                else if (_ObjectSpace > 2.5)
                {
                    surfaceData.occlusion = lerp(1.0h, cavity, _OcclusionStrength);
                    AfterfallWallInput wall;
                    wall.mode = (int)(_ObjectSpace + 0.5h);
                    wall.map = input.mapPos;
                    wall.positionWS = input.positionWS;
                    wall.normalWS = normalize(input.normalWS);
                    wall.code = input.color.a;
                    wall.relief = relief;
                    float3 wallNormal = wall.normalWS;
                    AfterfallCityWall(wall, surfaceData, wallNormal);
                    normalWS = wallNormal;
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = NormalizeNormalPerPixel(normalWS);
                AfterfallWetSurface(input.positionWS, inputData.normalWS, _WindStrength > 0.0 ? 0.35h : 0.75h, surfaceData.albedo, surfaceData.smoothness);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
                inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
            #else
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
            #endif
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 face = normalize(input.normalWS);
                inputData.bakedGI = AfterfallStreetAmbient(SampleSH(inputData.normalWS), input.positionWS, face, inputData.normalWS);
                if (_ObjectSpace > 2.5 && _ObjectSpace < 6.5) inputData.bakedGI += AfterfallFarStreetLight(input.positionWS, input.mapPos.y, (half)input.mapPos.z);
                AfterfallRoomAmbient(input.positionWS, face, inputData.normalWS, inputData.bakedGI, surfaceData.occlusion);
                AfterfallPolished(input.positionWS, inputData.normalWS, surfaceData.albedo, surfaceData.metallic, surfaceData.smoothness, surfaceData.emission, surfaceData.occlusion);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                if (_HoldsLamp < -0.5h) surfaceData.emission += surfaceData.albedo * AfterfallThroughCloth(input.positionWS, face);
                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                if (_HoldsLamp > 0.5h) color.rgb = AfterfallGlare(max(0.0h, color.rgb - surfaceData.emission), surfaceData.albedo, inputData.bakedGI, dot(inputData.normalWS, inputData.viewDirectionWS)) + surfaceData.emission;
                color.rgb = AfterfallMixFog(color.rgb, input.positionWS, inputData.fogCoord);
                color.a = 1.0h;
                outColor = color;
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "AfterfallSurfaceInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 positionWS = AfterfallApplyWind(TransformObjectToWorld(input.positionOS.xyz));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 ShadowFragment(Varyings input) : SV_TARGET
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            #include "AfterfallSurfaceInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = AfterfallApplyWind(TransformObjectToWorld(input.positionOS.xyz)), normalWS = TransformObjectToWorldNormal(input.normalOS);
                AfterfallThreads(input.uv, positionWS, normalWS);
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half DepthFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #include "AfterfallSurfaceInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = AfterfallApplyWind(TransformObjectToWorld(input.positionOS.xyz)), normalWS = TransformObjectToWorldNormal(input.normalOS);
                AfterfallThreads(input.uv, positionWS, normalWS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = NormalizeNormalPerVertex(normalWS);
                return output;
            }

            void DepthNormalsFragment(Varyings input, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            #if defined(_GBUFFER_NORMALS_OCT)
                float3 normalWS = normalize(input.normalWS);
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remapped = saturate(octNormalWS * 0.5 + 0.5);
                outNormalWS = half4(PackFloat2To888(remapped), 0.0);
            #else
                outNormalWS = half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
