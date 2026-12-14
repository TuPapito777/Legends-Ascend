Shader "LegendsAscend/Zoe/TurboStream"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            V vert(float3 p:POSITION,float2 uv:TEXCOORD0,half4 color:COLOR)
            {
                V o;
                o.clip=TransformObjectToHClip(p);
                o.uv=uv;
                o.color=color;
                o.color.a*=smoothstep(.4,1.9,o.clip.w);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float age=1-i.color.a;
                float t=_Time.y*8;
                float x=i.uv.x;
                float y=i.uv.y*2-1;
                float wave=sin(35*x+t)*.085+sin(x*78-t*.7)*.045;
                float d=abs(y+wave*(.32+age));
                float fringe=abs(d-.43-.16*sin(41*x-t+y*4));
                float thread=exp(-fringe*37)*(.58+.38*sin(19*x+t));
                float strands=pow(saturate(.5+.5*cos(26*y+sin(x*43+t)*1.8)),6);
                float3 stream=i.color.rgb*(.38*exp(-d*3.5)+.33*strands+.86*thread);
                stream+=float3(.94,.94,.94)*exp(-d*14);
                float fade=i.color.a*i.color.a*(1-smoothstep(.61,1,d));
                return half4(stream*fade,0);
            }
            ENDHLSL
        }
    }
}
