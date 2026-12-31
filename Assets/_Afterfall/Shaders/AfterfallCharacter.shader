// People and the infected: URP's own lit shading with the light of the room they stand in (AfterfallRooms.hlsl), worked out for
// every pixel as on the walls around them, and never burnt out by a lamp (AfterfallGlare.hlsl). The properties are those of
// Universal Render Pipeline/Lit that the character materials use. Whoever stands in the rain gets wet (AfterfallWet.hlsl).
Shader "Afterfall/Character"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha cutoff", Range(0, 1)) = 0.45
        _Smoothness("Smoothness", Range(0, 1)) = 0.2
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0
        _Metallic("Metallic", Range(0, 1)) = 0
        _MetallicGlossMap("Metallic", 2D) = "white" {}
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}
        _BumpScale("Normal strength", Float) = 1
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _Parallax("Unused", Range(0.005, 0.08)) = 0.005
        _ParallaxMap("Unused", 2D) = "black" {}
        _OcclusionStrength("Occlusion strength", Range(0, 1)) = 1
        _OcclusionMap("Occlusion", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0)
        _EmissionMap("Emission", 2D) = "white" {}
        _DetailMask("Unused", 2D) = "white" {}
        _DetailAlbedoMapScale("Unused", Range(0, 2)) = 1
        _DetailAlbedoMap("Unused", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Unused", Range(0, 2)) = 1
        [Normal] _DetailNormalMap("Unused", 2D) = "bump" {}
        [HideInInspector] _ClearCoatMask("Unused", Float) = 0
        [HideInInspector] _ClearCoatSmoothness("Unused", Float) = 0
        // Brows and lashes: the texture only says how much hair there is, which is laid over the skin in the tint.
        _Surface("Blended", Float) = 0
        [HideInInspector] _SrcBlend("Source blend", Float) = 1
        [HideInInspector] _DstBlend("Destination blend", Float) = 0
        [HideInInspector] _ZWrite("Depth write", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "Queue" = "Geometry+40" }
        LOD 300

        // People come after the walls and the ground, so that the mark they leave for the blood on the ground (AfterfallBlood.shader)
        // is not left on a wall that hides them.
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite [_ZWrite]
            Blend [_SrcBlend] [_DstBlend], One [_DstBlend]
            Stencil
            {
                Ref 1
                WriteMask 1
                Pass Replace
            }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment CharacterFragment

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON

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

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "AfterfallRooms.hlsl"
            #include "AfterfallGlare.hlsl"
            #include "AfterfallWet.hlsl"
            #include "AfterfallAir.hlsl"

            // The rim of a body mirrors what stands behind it, not the sky, and the reflection probe holds nothing else: along a cheek or
            // an arm in the shade it would draw a white line. This much of it is too much; what a wall or the ground sends back is left.
            half3 CharacterRim(InputData inputData, SurfaceData surfaceData)
            {
                half3 ray = reflect(-inputData.viewDirectionWS, inputData.normalWS);
                half grazing = Pow4(1.0h - saturate(dot(inputData.normalWS, inputData.viewDirectionWS)));
                half level = smoothstep(0.02h, 0.12h, grazing) * smoothstep(0.45h, 0.0h, ray.y);
                half3 rim = half3(0.0h, 0.0h, 0.0h);
                UNITY_BRANCH
                if (level > 0.0h)
                {
                    BRDFData brdfData;
                    InitializeBRDFData(surfaceData, brdfData);
                    half3 sky = GlossyEnvironmentReflection(ray, inputData.positionWS, brdfData.perceptualRoughness, 1.0h, inputData.normalizedScreenSpaceUV);
                    half open = CreateAmbientOcclusionFactor(inputData, surfaceData).indirectAmbientOcclusion;
                    rim = max(0.0h, sky - inputData.bakedGI * 0.35h) * EnvironmentBRDFSpecular(brdfData, grazing) * (level * open);
                }
                return rim;
            }

            void CharacterFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC, out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surfaceData;
                InitializeStandardLitSurfaceData(input.uv, surfaceData);
                bool blended = _Surface > 0.5;
                if (blended) surfaceData.albedo = _BaseColor.rgb;
                InputData inputData;
                InitializeInputData(input, surfaceData.normalTS, inputData);
                // Where a normal faces away from the eye, as at the rim of a cheek or a sleeve or where the normal map leans over it, the
                // surface would mirror the sky at full strength: white dots along a jaw in a dark room. It is turned back towards the eye.
                half3 towardsEye = inputData.viewDirectionWS;
                half3 outwards = inputData.normalWS;
            #ifdef _ALPHATEST_ON
                // Hair is drawn from both sides: the far side of a strand faces the eye as well.
                outwards = IS_FRONT_VFACE(face, outwards, -outwards);
            #endif
                inputData.normalWS = normalize(outwards + towardsEye * max(0.0h, 0.15h - dot(outwards, towardsEye)));
                // Rain soaks cloth and hair from every side as it does the ground: a dry shirt over wet earth would shine at night.
                AfterfallWetSurface(input.positionWS, half3(0.0h, 0.6h, 0.0h), 0.45h, surfaceData.albedo, surfaceData.smoothness);
                InitializeBakedGIData(input, inputData);
                inputData.bakedGI = AfterfallStreetAmbient(inputData.bakedGI, input.positionWS, half3(0.0h, 1.0h, 0.0h), inputData.normalWS);
                // From a little above: soles and whoever lies on the floor belong to the storey they are on.
                AfterfallRoomAmbientAt(input.positionWS + float3(0.0, 0.12, 0.0), input.positionWS, inputData.normalWS, inputData.bakedGI, surfaceData.occlusion);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = max(0.0h, color.rgb - CharacterRim(inputData, surfaceData));
                color.rgb = AfterfallGlare(color.rgb, surfaceData.albedo, inputData);
            #ifdef _ALPHATEST_ON
                // Brows and lashes are drawn after the haze and the mist have been laid over the face under them.
                if (blended) color.rgb = AfterfallThroughAir(color.rgb, inputData.positionWS, inputData.fogCoord, input.positionCS.xy);
                else
            #endif
                color.rgb = AfterfallMixFog(color.rgb, inputData.positionWS, inputData.fogCoord);
                color.a = blended ? saturate(surfaceData.alpha) : 1.0h;
                outColor = color;
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }

        // URP moves the outline of a caster inwards by one and a half texels of the shadow map, against stripes on walls. Within
        // 12 m that is 4 cm: all but nothing is left of an ankle and half of a calf, and further away only the trunk throws a
        // shadow, so that people seem to hover. A quarter of it will do here, and never more than a centimetre: a body is round,
        // and where the texels of the map are large it shadows itself no more for it.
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
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 AfterfallLimbShadow(float3 positionWS, float3 normalWS, float3 lightDirectionWS)
            {
                float inset = max(0.25 * _ShadowBias.y, -0.01) * (1.0 - saturate(dot(lightDirectionWS, normalWS)));
                return positionWS + lightDirectionWS * _ShadowBias.x + normalWS * inset;
            }

            #define ApplyShadowBias AfterfallLimbShadow
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
