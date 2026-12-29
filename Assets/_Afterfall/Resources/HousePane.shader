// The windows of a building that stands. From the end of the street a pane looks as the wall's shader paints it, with the room
// that one draws behind it (_Painted 1, before the glass); nearer it gives way, over a few steps, to the glass in the opening
// (_Painted 0) and to the room that is really there. Both mirror the street alike, so that only what is behind the pane changes.
Shader "Afterfall/House Pane"
{
    Properties
    {
        _Painted("The facade's pane, not the glass", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PaneVertex
            #pragma fragment PaneFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallAir.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallRooms.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallFacade.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Painted;
            CBUFFER_END

            // Metres from the eye where the painted pane begins to give way and where nothing of it is left. A floor is built when the
            // survivor is within 22 m of the house (CityBuildingViews).
            #define AF_PANE_FAR 17.5
            #define AF_PANE_NEAR 12.5
            // The same where the light of the rooms behind is not worked out (RoomLighting has it for the nearest houses only): the open
            // sky's would stand in them.
            #define AF_DARK_FAR 9.0
            #define AF_DARK_NEAR 6.0
            // Seconds a floor built nearer than that takes to show its windows.
            #define AF_PANE_NEW 0.8

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 map : TEXCOORD2;
                half4 color : TEXCOORD3;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4 fogFactorAndVertexLight : TEXCOORD4;
            #else
                half fogFactor : TEXCOORD4;
            #endif
            };

            Varyings PaneVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.map = float3(input.uv, AfterfallMains(output.positionWS));
                output.color = input.color;
                half fogFactor = ComputeFogFactor(output.positionCS.z);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.fogFactorAndVertexLight = half4(fogFactor, VertexLighting(output.positionWS, output.normalWS));
            #else
                output.fogFactor = fogFactor;
            #endif
                return output;
            }

            // x: how much of a pane is the facade's still, y: how much of the goods in a painted shop is left. They dissolve into the plain
            // tone of its far wall before the pane gives way, for the real ones stand elsewhere, and two shops would be seen through each
            // other. known: whether the light of the room is worked out.
            half2 PaneShare(float3 positionWS, half known, bool shop)
            {
                float away = length(positionWS - _WorldSpaceCameraPos);
                half2 far = (half2)saturate(float2((away - AF_PANE_NEAR) / (AF_PANE_FAR - AF_PANE_NEAR), (away - AF_DARK_NEAR) / (AF_DARK_FAR - AF_DARK_NEAR)));
                // When the floor was built (PlanBuilder.Arrive).
                half young = (half)saturate(1.0 - (_Time.y - asfloat(unity_RendererUserValue)) / AF_PANE_NEW);
                if (shop)
                {
                    half way = max(max(far.x, far.y * (1.0h - known)), young);
                    return smoothstep(half2(0.0h, 0.4h), half2(0.6h, 1.0h), half2(way, way));
                }
                far = smoothstep(0.0h, 1.0h, far);
                return half2(max(max(far.x, far.y * (1.0h - known)), young), 1.0h);
            }

            half4 PaneFragment(Varyings input) : SV_Target0
            {
                half3 face = normalize(input.normalWS);
                bool painted = _Painted > 0.5h;
                // Only the outer face of a window that the wall's shader knows has a place on the wall.
                bool mapped = painted || input.map.x > 0.01;
                uint code = (uint)(input.color.a * 255.0h + 0.5h);
                half2 share = half2(0.0h, 0.0h);
                if (mapped) share = PaneShare(input.positionWS, AfterfallRoomKnown(input.positionWS - face * 0.6), code >> 6 == 2u); // the plain glass of a church has 255
                // The inner faces of such windows, open casements and splinters (vertex blue, PlanBuilder.Behind) are farther than the painted
                // pane before them, and gone as long as that is whole: they would be drawn over its room.
                else if (input.color.b < 0.7h) share = PaneShare(input.positionWS, input.color.b < 0.25h ? AfterfallRoomKnown(input.positionWS + face * 0.6) : 1.0h, false);
                half shown = painted ? share.x : 1.0h - share.x;
                UNITY_BRANCH
                if (shown < 0.004h) return half4(0.0h, 0.0h, 0.0h, 0.0h);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = AF_PANE_F0;
                surface.metallic = 1.0h;
                surface.smoothness = AF_PANE_SMOOTH;
                surface.occlusion = 1.0h;
                surface.alpha = 1.0h;
                float3 normalWS = face;
                UNITY_BRANCH
                if (painted && code == 64u)
                {
                    // A shed's or a church's (Facades.LaidPane).
                    AfterfallLaidGlass(surface);
                }
                else if (painted)
                {
                    AfterfallWallInput wall;
                    bool shop = code >= 128u;
                    wall.mode = shop ? 6 : 5;
                    wall.map = input.map;
                    wall.positionWS = input.positionWS;
                    wall.normalWS = face;
                    // Facades.ShopPane has the trade and the hours of a shop in fewer bits, and one for a front whose glass is gone.
                    wall.code = shop ? (half)((((code >> 2) & 7u) << 3 | (code & 3u) << 6 | ((code >> 5) & 1u)) / 255.0) : input.color.a;
                    wall.relief = half2(0.0h, 0.0h);
                    wall.stock = share.y;
                    AfterfallCityWall(wall, surface, normalWS);
                }
                else if (mapped) normalWS = code >= 128u ? AfterfallShopPaneNormal(input.map.xy, face) : AfterfallPaneNormal(input.map.xy, face);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = NormalizeNormalPerPixel(normalWS);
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
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);
                inputData.bakedGI = AfterfallStreetAmbient(SampleSH(inputData.normalWS), input.positionWS, face, inputData.normalWS);
                AfterfallRoomAmbient(input.positionWS, face, inputData.normalWS, inputData.bakedGI, surface.occlusion);
                half3 lay = inputData.bakedGI * surface.occlusion;
                // An open casement and splinters stand across the opening (vertex green): what they mirror is a room of which the picture of
                // the frame before has only pieces, and those would lie on them as dots and blots.
                AfterfallPolishedBy(painted || input.color.g > 0.5h ? 1.0h : 0.0h, input.positionWS, inputData.normalWS, surface.albedo, surface.metallic, surface.smoothness, surface.emission, surface.occlusion);

                half3 color = UniversalFragmentPBR(inputData, surface).rgb;
                half alpha = 1.0h;
                if (!painted)
                {
                    // What the pane does not mirror is the room behind it, under a film of dust; splinters are dull with cracks (vertex red).
                    half film = 0.02h + 0.5h * (1.0h - input.color.r);
                    alpha = AfterfallMirrored(saturate(dot(face, inputData.viewDirectionWS)));
                    color += lay * (0.5h * film);
                    alpha = lerp(alpha, 1.0h, film);
                }
                color = (half3)AfterfallThroughAir(color / max(alpha, 0.02h), input.positionWS, inputData.fogCoord, input.positionCS.xy) * alpha;
                return half4(color, alpha) * shown;
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
