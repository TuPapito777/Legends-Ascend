Shader "Legends Ascend/Menu/Cinta"
{
    Properties
    {
        _Color ("Color", Color) = (0.6, 0.08, 0.1, 1)
        _Brillo ("Contraluz", Color) = (1.0, 0.55, 0.35, 1)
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

            float4 _Color, _Brillo;

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A a)
            {
                V o;
                o.pos = TransformObjectToHClip(a.pos.xyz);
                o.uv = a.uv;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float pliegue = step(0.5, frac(i.uv.y * 2.5 + i.uv.x * 0.6));
                float3 c = _Color.rgb * lerp(0.72, 1.12, pliegue);
                float borde = smoothstep(0.78, 1.0, i.uv.x);
                c += _Brillo.rgb * borde * 0.35;
                c *= lerp(1.0, 0.8, smoothstep(0.0, 0.15, abs(i.uv.x - 0.5) - 0.4));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
