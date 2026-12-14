Shader "LegendsAscend/Tattoo Glow URP"
{
 Properties {
 _TattooMask("Ink mask (linear)",2D)="black"{}
 [HDR]_Tint("Violet",Color)=(2.2,.12,4,1)
 [HDR]_Core("Core",Color)=(3,1.8,3.7,1)
 _Strength("Strength",Range(0,3))=0
 _Progress("Ignition",Range(0,1))=0
 _Offset("Normal offset (world metres)",Float)=.001
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent"}
 Pass {
 Blend One One ZWrite Off ZTest LEqual Cull Back
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_TattooMask); SAMPLER(sampler_TattooMask);
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint,_Core; float _Strength,_Progress,_Offset;
 CBUFFER_END
 struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
 struct Varyings {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
 Varyings Vert(Attributes a) {Varyings o;float3 worldPos=TransformObjectToWorld(a.positionOS.xyz)+TransformObjectToWorldNormal(a.normalOS)*_Offset;o.positionCS=TransformWorldToHClip(worldPos);o.uv=a.uv;return o;}
 half4 Frag(Varyings i):SV_Target {
 float ink=SAMPLE_TEXTURE2D(_TattooMask,sampler_TattooMask,i.uv).r;
 float flow=.5+.5*sin((i.uv.x+i.uv.y*.7)*230-_Time.y*12);
 float gate=smoothstep(0,.12,_Progress-frac(i.uv.y*3+i.uv.x));
 float pulse=.85+.15*sin(_Time.y*16);
 float intensity=ink*gate*_Strength*pulse;
 return half4(lerp(_Tint.rgb,_Core.rgb,pow(flow,12)*.55)*intensity,0);
 }
 ENDHLSL
 }
 }
}
