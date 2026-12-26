// Land nobody has explored, in the strategic view (TacticalController.cs): one sheet over the whole picture that is as dark as
// the map is where each pixel stands, so that crowns and roofs vanish with the ground under them however high they reach.
Shader "Afterfall/FogOfWar"
{
    Properties
    {
        [NoScaleOffset] _Unseen("Explored cells, clear where one has been", 2D) = "black" {}
        _PerMetre("1 / the map's width in metres", Float) = 0.001
    }
    SubShader
    {
        // Over water, smoke and the haloes of lamps as well.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+60" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _PerMetre;
            CBUFFER_END

            TEXTURE2D(_Unseen);
            SAMPLER(sampler_Unseen);
            float4 _AfterfallOrigin; // the world point at Unity's origin

            struct Attributes
            {
                float4 positionOS : POSITION; // already a corner of the picture
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = float4(input.positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1.0);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
            #if UNITY_REVERSED_Z
                float depth = SampleSceneDepth(uv);
                bool sky = depth <= 0.0;
            #else
                float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, SampleSceneDepth(uv));
                bool sky = depth >= 1.0;
            #endif
                float3 at = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                half4 unseen = SAMPLE_TEXTURE2D_LOD(_Unseen, sampler_Unseen, (at.xz + _AfterfallOrigin.xz) * _PerMetre, 0.0);
                return sky ? half4(0.0h, 0.0h, 0.0h, 0.0h) : unseen;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
