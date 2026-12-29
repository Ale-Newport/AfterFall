// The light around the city's lamps, added to the picture: a halo at each lens (four corners at one point,
// spread here to face the camera) and the pool a lamp throws on the ground where no real light does.
// The corner is in the UVs, a halo's in metres; the normal says which way the lamp shines (up: a pool; with corners at 2 instead of 1
// the band of light beside a row of windows).
// The second pass draws the halos' lamps on the sea (CityLights.Sea switches it on near the shore only).
Shader "Afterfall/CityGlow"
{
    Properties
    {
        _Mains("Share that needs the mains", Float) = 1
        _Near("Pools fade in between, from this strength (cars; 0: with the street lights)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallClouds.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallStreetLight.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Near;
                half _Mains;
            CBUFFER_END

            // Where the pool of real street lights ends, and how strong a drawn pool stays inside it (StreetLightPool).
            float4 _AfterfallLampReach;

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
                half3 light : TEXCOORD1;
                half pool : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 at = TransformObjectToWorld(input.positionOS.xyz);
                float3 towards = TransformObjectToWorldDir(input.normalOS);
                float3 toEye = _WorldSpaceCameraPos - at;
                float away = max(length(toEye), 0.01);
                toEye /= away;
                half light = AfterfallLampLight(input.color.a, lerp(1.0h, AfterfallMains(at), _Mains));
                output.pool = towards.y > 0.5 ? (abs(input.uv.x) > 1.5 ? 2.0h : 1.0h) : 0.0h;
                output.corner = sign(input.uv);
                UNITY_BRANCH
                if (output.pool > 0.5h)
                {
                    float3 fade = _Near.y > 0.0 ? _Near.xyz : _AfterfallLampReach.xyz;
                    bool failing = input.color.a > 0.28h && input.color.a < 0.38h;
                    if (!failing) light *= (half)lerp(fade.z, 1.0, smoothstep(fade.x, fade.y, away));
                    // Streets slope: nearer along the ray, so the ground does not swallow half of it.
                    at += toEye * min(away * 0.4, 0.5 + away * 0.02);
                }
                else
                {
                    half facing = towards.y < -0.5 ? 1.0h : (half)saturate(dot(towards, toEye) * 1.3 - 0.25);
                    // A lamp keeps its size on the retina long after its lens has none, and does not fill the view up close.
                    light *= facing * facing * (half)smoothstep(1.0, 7.0, away);
                    float3 right = normalize(cross(float3(0.0, 1.0, 0.0), toEye) + float3(1e-4, 0.0, 0.0));
                    // Rain and fog spread the light around it.
                    float grow = (1.0 + away * 0.011) * (1.25 + 1.1 * _AfterfallNightAir.x);
                    at += (right * input.uv.x + cross(toEye, right) * input.uv.y) * grow + toEye * min(away * 0.3, 0.45);
                }
                output.positionCS = light > 0.004h ? TransformWorldToHClip(at) : TransformWorldToHClip(AFTERFALL_NOWHERE);
                // A lamp pierces the haze that hides its street: over a city in the rain they still stand as soft spots of light.
                half through = ComputeFogIntensity(ComputeFogFactor(output.positionCS.z));
                output.light = input.color.rgb * light * (output.pool > 0.5h ? through : max(through, (half)exp(-away * 0.0011)));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half r2 = (half)dot(input.corner, input.corner);
                half edge = saturate(1.0h - r2);
                // Falls off all the way out, so that no disc shows.
                half wide = exp(-sqrt(r2) * 5.5h) * edge * (0.42h + 0.75h * (half)_AfterfallNightAir.x);
                half halo = wide + exp(-r2 * 85.0h) * 1.9h;
                half shape = halo;
                if (input.pool > 1.5h)
                {
                    // As bright at one end of the row as at the other, softer to the sides.
                    half across = 1.0h - input.corner.y * input.corner.y;
                    shape = smoothstep(0.0h, 0.4h, 1.0h - abs(input.corner.x)) * across * across * 0.12h;
                }
                else if (input.pool > 0.5h)
                {
                    shape = edge * edge * edge * 0.2h;
                    if (_Near.y > 0.0)
                    {
                        // A car's: from the bumper on, where it is brightest, wider and fainter ahead.
                        half ahead = input.corner.x * 0.5h + 0.5h, aside = input.corner.y / lerp(0.45h, 1.0h, saturate(ahead * 1.8h));
                        half beam = saturate(1.0h - aside * aside) * (1.0h - ahead);
                        shape = beam * beam * smoothstep(0.0h, 0.08h, ahead) * 0.24h;
                    }
                }
                return half4(input.light * (shape * (half)AfterfallPastClouds(input.positionCS)), 0.0h);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Sea"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Afterfall/Shaders/AfterfallSurf.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Near;
                half _Mains;
            CBUFFER_END

            // How steep the ripples are that turn a lamp's light towards the eye.
            #define AF_RIPPLES 0.05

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
                float2 flat_ : TEXCOORD0; // on the water from below the eye
                nointerpolation float4 way : TEXCOORD1; // the direction of the lamp, how far it is and how high over the sea
                nointerpolation half3 light : TEXCOORD2;
            };

            // Whether the lamp itself can be seen: one behind a house has no light on the water before it.
            bool Shows(float3 at)
            {
                float4 clip = TransformWorldToHClip(at);
                if (clip.w <= 0.0) return false;
                float2 uv = clip.xy / clip.w * 0.5 + 0.5;
            #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1.0 - uv.y;
            #endif
                if (any(uv < 0.0) || any(uv > 1.0)) return true;
                return LinearEyeDepth(LoadSceneDepth((uint2)(uv * (_CameraDepthTexture_TexelSize.zw - 0.5))), _ZBufferParams) > clip.w * 0.99 - 2.0;
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 at = TransformObjectToWorld(input.positionOS.xyz), towards = TransformObjectToWorldDir(input.normalOS), eye = _WorldSpaceCameraPos;
                half light = AfterfallLampLight(input.color.a, lerp(1.0h, AfterfallMains(at), _Mains));
                float2 way = at.xz - eye.xz;
                float away = max(length(way), 0.01), up = eye.y - _AfterfallSurf.x, lamp = at.y - _AfterfallSurf.x;
                way /= away;
                output.positionCS = TransformWorldToHClip(AFTERFALL_NOWHERE);
                if (_AfterfallSurf.y < 0.5 || towards.y > 0.5 || light < 0.004h || away < 20.0 || up < 0.4 || lamp < 0.4 || lamp > 60.0 || !Shows(at)) return output;
                half facing = towards.y < -0.5 ? 1.0h : (half)saturate(dot(towards.xz, -way) * 1.3 - 0.25);
                // From where the steepest ripples still show it to where they show it last, on the line between the two.
                float steep = AF_RIPPLES * 5.0, from = max(3.0, up / (steep + lamp / away)), to = max(from + 1.0, away - lamp / (steep + up / away));
                float d = input.uv.y < 0.0 ? from : to, wide = 3.0 * max(AF_RIPPLES * lerp(up, lamp, d / away), d * 0.0011);
                output.flat_ = way * d + float2(way.y, -way.x) * (sign(input.uv.x) * wide);
                output.way = float4(way, away, lamp);
                output.light = input.color.rgb * (light * facing * (half)exp(-away * 0.0011));
                output.positionCS = TransformWorldToHClip(float3(eye.x + output.flat_.x, _AfterfallSurf.x + 0.04, eye.z + output.flat_.y));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float up = _WorldSpaceCameraPos.y - _AfterfallSurf.x, d = max(dot(input.flat_, input.way.xy), 1.0), aside = dot(input.flat_, float2(input.way.y, -input.way.x));
                float rest = max(input.way.z - d, 0.5), low = up / d, slope = 0.5 * (low - input.way.w / rest);
                float wide = max(AF_RIPPLES * lerp(up, input.way.w, d / input.way.z), d * 0.0011);
                float shown = exp(-slope * slope / (2.0 * AF_RIPPLES * AF_RIPPLES) - aside * aside / (2.0 * wide * wide));
                // At a flat angle water is a mirror.
                shown *= 0.03 + 0.97 * pow(saturate(1.0 - low / sqrt(1.0 + low * low)), 5.0);
                // The ripples tear it into bars, as fine as the picture shows them.
                float bars = AfterfallNoise(float2(low * 260.0 + _Time.y * 2.1, input.way.z * 0.37 + aside / wide * 0.4 + _Time.y * 0.6));
                return half4(input.light * (half)(shown * (0.1 + 0.7 * bars * bars)), 0.0h);
            }
            ENDHLSL
        }
    }
}
