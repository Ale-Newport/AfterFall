// Sparks (Sparks.cs): each is a streak written once, when it is thrown. From its age the shader works out how far it has
// flown, that it falls, bounces once off the floor under it, turns back from a wall in its way, and cools.
Shader "Afterfall/Sparks"
{
    Properties
    {
        _Now("Time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+22" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One, Zero One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallClouds.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallFlames.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Now;
            CBUFFER_END

            float4 _AfterfallFireLook; // brightness for the hour's exposure; z: colour for its grading

            struct Attributes
            {
                float4 positionOS : POSITION; // where it was thrown
                float4 look : TEXCOORD0;      // corner, when, how long it lasts
                float4 way : TEXCOORD1;       // metres a second, height over the floor
                float4 more : TEXCOORD2;      // width, how hot at first, metres to a wall that way, 1 if an arc threw it
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 corner : TEXCOORD0; // z: how much of its length is round at each end
                float3 color : TEXCOORD1;
            };

            static const float Pull = 8.5, Drag = 0.85, Kept = 0.32;

            float3 Flown(float3 speed, float height, float wall, float t)
            {
                float lands = (speed.y + sqrt(speed.y * speed.y + 2.0 * Pull * max(height, 0.0))) / Pull;
                float up = Kept * (Pull * lands - speed.y), rests = lands + 2.0 * up / Pull;
                float after = clamp(t - lands, 0.0, rests - lands);
                float y = t < lands ? speed.y * t - 0.5 * Pull * t * t : -height + up * after - 0.5 * Pull * after * after;
                float run = min(t, lands) + after * 0.45;
                float2 flat_ = speed.xz * ((1.0 - exp(-Drag * run)) / Drag);
                float far = length(flat_);
                if (far > wall) flat_ *= max(wall - (far - wall) * 0.3, 0.0) / far;
                return float3(flat_.x, y, flat_.y);
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float age = _Now - input.look.z, gone = age / max(input.look.w, 0.01);
                if (age < 0.0 || gone >= 1.0) return output;
                float3 from = TransformObjectToWorld(input.positionOS.xyz);
                float3 head = from + Flown(input.way.xyz, input.way.w, input.more.z, age);
                // As long as it flies while the eye's picture is taken.
                float3 tail = from + Flown(input.way.xyz, input.way.w, input.more.z, max(age - 0.024, 0.0));
                float3 along = head - tail, view = normalize(head - _WorldSpaceCameraPos);
                float away = distance(head, _WorldSpaceCameraPos), least = away * 1.2 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                // Right before the eye it is a streak, not a slab.
                float wide = clamp(input.more.x, least, least * 3.5), run = length(along);
                along = run > 1e-4 ? along / run : float3(0.0, 1.0, 0.0);
                float3 side = cross(along, view);
                float across = length(side);
                side = across > 0.05 ? side / across : UNITY_MATRIX_V[0].xyz;
                float3 at = lerp(tail, head, input.look.y * 0.5 + 0.5) + along * (input.look.y * wide) + side * (input.look.x * wide);
                output.positionCS = TransformWorldToHClip(at);
                output.corner = float3(input.look.xy, wide / (run * 0.5 + wide));
                float heat = input.more.y * (1.0 - gone * 0.8);
                float3 iron = lerp(float3(3.2, 0.55, 0.06), float3(7.5, 4.6, 2.0), saturate(heat)), arc = lerp(float3(2.0, 0.6, 0.2), float3(6.0, 7.5, 9.5), saturate(heat * 1.4 - 0.3));
                // A crackle: they do not glow evenly.
                float crackle = 0.65 + 0.35 * sin(age * 90.0 + input.look.z * 700.0 + input.way.x * 40.0);
                output.color = AfterfallFireHue(lerp(iron, arc, input.more.w), _AfterfallFireLook.z) * (crackle * saturate((1.0 - gone) * 2.5) * min(input.more.x / wide * 1.4, 1.0) * saturate(away * 1.4 - 0.5) * _AfterfallFireLook.x * ComputeFogIntensity(ComputeFogFactor(output.positionCS.z)));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 end = float2(input.corner.x, max(abs(input.corner.y) - 1.0 + input.corner.z, 0.0) / input.corner.z);
                float body = saturate(1.0 - dot(end, end)) * (0.6 + 0.4 * input.corner.y);
                return half4(input.color * (body * AfterfallPastClouds(input.positionCS)), 0.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
