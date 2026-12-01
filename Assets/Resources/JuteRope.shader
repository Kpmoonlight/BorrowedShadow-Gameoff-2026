// The woven cloth handle on movable furniture, as a twisted jute rope.
// Colour stays the model's own vertex colours (the artist's teal); the shader only adds plies and fibres.
// UV (set by ClothHandle): x = distance along the loop, y = distance across it, in metres.
// Vertices with x < -5 (the wooden tabs it hangs from) get only a faint grain, no rope.
Shader "BorrowedShadow/Jute Rope"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Fibre grain", 2D) = "gray" {}
        _Plies ("Plies per metre", Float) = 22
        _Twist ("Twist", Float) = 1.6
        _Depth ("Ply relief", Range(0,1)) = 0.42
        _Fibre ("Fibre contrast", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        half _Plies, _Twist, _Depth, _Fibre;
        struct Input { float2 uv_MainTex; float4 color : COLOR; };

        float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float2 uv = IN.uv_MainTex;
            float3 pigment = IN.color.rgb * _Color.rgb;
            if (uv.x > -5)
            {
                // Plies wind diagonally round the rope: a rounded ridge per ply, a dark seam between.
                float a = (uv.x + uv.y * _Twist) * _Plies;
                float across = abs(frac(a) - 0.5) * 2;                 // 0 at a ply's crest, 1 in the seam
                float ridge = sqrt(saturate(1 - across * across));
                float seam = smoothstep(0.78, 1.0, across);
                // Fibres run along each ply: stretch a grain texture along it, plus a few stray hairs.
                float along = uv.x * 0.6 - uv.y * 2.1;
                float grain = dot(tex2D(_MainTex, float2(along * 1.7, a * 0.37)).rgb, float3(0.30, 0.59, 0.11));
                float hair = step(0.985, hash(floor(float2(a * 3.0, along * 60.0))));
                float shade = lerp(1 - _Depth * 0.55, 1 + _Depth * 0.18, ridge) - seam * _Depth * 0.45;
                shade *= 1 + (grain - 0.55) * _Fibre;
                shade += hair * 0.18;
                // Dry fibre is a touch less saturated than dyed cloth.
                float lum = dot(pigment, float3(0.30, 0.59, 0.11));
                pigment = lerp(pigment, lum.xxx, 0.08) * shade;
            }
            else
            {
                float grain = dot(tex2D(_MainTex, float2(uv.x + 10, uv.y) * 4).rgb, float3(0.30, 0.59, 0.11));
                pigment *= 1 + (grain - 0.55) * 0.5 * IN.color.a;
            }
            o.Albedo = pigment;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
