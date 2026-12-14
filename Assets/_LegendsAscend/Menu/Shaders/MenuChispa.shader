Shader "Legends Ascend/Menu/Chispa"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1.6, 1.1, 0.6, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Color;

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            V vert(A a)
            {
                V o;
                o.pos = TransformObjectToHClip(a.pos.xyz);
                o.uv = a.uv;
                o.color = a.color;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float d = length(i.uv - 0.5);
                float a = smoothstep(0.5, 0.05, d);
                return half4(_Color.rgb * i.color.rgb, a * i.color.a);
            }
            ENDHLSL
        }
    }
}
