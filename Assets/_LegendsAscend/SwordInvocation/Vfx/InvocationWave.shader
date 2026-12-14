Shader "LegendsAscend/Invocation Wave"
{
    Properties { [HDR] _Tint("Tint", Color)=(1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            CBUFFER_END
            struct A { float4 p:POSITION; float2 uv:TEXCOORD0; float4 c:COLOR; };
            struct V { float4 p:SV_POSITION; float2 uv:TEXCOORD0; float4 c:COLOR; };
            V Vert(A a) { V o; o.p=TransformObjectToHClip(a.p.xyz); o.uv=a.uv; o.c=a.c; return o; }
            half4 Frag(V i):SV_Target
            {
                float edge=pow(saturate(1-abs(i.uv.y*2-1)),1.5);
                float ends=smoothstep(0,.08,i.uv.x)*(1-smoothstep(.85,1,i.uv.x));
                return half4(i.c.rgb*_Tint.rgb,i.c.a*_Tint.a*edge*ends);
            }
            ENDHLSL
        }
    }
}
