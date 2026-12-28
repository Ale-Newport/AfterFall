// Dust and tyre smoke (TyreDust.cs). A puff is written once, when it is thrown up; from its age the shader lets it
// drift, grow and thin out. It is lit by the sky and the sun as a whole, fades towards the ground it rises from, and thins
// out where its flat card would cut into a car.
Shader "Afterfall/TyreDust"
{
    Properties
    {
        _Now("Time", Float) = 0
        _Life("Seconds until a puff has gone", Float) = 2
        _Born("Size when it is thrown up, as a share of the full size", Float) = 0.4
        [NoScaleOffset] _Billows("Billows, repeating", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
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
            #include "Assets/_Afterfall/Shaders/AfterfallAir.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Now;
                float _Life;
                float _Born;
            CBUFFER_END

            TEXTURE2D(_Billows);
            SAMPLER(sampler_Billows);
            float4 _AfterfallFireLook; // y: 1 where there is a depth texture

            struct Attributes
            {
                float4 positionOS : POSITION; // where it was thrown up
                float4 color : COLOR;
                float4 look : TEXCOORD0;      // corner (xy, -1..1), when, radius
                float3 drift : TEXCOORD1;     // metres a second at first
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float4 look : TEXCOORD0; // corner, place in the billows
                half2 air : TEXCOORD1;   // height over the ground in radii, fog
                float3 positionWS : TEXCOORD2;
                nointerpolation half soft : TEXCOORD3; // metres before a surface over which it thins out
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float age = _Now - input.look.z, gone = saturate(age / _Life);
                float3 ground = TransformObjectToWorld(input.positionOS.xyz);
                // None hangs before the camera itself.
                float away = -TransformWorldToView(ground).z;
                float radius = age < 0.0 || gone >= 1.0 || away < 0.8 ? 0.0 : input.look.w * (_Born + 1.15 * sqrt(gone));
                // The air stops it soon; warm or beaten up, it goes on rising a little.
                float3 at = ground + input.drift * ((1.0 - exp(-2.2 * age)) / 2.2) + float3(0.0, radius * 0.55 + age * 0.22, 0.0);
                at += (UNITY_MATRIX_V[0].xyz * input.look.x + UNITY_MATRIX_V[1].xyz * input.look.y) * radius;
                output.positionCS = TransformWorldToHClip(at);
                output.positionWS = at;
                output.soft = (half)clamp(radius * 0.6, 0.2, 0.7);
                half3 light = SampleSH(half3(0.0h, 1.0h, 0.0h)) + _MainLightColor.rgb * (0.25h + 0.65h * (half)saturate(_MainLightPosition.y));
                // Fresh it is dense; what it holds then spreads over a growing puff.
                half thin = (half)(saturate(age / 0.12) * pow(1.0 - gone, 1.6) * smoothstep(0.8, 3.2, away));
                output.color = half4(input.color.rgb * light, input.color.a * thin);
                // Each lies turned another way in the billows and is slowly stirred.
                float turn = frac(input.look.z * 11.7 + input.look.w * 5.3) * 6.2832 + age * 0.35;
                float2 across = float2(cos(turn), sin(turn)), at01 = input.look.xy * 0.3;
                output.look = float4(input.look.xy, float2(at01.x * across.x - at01.y * across.y, at01.x * across.y + at01.y * across.x) + frac(input.look.z * float2(7.31, 3.17)) + age * float2(0.02, -0.05));
                output.air = half2((at.y - ground.y) / max(input.look.w, 0.01), ComputeFogFactor(output.positionCS.z));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 p = input.look.xy;
                float cloud = SAMPLE_TEXTURE2D(_Billows, sampler_Billows, input.look.zw).r;
                // The billows bite into the edge, so that no puff is a disc.
                float out01 = length(p);
                half body = (half)((1.0 - smoothstep(0.0, 1.0, out01 + (0.5 - cloud) * 0.9)) * (1.0 - smoothstep(0.55, 1.0, out01)));
                half rises = (half)smoothstep(0.0, 0.45, input.air.x);
                half4 color = input.color;
                color.a *= body * rises * (half)(0.6 + 0.4 * cloud);
                if (color.a > 0.002h && _AfterfallFireLook.y > 0.5)
                {
                    float behind = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                    color.a *= (half)saturate((behind - input.positionCS.w) / input.soft);
                }
                color.rgb = (half3)AfterfallThroughAir(color.rgb, input.positionWS, InitializeInputDataFog(float4(input.positionWS, 1.0), input.air.y), input.positionCS.xy);
                return color;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
