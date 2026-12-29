// Everything that burns with an open flame (FlameView.cs): tongues on cards that turn to the camera, embers, the bed of
// coals and the flames behind a stove's glass, all in one mesh that stands still. What moves them is here and in
// AfterfallFlames.hlsl. One material for every fire; how strongly each burns comes in a property block.
Shader "Afterfall/Flames"
{
    Properties
    {
        _Fire("Strength, glow of the coals, lean (xz)", Vector) = (1, 1, 0, 0)
        _Of("A number of its own, brightness, 1 for spilt fuel", Vector) = (0, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+15" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallClouds.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallFlames.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Fire;
                float4 _Of;
            CBUFFER_END

            TEXTURE3D(_AfterfallCloudNoise);
            SAMPLER(sampler_AfterfallCloudNoise);
            float4 _AfterfallFireLook; // brightness for the hour's exposure, 1 where there is a depth texture, colour for its grading

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 size : NORMAL;     // half its width, its height, a number of its own
                float4 look : TEXCOORD0;  // corner, what it is (0 tongue, 1 ember, 2 coals, 3 behind an opening), its turn to come up
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 look : TEXCOORD1;                 // corner, brightness, fog
                nointerpolation float4 card : TEXCOORD2; // half width, height, number, what it is
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 at = TransformObjectToWorld(input.positionOS.xyz);
                float2 corner = input.look.xy, size = input.size.xy;
                float seed = input.size.z + _Of.x, kind = input.look.z, shown = 1.0;
                float share = AfterfallShare(_Fire.x, input.look.w);
                if (kind < 0.5)
                {
                    size *= float2(lerp(0.5, 1.0, min(share, 1.0)), share);
                    at = AfterfallTongueCorner(at, corner, size, _WorldSpaceCameraPos);
                    shown = saturate(share * 5.0);
                }
                else if (kind < 1.5)
                {
                    float4 ember = AfterfallEmber(seed, size.y, _Time.y, _Fire.zw);
                    at += ember.xyz;
                    float away = distance(at, _WorldSpaceCameraPos), least = away * 1.1 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                    float wide = max(size.x, least);
                    shown = ember.w * saturate(_Fire.x * 1.6 - input.look.w) * saturate(size.x * size.x / (wide * wide) * 1.5);
                    if (shown <= 0.0) wide = 0.0;
                    at += (UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y * 1.5) * wide;
                }
                else if (kind < 2.5)
                {
                    at += TransformObjectToWorldDir(float3(corner.x, 0.0, corner.y), false) * size.x;
                }
                else
                {
                    at += TransformObjectToWorldDir(float3(corner.x * size.x, corner.y * size.y, 0.0), false);
                    shown = saturate(_Fire.x * 3.0);
                }
                output.positionWS = at;
                output.positionCS = TransformWorldToHClip(at);
                output.look = float4(corner, shown, ComputeFogIntensity(ComputeFogFactor(output.positionCS.z)));
                output.card = float4(size, seed, kind);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 at = input.look.xy, size = input.card.xy;
                float seed = input.card.z, kind = input.card.w, gain = _AfterfallFireLook.x * _Of.y, now = _Time.y;
                float hidden = 1.0;
                if (_AfterfallFireLook.y > 0.5)
                {
                    // Where a card cuts a log, a body or the ground it fades out instead of ending in a line: to nothing, for a flame is many
                    // times as bright as what it stands on, and over a longer way where it is higher.
                    float behind = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                    float soft = clamp(size.y * 0.4, 0.1, 0.16);
                    hidden = smoothstep(0.0, soft, behind - input.positionCS.w);
                }
                float4 result;
                if (kind < 0.5)
                {
                    float3 across = TransformWorldToViewDir(float3(_Fire.z, 0.0, _Fire.w));
                    float heat = AfterfallTongue(TEXTURE3D_ARGS(_AfterfallCloudNoise, sampler_AfterfallCloudNoise), at, max(size, 0.02), seed, now, across.x, _Of.z);
                    // One stands in the middle of it now and then: no card fills the view, a high one fades from further away.
                    float near = smoothstep(0.6, 1.1 + 0.9 * size.y, input.positionCS.w);
                    float shown = smoothstep(0.0, 0.42, heat) * hidden * near * input.look.z;
                    result = float4(AfterfallFlameColour(heat) * shown, shown * 0.5);
                }
                else if (kind < 1.5)
                {
                    float shown = (1.0 - smoothstep(0.3, 1.0, length(at))) * input.look.z * smoothstep(0.3, 0.9, input.positionCS.w);
                    result = float4(float3(5.2, 1.5, 0.22) * shown, shown * 0.3);
                }
                else if (kind < 2.5)
                {
                    float2 coals = AfterfallCoals(TEXTURE3D_ARGS(_AfterfallCloudNoise, sampler_AfterfallCloudNoise), at, size.x, seed, now);
                    float3 ash = float3(0.045, 0.042, 0.04) * (SampleSH(float3(0.0, 1.0, 0.0)) + _MainLightColor.rgb * saturate(_MainLightPosition.y) * 0.3);
                    result = float4((ash + AfterfallFireHue(AfterfallCoalColour(coals.x * _Fire.y * 1.25), _AfterfallFireLook.z) * gain) * coals.y, coals.y * 0.94);
                    gain = 1.0;
                }
                else
                {
                    float heat = AfterfallHearth(TEXTURE3D_ARGS(_AfterfallCloudNoise, sampler_AfterfallCloudNoise), at, size, seed, now, _Fire.x);
                    float shown = smoothstep(0.0, 0.5, heat) * input.look.z;
                    float glow = _Fire.y * (0.75 - 0.6 * at.y);
                    // Behind the flames it is black with soot.
                    result = float4(AfterfallFlameColour(heat) * shown + float3(0.4, 0.06, 0.004) * glow, 0.93 * max(input.look.z, saturate(_Fire.y * 2.0)));
                }
                if (kind < 1.5 || kind > 2.5) result.rgb = AfterfallFireHue(result.rgb, _AfterfallFireLook.z);
                return half4(result.rgb * gain, result.a) * (input.look.w * AfterfallPastClouds(input.positionCS));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
