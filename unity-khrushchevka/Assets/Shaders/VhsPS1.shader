Shader "Khr/VhsPS1"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _LowRes;      // xy = low-res size, zw = 1/size

            float hash21(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            // 4x4 ordered dither (Bayer)
            float bayer4(float2 p)
            {
                int x = (int)fmod(p.x, 4.0);
                int y = (int)fmod(p.y, 4.0);
                float m[16] = {
                     0.0,  8.0,  2.0, 10.0,
                    12.0,  4.0, 14.0,  6.0,
                     3.0, 11.0,  1.0,  9.0,
                    15.0,  7.0, 13.0,  5.0
                };
                return m[y * 4 + x] / 16.0;
            }

            fixed4 frag (v2f_img i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.uv;

                // ---- VHS: tape wobble and tracking jitter ----
                float wob = sin(uv.y * 55.0 + t * 2.3) * 0.0010
                          + sin(uv.y * 7.0 + t * 0.6) * 0.0016;
                uv.x += wob;

                // ---- chromatic aberration ----
                float2 ca = float2(0.0016 + 0.0008 * sin(t * 1.7), 0.0);
                float3 col;
                col.r = tex2D(_MainTex, uv + ca).r;
                col.g = tex2D(_MainTex, uv).g;
                col.b = tex2D(_MainTex, uv - ca).b;

#ifndef UNITY_COLORSPACE_GAMMA
                col = LinearToGammaSpace(col);      // do the retro work in gamma space
#endif

                // ---- PS1 colour depth: 5 bit per channel + ordered dither ----
                float2 px = i.uv * _LowRes.xy;
                float dith = bayer4(px) - 0.5;
                col = floor((col + dith / 32.0) * 32.0) / 32.0;

                // ---- scanlines in low-res space ----
                float scan = 0.86 + 0.14 * step(0.5, frac(px.y * 0.5));
                col *= scan;

                // ---- tape noise / grain ----
                float n = hash21(px + float2(t * 61.0, t * 23.0));
                col += (n - 0.5) * 0.06;

                // ---- occasional white dropouts ----
                float band = step(0.9985, hash21(float2(floor(px.y * 0.35), floor(t * 4.0))));
                col += band * 0.08;

                // ---- cool night tint ----
                col *= float3(0.94, 0.98, 1.06);

                // ---- vignette ----
                float2 c = i.uv - 0.5;
                col *= 1.0 - dot(c, c) * 0.42;

                // ---- faint pixel grid ----
                float2 g = abs(frac(px) - 0.5);
                col *= 0.965 + 0.035 * smoothstep(0.0, 0.5, min(g.x, g.y));

#ifndef UNITY_COLORSPACE_GAMMA
                col = GammaToLinearSpace(col);
#endif
                return fixed4(saturate(col), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
