// LEGENDS ASCEND — GPU ash fall and rising embers: every particle lives in a box that wraps around the camera.
// Presentation only. Same mesh as the snowfall (HieloNevada). Blend: ash = alpha, embers = additive.
Shader "LegendsAscend/Fuego/Particulas"
{
    Properties
    {
        _Color ("Colour", Color) = (0.30, 0.25, 0.26, 0.8)
        _Box ("Box size", Vector) = (60, 34, 60, 0)
        _Size ("Particle size", Float) = 0.07
        _Fall ("Fall speed (negative rises)", Float) = 0.8
        _Wind ("Wind", Vector) = (2.2, 0, 0.8, 0)
        _Sway ("Sway", Float) = 0.7
        _Flicker ("Flicker", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Destination blend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+50" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha [_Dst]
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color, _Box, _Wind;
            float _Size, _Fall, _Sway, _Flicker, _Dst;
            CBUFFER_END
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
                fade *= lerp(1.0, 0.45 + 0.55 * sin(t * (3 + i.r.y * 6) + i.r.x * 60), _Flicker);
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
