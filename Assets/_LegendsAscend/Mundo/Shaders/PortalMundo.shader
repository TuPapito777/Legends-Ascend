Shader "Legends Ascend/Mundo/Portal"
{
    Properties
    {
        [HDR] _Color ("Color del remolino", Color) = (0.2, 0.7, 2.2, 1)
        [HDR] _Borde ("Color del borde", Color) = (1.4, 2.6, 3.4, 1)
        _Fondo ("Color del centro", Color) = (0.01, 0.04, 0.12, 1)
        _Velocidad ("Velocidad", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _Borde, _Fondo;
                float _Velocidad;
            CBUFFER_END

            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A a) { V o; o.p = TransformObjectToHClip(a.p.xyz); o.uv = a.uv * 2 - 1; return o; }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            float4 frag(V i) : SV_Target
            {
                float t = _Time.y * _Velocidad;
                float r = length(i.uv);
                float a = atan2(i.uv.y, i.uv.x);
                // Swirl: the angle winds with the radius; noise is sampled on a circle so there is no seam.
                float s = a + (1 - r) * 4.0 - t * 0.9;
                float2 q = float2(cos(s), sin(s)) * (1.6 + r * 2.2);
                float n = Noise(q + float2(0, r * 3 - t * 0.7)) * 0.65 + Noise(q * 2.3 - t * 0.5) * 0.35;
                float arms = smoothstep(0.46, 0.50, n) * 0.55 + smoothstep(0.62, 0.65, n) * 0.75;   // flat anime bands
                float edge = 0.88 + (Noise(float2(cos(a), sin(a)) * 4 + t * 1.6) - 0.5) * 0.09;
                float inside = 1 - smoothstep(edge - 0.015, edge, r);
                float rim = exp(-pow((r - edge) * 16, 2));
                float halo = exp(-max(r - edge, 0) * 13) * (1 - inside) * 0.5 * saturate((1 - r) * 12);
                float3 core = lerp(_Fondo.rgb, _Color.rgb, saturate(arms * (0.25 + r)));
                core += _Borde.rgb * smoothstep(0.55, 1.0, r / edge) * 0.35;
                float3 col = core * inside + _Borde.rgb * rim * saturate((1 - r) * 20) + _Color.rgb * halo;
                float alpha = saturate(inside * 0.94 + rim * saturate((1 - r) * 20));
                return float4(col, alpha);
            }
            ENDHLSL
        }
    }
}
