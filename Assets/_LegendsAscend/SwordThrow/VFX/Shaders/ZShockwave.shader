Shader "LegendsAscend/Z Shockwave"
{
 Properties {
 [HDR]_Energy("Energy",Color)=(2.3,.12,5,1)
 [HDR]_Core("Core",Color)=(4,2.5,6,1)
 _Intensity("Intensity",Float)=1
 _Progress("Progress",Range(0,1))=0
 _Thickness("Ring thickness",Range(.01,.3))=.08
 [Toggle(_Z_DISTORTION)]_DistortionEnabled("Distortion (opaque texture required)",Float)=0
 _Distortion("Distortion",Range(0,.02))=.004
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
 #pragma shader_feature_local_fragment _Z_DISTORTION
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #if defined(_Z_DISTORTION)
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 #endif
 CBUFFER_START(UnityPerMaterial)
 float4 _Energy,_Core;
 float _Intensity,_Progress,_Thickness,_DistortionEnabled,_Distortion;
 CBUFFER_END
 struct A {float4 p:POSITION; float2 uv:TEXCOORD0;};
 struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0;};
 V Vert(A a) {V o; o.p=TransformObjectToHClip(a.p.xyz); o.uv=a.uv; return o;}
 half4 Frag(V i):SV_Target {
 float2 q=i.uv*2-1; float r=length(q); float radius=lerp(.05,.94,saturate(_Progress));
 float ring=1-smoothstep(0,max(.001,_Thickness),abs(r-radius));
 float3 rgb=lerp(_Energy.rgb,_Core.rgb,ring*ring*.25)*ring*_Intensity*(1-_Progress);
 #if defined(_Z_DISTORTION)
 // Additive refraction delta; signed contribution preserves the existing scene.
 float2 uv=GetNormalizedScreenSpaceUV(i.p); float2 offset=q/max(r,.001)*_Distortion*ring;
 rgb+=(SampleSceneColor(uv+offset)-SampleSceneColor(uv))*ring*(1-_Progress);
 #endif
 return half4(rgb,0);
 }
 ENDHLSL
 }
 }
}
