// Tyre marks (TyreMarks.cs): they darken the ground that is already in the picture, so sun, lamps and shadows fall on
// them as on the ground itself. x of the UVs runs across the mark, y is how dark it is, z when it was made.
Shader "Afterfall/TyreMarks"
{
    Properties
    {
        _Now("Time", Float) = 0
        _Life("Seconds until a mark has gone", Float) = 90
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-60" "IgnoreProjector"="True" }
        Pass
        {
            Blend Zero SrcColor
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Now;
                float _Life;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 look : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 at : TEXCOORD0;
                half2 mark : TEXCOORD1; // side, dark
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.at = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.at);
                half left = (half)saturate((_Life - (_Now - input.look.z)) / (_Life * 0.35));
                output.mark = half2(input.look.x, input.look.y * left * ComputeFogIntensity(ComputeFogFactor(output.positionCS.z)));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half side = abs(input.mark.x);
                half edge = 1.0h - smoothstep(0.7h, 1.0h, side);
                // Three grooves, and the grain of the ground that the rubber does not reach.
                half tread = 0.78h + 0.22h * (half)smoothstep(-0.3, 0.3, cos(input.mark.x * 9.4));
                float2 cell = floor(input.at.xz * 38.0);
                half grain = 0.8h + 0.2h * (half)frac(sin(dot(cell, float2(12.9898, 78.233))) * 43758.5453);
                half dark = saturate(input.mark.y * edge * tread * grain);
                return half4(lerp(half3(1.0h, 1.0h, 1.0h), half3(0.12h, 0.115h, 0.11h), dark), 1.0h);
            }
            ENDHLSL
        }
    }
}
