// LEGENDS ASCEND — ice crystals of the caves: nearly dark on their own, they light up (HDR, for the bloom) when the Z wave reaches them.
Shader "LegendsAscend/Hielo/Cueva Cristal"
{
    Properties
    {
        _LampBase ("_LampBase", Vector) = (0.03, 0.20, 0.95, 1)
        _LampTip ("_LampTip", Vector) = (0.10, 0.75, 1.25, 1)
        _LampCore ("_LampCore", Vector) = (0.85, 1.25, 1.35, 1)
        _LampRim ("_LampRim", Vector) = (0.25, 0.85, 1.4, 1)
        _WaveTint ("_WaveTint", Vector) = (0.5, 1.1, 1.4, 1)
        _Deep ("Base colour", Color) = (0.10, 0.34, 0.80, 1)
        _Tip ("Tip colour", Color) = (0.60, 1.0, 1.0, 1)
        _Glow ("Glow", Float) = 2.4
        _Dim ("Glow in the dark", Float) = 0.17
        _Charge ("Woken by blows (0..1)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "HieloRevelado.hlsl"
        #include "HieloRacimos.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Deep, _Tip, _LampBase, _LampTip, _LampCore, _LampRim, _WaveTint;
        float _Glow, _Dim, _Charge;
        CBUFFER_END
        struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; };
        struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float4 c : TEXCOORD2; };
        V vert(A a)
        {
            V o;
            o.wp = TransformObjectToWorld(a.p.xyz);
            o.pos = TransformWorldToHClip(o.wp);
            o.n = TransformObjectToWorldNormal(a.n);
            o.c = a.c;
            return o;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 v = normalize(_WorldSpaceCameraPos - i.wp);
                float rim = pow(1 - saturate(dot(n, v)), 2.2);
                float flick = 0.88 + 0.12 * sin(_Time.y * 1.7 + i.c.g * 40.0);
                float3 col = lerp(_Deep.rgb, _Tip.rgb, pow(i.c.r, 1.4));
                col = col * (0.55 + 0.45 * saturate(n.y * 0.5 + 0.6)) + rim * _Tip.rgb * 0.8;
                float light, ring, seen;
                HieloReveal(i.wp, n, light, ring, seen);
                // in the dark only the tips breathe; the Z wave sets them alight
                float power = _Dim * (0.35 + 0.65 * pow(i.c.r, 3.0)) * (0.7 + 0.6 * sin(_Time.y * 0.9 + i.c.g * 25.0)) + seen * 0.62;
                // lit clusters burn from inside: deep blue body, white-cyan heart towards the tip, bright edges for the bloom
                float breathe = 0.92 + 0.08 * sin(_Time.y * 1.3 + i.c.g * 31.0);
                float facet = 0.72 + 0.55 * pow(saturate(dot(n, normalize(v + float3(0.35, 0.8, 0.2)))), 3.0);
                float3 lamp = lerp(_LampBase.rgb, _LampTip.rgb, smoothstep(0.15, 0.75, i.c.r));
                lamp = lerp(lamp, _LampCore.rgb, smoothstep(0.72, 1.0, i.c.r)) * facet + rim * _LampRim.rgb;
                // what is not lit itself still catches the light of the woken clusters (icicles stay readable)
                float3 dormant = col * _Glow * flick * power + _Deep.rgb * 0.7 * HieloClusterLight(i.wp, n);
                col = lerp(dormant, lamp * 1.25 * breathe, saturate(max(i.c.b, _Charge))) + ring * _WaveTint.rgb;
                return float4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fs
            float fs(V i) : SV_Target { return i.pos.z; }
            ENDHLSL
        }
    }
}
