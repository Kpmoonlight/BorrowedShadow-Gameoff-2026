// The title desk in perspective: a flat picture of the desk top laid onto a screen-space quad with
// perspective-correct texturing (texcoords carry q, the fragment divides by it).
Shader "Hidden/BorrowedShadow/Projected Quad"
{
    Properties { _MainTex ("Desk top", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Overlay" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct appdata { float4 vertex : POSITION; float3 uvq : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 uvq : TEXCOORD0; float4 color : COLOR; };
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uvq = v.uvq; o.color = v.color; return o; }
            fixed4 frag(v2f i) : SV_Target { return tex2D(_MainTex, i.uvq.xy / i.uvq.z) * i.color; }
            ENDCG
        }
    }
}
