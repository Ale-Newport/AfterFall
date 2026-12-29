// Falling rain (WeatherView.cs): thin streaks in tiles round the camera. The mesh holds the middle line of each blade and
// which way it is wide, so that a drop falling past the camera stays a hair's breadth and fades instead of being a grey beam.
// None falls below a roof (RoofMap.cs), so that it is seen through the windows of a dry room.
Shader "Afterfall/Rain"
{
    Properties
    {
        _Tint("Colour and strength", Color) = (1, 1, 1, 0.5)
        [NoScaleOffset] _Streak("A streak: its tail up", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END

            TEXTURE2D(_Streak);
            SAMPLER(sampler_Streak);

            float4 _AfterfallOrigin;            // the world point at Unity's origin
            float4 _AfterfallRoofRect;          // as in AfterfallWet.hlsl; w = 0: no map
            TEXTURE2D_FLOAT(_AfterfallRoofMap); // the height of whatever covers each square metre

            // 0 where any of the four square metres round a point is covered above it: nothing falls inside a wall.
            half Open(float3 at)
            {
                float2 p = (at.xz + _AfterfallOrigin.xz - _AfterfallRoofRect.xy) * _AfterfallRoofRect.z - 0.5;
                if (_AfterfallRoofRect.w < 1.0 || any(p < 0.0) || any(p >= _AfterfallRoofRect.w - 1.0)) return 1.0h;
                int2 c = int2(p);
                float roof = max(max(LOAD_TEXTURE2D_LOD(_AfterfallRoofMap, c, 0).r, LOAD_TEXTURE2D_LOD(_AfterfallRoofMap, c + int2(1, 0), 0).r),
                    max(LOAD_TEXTURE2D_LOD(_AfterfallRoofMap, c + int2(0, 1), 0).r, LOAD_TEXTURE2D_LOD(_AfterfallRoofMap, c + int2(1, 1), 0).r));
                return roof > at.y ? 0.0h : 1.0h;
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 side : NORMAL; // from the middle line to this edge, metres
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fog : TEXCOORD1;
                half open : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                float3 at = TransformObjectToWorld(input.positionOS.xyz);
                // The tail knows only that its head hangs up to 1.3 m below it (WeatherView): none reaches in through a ceiling.
                output.open = Open(at - float3(0.0, input.uv.y * 1.3, 0.0));
                // Nearer than five metres it takes up no more of the view than it does there; under a roof it has no width, and costs none of it.
                at += input.side * (output.open * min(1.0, distance(at, _WorldSpaceCameraPos) / 5.0));
                output.positionCS = TransformWorldToHClip(at);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half4 colour = _Tint;
                colour.a *= input.open;
                colour.a *= SAMPLE_TEXTURE2D(_Streak, sampler_Streak, input.uv).a * (half)smoothstep(0.8, 2.6, input.positionCS.w);
                colour.rgb = MixFog(colour.rgb, input.fog);
                return colour;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
