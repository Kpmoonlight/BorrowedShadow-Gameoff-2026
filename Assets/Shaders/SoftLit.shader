// Soft, painterly lighting for the room: light wraps around the forms (no hard black terminator),
// the shaded side keeps a little warm colour, and edges catch a gentle rim of light.
Shader "BorrowedShadow/SoftLit"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _MainTex ("Texture", 2D) = "white" {}
        _Wrap ("Light wrap", Range(0, 1)) = 0.55
        _ShadeColor ("Colour in the shade", Color) = (0.62, 0.5, 0.62, 1)
        _ShadeAmount ("Shade colour amount", Range(0, 1)) = 0.22
        _RimColor ("Rim light", Color) = (1, 0.88, 0.7, 1)
        _RimPower ("Rim power", Range(0.5, 8)) = 3
        _RimStrength ("Rim strength", Range(0, 1)) = 0.22
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf SoftWrap fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Wrap;
        fixed4 _ShadeColor;
        half _ShadeAmount;
        fixed4 _RimColor;
        half _RimPower;
        half _RimStrength;

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
        };

        half4 LightingSoftWrap(SurfaceOutput s, half3 lightDir, half atten)
        {
            half ndl = dot(s.Normal, lightDir);
            half diff = saturate((ndl + _Wrap) / (1 + _Wrap));
            half lit = diff * atten;
            // where the light does not reach, drift toward a soft warm-violet instead of grey
            half3 shade = s.Albedo * _ShadeColor.rgb * _ShadeAmount * (1 - lit);
            half3 c = s.Albedo * _LightColor0.rgb * lit + shade * _LightColor0.rgb;
            return half4(c, s.Alpha);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            half rim = 1 - saturate(dot(normalize(IN.viewDir), o.Normal));
            o.Emission = _RimColor.rgb * c.rgb * pow(rim, _RimPower) * _RimStrength;
            o.Alpha = c.a;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
