Shader "LegendsAscend/Z Energy Additive"
{
 Properties {
 [HDR]_Energy("Energy",Color)=(2.3,.12,5,1)
 [HDR]_Core("Core",Color)=(4,2.5,6,1)
 _Intensity("Intensity",Float)=1
 _Shell("Mesh shell",Float)=0
 _Sweep("Blade sweep",Range(0,1))=0
 _BladeMin("Local blade min Y",Float)=0
 _BladeMax("Local blade max Y",Float)=1
 [Toggle(_SOFT_PARTICLES)]_SoftParticles("Soft particles (requires depth)",Float)=0
 _SoftDistance("Soft distance",Float)=.2
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass {
 Tags {"LightMode"="SRPDefaultUnlit"}
 Blend One One
 ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma shader_feature_local_fragment _SOFT_PARTICLES
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #if defined(_SOFT_PARTICLES)
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 #endif
 CBUFFER_START(UnityPerMaterial)
 float4 _Energy,_Core;
 float _Intensity,_Shell,_Sweep,_BladeMin,_BladeMax,_SoftParticles,_SoftDistance;
 CBUFFER_END
 struct A {float4 p:POSITION; float2 uv:TEXCOORD0; float4 c:COLOR;};
 struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0; float4 c:COLOR; float y:TEXCOORD1; float eye:TEXCOORD2;};
 V Vert(A a) {V o; float3 w=TransformObjectToWorld(a.p.xyz); o.p=TransformWorldToHClip(w); o.uv=a.uv; o.c=a.c; o.y=a.p.y; o.eye=-TransformWorldToView(w).z; return o;}
 half4 Frag(V i):SV_Target {
 float r=length(i.uv-.5)*2;
 float mask=pow(saturate(1-r),2);
 float core=pow(saturate(1-r*2),4);
 float y=saturate((i.y-_BladeMin)/max(.001,_BladeMax-_BladeMin));
 float sweep=exp(-pow((y-_Sweep)*18,2));
 mask=lerp(mask,.08+sweep*.8,_Shell); core=lerp(core,sweep*.3,_Shell);
 float fade=1;
 #if defined(_SOFT_PARTICLES)
 float scene=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.p)),_ZBufferParams);
 fade=saturate((scene-i.eye)/max(.001,_SoftDistance));
 #endif
 float3 color=lerp(_Energy.rgb,_Core.rgb,core)*lerp(i.c.rgb,1,_Shell);
 return half4(color*mask*_Intensity*lerp(i.c.a,1,_Shell)*fade,0);
 }
 ENDHLSL
 }
 }
}
