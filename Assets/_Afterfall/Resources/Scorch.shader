// Burnt ground (Scorches.cs): a box laid over the ground, in which every pixel asks the depth texture what is drawn there
// and blackens it, so the mark follows a slope and a kerb. While it is hot, embers glow in it. Without a depth texture it
// is a sheet laid on the ground.
Shader "Afterfall/Scorch"
{
    Properties
    {
        _Burn("Strength, heat, rays, a number of its own", Vector) = (1, 0, 0.45, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _DepthTest("Depth test", Float) = 8
    }
    SubShader
    {
        // After the solid world and spilt blood, before the mist and everything transparent.
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-59" "IgnoreProjector"="True" }
        Pass
        {
            Blend One SrcAlpha, Zero One
            ZWrite Off
            ZTest [_DepthTest]
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallFlames.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Burn;
                float _DepthTest;
            CBUFFER_END

            TEXTURE3D(_AfterfallCloudNoise);
            SAMPLER(sampler_AfterfallCloudNoise);
            float4 _AfterfallFireLook; // brightness for the hour's exposure, 1 where there is a depth texture, colour for its grading

            struct Attributes
            {
                float4 positionOS : POSITION; // the corners of a cube one metre wide
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 at = input.positionOS.xyz;
                if (_AfterfallFireLook.y < 0.5) at.y = at.y * 0.02 + 0.03;
                output.positionWS = TransformObjectToWorld(at);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 seen = input.positionWS;
                float turned = 1.0;
                if (_AfterfallFireLook.y > 0.5)
                {
                    float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                    seen = ComputeWorldSpacePosition(screen, SampleSceneDepth(screen), UNITY_MATRIX_I_VP);
                    turned = 0.0;
                }
                float3 facing = normalize(cross(ddy(seen), ddx(seen)) + 1e-9);
                float3 at = TransformWorldToObject(seen);
                if (max(max(abs(at.x), abs(at.z)), abs(at.y)) > 0.5) return half4(0.0, 0.0, 0.0, 1.0);
                float radius = length(TransformObjectToWorldDir(float3(0.5, 0.0, 0.0), false));
                // Not on what stands in it: a wall is only sooty where it meets the ground.
                float3 up = TransformObjectToWorldNormal(float3(0.0, 1.0, 0.0));
                // Nor the seat of a chair in it: only so far up or down as ground is uneven.
                float over = abs(at.y) * length(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), false));
                float lies = max(turned, smoothstep(0.35, 0.75, abs(dot(facing, up)))) * saturate((0.5 - abs(at.y)) * 5.0) * (1.0 - smoothstep(0.16 + 0.03 * radius, 0.3 + 0.05 * radius, over));
                float4 mark = AfterfallScorch(TEXTURE3D_ARGS(_AfterfallCloudNoise, sampler_AfterfallCloudNoise), at.xz * 2.0, radius, _Burn.w, _Time.y, _Burn.x, _Burn.y, _Burn.z);
                float air = ComputeFogIntensity(ComputeFogFactor(TransformWorldToHClip(seen).z)) * lies;
                // In daylight embers hardly show.
                float seenBy = _AfterfallFireLook.x * lerp(1.0, 0.3, saturate(_MainLightColor.g * 0.7));
                return half4(AfterfallFireHue(mark.rgb, _AfterfallFireLook.z) * (seenBy * air), lerp(1.0, mark.w, air));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
