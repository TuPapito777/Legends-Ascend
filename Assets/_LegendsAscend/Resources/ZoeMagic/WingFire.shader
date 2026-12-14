Shader "LegendsAscend/Zoe/WingFire"
{
    Properties { _Surge("Turbo",Range(0,1))=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Surge;
            CBUFFER_END
            struct V { float4 clip:SV_POSITION;float3 uv:TEXCOORD0; };
            V vert(float3 p:POSITION,float3 uv:TEXCOORD0)
            {
                V o;
                o.uv=uv;
                if(uv.z>1.5)
                {
                    float id=uv.z-2;
                    float size=id<14?.245:(id<18?.36:.232);
                    float3 view=TransformWorldToView(TransformObjectToWorld(p));
                    // El núcleo opaco oculta la parte interior, dejando visible el contorno.
                    view.z-=.095;
                    view.xy+=uv.xy*size*(1+.28*_Surge)*float2(1,1.17);
                    o.clip=mul(UNITY_MATRIX_P,float4(view,1));
                }
                else o.clip=TransformObjectToHClip(p);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float x=i.uv.x, y=i.uv.y, t=_Time.y*(6+_Surge*5);
                if(i.uv.z>1.5)
                {
                    float id=i.uv.z-2;
                    float2 p=i.uv.xy;
                    float flicker=sin(p.x*14+id*3+sin(p.y*7-t))*.09+sin(p.x*29-p.y*6+t+id)*.047;
                    float radius=length(p)+flicker;
                    float shell=1-smoothstep(.29,.88,radius);
                    float veil=pow(saturate(1-length(p)),2);
                    float fringe=exp(-abs(radius-.57)*42)*smoothstep(-.28,.6,p.y);
                    float glow=(.19*shell+.56*veil+.23*fringe)*(.74+.42*_Surge);
                    return half4(glow.xxx,0);
                }
                float strands=x*41+sin(y*8-t+7*x)*(.5+y)+sin(x*17+t*.5)*.7;
                float licks=.55+.22*sin(strands)+.13*sin(strands*2.36-t*.31)+.07*sin(x*123-y*9+t);
                float envelope=smoothstep(0,.15,y)*smoothstep(0,.14,x)*(1-smoothstep(.9,1,x));
                float tip=1-smoothstep(licks*.65,licks+.065,y);
                float vein=pow(saturate(.5+.5*cos(strands*2.1)),8);
                float heat=(.26+vein*.75+.23*sin(strands-y*6))*tip;
                float haze=(heat+.38*exp(-abs(y-licks*.7)*55))*envelope;
                return half4(haze.xxx*(.68+_Surge*.93),0);
            }
            ENDHLSL
        }
    }
}
