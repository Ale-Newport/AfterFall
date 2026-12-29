// Burnt ground (Scorches.cs): a box laid over the ground, in which every pixel asks the depth texture what is drawn there
// and lays char, ash and torn earth over it, in the light that falls there, so the mark follows a slope and a kerb. While it is
// hot, embers glow in it. Without a depth texture it is a sheet laid on the ground.
Shader "Afterfall/Scorch"
{
    Properties
    {
        _Burn("Strength, heat, rays, a number of its own", Vector) = (1, 0, 0.45, 0)
        _Kind("Soft ground, torn by a blast", Vector) = (1, 1, 0, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _DepthTest("Depth test", Float) = 8
    }
    SubShader
    {
        // After the solid world and spilt blood, before the mist and everything transparent.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-59" "IgnoreProjector"="True" }
        Pass
        {
            Name "Scorch"
            Tags { "LightMode"="UniversalForward" }
            Blend One SrcAlpha, Zero One
            ZWrite Off
            ZTest [_DepthTest]
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallDrawn.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallRooms.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallAir.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallFlames.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Burn;
                float4 _Kind;
                float _DepthTest;
            CBUFFER_END

            TEXTURE3D(_AfterfallCloudNoise);
            SAMPLER(sampler_AfterfallCloudNoise);
            float4 _AfterfallFireLook; // brightness for the hour's exposure, 1 where there is a depth texture, colour for its grading

            struct Attributes
            {
                float4 positionOS : POSITION; // the corners of a cube one metre wide
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 at = input.positionOS.xyz;
                if (_AfterfallFireLook.y < 0.5) at.y = at.y * 0.02 + 0.03;
                output.positionWS = TransformObjectToWorld(at);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            // Char and earth are dull: they only scatter what light falls on them.
            half3 Lit(float3 positionWS, half3 surface, half3 normalWS, float2 screen)
            {
                InputData inputData = (InputData)0; // what the loop over the lights asks for
                inputData.positionWS = positionWS;
                inputData.normalizedScreenSpaceUV = screen;
                half4 mask = half4(1.0h, 1.0h, 1.0h, 1.0h);
                Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS), positionWS, mask);
                half3 lit = sun.color * (sun.distanceAttenuation * sun.shadowAttenuation * saturate(dot(normalWS, sun.direction)));
            #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, positionWS, mask);
                    lit += light.color * (light.distanceAttenuation * light.shadowAttenuation * saturate(dot(normalWS, light.direction)));
                LIGHT_LOOP_END
            #endif
                half3 around = AfterfallStreetAmbient(SampleSH(normalWS), positionWS, surface, normalWS);
                half open = 1.0h;
                AfterfallRoomAmbient(positionWS, surface, normalWS, around, open);
                return lit + around * open;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                const half4 nothing = half4(0.0h, 0.0h, 0.0h, 1.0h);
                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 up = TransformObjectToWorldNormal(float3(0.0, 1.0, 0.0));
                float3 seen = input.positionWS, facing = up;
                if (_AfterfallFireLook.y > 0.5) facing = AfterfallDrawnFacing(screen, seen);
                float3 at = TransformWorldToObject(seen);
                if (max(max(abs(at.x), abs(at.z)), abs(at.y)) > 0.5) return nothing;
                float3 along = TransformObjectToWorldDir(float3(0.5, 0.0, 0.0), false), across = TransformObjectToWorldDir(float3(0.0, 0.0, 0.5), false);
                float radius = length(along);
                // Not on what stands in it: a wall is only sooty where it meets the ground.
                // Nor the seat of a chair in it: only so far up or down as ground is uneven.
                float over = abs(at.y) * length(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), false));
                float lies = smoothstep(0.35, 0.75, abs(dot(facing, up))) * saturate((0.5 - abs(at.y)) * 5.0) * (1.0 - smoothstep(0.16 + 0.03 * radius, 0.3 + 0.05 * radius, over));
                if (lies <= 0.0) return nothing;
                // The metres a pixel covers there, more where the ground is seen at a flat angle.
                float3 eye = GetWorldSpaceViewDir(seen);
                float away = length(eye), pixel = away * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y) / sqrt(max(abs(dot(up, eye)) / max(away, 1e-3), 0.06));
                AfterfallBurnt mark = AfterfallScorch(TEXTURE3D_ARGS(_AfterfallCloudNoise, sampler_AfterfallCloudNoise), at.xz * 2.0, radius, pixel, _Burn.w, _Time.y, _Burn.x, _Burn.y, _Burn.z, _Kind.x, _Kind.y);
                float cover = mark.cover * lies;
                if (cover < 0.003 && max(mark.glow.r, mark.glow.g) < 0.001) return nothing;

                half3 normalWS = (half3)normalize(up + (along * mark.slope.x + across * mark.slope.y) / radius);
                float fogFactor = ComputeFogFactor(TransformWorldToHClip(seen).z);
                half3 lit = (half3)mark.albedo * Lit(seen, (half3)up, normalWS, screen);
                float3 shown = AfterfallThroughAir(lit, seen, InitializeInputDataFog(float4(seen, 1.0), fogFactor), input.positionCS.xy) * cover;
                // In daylight embers hardly show.
                float seenBy = _AfterfallFireLook.x * lerp(1.0, 0.3, saturate(_MainLightColor.g * 0.7)) * ComputeFogIntensity(fogFactor) * lies;
                return half4(shown + AfterfallFireHue(mark.glow, _AfterfallFireLook.z) * seenBy, 1.0 - cover);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
