Shader "LegendsAscend/CombatFX/Smoke"
{
    Properties { _Tint("Tint",Color)=(0.16,0.25,0.35,0.3) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct Input { float4 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Output { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Output Vert(Input v)
            {
                Output o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.uv=v.uv; o.color=v.color; return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float2 p=i.uv*2-1;
                float irregular=sin(atan2(p.y,p.x)*7+_Time.y*1.8)*.07;
                float edge=saturate((1-length(p)+irregular)*1.6);
                float cloud=sin(i.uv.x*17+_Time.y)*sin(i.uv.y*13-_Time.y*.7)*.15+.85;
                return half4(_Tint.rgb*i.color.rgb, _Tint.a*i.color.a*edge*edge*cloud);
            }
            ENDHLSL
        }
    }
}
