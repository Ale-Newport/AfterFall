// Falling rain (WeatherView.cs): thin streaks in tiles round the camera. The mesh holds the middle line of each blade and
// which way it is wide, so that a drop falling past the camera stays a hair's breadth and fades instead of being a grey beam.
Shader "Afterfall/Rain"
{
    Properties
    {
        _Tint("Colour and strength", Color) = (1, 1, 1, 0.5)
        [NoScaleOffset] _Streak("A streak: its tail up", 2D) = "white" {}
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

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END

            TEXTURE2D(_Streak);
            SAMPLER(sampler_Streak);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 side : NORMAL; // from the middle line to this edge, metres
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fog : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 at = TransformObjectToWorld(input.positionOS.xyz);
                // Nearer than five metres it takes up no more of the view than it does there.
                at += input.side * min(1.0, distance(at, _WorldSpaceCameraPos) / 5.0);
                output.positionCS = TransformWorldToHClip(at);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half4 colour = _Tint;
                colour.a *= SAMPLE_TEXTURE2D(_Streak, sampler_Streak, input.uv).a * (half)smoothstep(0.8, 2.6, input.positionCS.w);
                colour.rgb = MixFog(colour.rgb, input.fog);
                return colour;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
