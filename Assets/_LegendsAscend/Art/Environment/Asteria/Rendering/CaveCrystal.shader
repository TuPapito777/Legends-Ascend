Shader "LegendsAscend/Asteria Cave Crystal"
{
    Properties { _MatrixMap("Roca matriz", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MatrixMap); SAMPLER(sampler_MatrixMap);
            struct Vertex { float3 p:POSITION; half3 n:NORMAL; float2 uv:TEXCOORD0; };
            struct Varying { float4 p:SV_POSITION; half2 uv:TEXCOORD0; half3 n:TEXCOORD1; float3 world:TEXCOORD2; };
            Varying Vert(Vertex v)
            {
                Varying o;
                o.world=TransformObjectToWorld(v.p);
                o.p=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(v.n);
                o.uv=v.uv;
                return o;
            }
            half4 Frag(Varying i):SV_Target
            {
                half h=saturate(i.uv.y);
                half face=saturate(.5+.5*dot(normalize(i.n),normalize(half3(-.45,.63,-.62))));
                if(i.uv.y<0)
                {
                    half3 weights=abs(normalize(i.n)); weights/=dot(weights,half3(1,1,1));
                    float3 p=i.world*.66;
                    half3 stone=SAMPLE_TEXTURE2D(_MatrixMap,sampler_MatrixMap,p.zy).rgb*weights.x
                               +SAMPLE_TEXTURE2D(_MatrixMap,sampler_MatrixMap,p.xz).rgb*weights.y
                               +SAMPLE_TEXTURE2D(_MatrixMap,sampler_MatrixMap,p.xy).rgb*weights.z;
                    half vein=smoothstep(.23,.34,stone.g);
                    return half4(stone*(.17+.35*face)*half3(.39,.76,.99)
                        +vein*half3(.005,.022,.024),1);
                }
                half edge=1-smoothstep(.005,.055,min(i.uv.x,1-i.uv.x));
                half fresnel=smoothstep(.35,.92,1-abs(dot(normalize(i.n),GetWorldSpaceNormalizeViewDir(i.world))));
                half core=smoothstep(.08,.69,h)*(.15+.83*pow(face,1.6));
                half inner=smoothstep(.15,.84,h)*(1-smoothstep(.10,.55,abs(i.uv.x-.48+h*.16)));
                half inclusion=1-smoothstep(.005,.034,abs(h-(.22+.25*i.uv.x)));
                half3 col=lerp(half3(.012,.024,.115),half3(.055,.60,.91),core);
                half frost=smoothstep(.17,.48,h)*(1-smoothstep(.35,.86,h))*sin(i.uv.x*4+h*9)*.045;
                col+=half3(.02,.19,.19)*inner + half3(.09,.02,.13)*saturate(1-h*1.8)*face;
                col+=half3(.42,.25,1)*frost;
                col+=half3(.47,.86,.94)*(edge*.67+fresnel*.17+inclusion*.13)*smoothstep(.05,.48,h);
                col+=half3(.46,.61,.72)*smoothstep(.72,.99,h)*face;
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
