// The light around the city's lamps, added to the picture: a halo at each lens (four corners at one point,
// spread here to face the camera) and the pool a lamp throws on the ground where no real light does.
// The corner is in the UVs, a halo's in metres; the normal says which way the lamp shines (up: a pool).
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
                output.pool = towards.y > 0.5 ? 1.0h : 0.0h;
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
                half shape = input.pool > 0.5h ? edge * edge * edge * 0.2h : halo;
                return half4(input.light * shape, 0.0h);
            }
            ENDHLSL
        }
    }
}
