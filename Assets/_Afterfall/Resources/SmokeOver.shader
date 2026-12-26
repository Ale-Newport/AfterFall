// Lays the half-size picture of the clouds (SmokeCloud.shader) over the world: a sheet right before the eye, as large as
// what they cover, drawn before the flames and puffs, which take off themselves what the smoke before them hides
// (AfterfallClouds.hlsl). At an edge of the solid world it takes the smoke of its own side.
Shader "Hidden/Afterfall/SmokeOver"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+9" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D_X(_AfterfallClouds);

            CBUFFER_START(UnityPerMaterial)
                float4 _Cover; // the part of the view they cover, 0..1 from the lower left
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION; // corners of a sheet, 0..1
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float2 at = lerp(_Cover.xy, _Cover.zw, input.positionOS.xy) * 2.0 - 1.0;
                // By way of the camera's own matrix, whichever way up the picture is.
                output.positionCS = mul(UNITY_MATRIX_P, float4(at.x / UNITY_MATRIX_P._m00, at.y / abs(UNITY_MATRIX_P._m11), -1.0, 1.0));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                int2 at = (int2)input.positionCS.xy, last = (int2)_CameraDepthTexture_TexelSize.zw - 1;
                float eye = LinearEyeDepth(LOAD_TEXTURE2D_X(_CameraDepthTexture, at).r, _ZBufferParams);
                float2 place = (at + 0.5) * 0.5;
                int2 middle = (int2)floor(place);
                float2 f = place - middle;
                float4 sum = 0.0;
                float weight = 1e-5;
                for (uint i = 0u; i < 9u; i++)
                {
                    int2 c = (int2)uint2(i % 3u, i / 3u) - 1, from = clamp(middle + c, 0, last >> 1);
                    float there = LinearEyeDepth(LOAD_TEXTURE2D_X(_CameraDepthTexture, min(from * 2, last)).r, _ZBufferParams);
                    // Every other pixel of a row weighs as much as those between, so what the steps leave behind cancels out.
                    float2 share = float2(c == 0) * 0.5 + float2(c < 0) * (0.5 - 0.5 * f) + float2(c > 0) * 0.5 * f;
                    float k = (share.x * share.y + 0.001) / (0.04 + abs(there - eye) / min(there, eye));
                    sum += LOAD_TEXTURE2D_X(_AfterfallClouds, from) * k;
                    weight += k;
                }
                return sum / weight;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
