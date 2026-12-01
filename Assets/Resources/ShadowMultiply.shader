// Real-looking wall shadows (try-out, -realshadows): the shadow darkens what is already on the wall by
// multiplying it with the shadow colour, so the wallpaper shows through. Vertex alpha fades the soft edge
// to nothing. The stencil keeps overlapping shadows from darkening twice (one sun, one shadow depth).
Shader "BorrowedShadow/ShadowMultiply"
{
    Properties
    {
        _Color ("Shadow colour (multiplies the wall)", Color) = (0.55, 0.55, 0.7, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend DstColor Zero
            ZWrite Off
            Cull Off
            Stencil
            {
                Ref 2
                Comp NotEqual
                Pass Replace
            }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                clip(i.color.a - 0.004);
                return fixed4(lerp(fixed3(1, 1, 1), _Color.rgb, i.color.a), 1);
            }
            ENDCG
        }
    }
}
