// LEGENDS ASCEND — GPU snowfall: every flake lives in a box that wraps around the camera. Presentation only.
Shader "LegendsAscend/Hielo/Copos"
{
    Properties
    {
        _Color ("Colour", Color) = (0.92, 0.97, 1.0, 0.9)
        _Box ("Box size", Vector) = (60, 34, 60, 0)
        _Size ("Flake size", Float) = 0.055
        _Fall ("Fall speed", Float) = 1.5
        _Wind ("Wind", Vector) = (0.9, 0, 0.5, 0)
        _Sway ("Sway", Float) = 0.55
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color, _Box, _Wind;
            float _Size, _Fall, _Sway;
            CBUFFER_END
            // POSITION = random seed in 0..1, uv = quad corner, uv1 = random size / phase
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float2 r : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float a : TEXCOORD1; };
            V vert(A i)
            {
                V o;
                float3 box = _Box.xyz;
                float t = _Time.y;
                float3 w = i.p.xyz * box;
                w += float3(_Wind.x, -_Fall * (0.7 + i.r.x * 0.6), _Wind.z) * t;
                w.x += sin(t * (0.6 + i.r.y) + i.r.y * 40) * _Sway;
                w.z += cos(t * (0.5 + i.r.x) + i.r.x * 40) * _Sway;
                float3 fwd = -UNITY_MATRIX_V[2].xyz;
                float3 center = _WorldSpaceCameraPos + fwd * box.x * 0.3;
                w = center + (frac((w - center) / box + 0.5) - 0.5) * box;
                float size = _Size * (0.55 + i.r.x * i.r.x * 1.1);
                float3 d = abs(w - center) / box * 2;
                float fade = saturate((1 - max(d.x, max(d.y, d.z))) * 4) * saturate((distance(w, _WorldSpaceCameraPos) - 0.8) / 2.5);
                w += (UNITY_MATRIX_V[0].xyz * (i.uv.x - 0.5) + UNITY_MATRIX_V[1].xyz * (i.uv.y - 0.5)) * size;
                o.pos = TransformWorldToHClip(w);
                o.uv = i.uv * 2 - 1;
                o.a = fade;
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                float r = length(i.uv);
                float core = smoothstep(0.62, 0.40, r);
                float glow = smoothstep(1.0, 0.2, r) * 0.35;
                return float4(_Color.rgb, saturate(core + glow) * _Color.a * i.a);
            }
            ENDHLSL
        }
    }
}
