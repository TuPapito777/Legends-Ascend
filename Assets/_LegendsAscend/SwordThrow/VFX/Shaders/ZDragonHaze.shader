// Refraction shell for the Z dragon (presentation only). Drawn as an extra material slot on the dragon renderers in
// the transparent queue: it samples URP's opaque texture (enabled in PC_RPAsset), so it bends the dragon's own
// pixels and the air around its silhouette, plus an additive energy rim. The distortion fades to zero exactly at the
// silhouette so the shell never shows a hard edge.
Shader "LegendsAscend/Z Dragon Haze"
{
 Properties {
 _HazeWidth("Shell extrusion (object metres)",Float)=.022
 _Distortion("Screen distortion",Range(0,.08))=.018
 _NoiseScale("Noise scale (world)",Float)=2.6
 _NoiseSpeed("Noise speed",Float)=2.2
 _Wobble("Shell wobble",Range(0,1))=.45
 [HDR]_RimColor("Rim energy",Color)=(2.2,.25,6,1)
 _RimPower("Rim power",Float)=2.4
 _HazeStrength("Strength (driven at runtime)",Range(0,1))=1
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True"}
 Pass {
 Name "DragonHaze" Tags {"LightMode"="UniversalForward"}
 Blend One Zero ZWrite Off ZTest LEqual Cull Back
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _RimColor;
 float _HazeWidth,_Distortion,_NoiseScale,_NoiseSpeed,_Wobble,_RimPower,_HazeStrength;
 CBUFFER_END
 struct A {float4 p:POSITION; float3 n:NORMAL;};
 struct V {float4 p:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1;};
 float hash(float3 p) {return frac(sin(dot(p,float3(12.989,78.233,37.719)))*43758.5453);}
 float noise(float3 p) {
 float3 a=floor(p), b=frac(p); b=b*b*(3-2*b);
 return lerp(lerp(lerp(hash(a),hash(a+float3(1,0,0)),b.x),lerp(hash(a+float3(0,1,0)),hash(a+float3(1,1,0)),b.x),b.y),
 lerp(lerp(hash(a+float3(0,0,1)),hash(a+float3(1,0,1)),b.x),lerp(hash(a+float3(0,1,1)),hash(a+1),b.x),b.y),b.z); }
 V Vert(A a) {
 V o;
 float3 w0=TransformObjectToWorld(a.p.xyz);
 float wob=1+_Wobble*(noise(w0*_NoiseScale*1.7+_Time.y*_NoiseSpeed*1.3)*2-1);
 float3 local=a.p.xyz+a.n*_HazeWidth*wob*_HazeStrength;
 o.w=TransformObjectToWorld(local); o.p=TransformWorldToHClip(o.w); o.n=TransformObjectToWorldNormal(a.n);
 return o; }
 half4 Frag(V i):SV_Target {
 float3 n=normalize(i.n); float3 v=normalize(GetWorldSpaceViewDir(i.w));
 float fres=saturate(1-abs(dot(n,v)));
 float2 uv=GetNormalizedScreenSpaceUV(i.p);
 float3 q=i.w*_NoiseScale+float3(0,_Time.y*_NoiseSpeed,_Time.y*_NoiseSpeed*.6);
 float2 offset=float2(noise(q),noise(q+17.3))*2-1;
 // strongest over the body, zero at the very silhouette (seamless with what lies behind)
 float amount=_Distortion*_HazeStrength*(.55+.45*fres)*(1-smoothstep(.72,.98,fres));
 float3 scene=SampleSceneColor(saturate(uv+offset*amount));
 float rim=pow(fres,max(.5,_RimPower))*(1-smoothstep(.9,1,fres)*.6);
 float flicker=.8+.2*noise(q*2.3);
 return half4(scene+_RimColor.rgb*rim*flicker*_HazeStrength,1);
 }
 ENDHLSL
 }
 }
 FallBack Off
}
