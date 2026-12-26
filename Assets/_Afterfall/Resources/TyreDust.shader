// Dust and tyre smoke (TyreDust.cs). A puff is written once, when it is thrown up; from its age the shader lets it
// drift, grow and thin out. It is lit by the sky and the sun as a whole, and fades towards the ground it rises from.
Shader "Afterfall/TyreDust"
{
    Properties
    {
        _Now("Time", Float) = 0
        _Life("Seconds until a puff has gone", Float) = 2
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
            #include "Assets/_Afterfall/Shaders/AfterfallAir.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Now;
                float _Life;
            CBUFFER_END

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
                float3 look : TEXCOORD0; // corner, a number of its own
                half2 air : TEXCOORD1;   // height over the ground in radii, fog
                float3 positionWS : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float age = _Now - input.look.z, gone = saturate(age / _Life);
                float radius = age < 0.0 || gone >= 1.0 ? 0.0 : input.look.w * (0.3 + sqrt(gone));
                float3 ground = TransformObjectToWorld(input.positionOS.xyz);
                // The air stops it soon; warm or beaten up, it goes on rising a little.
                float3 at = ground + input.drift * ((1.0 - exp(-2.2 * age)) / 2.2) + float3(0.0, radius * 0.55 + age * 0.22, 0.0);
                at += (UNITY_MATRIX_V[0].xyz * input.look.x + UNITY_MATRIX_V[1].xyz * input.look.y) * radius;
                output.positionCS = TransformWorldToHClip(at);
                output.positionWS = at;
                half3 light = SampleSH(half3(0.0h, 1.0h, 0.0h)) + _MainLightColor.rgb * (0.25h + 0.65h * (half)saturate(_MainLightPosition.y));
                half thin = (half)(saturate(age / 0.07) * pow(1.0 - gone, 1.4));
                output.color = half4(input.color.rgb * light, input.color.a * thin);
                output.look = float3(input.look.xy, frac(input.look.z * 7.31) * 40.0);
                output.air = half2((at.y - ground.y) / max(input.look.w, 0.01), ComputeFogFactor(output.positionCS.z));
                return output;
            }

            float PuffHash(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            float PuffNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(PuffHash(i), PuffHash(i + float2(1.0, 0.0)), f.x), lerp(PuffHash(i + float2(0.0, 1.0)), PuffHash(i + float2(1.0, 1.0)), f.x), f.y);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 p = input.look.xy;
                float cloud = PuffNoise(p * 1.7 + input.look.z) * 0.65 + PuffNoise(p * 4.1 + input.look.z * 1.7) * 0.35;
                // The billows bite into the edge, so that no puff is a disc.
                float out01 = length(p);
                half body = (half)((1.0 - smoothstep(0.15, 1.0, out01 + (0.5 - cloud) * 0.7)) * (1.0 - smoothstep(0.7, 1.0, out01)));
                half rises = (half)smoothstep(0.0, 0.45, input.air.x);
                half4 color = input.color;
                color.a *= body * rises * (half)(0.6 + 0.4 * cloud);
                color.rgb = (half3)AfterfallThroughAir(color.rgb, input.positionWS, InitializeInputDataFog(float4(input.positionWS, 1.0), input.air.y), input.positionCS.xy);
                return color;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
