// Copies an authored ground material into a slice of the ground's texture arrays (GroundSurfaces.cs): its colour with
// one smoothness, or its slope with the brightness of the stone as its height.
Shader "Hidden/Afterfall/GroundSlice"
{
    Properties
    {
        _MainTex("Colour", 2D) = "white" {}
        _Bump("Normal", 2D) = "bump" {}
        _Smoothness("Smoothness", Float) = 0.1
    }
    SubShader
    {
        ZTest Always ZWrite Off Cull Off

        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Bump;
        float _Smoothness;
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Colour
            float4 Colour(v2f_img i) : SV_Target { return float4(tex2D(_MainTex, i.uv).rgb, _Smoothness); }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Relief
            float4 Relief(v2f_img i) : SV_Target
            {
                float3 n = UnpackNormal(tex2D(_Bump, i.uv));
                float bright = LinearRgbToLuminance(tex2D(_MainTex, i.uv).rgb), mean = LinearRgbToLuminance(tex2Dlod(_MainTex, float4(i.uv, 0, 12)).rgb);
                return float4(n.xy * 0.5 + 0.5, saturate(bright / max(mean, 0.001) * 0.6 - 0.1), 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
