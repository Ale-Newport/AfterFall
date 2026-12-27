// The shaft of a searchlight in the night air: a strip along the light (mesh: z from 0 at the lamp to 1 at the ground, the
// side in the UVs), turned here about its axis to face the camera and as wide as the cone is there.
Shader "Afterfall/SearchBeam"
{
    Properties
    {
        _Strength("How bright (0 by day)", Float) = 1
        _Spread("Half width per metre", Float) = 0.1
        _Tint("Colour", Color) = (0.72, 0.84, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+15" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallClouds.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Strength;
                float _Spread;
            CBUFFER_END

            float4 _AfterfallFireLook; // y: 1 where there is a depth texture (FireMaterials.cs)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 side : TEXCOORD0; // across the shaft, and 0..1 along it
                half light : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 lamp = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 axis = TransformObjectToWorld(float3(0.0, 0.0, 1.0)) - lamp;
                float reach = max(length(axis), 0.01);
                axis /= reach;
                float t = input.positionOS.z;
                float3 at = lamp + axis * (t * reach);
                float3 toEye = _WorldSpaceCameraPos - at;
                float away = max(length(toEye), 0.01);
                float3 across = cross(axis, toEye / away);
                float seen = length(across);
                at += across / max(seen, 0.05) * (input.uv.x * (0.22 + t * reach * _Spread));
                output.positionCS = TransformWorldToHClip(at);
                output.side = float2(input.uv.x, t);
                // The same light spread over ever more air, down to the ground it lights: there it dies away over the last quarter.
                // Nothing when one looks along the shaft or stands in it.
                half light = (half)(_Strength * smoothstep(0.05, 0.4, seen) * smoothstep(6.0, 40.0, away) * smoothstep(1.0, 0.74, t) / (1.0 + t * 3.5));
                output.light = light * (half)ComputeFogIntensity(ComputeFogFactor(output.positionCS.z));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half edge = saturate(1.0h - (half)(input.side.x * input.side.x));
                half free = 1.0h;
                UNITY_BRANCH
                if (_AfterfallFireLook.y > 0.5)
                {
                    // It thins out before a roof or a wall instead of ending in a line on it.
                    float behind = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                    free = half(saturate((behind - input.positionCS.w) / 12.0));
                }
                return half4((half3)_Tint.rgb * (edge * edge * input.light * free * (half)AfterfallPastClouds(input.positionCS)), 0.0h);
            }
            ENDHLSL
        }
    }
}
