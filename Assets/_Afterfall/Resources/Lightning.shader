// A bolt of lightning (Lightning.cs): pieces of a jagged line that turn to the eye, white-hot in the middle with a violet
// glow round it, and a pale light in the cloud it comes out of. The brighter of what overlaps is kept, so the joints do not show.
Shader "Afterfall/Lightning"
{
    Properties
    {
        _Bolt("Brightness, brightness of the branches", Vector) = (1, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" "IgnoreProjector"="True" }
        Pass
        {
            BlendOp Max
            Blend One One, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Bolt;
            CBUFFER_END

            float4 _AfterfallFireLook; // brightness for the hour's exposure

            struct Attributes
            {
                float4 positionOS : POSITION; // middle of the piece
                float4 along : TEXCOORD0;     // half of it, as a vector; width of the hot core (m)
                float4 look : TEXCOORD1;      // corner; 0 the channel, 1 a branch, 2 the light in the cloud; brightness
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 at : TEXCOORD0;                   // metres along and across
                nointerpolation float4 piece : TEXCOORD1; // half its length, core, glow, brightness
                nointerpolation float kind : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 middle = TransformObjectToWorld(input.positionOS.xyz), half_ = TransformObjectToWorldDir(input.along.xyz, false);
                float away = distance(middle, _WorldSpaceCameraPos), pixel = away * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                // A channel is no thicker than a hand; from afar it is as wide as its glare.
                float length_ = length(half_), core = max(min(input.along.w, away * 0.0028), pixel * 1.1);
                bool cloud = input.look.z > 1.5;
                float3 dir = cloud ? UNITY_MATRIX_V[0].xyz : half_ / max(length_, 1e-4);
                float3 side = cloud ? UNITY_MATRIX_V[1].xyz : normalize(cross(dir, middle - _WorldSpaceCameraPos) + 1e-5);
                float glow = cloud ? input.along.w : max(core * 9.0, away * 0.018);
                length_ = cloud ? 0.0 : length_;
                float2 at = float2(input.look.x * (length_ + glow), input.look.y * glow);
                output.positionCS = TransformWorldToHClip(middle + dir * at.x + side * at.y);
                output.at = at;
                // Thinner than a pixel it is drawn a pixel wide and that much dimmer.
                float bright = input.look.w * (input.look.z > 0.5 && !cloud ? _Bolt.y : _Bolt.x) * lerp(1.0, saturate(min(input.along.w, away * 0.0028) / core), 0.6);
                output.piece = float4(length_, core, glow, bright * pow(max(ComputeFogIntensity(ComputeFogFactor(output.positionCS.z)), 1e-3), 0.4) * _AfterfallFireLook.x);
                output.kind = input.look.z;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 off = float2(max(abs(input.at.x) - input.piece.x, 0.0), input.at.y);
                float away = length(off), rim = saturate(1.0 - away / input.piece.z);
                if (input.kind > 1.5) return half4(float3(0.62, 0.66, 1.0) * (rim * rim * (0.35 + 0.65 * rim) * input.piece.w), 0.0);
                float core = exp(-away * away / (input.piece.y * input.piece.y * 0.4));
                float3 color = float3(9.0, 9.6, 12.0) * core + float3(0.55, 0.5, 1.25) * (rim * rim * rim * 0.8);
                return half4(color * input.piece.w, 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
