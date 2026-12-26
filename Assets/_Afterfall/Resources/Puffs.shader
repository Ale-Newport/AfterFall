// Small smoke, dust and powder (Puffs.cs). A puff is written once, when it is let go; from its age the shader lets it
// drift, grow and thin out. It is lit as a soft ball: the sky above, sun or moon on their side, a fire from below.
Shader "Afterfall/Puffs"
{
    Properties
    {
        _Now("Time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha, Zero One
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
            #include "Assets/_Afterfall/Shaders/AfterfallClouds.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallRooms.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallPuffs.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallFlames.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Now;
            CBUFFER_END

            TEXTURE3D(_AfterfallCloudNoise);
            SAMPLER(sampler_AfterfallCloudNoise);
            float4 _AfterfallFireLook; // brightness for the hour's exposure, 1 where there is a depth texture, colour for its grading
            float4 _AfterfallWind;     // metres a second

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;       // linear; how much it hides at most
                float4 look : TEXCOORD0;    // corner, when it was let go, how long it lasts
                float4 push : TEXCOORD1;    // metres a second at first; how soon that is spent
                float4 size : TEXCOORD2;    // radius at first and at last, metres a second it rises, share of the wind it takes
                float4 glow : TEXCOORD3;    // light of the fire under it; seconds it stays in that light
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 look : TEXCOORD1;                  // corner, age, share of its life
                nointerpolation float4 color : TEXCOORD2;
                nointerpolation float4 glow : TEXCOORD3;  // light; a number of its own
                nointerpolation float4 more : TEXCOORD4;  // radius, share of the sun it gets, fog, radius at last
                nointerpolation float4 room : TEXCOORD5;  // the light of the room it is in; w: 0 under the open sky
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float age = _Now - input.look.z, gone = saturate(age / max(input.look.w, 0.01));
                if (age < 0.0 || gone >= 1.0) return output;
                float radius = lerp(input.size.x, input.size.y, 1.0 - (1.0 - gone) * (1.0 - gone));
                float3 at = TransformObjectToWorld(input.positionOS.xyz)
                    + AfterfallPuffWay(input.push.xyz, input.push.w, input.size.z, _AfterfallWind.xyz, input.size.w, age);
                output.more.x = radius;
                output.more.w = input.size.y;
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                output.more.y = MainLightRealtimeShadow(TransformWorldToShadowCoord(at));
            #else
                output.more.y = 1.0;
            #endif
                half4 day, lamps;
                if (_RoomCount > 0 && AfterfallRoomMaps(at, day, lamps))
                    output.room = float4((SampleSH(float3(0.0, 0.45, 0.0)) * 1.2 + _MainLightColor.rgb * 0.07) * day.x * 0.9 + AfterfallRoomLampColour(lamps.a) * (lamps.x * 0.62), 1.0);
                at += (UNITY_MATRIX_V[0].xyz * input.look.x + UNITY_MATRIX_V[1].xyz * input.look.y) * radius;
                output.positionWS = at;
                output.positionCS = TransformWorldToHClip(at);
                output.more.z = ComputeFogFactor(output.positionCS.z);
                output.look = float4(input.look.xy, age, gone);
                // What is let go small is there at once: a jet begins at its nozzle.
                float thin = saturate(age / min(0.12, input.size.x * 0.2)) * pow(1.0 - gone, 1.3);
                output.color = float4(input.color.rgb, input.color.a * thin);
                output.glow = float4(AfterfallFireHue(input.glow.rgb, _AfterfallFireLook.z) * saturate(1.0 - age / max(input.glow.w, 0.01)), frac(input.look.z * 3.7 + input.size.x * 17.0));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 slope;
                float body = AfterfallPuffBody(TEXTURE3D_ARGS(_AfterfallCloudNoise, sampler_AfterfallCloudNoise), input.look.xy, input.more.w, input.glow.w, input.look.z, input.look.w, slope);
                float alpha = body * input.color.a;
                // Most of its square is empty: nothing more is asked there.
                if (alpha < 0.002) return 0.0;
                // Soft where it meets the ground, a wall or a body, and gone before it fills the view.
                float soft = max(input.more.x, 0.05);
                if (_AfterfallFireLook.y > 0.5)
                {
                    float behind = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS)), _ZBufferParams);
                    alpha *= saturate((behind - input.positionCS.w) / soft);
                }
                alpha *= saturate((input.positionCS.w - 0.3) / (0.5 + input.more.x)) * AfterfallPastClouds(input.positionCS);
                if (alpha < 0.002) return 0.0;
                float3 normal = float3(slope, sqrt(saturate(1.0 - dot(slope, slope) * 0.7)) * 0.7 + 0.15);
                normal = normalize(UNITY_MATRIX_V[0].xyz * normal.x + UNITY_MATRIX_V[1].xyz * normal.y + UNITY_MATRIX_V[2].xyz * normal.z);
                float facing = saturate(dot(normal, _MainLightPosition.xyz) * 0.6 + 0.4);
                float3 light = (input.room.w > 0.5 ? input.room.rgb * (0.85 + 0.15 * normal.y) : SampleSH(normal)) + _MainLightColor.rgb * (facing * facing * 0.55 * input.more.y);
                light += input.glow.rgb * saturate(0.55 - normal.y * 0.6);
                float3 color = AfterfallThroughAir(input.color.rgb * light, input.positionWS, input.more.z, input.positionCS.xy);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
