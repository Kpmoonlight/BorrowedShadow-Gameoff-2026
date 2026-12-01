// The shadow kid while it slips into the goal: an ordinary sprite, except that everything below the opening's
// lower edge (inside the opening's width) is cut away, so the kid seems to drop behind the wallpaper's lip.
// _ClipLine: a point (xy) and an upward normal (zw) of the lip, in world space; _ClipSpan: x from .. x to.
// _Warm: amber mixed into the lit side of the silhouette (the eyes keep their colour via _WarmMask = 0).
Shader "BorrowedShadow/Kid Clip"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _ClipLine ("Lip point (xy) and up normal (zw)", Vector) = (0, -1000, 0, 1)
        _ClipSpan ("Lip from x, to x", Vector) = (-1000, 1000, 0, 0)
        _ClipOn ("Clip on", Float) = 0
        _Warm ("Warm light (rgb) and amount (a)", Color) = (1, 0.75, 0.4, 0)
        _WarmFrom ("Light comes from x", Float) = 0
        _WarmMask ("Warm on this part", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _ClipLine, _ClipSpan, _Warm;
            float _ClipOn, _WarmFrom, _WarmMask;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float2 world : TEXCOORD1; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                if (_ClipOn > 0.5 && i.world.x > _ClipSpan.x && i.world.x < _ClipSpan.y
                    && dot(i.world - _ClipLine.xy, _ClipLine.zw) < 0) discard;
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                // Warm light on the side facing the opening: a mix, since black times orange is still black.
                float side = saturate(1 - abs(i.world.x - _WarmFrom) * 1.6);
                c.rgb = lerp(c.rgb, _Warm.rgb * 0.55, _Warm.a * side * _WarmMask);
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
