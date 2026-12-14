// Centro de los portales de cueva (11-12-2026): vórtice anime en un quad. Brazos en espiral con bandas planas,
// núcleo luminoso que late, chispas que caen hacia el centro y borde brillante; máscara elíptica suave (el quad se
// escala a la abertura del marco). Aditivo-premultiplicado, doble cara.
Shader "Legends Ascend/Mundo/Portal Vortice"
{
    Properties
    {
        [HDR] _Outer ("Color exterior", Color) = (0.15, 0.55, 2.2, 1)
        [HDR] _Inner ("Color de los brazos", Color) = (0.6, 1.8, 3.2, 1)
        [HDR] _Core ("Núcleo", Color) = (2.6, 3.4, 4, 1)
        [HDR] _Rim ("Borde", Color) = (1.6, 3.2, 4, 1)
        _Deep ("Fondo", Color) = (0.01, 0.03, 0.1, 1)
        _Arms ("Brazos", Range(2, 8)) = 4
        _Twist ("Torsión", Range(1, 12)) = 5.5
        _Speed ("Velocidad", Range(0, 4)) = 1.1
        _Bands ("Bandas", Range(2, 8)) = 4
        _Sparkle ("Chispas", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Outer, _Inner, _Core, _Rim, _Deep; half _Arms, _Twist, _Speed, _Bands, _Sparkle;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A a) { V o; o.pos = TransformObjectToHClip(a.pos.xyz); o.uv = a.uv; return o; }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            half4 Frag(V i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float r = length(p);
                if (r > 1) discard;
                float ang = atan2(p.y, p.x);
                float t = _Time.y * _Speed;
                // brazos en espiral (la torsión crece hacia el centro)
                float spiral = sin(ang * _Arms + log(max(r, .02)) * _Twist * 2 - t * 3);
                float arms = saturate(spiral * .5 + .5);
                arms = floor(arms * _Bands) / _Bands;             // bandas planas anime
                float fall = 1 - r;
                half3 col = lerp(_Deep.rgb, _Outer.rgb, smoothstep(1, .35, r) * .8);
                col = lerp(col, _Inner.rgb, arms * smoothstep(1, .15, r) * .85);
                // anillos que se tragan hacia el centro
                float rings = frac(r * 3 + t * .9);
                col += _Inner.rgb * smoothstep(.08, 0, abs(rings - .5) - .38) * .25 * fall;
                // núcleo que late
                float pulse = .85 + .15 * sin(t * 4);
                col += _Core.rgb * pow(saturate(1 - r / (.32 * pulse)), 2.2);
                // chispas en órbita que caen hacia dentro
                float2 cell = float2(ang * 6 / 6.2831, r * 6 + t * 1.5);
                float2 id = floor(cell); float2 f = frac(cell) - .5;
                float h = Hash(id);
                float spark = step(.82, h) * smoothstep(.12, 0, length(f + (h - .5) * .4));
                col += _Core.rgb * spark * _Sparkle * fall * 1.5;
                // borde luminoso
                float rim = smoothstep(.86, .97, r) * (1 - smoothstep(.97, 1, r));
                col += _Rim.rgb * rim * (.8 + .3 * sin(ang * 3 + t * 2));
                float alpha = smoothstep(1, .9, r);
                return half4(col * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
