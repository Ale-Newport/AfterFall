// The panes of vehicles and the clear covers of their lamps: tinted, mirroring, with rain, dirt, cracks and what is
// left of a smashed one. See AfterfallCar.hlsl.
Shader "Afterfall/Car Glass"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GlassVertex
            #pragma fragment GlassFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "AfterfallCar.hlsl"
            #include "AfterfallCarLight.hlsl"
            #include "AfterfallAir.hlsl"
            #ifdef LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                half3 normalOS : TEXCOORD3;
                half4 color : TEXCOORD4;
                half2 more : TEXCOORD5; // bare, fog
                nointerpolation half2 kind : TEXCOORD6;
            };

            Varyings GlassVertex(CarAttributes input)
            {
                Varyings output = (Varyings)0;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                int light = CarLight(input.kind);
                if (CarIs(CAR_BURNT) || (light == CAR_WINDOW && CarIs(CAR_NO_WINDOW)) || (light == CAR_SHARDS && !CarIs(CAR_NO_WINDOW))) output.positionCS = CAR_NOWHERE;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS.xyz);
                output.positionOS = input.positionOS;
                output.normalOS = half3(input.normalOS.xyz);
                output.color = input.color;
                output.more = half2(input.kind.w, half(ComputeFogFactor(output.positionCS.z)));
                output.kind = input.kind.xy;
                return output;
            }

            // Cracks running out from a point, joined by rings: x how much of the spot is crack, y how crazed.
            half GlassStar(float2 d, float seed, half reach, float grain)
            {
                float r = length(d), turn = atan2(d.y, d.x) / TWO_PI + 0.5;
                float spokes = 13.0;
                float bent = turn * spokes + (CarNoise(float3(d * 9.0, seed)) - 0.5) * 0.9;
                float n = floor(bent);
                float thin = lerp(0.0011, 0.0003, saturate(r / reach)), wide = thin + grain * 0.6;
                float spoke = abs(frac(bent) - 0.5) * r * TWO_PI / spokes;
                half length_ = reach * half(0.45 + 0.75 * CarHash(int3((int)n, 7, (int)seed)));
                half line_ = half(smoothstep(wide, wide * 0.3, spoke)) * step(half(r), length_);
                float rings = r * 26.0 + CarHash(int3((int)n, 9, (int)seed)) * 1.4;
                half ring = half(smoothstep(wide * 26.0, wide * 8.0, abs(frac(rings) - 0.5))) * step(half(r), reach * 0.36h) * 0.7h;
                half heart = half(smoothstep(0.03, 0.004, r));
                // Finer than a pixel they are drawn as wide as one, and so much the fainter.
                return max(max(line_, ring), heart) * half(saturate(0.16 + 5.0 * thin / wide));
            }

            half4 GlassFragment(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target0
            {
            #ifdef LOD_FADE_CROSSFADE
                LODFadeCrossFade(input.positionCS);
            #endif
                half side = IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                float3 at = input.positionOS;
                half3 normalOS = normalize(input.normalOS), face = normalize(input.normalWS);
                int light = CarLight(input.kind.xyxy);
                float grain = max(length(ddx(at)), length(ddy(at)));
                float away = length(_WorldSpaceCameraPos - input.positionWS);
                half close = half(saturate(2.0 - grain * 450.0));
                half3 tint = input.color.rgb * input.color.rgb;
                float2 plane;
                half3 right, up;
                CarPlane(at, normalOS, plane, right, up);
                half3 bent = normalOS;
                half white = 0.0h, cover = 0.0h;
                bool lamp = light > 0 && light <= 9;

                if (lamp)
                {
                    if (CarLampBroken(light, at))
                    {
                        half left = half(CarNoise(at * 46.0) * 0.7 + CarNoise(at * 120.0) * 0.3);
                        clip(left - 0.6h);
                        white = smoothstep(0.64h, 0.6h, left) * 0.5h;
                    }
                    // Flutes in the glass of a headlamp.
                    bent = normalize(bent + right * half(sin(at.x * 520.0) * 0.22 * saturate(1.4 - grain * 330.0)));
                }
                else if (light == CAR_SCREEN && CarScreen() > 0u)
                {
                    float3 seed = CarSeed();
                    float2 middle = float2(0.12 + 0.045 * (seed.x - 50.0) / 7.31, 1.12);
                    white = GlassStar(at.xy - middle, seed.x, CarScreen() > 1u ? 0.75h : 0.34h, float(grain));
                    if (CarScreen() > 1u)
                    {
                        // Safety glass that has given everywhere: thousands of crumbs held by the film.
                        float2 g = at.xy * 85.0 + 0.6 * float2(CarNoise(at * 40.0), CarNoise(at * 40.0 + 7.0));
                        half crumbs = half(smoothstep(0.34, 0.47, max(abs(frac(g.x) - 0.5), abs(frac(g.y) - 0.5)))) * half(saturate(1.6 - grain * 260.0));
                        half spread = smoothstep(0.38h, 0.6h, half(CarNoise(at * 3.2 + seed)));
                        white = max(white, max(crumbs * 0.55h, 0.22h) * spread);
                        bent = normalize(bent + (right * half(CarHash(int3(int2(floor(g)), 1)) - 0.5) + up * half(CarHash(int3(int2(floor(g)), 2)) - 0.5)) * 0.35h * spread);
                    }
                }
                else if (light == CAR_SHARDS) white = 0.12h;

                // Dust and the splashes of the road, thicker towards the edges a wiper never reaches.
                half dirt = CarDirt();
                half film = dirt * (0.09h + 0.3h * half(CarNoise(at * 5.0 + CarSeed())) * half(CarNoise(at * 23.0))) * lerp(1.0h, 0.4h, half(_AfterfallWet));
                film = saturate(film + input.more.x * 0.2h);

                half wet = 0.0h;
                UNITY_BRANCH
                if (_AfterfallWet > 0.002 && grain < 0.005)
                {
                    wet = half(_AfterfallWet) * AfterfallExposure(input.positionWS + face * 0.12);
                    half2 bend;
                    cover = CarBeads(plane, saturate(1.0h - abs(normalOS.y) * 0.5h), wet, bend) * close;
                    bent = normalize(bent + (right * bend.x + up * bend.y) * cover);
                }

                half3 normalWS = half3(NormalizeNormalPerPixel(TransformObjectToWorldNormal(bent))) * side;
                face *= side;
                InputData inputData = CarInput(input.positionWS, input.positionCS, normalWS);
                half open = input.color.a;
                half dim = 1.0h;
                AfterfallRoomAmbient(input.positionWS, face, normalWS, inputData.bakedGI, dim);
                half facing_ = saturate(dot(normalWS, inputData.viewDirectionWS));
                // A pane mirrors at both of its faces.
                half mirrors = saturate(0.075h + 0.925h * Pow4(1.0h - facing_) * (1.0h - facing_));
                // From within, the pane shows the dark cabin rather than the sky.
                half outside = side > 0.0h ? 1.0h : 0.18h;
                half3 seen = CarMirror(input.positionWS, normalWS, inputData.viewDirectionWS, 0.03h, away, inputData.normalizedScreenSpaceUV) * dim;

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = half3(0.5h, 0.5h, 0.5h);
                surface.smoothness = CarSoftened(0.95h, face);
                surface.occlusion = 1.0h;
                surface.alpha = 1.0h;
                BRDFData gloss, coat;
                InitializeBRDFData(surface, gloss);
                coat = CreateClearCoatBRDFData(surface, gloss);
                half4 mask = half4(1.0h, 1.0h, 1.0h, 1.0h);
                AmbientOcclusionFactor shade;
                shade.directAmbientOcclusion = shade.indirectAmbientOcclusion = 1.0h;
                BRDFData plain = gloss;
                plain.specular = half3(0.0h, 0.0h, 0.0h);
                BRDFData bare = gloss;
                bare.diffuse = half3(0.0h, 0.0h, 0.0h);
                Light sun = GetMainLight(inputData, mask, shade);
                half3 shine = LightingPhysicallyBased(bare, coat, sun, normalWS, inputData.viewDirectionWS, 0.0h, false);
                // What lies on the pane is lit from both sides of it.
                half3 lay = inputData.bakedGI * dim + sun.color * (sun.distanceAttenuation * sun.shadowAttenuation * (0.25h + 0.75h * saturate(dot(face, sun.direction))) * 0.8h);
            #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light other = GetAdditionalLight(lightIndex, inputData, mask, shade);
                    shine += LightingPhysicallyBased(bare, coat, other, normalWS, inputData.viewDirectionWS, 0.0h, false);
                    lay += other.color * (other.distanceAttenuation * other.shadowAttenuation * (0.3h + 0.7h * saturate(dot(face, other.direction))) * 0.6h);
                LIGHT_LOOP_END
            #endif
                half through = dot(tint, half3(0.3h, 0.5h, 0.2h));
                // The eye behind the pane is used to its tint.
                if (side < 0.0h) through = sqrt(through);
                half3 colour = seen * (mirrors * outside) + shine;
                half alpha = 1.0h - through * (1.0h - mirrors * outside);
                // The tint of the glass itself, where light falls through it.
                colour += tint * lay * (0.035h * open);
                half on = saturate(white + film);
                half3 stuff = lerp(half3(0.17h, 0.145h, 0.11h), half3(0.62h, 0.66h, 0.65h), white / max(0.001h, white + film));
                colour = lerp(colour, stuff * lay, on);
                alpha = lerp(alpha, 1.0h, on);
                half burn = lamp && !CarLampBroken(light, at) ? CarLamp(light) : 0.0h;
                colour += half3(1.0h, 0.9h, 0.72h) * (burn * 0.22h);
                colour = half3(AfterfallThroughAir(colour / max(alpha, 0.02h), input.positionWS, InitializeInputDataFog(float4(input.positionWS, 1.0), input.more.y), input.positionCS.xy)) * alpha;
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
