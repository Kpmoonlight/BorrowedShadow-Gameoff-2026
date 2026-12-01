// Camera filter: a soft bloom (bright things glow and bleed a little), then a warm, cosy grade:
// warmer white balance, violet-tinted shadows, golden highlights, gentle contrast, lifted blacks, vignette.
Shader "Hidden/BorrowedShadow/SoftGlow"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;

    half _Threshold;
    half _Knee;
    half _Intensity;

    half4 _WhiteBalance;   // rgb multiplier
    half4 _ShadowTint;     // rgb tint, a = strength
    half4 _HighlightTint;  // rgb tint, a = strength
    half _Contrast;
    half4 _Lift;           // rgb colour of the lifted blacks, a = amount
    half _Saturation;
    half4 _VignetteColor;  // rgb colour, a = strength

    half3 Sample4(float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-d, -d, d, d);
        half3 s = tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb
                + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb;
        return s * 0.25;
    }

    half4 FragPrefilter(v2f_img i) : SV_Target
    {
        half3 c = Sample4(i.uv, 1);
        half br = max(c.r, max(c.g, c.b));
        half soft = clamp(br - _Threshold + _Knee, 0, 2 * _Knee);
        soft = soft * soft / (4 * _Knee + 1e-4);
        half w = max(soft, br - _Threshold) / max(br, 1e-4);
        return half4(c * w, 1);
    }

    half4 FragDown(v2f_img i) : SV_Target
    {
        return half4(Sample4(i.uv, 1), 1);
    }

    half4 FragUp(v2f_img i) : SV_Target
    {
        return half4(Sample4(i.uv, 0.5), 1);
    }

    half3 Grade(half3 c)
    {
        c *= _WhiteBalance.rgb;
        half l = dot(c, half3(0.299, 0.587, 0.114));
        c = lerp(c, c * _ShadowTint.rgb, (1 - saturate(l * 1.8)) * _ShadowTint.a);
        c = lerp(c, c * _HighlightTint.rgb, saturate((l - 0.45) * 1.8) * _HighlightTint.a);
        c = (c - 0.5) * _Contrast + 0.5;
        c = c * (1 - _Lift.a) + _Lift.rgb * _Lift.a;
        l = dot(c, half3(0.299, 0.587, 0.114));
        c = lerp(l.xxx, c, _Saturation);
        return saturate(c);
    }

    half4 FragCombine(v2f_img i) : SV_Target
    {
        half4 base = tex2D(_MainTex, i.uv);
        half3 c = base.rgb + tex2D(_BloomTex, i.uv).rgb * _Intensity;
        c = Grade(c);
        float2 d = (i.uv - 0.5) * float2(1.15, 1.0);
        half v = saturate(dot(d, d) * 2.2);
        c = lerp(c, c * _VignetteColor.rgb, v * _VignetteColor.a);
        return half4(c, base.a);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass // 0 prefilter
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragPrefilter
            ENDCG
        }
        Pass // 1 downsample
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragDown
            ENDCG
        }
        Pass // 2 upsample, added onto the larger level
        {
            Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragUp
            ENDCG
        }
        Pass // 3 combine + grade
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragCombine
            ENDCG
        }
    }
}
