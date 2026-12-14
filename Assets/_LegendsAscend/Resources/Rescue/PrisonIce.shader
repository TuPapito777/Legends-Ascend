Shader "LegendsAscend/PrisonIce"
{
    Properties
    {
        _Open ("Fractura", Float) = 0
        _Fade ("Visibilidad", Float) = 1
        _Burst ("Destello", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Open, _Fade, _Burst;
            CBUFFER_END
            struct v2f { float4 pos:SV_POSITION; float3 local:TEXCOORD0; half3 n:TEXCOORD1; float3 view:TEXCOORD2; };
            v2f vert(float3 p:POSITION, float3 n:NORMAL)
            {
                v2f o;
                o.pos=TransformObjectToHClip(p);
                o.local=p;
                o.n=TransformObjectToWorldNormal(n);
                o.view=GetWorldSpaceViewDir(TransformObjectToWorld(p));
                return o;
            }
            half4 frag(v2f i):SV_Target
            {
                float3 p=i.local;
                half3 n=normalize(i.n);
                half rim=1-abs(dot(n,normalize(i.view)));
                half frost=saturate(0.5+0.5*n.y);
                float2 uv=float2(p.x+p.z,p.y)*8;
                float wave=sin(uv.x*3.1+uv.y*1.8)+0.42*sin(uv.x*9.4-uv.y*5.7);
                float stripe=abs(frac(uv.y*0.36+uv.x*.21+wave*.06)-.5);
                half vein=1-smoothstep(.002,.019+fwidth(stripe),stripe);
                half band=1-smoothstep(.008,.06,abs(frac(p.y*.75-_Time.y*.21)-.5));
                half wall=smoothstep(.135,.21,p.y)*(1-smoothstep(.61,.7,p.y));
                half corner=smoothstep(.29,.36,min(abs(p.x),abs(p.z)));
                half glass=wall*(1-corner);
                half3 base=lerp(half3(.025,.115,.31),half3(.28,.76,.98),frost*frost);
                half3 glow=lerp(half3(.17,.92,1.3),half3(1.45,.78,.21),_Open);
                half3 color=base+rim*rim*half3(.43,.73,.99)+glow*(vein*(.42+_Open)+band*.44+_Burst);
                half alpha=lerp(.95,.085,glass)+glass*(.65*rim*rim+.18*vein+.07*band);
                return half4(color,saturate(alpha+_Burst)*_Fade);
            }
            ENDHLSL
        }
    }
}
