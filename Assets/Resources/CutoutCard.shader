// A paper cut-out that only throws a shadow (the title card and the kid on the title page): alpha-tested,
// with a shadow caster pass so the lamp casts its exact outline onto the wall.
Shader "BorrowedShadow/Cutout Card"
{
    Properties
    {
        _MainTex ("Cut-out (alpha)", 2D) = "white" {}
        _Cutoff ("Alpha cut-off", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert alphatest:_Cutoff addshadow
        sampler2D _MainTex;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex);
            o.Albedo = c.rgb;
            o.Alpha = c.a;
        }
        ENDCG
    }
}
