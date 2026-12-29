// Clouds with a body (SmokeClouds.cs): the smoke of a bomb and the fireball of a blast. A box is drawn round each at half
// size before anything transparent, and every pixel follows its ray through the cloud up to what stands in it
// (AfterfallSmoke.hlsl, AfterfallBlast.hlsl). SmokeOver.shader then lays the picture over the world; a second one says how
// far away the smoke is, for what is drawn after it (AfterfallClouds.hlsl).
Shader "Hidden/Afterfall/SmokeCloud"
{
    HLSLINCLUDE
    #pragma target 3.5
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
    #include "Assets/_Afterfall/Shaders/AfterfallAir.hlsl"
    #include "Assets/_Afterfall/Shaders/AfterfallRooms.hlsl"
    #include "Assets/_Afterfall/Shaders/AfterfallFlames.hlsl"
    #include "Assets/_Afterfall/Shaders/AfterfallSmoke.hlsl"
    #include "Assets/_Afterfall/Shaders/AfterfallBlast.hlsl"

    TEXTURE3D(_AfterfallCloudNoise);
    SAMPLER(sampler_AfterfallCloudNoise);
    #define BEAMS 75.0 // metres of air that the sun's beams come out of where nothing ends them sooner (GroundMist.BeamReach: from half of it they fade)

    TEXTURE2D(_CloudPlan);
    float4 _AfterfallFireLook; // brightness for the hour's exposure; z: colour for its grading
    float4 _CloudMiddle; // xyz, steps
    float4 _CloudState;  // smoke: reach, thickness, height, age; blast: age, size, a number of its own, ceiling
    float4 _CloudDrift;  // smoke: metres the wind has carried it; blast: metres a second; w: a number of its own
    float4 _CloudLow, _CloudHigh; // corners of the box round it, from its middle
    float4 _CloudSky, _CloudSide; // the light from above and from around; w: share of the light of the sun or the moon
    float4 _CloudWho;   // where the survivor stands, from its middle; metres round them that they fill
    float4 _CloudClose; // how deep they stand in it, how much of what is between them and the eye is taken away, whether the eye follows them, share of its height that counts for its light

    struct Attributes
    {
        float4 positionOS : POSITION;
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float3 positionWS : TEXCOORD0;
    };

    Varyings Vertex(Attributes input)
    {
        Varyings output;
        // Who stands in it sees nothing else, wherever the eye is: then the box goes round that as well.
        float3 eye = _WorldSpaceCameraPos - _CloudMiddle.xyz, low = _CloudLow.xyz, high = _CloudHigh.xyz;
        if (_CloudClose.x > 0.0)
        {
            low = min(low, eye - 0.5);
            high = max(high, eye + 0.5);
        }
        output.positionWS = _CloudMiddle.xyz + lerp(low, high, input.positionOS.xyz + 0.5);
        output.positionCS = TransformWorldToHClip(output.positionWS);
        return output;
    }

    struct Picture
    {
        float4 color : SV_Target0;
        float4 far : SV_Target1; // times how much it hides: metres along the view to its smoke, and how deep that is
    };

    // The ray of a pixel from the middle of the cloud, the stretch of it in the box, and where the solid world begins.
    void RayOf(Varyings input, out int2 pixel, out float3 eye, out float3 ray, out float near, out float far, out float solid, out float dither)
    {
        pixel = (int2)input.positionCS.xy * 2;
        ray = normalize(input.positionWS - _WorldSpaceCameraPos);
        eye = _WorldSpaceCameraPos - _CloudMiddle.xyz;
        float raw = LOAD_TEXTURE2D_X(_CameraDepthTexture, min(pixel, (int2)_CameraDepthTexture_TexelSize.zw - 1)).r;
        solid = LinearEyeDepth(raw, _ZBufferParams) / max(dot(ray, -UNITY_MATRIX_V[2].xyz), 0.05);
        float3 a = (_CloudLow.xyz - eye) / ray, b = (_CloudHigh.xyz - eye) / ray;
        near = max(max(min(a.x, b.x), min(a.y, b.y)), max(min(a.z, b.z), 0.05));
        far = min(min(max(a.x, b.x), max(a.y, b.y)), max(a.z, b.z));
        // Four pixels in a square share the work of four times the steps: SmokeOver.shader averages them again exactly.
        int2 at = (int2)input.positionCS.xy & 1;
        dither = (at.y == 0 ? (at.x == 0 ? 0.125 : 0.625) : (at.x == 0 ? 0.875 : 0.375));
    }

    // The light where most of what is seen of the cloud lies: from above, from around, from the sun, and from lamps and fires, of
    // which one gives at most `most` of its candela, however near it is.
    void LightAt(float3 at, float2 screen, float most, out float3 sky, out float3 side, out float3 sun, out float3 lamps)
    {
        sky = _CloudSky.rgb;
        side = _CloudSide.rgb;
        half4 day, burning;
        if (_RoomCount > 0 && AfterfallRoomMaps(at, day, burning))
        {
            float3 room = (lerp(side, sky, 0.45) * 1.2 + _MainLightColor.rgb * 0.07) * day.x * 0.9 + AfterfallRoomLampColour(burning.a) * (burning.x * 0.62);
            sky = room;
            side = room * 0.8;
        }
        sun = _MainLightColor.rgb * _CloudSky.w;
    #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        sun *= (MainLightRealtimeShadow(TransformWorldToShadowCoord(at)) + MainLightRealtimeShadow(TransformWorldToShadowCoord(at + float3(0.0, 1.0, 0.0)))) * 0.5;
    #endif
        lamps = float3(0.0, 0.0, 0.0);
    #if defined(_ADDITIONAL_LIGHTS) && defined(_CLUSTER_LIGHT_LOOP)
        InputData inputData = (InputData)0;
        inputData.normalizedScreenSpaceUV = screen;
        inputData.positionWS = at;
        uint pixelLightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(pixelLightCount)
            Light light = GetAdditionalLight(lightIndex, at);
            lamps += light.color * min(light.distanceAttenuation, most);
        LIGHT_LOOP_END
    #endif
    }

    Picture InTheAir(float3 color, float hidden, float3 ray, float2 away, float solid, int2 pixel)
    {
        Picture picture = (Picture)0;
        if (hidden < 0.003) return picture;
        float3 at = _WorldSpaceCameraPos + ray * away.x;
        color = AfterfallThroughHaze(color / hidden, at, ComputeFogFactor(TransformWorldToHClip(at).z));
        // Of the sun's beams only those before it: they are measured up to what stands behind, which would show in it as a dark shape.
        if (_AfterfallAirHorizon.w > 0.0) color += AfterfallBeamsAt(pixel) * saturate(away.x / clamp(solid, 0.1, BEAMS));
        picture.color = float4(color * hidden, hidden);
        picture.far = float4(away * (dot(ray, -UNITY_MATRIX_V[2].xyz) * hidden), 0.0, hidden);
        return picture;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        ZWrite Off ZTest Always Cull Front

        Pass
        {
            Name "Smoke"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Smoke
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP

            Picture Smoke(Varyings input)
            {
                int2 pixel;
                float3 eye, ray;
                float near, far, solid, dither;
                float2 away;
                RayOf(input, pixel, eye, ray, near, far, solid, dither);
                if (min(far, solid) <= near && _CloudClose.x <= 0.0) return (Picture)0;
                AfterfallCloud cloud;
                cloud.reach = _CloudState.x;
                cloud.thickness = _CloudState.y;
                cloud.height = _CloudState.z;
                cloud.age = _CloudState.w;
                cloud.seed = _CloudDrift.w;
                cloud.drift = _CloudDrift.xyz;
                cloud.sun = _MainLightPosition.xyz;
                cloud.who = _CloudWho.xyz;
                cloud.clear = _CloudWho.w;
                cloud.within = _CloudClose.x;
                cloud.veil = _CloudClose.y;
                cloud.follows = _CloudClose.z;
                cloud.light = _CloudClose.w;
                cloud.several = _CloudLow.w;
                float4 found = AfterfallCloudRay(TEXTURE3D_ARGS(_AfterfallCloudNoise, sampler_AfterfallCloudNoise), TEXTURE2D_ARGS(_CloudPlan, sampler_LinearClamp), cloud, eye, ray, near, far, solid, _CloudMiddle.w, dither, away);
                float3 at = _WorldSpaceCameraPos + ray * away.x, sky, side, sun, lamps;
                LightAt(at, (pixel + 0.5) * _CameraDepthTexture_TexelSize.xy, 1.5, sky, side, sun, lamps);
                // Lamps and fires light it from inside; however near a fire is, its light spreads through the smoke and does not
                // burn a white hole into it.
                lamps /= 1.0 + 0.3 * max(lamps.r, max(lamps.g, lamps.b));
                // Thrown about in it the light of the sky loses most of its blue, or by night the cloud would be violet round a fire.
                sky = lerp(dot(sky, float3(0.33, 0.34, 0.33)).xxx, sky, 0.3);
                side = lerp(dot(side, float3(0.33, 0.34, 0.33)).xxx, side, 0.3);
                float3 color = float3(0.545, 0.555, 0.57) * (sky * (found.x * 0.75) + side * (found.z * 0.26) + sun * (found.y * 0.42) + lamps * (found.z * 0.42));
                return InTheAir(color, 1.0 - found.w, ray, away, solid, pixel);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Blast"
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Blast
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP

            float4 _CloudBillows[AFTERFALL_BILLOWS];

            Picture Blast(Varyings input)
            {
                int2 pixel;
                float3 eye, ray;
                float near, far, solid, dither;
                float2 away;
                RayOf(input, pixel, eye, ray, near, far, solid, dither);
                if (min(far, solid) <= near) return (Picture)0;
                AfterfallBlast blast;
                blast.age = _CloudState.x;
                blast.size = _CloudState.y;
                blast.seed = _CloudState.z;
                blast.ceiling = _CloudState.w;
                blast.wind = _CloudDrift.xyz;
                blast.sun = _MainLightPosition.xyz;
                blast.who = float4(_CloudWho.xyz + float3(0.0, 1.0, 0.0), _CloudClose.z);
                float first = 1e5, last = 0.0;
                UNITY_UNROLL
                for (int i = 0; i < AFTERFALL_BILLOWS; i++)
                {
                    blast.billows[i] = _CloudBillows[i];
                    float3 o = eye - _CloudBillows[i].xyz;
                    float along = dot(o, ray), inside = along * along - dot(o, o) + _CloudBillows[i].w * _CloudBillows[i].w;
                    if (inside <= 0.0) continue;
                    inside = sqrt(inside);
                    first = min(first, -along - inside);
                    last = max(last, -along + inside);
                }
                near = max(near, first);
                far = min(min(far, last), solid);
                if (far <= near) return (Picture)0;
                // Its light is looked up once, by the way in: the whole of it is soot. The glow of its own fire climbs inside it, a
                // hand's breadth from that place at some pixels and metres from it at others: soot lets none of that through, and it
                // counts as no nearer than four metres, or it would burn a pale patch into the black smoke.
                float3 sky, side, sun, lamps;
                LightAt(_WorldSpaceCameraPos + ray * min(near + blast.size, far), (pixel + 0.5) * _CameraDepthTexture_TexelSize.xy, 0.06, sky, side, sun, lamps);
                float4 found = AfterfallBlastRay(TEXTURE3D_ARGS(_AfterfallCloudNoise, sampler_AfterfallCloudNoise), TEXTURE2D_ARGS(_CloudPlan, sampler_LinearClamp), blast, eye, ray, near, far,
                    _CloudMiddle.w, dither, sky, lamps, sun * 0.8, _AfterfallFireLook.x, _AfterfallFireLook.z, away);
                return InTheAir(found.rgb, 1.0 - found.w, ray, away, solid, pixel);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
