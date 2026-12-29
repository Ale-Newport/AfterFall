// Smoke, flames and their glow over a burning house or a fallen district. One mesh of puffs (four corners at one
// point, spread here to face the camera) that rise, drift and thin out by the clock: nothing is simulated.
// The corner is in the UVs. Normal: x where in its life a puff is, y its size (m), z how high it rises (1: 46 m).
// Colour: r a random number, b the kind (0 smoke, 0.5 flame, 1 glow), a its strength. The flames are those of every other fire
// (AfterfallFlames.hlsl).
Shader "Afterfall/CitySmoke"
{
    Properties
    {
        _Wind("Drift at the end of a puff's life (m)", Vector) = (26, 0, 15, 0)
        // Set for each fire: x how strongly it burns, y how much of it the haze lets through, z how dark the night is.
        _State("Fire", Vector) = (1, 1, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallAir.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallClouds.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallFlames.hlsl"

            TEXTURE3D(_AfterfallCloudNoise);
            SAMPLER(sampler_AfterfallCloudNoise);
            float4 _AfterfallFireLook; // brightness for the hour's exposure; z: colour for its grading

            CBUFFER_START(UnityPerMaterial)
                float4 _Wind;
                float4 _State;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                half4 light : TEXCOORD1; // premultiplied later: colour and how much it covers
                half3 glow : TEXCOORD2;
                half3 more : TEXCOORD3;  // seed, kind, age
                half3 haze : TEXCOORD4;  // what the smoke fades into far off: the sky behind it
                nointerpolation float3 tongue : TEXCOORD5; // a flame's half width and height in metres, and a number of its own
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float scale = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                float3 at = TransformObjectToWorld(input.positionOS.xyz);
                float phase = input.normalOS.x, size = input.normalOS.y, lift = input.normalOS.z;
                half kind = input.color.b, strength = input.color.a * (half)_State.x;
                float3 toEye = _WorldSpaceCameraPos - at;
                float away = max(length(toEye), 0.01);
                toEye /= away;
                float3 right = normalize(cross(float3(0.0, 1.0, 0.0), toEye) + float3(1e-4, 0.0, 0.0));
                float3 up = cross(toEye, right);
                float2 corner = input.uv;
                float flicker = 0.82 + 0.18 * sin(_Time.y * 11.0 + phase * 20.0) * sin(_Time.y * 7.3 + phase * 9.0);
                output.glow = 0.0h;
                output.light = 0.0h;
                output.more = half3(input.color.r, kind, 0.0h);
                output.tongue = 0.0;
                output.corner = input.uv;
                if (kind < 0.25h)
                {
                    float life = frac(_Time.y * 0.055 / max(lift, 0.3) + phase);
                    float h = 46.0 * lift * (1.0 - pow(1.0 - life, 1.5));
                    float2 sway = sin(_Time.y * 0.19 + phase * 37.0 + float2(0.0, 1.7)) * h * 0.07;
                    at += (float3(sway.x, h, sway.y) + _Wind.xyz * (life * life * lift)) * scale;
                    size *= lerp(1.0, 7.0, sqrt(life)) * scale;
                    float turn = (input.color.r - 0.5) * (6.28 + _Time.y * 0.22), s, c;
                    sincos(turn, s, c);
                    float2 spun = float2(corner.x * c - corner.y * s, corner.x * s + corner.y * c);
                    at += (right * spun.x + up * spun.y) * size;
                    half cover = strength * (half)(smoothstep(0.0, 0.05, life) * pow(1.0 - life, 1.15));
                    half3 day = SampleSH(half3(0.0, 1.0, 0.0)) + GetMainLight().color * 0.35h;
                    output.light = half4(lerp(0.035h, 0.2h, (half)life) * day, cover);
                    // Lit from below by what burns there.
                    output.glow = half3(1.0, 0.3, 0.06) * (half)(exp(-h * 0.11) * (0.11 + 0.6 * _State.z) * flicker);
                    output.more.z = (half)life;
                }
                else if (kind < 0.75h)
                {
                    // A tongue on a card that stands on its window sill: what moves is the fire in it.
                    output.tongue = float3(size * float2(0.68, 2.3 * lift) * lerp(0.45, 1.0, strength), phase * 17.0 + input.color.r * 41.0);
                    output.corner = float2(corner.x, corner.y * 0.5 + 0.5);
                    at = AfterfallTongueCorner(at, output.corner, output.tongue.xy * scale, _WorldSpaceCameraPos);
                    output.light.a = saturate(strength * 3.0h);
                }
                else
                {
                    size *= scale;
                    at += (right * corner.x + up * corner.y) * size + toEye * min(away * 0.3, 1.5);
                    output.light.a = strength * (half)(flicker * (0.1 + 0.9 * _State.z));
                }
                output.haze = _AfterfallAirHorizon.w > 0.0 ? (half3)AfterfallAirColor(normalize(at - _WorldSpaceCameraPos)) : unity_FogColor.rgb + (half3)AfterfallFogGlow(normalize(at - _WorldSpaceCameraPos));
                // Never a wall of smoke right before the eyes.
                output.light.a *= (half)smoothstep(1.0, 7.0, away);
                output.positionCS = TransformWorldToHClip(at);
                return output;
            }

            half Cell(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030) + 0.137);
                p += dot(p, p.yx + 33.33);
                return (half)frac((p.x + p.y) * p.x * 7.31);
            }

            half Billow(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Cell(i), Cell(i + float2(1, 0)), (half)f.x), lerp(Cell(i + float2(0, 1)), Cell(i + float2(1, 1)), (half)f.x), (half)f.y);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half seed = input.more.x, kind = input.more.y;
                half r = (half)length(input.corner);
                half clear = (half)_State.y;
                input.light.a *= (half)AfterfallPastClouds(input.positionCS);
                if (kind > 0.75h)
                {
                    half halo = saturate(1.0h - r);
                    return half4((half3)AfterfallFireHue(float3(1.0, 0.34, 0.07), _AfterfallFireLook.z) * (halo * halo * input.light.a * 0.55h * (half)_AfterfallFireLook.x * clear), 0.0h);
                }
                float2 p = input.corner * 1.9 + seed * 61.0;
                if (kind > 0.25h)
                {
                    float heat = AfterfallTongue(TEXTURE3D_ARGS(_AfterfallCloudNoise, sampler_AfterfallCloudNoise), input.corner, max(input.tongue.xy, 0.02), input.tongue.z, _Time.y, 0.12, 0.0);
                    float shown = smoothstep(0.0, 0.42, heat) * input.light.a * clear;
                    return half4((half3)AfterfallFireHue(AfterfallFlameColour(heat) * shown, _AfterfallFireLook.z) * (half)(1.2 * _AfterfallFireLook.x), (half)(shown * 0.4));
                }
                half n = Billow(p) * 0.65h + Billow(p * 2.3 + 7.1 + _Time.y * 0.05) * 0.35h;
                half puff = saturate((1.0h - r) * 1.5h - (1.0h - n) * 0.62h);
                half cover = saturate(puff * 1.5h) * input.light.a;
                half3 lit = input.light.rgb * (0.7h + 0.6h * n) + input.glow * (0.4h + n);
                // Far off it goes the way of everything in the haze.
                lit = lerp(input.haze, lit, clear);
                cover *= 0.25h + 0.75h * clear;
                return half4(lit * cover, cover);
            }
            ENDHLSL
        }
    }
}
