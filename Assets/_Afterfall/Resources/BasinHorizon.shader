Shader "Afterfall/BasinHorizon"
{
    Properties
    {
        [NoScaleOffset] _LoadedTiles("Loaded terrain", 2D) = "black" {}
        _InverseWorldSize("Inverse basin width", Float) = 0.000015258789
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallStreetLight.hlsl"

            TEXTURE2D(_LoadedTiles);
            SAMPLER(sampler_LoadedTiles);
            CBUFFER_START(UnityPerMaterial)
                float _InverseWorldSize;
            CBUFFER_END

            struct Input
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 basinUV : TEXCOORD0;
                half3 color : COLOR;
                half fog : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };
            Varyings Vertex(Input input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.basinUV = input.positionOS.xz * _InverseWorldSize;
                half3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                Light sun = GetMainLight();
                output.color = input.color.rgb * (SampleSH(normalWS) + sun.color * saturate(dot(normalWS, sun.direction)));
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Fragment(Varyings input) : SV_Target
            {
                clip(0.5h - SAMPLE_TEXTURE2D(_LoadedTiles, sampler_LoadedTiles, input.basinUV).r);
                return half4(AfterfallMixFog(input.color, input.positionWS, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
