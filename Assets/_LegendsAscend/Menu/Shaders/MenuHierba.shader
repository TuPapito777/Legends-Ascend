Shader "Legends Ascend/Menu/Hierba"
{
    Properties
    {
        _Pie ("Pie", Color) = (0.14, 0.10, 0.13, 1)
        _Punta ("Punta", Color) = (0.95, 0.66, 0.34, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Pie, _Punta;
            float4 _MenuViento;

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A a)
            {
                V o;
                float3 w = TransformObjectToWorld(a.pos.xyz);
                float t = _Time.y;
                float racha = 0.55 + 0.45 * sin(t * 1.3 - w.x * 1.7 + w.z * 0.9) + 0.18 * sin(t * 6.0 + w.x * 11.0 + w.z * 7.0);
                float k = a.uv.y * a.uv.y;
                w.xz += _MenuViento.xz * (0.085 * racha * k);
                w.y -= 0.028 * abs(racha) * k;
                o.pos = TransformWorldToHClip(w);
                o.uv = a.uv;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                return half4(lerp(_Pie.rgb, _Punta.rgb, i.uv.y * i.uv.y), 1);
            }
            ENDHLSL
        }
    }
}
