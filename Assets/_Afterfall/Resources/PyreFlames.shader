// The flames of a pyre: upright cards that turn to the camera, their tongues made of rising noise. Everything moves here;
// the mesh stands still (PyreView). The corner is in the UVs, a card's width, height and seed in its normal; the height
// also follows the object's own scale, with which a fire flares up and dies down.
Shader "Afterfall/PyreFlames"
{
    Properties
    {
        _Glow("Brightness", Float) = 0.85
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+15" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 corner : TEXCOORD0;
                half fade : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 at = TransformObjectToWorld(input.positionOS.xyz);
                float grow = length(mul((float3x3)GetObjectToWorldMatrix(), float3(0.0, 1.0, 0.0)));
                float3 toEye = _WorldSpaceCameraPos - at;
                toEye.y = 0.0;
                float3 right = normalize(cross(float3(0.0, 1.0, 0.0), toEye) + float3(1e-4, 0.0, 0.0));
                float seed = input.normalOS.z;
                float height = input.normalOS.y * grow * (0.86 + 0.14 * sin(_Time.y * 5.3 + seed * 17.0));
                float lean = sin(_Time.y * 2.1 + seed * 9.0) * 0.13 + sin(_Time.y * 3.7 + seed * 23.0) * 0.07;
                at += right * (input.uv.x * input.normalOS.x * lerp(0.6, 1.0, saturate(grow)) + lean * input.uv.y * height);
                at.y += input.uv.y * height;
                output.positionCS = TransformWorldToHClip(at);
                output.corner = float3(input.uv, seed);
                output.fade = (half)(saturate(grow * 1.5) * ComputeFogIntensity(ComputeFogFactor(output.positionCS.z)));
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 345.45));
                p += dot(p, p + 34.345);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1.0, 0.0)), f.x), lerp(Hash(i + float2(0.0, 1.0)), Hash(i + float2(1.0, 1.0)), f.x), f.y);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 c = input.corner.xy;
                float shift = input.corner.z * 41.0;
                // Two layers of noise, the finer the faster, so the tongues tear off as they rise.
                float n = Noise(float2(c.x * 1.7 + shift, c.y * 2.3 - _Time.y * 2.2)) * 0.62 + Noise(float2(c.x * 4.1 - shift, c.y * 5.0 - _Time.y * 4.3)) * 0.38;
                float half_width = 0.92 * pow(saturate(1.0 - c.y), 0.55) * smoothstep(-0.12, 0.22, c.y);
                float body = 1.0 - abs(c.x + (n - 0.5) * 0.5 * c.y) / max(half_width, 0.02);
                float heat = saturate(body * 1.25 + (n - 0.6) * (1.6 + 1.6 * c.y) - c.y * 0.3);
                heat = heat * heat * (3.0 - 2.0 * heat);
                half3 colour = lerp(half3(0.7h, 0.09h, 0.01h), half3(1.0h, 0.36h, 0.05h), (half)smoothstep(0.1, 0.75, heat));
                colour = lerp(colour, half3(1.0h, 0.62h, 0.2h), (half)smoothstep(0.75, 1.05, heat * (1.15 - c.y)));
                // It rises out of what burns: no card shows where it begins.
                half shown = (half)(heat * smoothstep(0.0, 0.2, c.y)) * input.fade;
                return half4(colour * shown * _Glow, shown * 0.92h);
            }
            ENDHLSL
        }
    }
}
