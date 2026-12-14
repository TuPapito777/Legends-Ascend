Shader "LegendsAscend/VFX/Core Particle"
{
 Properties {
 _MainTex("Texture",2D)="white" {}
 [HDR]_Tint("Tint",Color)=(.7,.12,2.4,1)
 _Intensity("Emission",Float)=1
 _SoftParticle("Procedural soft disc",Float)=0
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
 Pass {
 Tags {"LightMode"="SRPDefaultUnlit"}
 Blend One OneMinusSrcAlpha
 ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 CBUFFER_START(UnityPerMaterial)
 float4 _MainTex_ST,_Tint; float _Intensity,_SoftParticle;
 CBUFFER_END
 struct A {float4 p:POSITION; float2 uv:TEXCOORD0; half4 c:COLOR;};
 struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0; half4 c:COLOR;};
 V Vert(A a) { V o; o.p=TransformObjectToHClip(a.p.xyz); o.uv=TRANSFORM_TEX(a.uv,_MainTex); o.c=a.c; return o; }
 half4 Frag(V i):SV_Target { half4 t=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv); half mask=t.a*max(t.r,max(t.g,t.b)); mask*=lerp(1,pow(saturate(1-length(i.uv*2-1)),2),_SoftParticle); half a=saturate(mask*i.c.a*_Tint.a); return half4(_Tint.rgb*_Intensity*a,a); }
 ENDHLSL
 }
 }
}
