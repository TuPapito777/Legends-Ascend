// LEGENDS ASCEND — the blue flame that marks a completed ice cave: additive anime fire in three flat bands over nested tongues,
// swaying with the Hielo noise. Presentation only.
Shader "LegendsAscend/Hielo/Llama"
{
    Properties
    {
        _Outer ("Outer colour", Color) = (0.05, 0.16, 0.95, 1)
        _Mid ("Middle colour", Color) = (0.10, 0.60, 1.0, 1)
        _Core ("Core colour", Color) = (0.75, 1.0, 1.0, 1)
        _Glow ("Glow", Float) = 2.2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Outer, _Mid, _Core;
            float _Glow;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float3 op : TEXCOORD3; };
            V vert(A a)
            {
                V o;
                float3 p = a.p.xyz;
                float h = a.uv.y, t = _Time.y;
                float lick = sin(atan2(p.z, p.x) * 3 + t * 6.0 - h * 7.0 + a.uv.x * 9.0);
                p.xz *= 1 + lick * 0.22 * h;
                p.x += sin(t * 3.1 + h * 5.0) * 0.28 * h * h;
                p.z += cos(t * 2.3 + h * 4.0) * 0.28 * h * h;
                p.y *= 1 + sin(t * 7.0 + a.uv.x * 11.0 + p.x * 4.0) * 0.07 * h;
                o.op = p;
                o.wp = TransformObjectToWorld(p);
                o.pos = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(a.n);
                o.uv = a.uv;
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                float3 v = normalize(_WorldSpaceCameraPos - i.wp);
                float face = abs(dot(normalize(i.n), v));
                float h = i.uv.y, t = _Time.y;
                float ripple = sin(i.op.x * 4.0 + t * 3.0) * sin(i.op.y * 3.2 - t * 8.0) * sin(i.op.z * 4.0 - t * 2.0);
                float body = face * 1.15 - h * 0.75 + ripple * 0.35;
                float flat3 = step(0.02, body) * 0.35 + step(0.35, body) * 0.45;
                float3 col = i.uv.x < 0.25 ? _Outer.rgb : (i.uv.x < 0.75 ? _Mid.rgb : _Core.rgb);
                float edge = smoothstep(0.30, 0.05, face) * (1 - h) * 0.25;
                return float4(col * (flat3 + edge) * _Glow * (1 - smoothstep(0.82, 1.0, h)) * 0.55, 1);
            }
            ENDHLSL
        }
    }
}
