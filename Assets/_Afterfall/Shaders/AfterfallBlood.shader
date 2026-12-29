// Spilt blood. Splashes, runs and pools are thin boxes laid over a surface; every pixel asks the depth texture what is
// drawn there and takes the stain if that lies inside the box and faces its way, so blood follows the ground without
// floating over it or fighting with it. Drops in the air are small quads turned to the eye. BloodEffects.cs fills one mesh
// with both; BloodAtlas has the shapes. Without a depth texture (_Flat 1) a stain is a sheet laid on the surface.
Shader "Afterfall/Blood"
{
    Properties
    {
        _Shapes("Slope, thickness, how far inside", 2D) = "black" {}
        _Flat("No depth texture", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _DepthTest("Depth test", Float) = 8
        [Enum(UnityEngine.Rendering.CompareFunction)] _People("Beside the mark of people", Float) = 8
    }

    SubShader
    {
        // After the solid world, before the mist and everything transparent.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Blood"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest [_DepthTest]
            // What is spilt on the ground is not painted over the hand that lies in it: people leave a mark (AfterfallCharacter.shader).
            Stencil
            {
                Ref 1
                ReadMask 1
                Comp [_People]
            }
            // The far side of a box is there even with the eye inside it.
            Cull Front
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex BloodVertex
            #pragma fragment BloodFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #define _SPECULAR_SETUP 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AfterfallDrawn.hlsl"
            #include "AfterfallRooms.hlsl"
            #include "AfterfallAir.hlsl"

            TEXTURE2D(_Shapes);
            SAMPLER(sampler_Shapes);

            CBUFFER_START(UnityPerMaterial)
                float _Flat;
                float _DepthTest;
                float _People;
            CBUFFER_END

            // Metres: how far below its surface a stain still lies on what falls away there, and over how much it ends above and below.
            static const float Below = 0.11, Ends = 0.013;
            // The ground is drawn the coarser the farther it is: by so much more a stain reaches with every metre beyond the first four.
            static const float Coarser = 0.0025;

            struct Attributes
            {
                float3 corner : POSITION;   // -1 or 1 along each axis of the box
                float4 middle : TEXCOORD0;  // object space; half the length
                float4 along : TEXCOORD1;   // the way it runs; half the width
                float4 normal : TEXCOORD2;  // of the surface; how far over it the stain reaches (StainReach.cs), 0 for a drop in the air
                float4 kind : TEXCOORD3;    // cell of the sheet, where its edge lies, how dry, how much is left
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 corner : TEXCOORD1;
                nointerpolation float4 middle : TEXCOORD2;
                nointerpolation float4 along : TEXCOORD3;
                nointerpolation float4 normal : TEXCOORD4;
                nointerpolation float4 kind : TEXCOORD5;
                nointerpolation float below : TEXCOORD6;
            };

            Varyings BloodVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 middle = TransformObjectToWorld(input.middle.xyz);
                float3 along = input.along.xyz, normal = input.normal.xyz;
                float3 positionWS;
                float over = input.normal.w, below = Below;
                if (input.normal.w <= 0.0)
                {
                    // A drop: stretched along its flight, its broad side to the eye.
                    normal = normalize(_WorldSpaceCameraPos - middle);
                    float3 side = normalize(cross(normal, along) + 1e-4);
                    positionWS = middle + along * (input.corner.x * input.middle.w) + side * (input.corner.y * input.along.w);
                }
                else
                {
                    float3 across = cross(normal, along);
                    float coarse = Coarser * max(distance(middle, _WorldSpaceCameraPos) - 4.0, 0.0);
                    over += coarse;
                    below += coarse;
                    float up = _Flat > 0.5 ? 0.008 : input.corner.z > 0.0 ? over : -below;
                    positionWS = middle + along * (input.corner.x * input.middle.w) + across * (input.corner.y * input.along.w) + normal * up;
                }
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.corner = input.corner.xy;
                output.middle = float4(middle, input.middle.w);
                output.along = input.along;
                output.normal = float4(normal, over);
                output.below = below;
                output.kind = input.kind;
                return output;
            }

            half4 BloodFragment(Varyings input) : SV_Target0
            {
                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS);
                bool drop = input.normal.w <= 0.0;
                float3 positionWS = input.positionWS;
                half3 surface = input.normal.xyz, normalWS;
                half alpha, thick;

                // What is drawn here, and which way it faces.
                float3 seen = input.positionWS, facing = surface;
                if (_Flat < 0.5) facing = AfterfallDrawnFacing(screen, seen);
                float3 from = seen - input.middle.xyz;
                float3 across = cross(input.normal.xyz, input.along.xyz);
                float2 at = float2(dot(from, input.along.xyz) / input.middle.w, dot(from, across) / max(input.along.w, 1e-4));

                if (drop)
                {
                    float r = dot(input.corner, input.corner);
                    float gap = dot(positionWS - seen, normalize(_WorldSpaceCameraPos - positionWS));
                    clip(min(1.0 - r, _Flat > 0.5 ? 1.0 : gap));
                    alpha = saturate((1.0 - r) * 4.0);
                    thick = 1.0h - r * 0.6h;
                    normalWS = normalize(surface * (1.2 - r) + input.along.xyz * input.corner.x + normalize(cross(surface, input.along.xyz) + 1e-4) * input.corner.y);
                }
                else
                {
                    // How far within its reach, from above and from below.
                    float off = dot(from, input.normal.xyz), within = _Flat > 0.5 ? Ends : min(input.normal.w - off, off + input.below);
                    clip(min(1.0 - max(abs(at.x), abs(at.y)), within));
                    float row = floor((input.kind.x + 0.5) / 4.0);
                    float2 cell = float2(floor(input.kind.x + 0.5) - row * 4.0, row);
                    // The mip level by the distance: neighbouring pixels may lie on different things.
                    float texels = distance(positionWS, _WorldSpaceCameraPos) * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y) * 128.0 / max(min(input.middle.w, input.along.w), 1e-3);
                    half4 shape = SAMPLE_TEXTURE2D_LOD(_Shapes, sampler_Shapes, (cell + at * 0.5 + 0.5) * 0.25, clamp(log2(max(texels, 1.0)) * 0.85, 0.0, 5.0));
                    half soft = clamp(texels * 0.012, 0.035, 0.3);
                    alpha = smoothstep(input.kind.y - soft, input.kind.y + soft, shape.a);
                    thick = shape.b * saturate((shape.a - input.kind.y) * 5.0 + 0.35);
                    // Nothing on what turns away from the surface (a shoe, the edge of a kerb) or stands above it.
                    if (_Flat < 0.5)
                    {
                        half turned = abs(dot(facing, input.normal.xyz));
                        alpha *= smoothstep(0.35h, 0.6h, turned) * half(saturate(within / Ends));
                    }
                    half2 slope = shape.rg * 2.0h - 1.0h;
                    normalWS = normalize(surface + (half3)(input.along.xyz * slope.x + across * slope.y) * 0.8h);
                    positionWS = seen;
                }
                clip(alpha - 0.004);

                // Thin blood is red, deep blood nearly black; it browns from the rim inwards and dulls well before that.
                half age = input.kind.z;
                half dry = saturate(age * 1.7h - thick * 0.7h);
                half wet = saturate(1.0h - age * 2.6h) * saturate(thick * 1.6h);
                half3 fresh = lerp(half3(0.112h, 0.005h, 0.0042h), half3(0.026h, 0.0013h, 0.0013h), thick);
                half3 old = lerp(half3(0.056h, 0.019h, 0.0115h), half3(0.0165h, 0.0066h, 0.005h), thick);
                half3 albedo = lerp(fresh, old, dry);
                alpha *= lerp(0.72h, 0.96h, thick) * input.kind.w;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.alpha = 1.0h;
                surfaceData.specular = half3(0.02h, 0.0048h, 0.004h) * wet;
                surfaceData.smoothness = lerp(0.1h, 0.84h, wet);
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                // The sky's light is added below: its shine on a wet surface would be white.
                surfaceData.occlusion = 0.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
            #endif
                inputData.normalizedScreenSpaceUV = screen;
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);
                half3 lit = UniversalFragmentPBR(inputData, surfaceData).rgb;

                half3 around = AfterfallStreetAmbient(SampleSH(normalWS), positionWS, surface, normalWS);
                // In a room it has the room's light, like the floor it lies on.
                half open = 1.0h;
                AfterfallRoomAmbient(positionWS, surface, normalWS, around, open);
                half rim = pow(1.0h - saturate(dot(normalWS, inputData.viewDirectionWS)), 5.0h);
                half3 mirrored = GlossyEnvironmentReflection(reflect(-inputData.viewDirectionWS, normalWS), positionWS, 0.16h, 1.0h, screen);
                lit += (albedo * around + min(mirrored, 1.2h) * half3(0.5h, 0.11h, 0.09h) * (wet * (0.022h + 0.045h * rim))) * open;

                float fogFactor = ComputeFogFactor(TransformWorldToHClip(positionWS).z);
                return half4(AfterfallThroughAir(lit, positionWS, InitializeInputDataFog(float4(positionWS, 1.0), fogFactor), input.positionCS.xy), alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
