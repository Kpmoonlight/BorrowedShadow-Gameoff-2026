Shader "BorrowedShadow/Bedroom Paint"
{
    Properties
    {
        _Color ("Pigment", Color) = (1,1,1,1)
        _MainTex ("Grain", 2D) = "white" {}
        _Grain ("Grain contrast", Range(0,1)) = 0.2
        [Toggle] _Plaster ("Sunlit plaster", Float) = 0
        [NoScaleOffset] _PaperPrint ("Wallpaper printing plates", 2D) = "black" {}
        [Toggle] _Woven ("Woven rug", Float) = 0
        [Toggle] _PaintedMesh ("Painted furniture palette", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        sampler2D _PaperPrint;
        fixed4 _Color;
        half _Grain, _Plaster, _Woven, _PaintedMesh;
        struct Input { float2 uv_MainTex; float3 worldPos; float4 color : COLOR; };

        float weaveLine(float d, float width) { return 1 - smoothstep(width, width + 0.003, abs(d)); }

        void surf(Input IN, inout SurfaceOutput o)
        {
            float2 uv = IN.uv_MainTex;
            float grain = dot(tex2D(_MainTex, uv).rgb, float3(0.30,0.59,0.11));
            float3 pigment = _Color.rgb * (1 + (grain - 0.55) * _Grain);
            if (_PaintedMesh > 0.5)
            {
                // RGB stores the artist's pigments. Alpha controls grain strength on wood, cloth and brass.
                float3 dyed = _Color.rgb * IN.color.rgb;
                if (_Woven > .5)
                {
                    // Only the cool field yarn takes the room's dye. The flax and ochre motifs keep their colour.
                    float field = smoothstep(-.01, .07, IN.color.b - IN.color.r);
                    float3 dyedField = IN.color.rgb * _Color.rgb / float3(.51, .58, .62);
                    dyed = lerp(IN.color.rgb, dyedField, field);
                }
                pigment = dyed * (1 + (grain - .55) * _Grain * IN.color.a);
            }
            if (_Plaster > 0.5)
            {
                // The walls are painted like the level-select scroll's bedroom (ArtReview/Walls, direction A):
                // warm peach on the window side turning rose-lilac toward the far end, laid on in soft washes,
                // no printed pattern. The old wallpaper plates (_PaperPrint) are no longer used.
                float2 p = IN.worldPos.xy;
                float sunSide = _WorldSpaceLightPos0.x;
                float shaft = p.x + (p.y - 4) * (0.75 + sunSide) + sunSide * 8;
                float light = 1 - smoothstep(0.6, 6.6, abs(shaft + 1));
                float foot = smoothstep(0.0, 2.4, p.y);
                float edges = smoothstep(5.6, 11.1, abs(p.x));
                float ceiling = smoothstep(8.2, 10.8, p.y);
                float shade = saturate(0.58 * edges + 0.40 * ceiling + 0.65 * (1 - foot));
                float sideWall = step(11.05, abs(p.x));
                float paperX = p.x - sign(p.x) * IN.worldPos.z * sideWall;
                float across = smoothstep(-12.0, 12.0, paperX);
                float3 wash = lerp(float3(0.92, 0.79, 0.61), float3(0.84, 0.70, 0.72), across);
                // broad brush washes: the paper grain sampled very large, twice, at different angles
                float blot = dot(tex2D(_MainTex, float2(paperX, p.y) * 0.045).rgb, float3(0.30, 0.59, 0.11));
                float blot2 = dot(tex2D(_MainTex, float2(p.y, paperX) * 0.11 + 0.37).rgb, float3(0.30, 0.59, 0.11));
                wash *= 0.95 + 0.10 * (blot - 0.5) + 0.06 * (blot2 - 0.5);
                pigment = wash * (1 + (grain - 0.55) * _Grain);
                // corners and the ceiling fall into a soft mauve, not a cold blue
                pigment *= lerp(float3(0.88, 0.84, 0.82), float3(0.70, 0.62, 0.68), shade);
                pigment += light * foot * float3(0.069, 0.047, 0.021);
            }
            if (_Woven > 0.5 && _PaintedMesh < 0.5)
            {
                float2 p = abs(uv - 0.5);
                float edge = min((0.5-p.x)*2.0, 0.5-p.y);
                float band = max(weaveLine(edge-0.027,0.007),weaveLine(edge-0.10,0.004));
                float along = (0.5-p.x)*2 < 0.5-p.y ? uv.y : uv.x*2;
                float diamond = abs(frac(along*11)-0.5)*0.070 + abs(edge-0.064);
                band = max(band,1-smoothstep(0.022,0.025,diamond));
                float2 sun = (uv-0.5)*float2(2,1);
                band = max(band, weaveLine(length(sun)-0.16,0.006));
                band = max(band, weaveLine(abs(sun.x)*0.47+abs(sun.y)-0.21,0.004));
                pigment = lerp(pigment, float3(0.79,0.72,0.57),band*0.90);
            }
            o.Albedo = pigment;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
