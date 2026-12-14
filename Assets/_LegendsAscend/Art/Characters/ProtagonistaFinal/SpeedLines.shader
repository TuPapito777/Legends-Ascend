// LEGENDS ASCEND - anime speed lines (test scene). Additive, no depth test/write so the screen-space wind
// reads over the ground like a 2D overlay. Vertex colour (particle colour/alpha) x soft texture.
Shader "LegendsAscend/Speed Lines URP"
{
    Properties
    {
        [MainTexture] _BaseMap("Line texture", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+50" "IgnoreProjector"="True" }
        Pass
        {
            Name "SpeedLines"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct A { float4 positionOS:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct V { float4 positionCS:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            V vert(A i)
            {
                V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.color = i.color * _BaseColor; o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                return half4(i.color.rgb * t.rgb, i.color.a * t.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
