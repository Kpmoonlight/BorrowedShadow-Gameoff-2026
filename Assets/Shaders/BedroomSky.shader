Shader "BorrowedShadow/Sky Picture"
{
    Properties { _Color ("Sky", Color) = (0.54,0.73,0.84,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            struct vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            fixed4 _Color;
            varyings vert(vertex v) { varyings o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; return o; }
            fixed4 frag(varyings i) : SV_Target
            {
                float2 p=i.uv;
                float3 sky=lerp(float3(0.94,0.78,0.60),_Color.rgb,smoothstep(0.15,0.96,p.y));
                float2 sunAt = float2(0.54 - 0.29 * _WorldSpaceLightPos0.x,
                                       0.55 + 0.30 * _WorldSpaceLightPos0.y);
                float sunDist = length((p - sunAt) * float2(0.79,1));
                sky += (1 - smoothstep(0.025,0.23,sunDist)) * float3(0.12,0.075,0.018);
                sky = lerp(sky,float3(0.99,0.89,0.67),1-smoothstep(0.040,0.046,sunDist));
                float ridge=0.34+0.07*sin(p.x*5.2)+0.052*sin(p.x*16+2);
                sky=lerp(sky,float3(0.51,0.59,0.68),1-smoothstep(ridge,ridge+0.012,p.y));
                float bank=0.24+0.053*sin(8*p.x)+0.022*cos(24*p.x);
                sky=lerp(sky,float3(0.68,0.73,0.71),1-smoothstep(bank,bank+0.013,p.y));
                float low=0.095+0.043*sin(p.x*8-1);
                // Irregular groups of firs along the closest ridge.
                float tree = p.x * 23;
                float tip = 1 - abs(frac(tree) * 2 - 1);
                float height = 0.013 + 0.044 * frac(sin(floor(tree) * 17.13) * 754.31);
                low += tip * height;
                sky=lerp(sky,float3(0.33,0.46,0.47),1-smoothstep(low,low+0.009,p.y));
                // Slight waviness and a broad, broken reflection in the old glazing.
                float ripple = sin(p.y * 24 + 1.5 * sin(p.x * 11)) * .006;
                float diagonal = p.x + .37 * p.y + ripple;
                float reflection = 1 - smoothstep(.012,.065, abs(diagonal - .33));
                reflection += .40 * (1 - smoothstep(.006,.024, abs(diagonal - .42)));
                sky = lerp(sky, float3(.97,.91,.77), reflection * .13);
                float2 border = min(p, 1 - p);
                sky *= .87 + .13 * smoothstep(0, .035, min(border.x, border.y));
                return fixed4(sky*lerp(float3(1,1,1),_LightColor0.rgb,0.40),1);
            }
            ENDCG
        }
    }
}
