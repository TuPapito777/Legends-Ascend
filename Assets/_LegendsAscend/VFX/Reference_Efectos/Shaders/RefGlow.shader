// Procedural billboard / particle sprite (no texture). _Shape: 0 soft glow, 1 anamorphic star flare,
// 2 flat fill (screen flash), 3 smoke puff (alpha blend, noisy edge), 4 spark (hard core).
Shader "LegendsAscend/ReferenceEfectos/Glow"
{
    Properties
    {
        [HDR]_Tint("Tint (HDR)", Color) = (3,0.4,7,1)
        [HDR]_Core("Core (HDR)", Color) = (9,7.5,10,1)
        _Shape("Shape", Float) = 0
        _Fade("Fade", Range(0,1)) = 1
        _Seed("Seed", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)]_Src("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]_Dst("Dst", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)]_ZTest("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend [_Src] [_Dst]
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Core;
                float _Shape, _Fade, _Seed;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            V Vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; o.color = v.color; return o; }
            float H2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(H2(i), H2(i + float2(1, 0)), f.x), lerp(H2(i + float2(0, 1)), H2(i + 1), f.x), f.y); }
            half4 Frag(V i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float r = length(p);
                half3 c = 0; float a = 0;
                if (_Shape < 0.5)
                {   // soft glow: wide halo + hot centre
                    float halo = exp(-r * r * 4.5);
                    float core = exp(-r * r * 40);
                    c = _Tint.rgb * halo + _Core.rgb * core; a = saturate(halo + core);
                }
                else if (_Shape < 1.5)
                {   // anamorphic flare: long horizontal streak, short vertical, 6-point star, core
                    float hs = exp(-abs(p.y) * 60) * saturate(1 - abs(p.x));
                    float vs = exp(-abs(p.x) * 70) * saturate(1 - abs(p.y) * 1.6);
                    float ang = atan2(p.y, p.x);
                    float star = pow(abs(cos(ang * 3)), 40) * saturate(1 - r * 1.4);
                    float halo = exp(-r * r * 9);
                    float core = exp(-r * r * 90);
                    c = _Tint.rgb * (hs * 1.2 + vs * 0.6 + star * 0.8 + halo * 0.6) + _Core.rgb * core;
                    a = saturate(hs + vs + star + halo + core);
                }
                else if (_Shape < 2.5) { c = _Tint.rgb; a = 1; }
                else if (_Shape < 3.5)
                {   // smoke puff: alpha blended, noisy edge, darker centre
                    float n = N2(p * 2.2 + _Seed * 17.3) * 0.65 + N2(p * 5.1 - _Seed * 3.1) * 0.35;
                    float m = saturate((1 - r) * 1.6 - 0.25 + (n - 0.5) * 0.9);
                    m = smoothstep(0, 0.8, m);
                    c = _Tint.rgb * lerp(1, 0.55, m); a = m * _Tint.a;
                    return half4(c, a * _Fade * i.color.a);
                }
                else
                {   // spark: hard elongated core (stretched billboards give the length)
                    float core = exp(-r * r * 14);
                    c = _Tint.rgb * core + _Core.rgb * exp(-r * r * 60); a = saturate(core);
                }
                float k = _Fade * i.color.a;
                return half4(c * i.color.rgb * k, a * k);
            }
            ENDHLSL
        }
    }
}
