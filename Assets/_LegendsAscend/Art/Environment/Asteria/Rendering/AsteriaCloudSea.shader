Shader "LegendsAscend/Asteria Cloud Sea"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 clip : SV_POSITION; float2 world : TEXCOORD0; };
            V vert(float4 pos:POSITION)
            {
                V o;float3 w=TransformObjectToWorld(pos.xyz);
                o.clip=TransformWorldToHClip(w);o.world=w.xz;return o;
            }
            float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float cloud(float2 p)
            {
                float2 cell=floor(p), f=frac(p);float dist=2;
                for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++)
                {
                    float2 g=float2(x,y);
                    float2 offset=float2(hash(cell+g),hash(cell+g+31));
                    dist=min(dist,length(g+0.25+0.5*offset-f));
                }
                return dist;
            }
            half4 frag(V i):SV_Target
            {
                float2 p=i.world/44+_Time.y*float2(.006,.001);
                float d=cloud(p)+.22*cloud(p*2.6);
                float3 col=lerp(float3(.48,.63,.82),float3(.82,.88,.98),smoothstep(.77,.82,1.34-d));
                col=lerp(col,float3(.98,.97,.96),1-smoothstep(.39,.44,d));
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
