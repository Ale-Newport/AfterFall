// The gas over a burst body (GasView.cs): cards of billows that face the eye. It is lit as a soft ball by the sky and the
// sun, or by the room it hangs in, and fades where it meets the ground, a wall or somebody who stands in it, and before the eye.
Shader "Afterfall/Gas"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Billows, in the alpha", 2D) = "white" {}
        _BaseColor("Colour, and how much it hides at most", Color) = (0.6, 0.63, 0.27, 0.4)
        _Soft("Metres in which it fades towards what stands in it", Float) = 0.45
        _Depth("1 where there is a depth texture", Float) = 0
        _Feet("Without one: where the survivor's feet are, and the height of the ground under the cloud", Vector) = (0, 0, 0, 0)
        _Head("And the survivor's head", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallAir.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallRooms.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Soft;
                float _Depth;
                float4 _Feet;
                float4 _Head;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                nointerpolation float4 room : TEXCOORD2; // the light of the room it is in; w: 0 under the open sky
                float2 more : TEXCOORD3;                 // share of the sun it gets, fog
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 middle = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                output.more.x = MainLightRealtimeShadow(TransformWorldToShadowCoord(middle));
            #else
                output.more.x = 1.0;
            #endif
                output.more.y = ComputeFogFactor(output.positionCS.z);
                half4 day, lamps;
                if (_RoomCount > 0 && AfterfallRoomMaps(middle, day, lamps))
                    output.room = float4((SampleSH(float3(0.0, 0.45, 0.0)) * 1.2 + _MainLightColor.rgb * 0.07) * day.x * 0.9 + AfterfallRoomLampColour(lamps.a) * (lamps.x * 0.62), 1.0);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a * _BaseColor.a;
                // Most of its square is empty: nothing more is asked there.
                if (alpha < 0.002) return 0.0;
                if (_Depth > 0.5)
                {
                    float behind = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                    alpha *= smoothstep(0.0, _Soft, behind - input.positionCS.w);
                }
                else
                {
                    // Nothing says what stands in it: it gives way round the survivor, whose place is known, and at the ground.
                    float3 body = _Head.xyz - _Feet.xyz, off = input.positionWS - _Feet.xyz;
                    off -= body * saturate(dot(off, body) / max(dot(body, body), 0.0001));
                    alpha *= smoothstep(0.25, 0.25 + _Soft, length(off)) * smoothstep(0.0, _Soft, input.positionWS.y - _Feet.w);
                }
                alpha *= smoothstep(0.2, 1.3, input.positionCS.w);
                // The card is turned to and fro: its own axes say how it bulges.
                float2 bulge = (input.uv * 2.0 - 1.0) * 0.8;
                float3 across = normalize(TransformObjectToWorldDir(float3(1.0, 0.0, 0.0), false)), up = normalize(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), false));
                float3 normal = normalize(across * bulge.x + up * bulge.y + UNITY_MATRIX_V[2].xyz * (0.25 + 0.65 * saturate(1.0 - dot(bulge, bulge))));
                float facing = saturate(dot(normal, _MainLightPosition.xyz) * 0.6 + 0.4);
                float3 light = (input.room.w > 0.5 ? input.room.rgb * (0.85 + 0.15 * normal.y) : SampleSH(normal)) + _MainLightColor.rgb * (facing * facing * 0.55 * input.more.x);
                return half4(AfterfallThroughAir(_BaseColor.rgb * light, input.positionWS, input.more.y, input.positionCS.xy), alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
