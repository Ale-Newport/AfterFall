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
                half3 more : TEXCOORD5; // bare, fog, figure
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
                output.more = half3(input.kind.w, half(ComputeFogFactor(output.positionCS.z)), input.kind.z);
                output.kind = input.kind.xy;
                return output;
            }

            // One set of cracks running out from a point: so many of them, how far they stray, how wide and how long they are;
            // with rings, pieces of a second kind join them near the middle.
            half GlassCracks(float r, float turn, float stray, float seed, float spokes, float wander, float thick, float reach, float grain, bool rings)
            {
                float bent = turn * spokes + stray * wander, n = fmod(floor(bent) + spokes, spokes);
                float thin = lerp(thick, thick * 0.25, saturate(r / reach)), wide = thin + grain * 0.55;
                // How far off the crack lies is measured in the picture: where it bends, the way round the star says nothing about that.
                // The steepest is where the turns end and begin again.
                float steep = min(length(float2(ddx(bent), ddy(bent))) / grain, 4.0 * spokes / (TWO_PI * max(r, 1e-4)));
                int3 which = int3((int)n, 7, (int)seed);
                half crack = half(smoothstep(wide, wide * 0.3, abs(frac(bent) - 0.5) / max(steep, 1e-3))) * step(half(r), half(reach * (0.45 + 0.75 * CarHash(which)))) * half(0.5 + 0.5 * CarHash(which + int3(0, 10, 0)));
                if (rings)
                {
                    float ring = r * 24.0 + CarHash(which + int3(0, 2, 0)) * 1.9 + stray * 0.4, k = floor(ring);
                    half there = step(CarHash(which + int3(0, 6 + (int)k * 31, 0)), 0.62) * step(half(r), half(reach * 0.4));
                    crack = max(crack, half(smoothstep(wide * 24.0, wide * 7.0, abs(ring - k - 0.5))) * there * 0.8h);
                }
                // Finer than a pixel they are drawn as wide as one, and so much the fainter.
                return crack * half(saturate(1.5 * thin / wide));
            }

            // Where something struck the screen.
            half GlassStar(float2 d, float seed, half reach, float grain)
            {
                float r = length(d), turn = atan2(d.y, d.x) / TWO_PI + 0.5;
                float stray = CarNoise(float3(d * 9.0, seed)) - 0.5, jag = (CarNoise(float3(d * 47.0, seed)) - 0.5) * 0.2;
                half cracks = GlassCracks(r, turn, stray + jag, seed, 17.0, 0.7, 0.0007, reach, grain, true);
                cracks = max(cracks, GlassCracks(r, turn, stray + jag, seed + 3.0, 41.0, 1.1, 0.0005, reach * 0.34, grain, false));
                return max(cracks, half(smoothstep(0.022, 0.004, r) * (0.45 + 0.35 * CarNoise(float3(d * 260.0, seed)))));
            }

            // What a drop on the pane shows: whatever the picture of the frame before has in that direction beyond the cabin, else the
            // street and the sky.
            half3 CarBeyond(half3 way, float3 positionWS, float2 screen)
            {
                half3 sky = GlossyEnvironmentReflection(normalize(half3(way.x, max(way.y, 0.03h), way.z)), positionWS, 0.12h, 1.0h, screen);
                half3 beyond = lerp(CarGround(-way.y, SampleSH(half3(0.0h, 1.0h, 0.0h)) + CarStreet(positionWS)), sky, smoothstep(-0.05h, 0.09h, way.y));
                UNITY_BRANCH
                if (_AfterfallSeenSize.z > 0.5)
                {
                    float3 at = AfterfallSeenAt(_WorldSpaceCameraPos + way * 40.0);
                    float rim = min(min(at.x, 1.0 - at.x), min(at.y, 1.0 - at.y));
                    half4 seen = half4(SAMPLE_TEXTURE2D_LOD(_AfterfallSeen, sampler_LinearClamp, saturate(at.xy), 0.0));
                    beyond = lerp(beyond, min(seen.rgb, 24.0h), half(saturate(rim * 14.0)) * (seen.a <= 0.0h || seen.a > 3.0h ? 1.0h : 0.0h));
                }
                return beyond;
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
                bool screen = light == CAR_SCREEN;
                half3 tint = screen ? half3(0.42h, 0.5h, 0.47h) : input.color.rgb * input.color.rgb;
                float2 plane;
                half3 right, up;
                CarPlane(at, normalOS, plane, right, up);
                float wiped = -1.0, swing = 0.0;
                if (screen)
                {
                    // However flat it lies, drops run down it; and it knows where its wipers pass (CarWipers.Tell).
                    half rise = max(input.more.z, 0.2h);
                    up = half3(0.0h, rise, -sqrt(1.0h - rise * rise));
                    right = half3(1.0h, 0.0h, 0.0h);
                    plane = float2(at.x, at.y / rise);
                    wiped = CarWiped(at.xy, input.color.rgb, rise, swing);
                }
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
                else if (screen && CarScreen() > 0u)
                {
                    float3 seed = CarSeed();
                    float2 middle = float2(0.12 + 0.045 * (seed.x - 50.0) / 7.31, 1.12 / max(input.more.z, 0.2h));
                    // Measured along the pane, however far it lies back.
                    white = GlassStar(plane - middle, seed.x, CarScreen() > 1u ? 0.75h : 0.34h, float(grain));
                    if (CarScreen() > 1u)
                    {
                        // Safety glass that has given everywhere: thousands of crumbs held by the film.
                        float2 g = plane * float2(95.0, 80.0);
                        int2 cell = int2(floor(g)), own = cell;
                        float first = 9.0, second = 9.0;
                        for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                        {
                            int2 c = cell + int2(x, y);
                            float2 d = float2(c) + 0.15 + 0.7 * float2(CarHash(int3(c, 1)), CarHash(int3(c, 2))) - g;
                            float r = length(d);
                            if (r < first) { second = first; first = r; own = c; }
                            else second = min(second, r);
                        }
                        half crumbs = half(smoothstep(0.16, 0.03, second - first)) * half(saturate(1.6 - grain * 260.0));
                        half spread = smoothstep(0.38h, 0.6h, half(CarNoise(at * 3.2 + seed)));
                        white = max(white, max(crumbs * 0.5h, 0.17h + 0.1h * half(CarHash(int3(own, 3)))) * spread);
                        bent = normalize(bent + (right * half(CarHash(int3(own, 1)) - 0.5) + up * half(CarHash(int3(own, 2)) - 0.5)) * 0.35h * spread);
                    }
                }
                else if (light == CAR_SHARDS)
                {
                    // What still stands in the frame: clear, and white where it broke. The mesh tells how far off its two broken edges are, in tenths of a metre.
                    float off = min(input.color.r, input.color.g) * 0.1, wide = 0.0035 + grain * 0.55;
                    white = 0.05h + 0.75h * half(smoothstep(wide, wide * 0.25, off) * saturate(1.5 * 0.0035 / wide));
                    tint = half3(0.66h, 0.76h, 0.72h);
                }

                // Dust and the splashes of the road, thicker towards the edges a wiper never reaches.
                half dirt = CarDirt();
                half film = dirt * (0.09h + 0.3h * half(CarNoise(at * 5.0 + CarSeed())) * half(CarNoise(at * 23.0))) * lerp(1.0h, 0.4h, half(_AfterfallWet));
                film = saturate(film * (wiped < 0.0 ? 1.0h : 0.3h) + input.more.x * 0.2h);

                half wet = 0.0h;
                half3 lens = half3(0.0h, 0.0h, 0.0h);
                UNITY_BRANCH
                if (_AfterfallWet > 0.002 && grain < 0.005)
                {
                    wet = half(_AfterfallWet) * AfterfallExposure(input.positionWS + face * 0.12);
                    // Behind a blade the pane is clear, and fills again until the next one passes: with other drops each time.
                    bool cleared = wiped >= 0.0 && CarWiping();
                    if (cleared) wet *= half(saturate(wiped * 0.6) * _AfterfallWipers) + 1.0h - half(_AfterfallWipers);
                    // Never so many that the driver sees only drops.
                    if (side < 0.0h) wet *= 0.7h;
                    half2 bend;
                    cover = CarBeads(plane * 1.4 + (cleared ? floor(frac(swing * 0.173) * 64.0) : 0.0), saturate(1.0h - abs(normalOS.y) * 0.5h), wet, bend) * half(saturate(2.0 - grain * 600.0));
                    bent = normalize(bent + (right * bend.x + up * bend.y) * cover);
                    lens = right * bend.x + up * bend.y;
                }

                half3 normalWS = half3(NormalizeNormalPerPixel(TransformObjectToWorldNormal(bent))) * side;
                face *= side;
                InputData inputData = CarInput(input.positionWS, input.positionCS, normalWS);
                half open = input.color.a;
                half dim = 1.0h;
                inputData.bakedGI = AfterfallStreetAmbient(inputData.bakedGI, input.positionWS, face, normalWS);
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
                half3 falls = half3(0.0h, 0.0h, 0.0h);
            #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light other = GetAdditionalLight(lightIndex, inputData, mask, shade);
                    shine += LightingPhysicallyBased(bare, coat, other, normalWS, inputData.viewDirectionWS, 0.0h, false);
                    falls += other.color * (other.distanceAttenuation * other.shadowAttenuation * (0.3h + 0.7h * saturate(dot(face, other.direction))) * 0.6h);
                LIGHT_LOOP_END
            #endif
                lay += AfterfallEased(falls, inputData.bakedGI);
                half through = dot(tint, half3(0.3h, 0.5h, 0.2h));
                // From within, a drop is a small lens: it shows the road and the sky upside down, and catches the lamps ahead.
                bool within = side < 0.0h && cover > 0.0h;
                half3 through_ = half3(0.0h, 0.0h, 1.0h), drop = half3(0.0h, 0.0h, 0.0h);
                if (within)
                {
                    through_ = normalize(-inputData.viewDirectionWS - half3(TransformObjectToWorldDir(lens, false)) * 1.5h);
                    drop = CarBeyond(through_, input.positionWS, inputData.normalizedScreenSpaceUV);
                    // Towards its rim hardly any light comes through.
                    drop *= 1.0h - 0.75h * smoothstep(0.35h, 0.85h, length(lens));
                    drop += sun.color * (pow(saturate(dot(through_, sun.direction)), 24.0h) * 0.5h);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint lamps = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lamps)
                        Light other = GetAdditionalLight(lightIndex, inputData, mask, shade);
                        drop += other.color * (other.distanceAttenuation * pow(saturate(dot(through_, other.direction)), 40.0h));
                    LIGHT_LOOP_END
                #endif
                }
                // The eye behind the pane is used to its tint.
                if (side < 0.0h) through = sqrt(through);
                half3 colour = seen * (mirrors * outside) + shine;
                half alpha = 1.0h - through * (1.0h - mirrors * outside);
                // The tint of the glass itself, where light falls through it.
                colour += tint * lay * (0.035h * open);
                if (within)
                {
                    colour = lerp(colour, drop, cover * 0.85h);
                    alpha = lerp(alpha, 1.0h, cover * 0.85h);
                }
                half on = saturate(white + film);
                half3 stuff = lerp(half3(0.17h, 0.145h, 0.11h), half3(0.5h, 0.54h, 0.54h), white / max(0.001h, white + film));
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
