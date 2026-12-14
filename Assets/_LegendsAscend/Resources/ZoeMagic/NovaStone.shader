Shader "LegendsAscend/Zoe/NovaStone"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" "RenderType"="Transparent" }
        Pass
        {
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 clip:SV_POSITION; half3 n:TEXCOORD0; float3 view:TEXCOORD1; half4 tint:COLOR; };
            V vert(float3 p:POSITION, float3 normal:NORMAL, half4 tint:COLOR)
            {
                V o;
                o.clip=TransformObjectToHClip(p);
                o.n=TransformObjectToWorldNormal(normal);
                o.view=GetWorldSpaceViewDir(TransformObjectToWorld(p));
                o.tint=tint;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float3 n=normalize(i.n);
                float rim=1-saturate(dot(n,normalize(i.view)));
                half sheen=pow(rim,3)+.19*saturate(n.y+.08);
                return half4(half3(.028,.022,.054)+i.tint.rgb*(sheen*1.8+.03),1);
            }
            ENDHLSL
        }
    }
}
