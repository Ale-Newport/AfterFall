// Vehicles: paint under a clear coat, chrome, plastics, lamps and the cabin in one opaque material for all of them.
// See AfterfallCar.hlsl for what the mesh and the renderer's bits carry.
Shader "Afterfall/Car"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off // sheet metal has no inside of its own
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CarVertex
            #pragma fragment CarFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "AfterfallCar.hlsl"
            #include "AfterfallCarLight.hlsl"
            #include "AfterfallCarSkin.hlsl"
            #include "AfterfallAir.hlsl"
            #ifdef LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                half3 normalOS : TEXCOORD3;
                half4 color : TEXCOORD4;
                half4 more : TEXCOORD5; // rust, figure, bare, fog
                nointerpolation half2 kind : TEXCOORD6;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half3 vertexLight : TEXCOORD7;
            #endif
            };

            Varyings CarVertex(CarAttributes input)
            {
                Varyings output = (Varyings)0;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionOS = input.positionOS;
                half figure = input.kind.z;
                float3 normalOS = input.normalOS.xyz;
                int stuff = CarStuff(input.kind);
                if (stuff == CAR_LINE) figure = half(CarLine(input, output.positionOS, output.positionWS));
                else if (stuff == CAR_WIPER)
                {
                    CarWiper(input, output.positionOS, normalOS);
                    output.positionWS = TransformObjectToWorld(output.positionOS);
                }
                float3 normalWS = TransformObjectToWorldNormal(normalOS);
                if (stuff == CAR_THREAD)
                {
                    figure = 1.0h - AfterfallThread(input.kind.z * 0.02, output.positionWS, normalWS);
                    normalOS = TransformWorldToObjectNormal(normalWS);
                }
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = half3(normalWS);
                output.normalOS = half3(normalOS);
                output.color = input.color;
                output.more = half4(half(input.normalOS.w), figure, input.kind.w, half(ComputeFogFactor(output.positionCS.z)));
                output.kind = input.kind.xy;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                output.vertexLight = VertexLighting(output.positionWS, output.normalWS);
            #endif
                return output;
            }

            half4 CarFragment(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target0
            {
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(input.positionCS);
            #endif
                int stuff = CarStuff(input.kind.xyxy);
                half side = stuff == CAR_LINE || stuff == CAR_THREAD ? 1.0h : IS_FRONT_VFACE(facing, 1.0h, -1.0h), line_ = 0.0h;
                half4 behind = half4(0.0h, 0.0h, 0.0h, 0.0h);
                CarSpot s;
                s.at = input.positionOS;
                s.normal = normalize(input.normalOS) * side;
                s.colour = input.color.rgb * input.color.rgb * half3(_BaseColor.rgb);
                s.rust = abs(input.more.x);
                s.roofed = saturate(input.more.x * -50.0h);
                s.figure = input.more.y;
                s.bare = input.more.z;
                s.stuff = stuff;
                s.light = CarLight(input.kind.xyxy);
                s.grain = max(length(ddx(input.positionOS)), length(ddy(input.positionOS)));
                s.away = length(_WorldSpaceCameraPos - input.positionWS);
                half3 face = normalize(input.normalWS) * side;
                if (stuff == CAR_LINE)
                {
                    // The paint on both sides of the gap, and over it as much shade as the gap takes up.
                    line_ = s.figure;
                    s.figure = 0.0h;
                    s.stuff = s.rust > 0.5h ? CAR_ENAMEL : CAR_PAINT;
                    s.colour = s.rust > 0.5h ? half3(0.8h, 0.8h, 0.8h) : half3(1.0h, 1.0h, 1.0h);
                    s.rust = 0.3h;
                }

                else if (stuff == CAR_WIPER)
                {
                    s.stuff = CAR_PLASTIC;
                    s.colour = half3(0.022h, 0.022h, 0.024h);
                    s.rust = 0.1h;
                }
                else if (stuff == CAR_THREAD)
                {
                    // Only a part of the pixel is the rod. Through the rest one sees what is behind it, or shade where that is not known.
                    UNITY_BRANCH
                    if (s.figure > 0.01h)
                    {
                        for (int i = -1; i <= 1; i += 2)
                        {
                            float far;
                            half4 beside = AfterfallSeenBeside(input.positionWS, i, far);
                            if (beside.a > 0.0h) behind += half4(half3(AfterfallAirBehind(beside.rgb, input.positionWS, far)), 1.0h);
                        }
                        behind = half4(behind.rgb / max(behind.a, 1.0h), saturate(behind.a));
                    }
                    line_ = s.figure * (1.0h - behind.a);
                    behind.a *= s.figure;
                    s.figure = 0.0h;
                    s.stuff = CAR_STEEL;
                }

                CarSkin k;
                if (CarIs(CAR_BURNT)) k = CarRuin(s);
                else
                {
                    k = CarStuffs(s);
                    CarAge(s, k);
                }
                CarRain(s, input.positionWS, face, k);
                k.albedo *= 1.0h - line_;
                k.coat *= 1.0h - line_;
                k.metallic *= 1.0h - line_;
                k.smoothness *= 1.0h - line_;

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = k.albedo;
                surface.metallic = saturate(k.metallic);
                surface.smoothness = saturate(k.smoothness);
                surface.clearCoatMask = saturate(k.coat);
                surface.occlusion = input.color.a;
                surface.emission = k.emission;
                surface.alpha = 1.0h;
                half3 normalWS = half3(NormalizeNormalPerPixel(TransformObjectToWorldNormal(k.normal)));
                surface.smoothness = CarSoftened(surface.smoothness, face);
                surface.clearCoatSmoothness = CarSoftened(saturate(k.coatSmoothness), face);

                InputData inputData = CarInput(input.positionWS, input.positionCS, normalWS);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                inputData.vertexLighting = input.vertexLight;
            #endif
                inputData.bakedGI = AfterfallStreetAmbient(inputData.bakedGI, input.positionWS, face, normalWS);
                AfterfallRoomAmbient(input.positionWS, face, normalWS, inputData.bakedGI, surface.occlusion);
                half3 lit = CarLit(inputData, surface, s.away, s.stuff == CAR_MIRROR);
                lit = AfterfallMixFog(lit, input.positionWS, InitializeInputDataFog(float4(input.positionWS, 1.0), input.more.w));
                return half4(lerp(lit, behind.rgb, behind.a), 1.0h);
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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "AfterfallCar.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVertex(CarAttributes input) : SV_POSITION
            {
                // The ribbons of the shut lines have no width here, and throw no shadow.
                float3 positionWS = TransformObjectToWorld(input.positionOS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS.xyz);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE

            #include "AfterfallCar.hlsl"
            #ifdef LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            float4 DepthVertex(CarAttributes input) : SV_POSITION
            {
                float3 positionOS = input.positionOS, normalOS = input.normalOS.xyz;
                int stuff = CarStuff(input.kind);
                if (stuff == CAR_WIPER) CarWiper(input, positionOS, normalOS);
                float3 positionWS = TransformObjectToWorld(positionOS);
                if (stuff == CAR_LINE) CarLine(input, positionOS, positionWS);
                else if (stuff == CAR_THREAD)
                {
                    float3 normalWS = TransformObjectToWorldNormal(normalOS);
                    AfterfallThread(input.kind.z * 0.02, positionWS, normalWS);
                }
                return TransformWorldToHClip(positionWS);
            }

            half DepthFragment(float4 positionCS : SV_POSITION) : SV_Target
            {
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(positionCS);
            #endif
                return positionCS.z;
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
