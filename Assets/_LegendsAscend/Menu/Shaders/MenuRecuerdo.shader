Shader "Legends Ascend/Menu/Recuerdo"
{
    // Imagen de la cámara durante los recuerdos de la caída (RawImage a pantalla completa): glitch de imagen rota
    // (franjas desplazadas, bloques, separación de color, ruido y líneas), tono de recuerdo y viñeta.
    // _Glitch 0–1 lo anima MenuInicio.Recuerdos.cs al ritmo del sonido «recordar».
    Properties
    {
        [PerRendererData] _MainTex ("Imagen", 2D) = "black" {}
        _Glitch ("Glitch", Range(0, 1)) = 0
        _Tinte ("Tinte del recuerdo", Color) = (0.75, 0.85, 1, 1)
        _Desat ("Desaturación", Range(0, 1)) = 0.35
        _Vineta ("Viñeta", Range(0, 1)) = 0.6
        _Oscuro ("Oscuro", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Glitch, _Desat, _Vineta, _Oscuro;
            float4 _Tinte;

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A a) { V o; o.pos = TransformObjectToHClip(a.pos.xyz); o.uv = a.uv; return o; }

            float Azar(float n) { return frac(sin(n * 12.9898) * 43758.5453); }
            float Azar2(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            float3 Leer(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(uv)).rgb; }

            half4 frag(V i) : SV_Target
            {
                float g = _Glitch;
                float t = _Time.y;
                float2 uv = i.uv;
                float paso = floor(t * 22.0);

                // franjas horizontales que se desplazan (imagen rota)
                float filas = lerp(14.0, 70.0, Azar(paso * 0.37));
                float fila = floor(uv.y * filas);
                float n = Azar(fila * 1.31 + paso);
                uv.x += (n > 1.0 - g * 0.55) ? (Azar(fila * 2.7 + paso * 1.9) - 0.5) * 0.22 * g : 0.0;

                // bloques que saltan a otro sitio
                float2 bloque = floor(uv * float2(9.0, 7.0));
                float nb = Azar2(bloque + paso * 0.71);
                uv += (nb > 1.0 - g * 0.18) ? (float2(Azar(nb * 9.1), Azar(nb * 4.3)) - 0.5) * 0.12 * g : 0.0;

                // separación de color
                float s = 0.002 + 0.028 * g * (0.6 + 0.4 * Azar(paso));
                float3 c;
                c.r = Leer(uv + float2(s, 0.0)).r;
                c.g = Leer(uv).g;
                c.b = Leer(uv - float2(s, s * 0.35)).b;

                // tono de recuerdo: algo desaturado y teñido
                float l = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(c, l * _Tinte.rgb * 1.25, _Desat);

                // líneas, ruido y destellos invertidos en los picos
                c *= 1.0 - 0.18 * g * (0.5 + 0.5 * sin(i.uv.y * 820.0 + t * 40.0));
                c += (Azar2(i.uv * 913.0 + t) - 0.5) * (0.06 + 0.22 * g);
                float inv = step(0.97 - 0.12 * g, Azar(paso * 3.3)) * step(0.45, g);
                c = lerp(c, 1.0 - c, inv * 0.7);

                // viñeta
                float d = length((i.uv - 0.5) * float2(1.25, 1.0));
                c *= lerp(1.0, smoothstep(0.95, 0.25, d), _Vineta);

                c *= 1.0 - _Oscuro;
                return half4(saturate(c), 1.0);
            }
            ENDHLSL
        }
    }
}
