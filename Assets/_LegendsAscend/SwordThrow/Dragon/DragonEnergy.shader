// Replacement at the ORIGINAL path only; do not import a second shader with this name.
Shader "LegendsAscend/Dragon Energy URP"
{
 Properties {
 [MainTexture]_BaseMap("Base texture",2D)="white"{}
 _BaseColor("Tint",Color)=(.3,.12,.5,1)
 _Dark("Dark body",Color)=(.015,.002,.035,1)
 [HDR]_Energy("Energy",Color)=(2.3,.12,5,1)
 [HDR]_Core("Core",Color)=(4,2.5,6,1)
 _Intensity("Intensity",Float)=1
 _Appear("Appear",Range(0,1))=1
 _FlowScale("Flow scale",Float)=14
 _FlowSpeed("Flow speed",Float)=2
 _FlowStrength("Flow strength",Float)=.8
 _GlowThreshold("Bright texture threshold",Range(0,1))=.78
 _GlowFromAlbedo("Bright detail emission",Float)=.55
 _HaloWidth("Halo extrusion (object metres)",Float)=.012
 _HaloStrength("Halo strength",Float)=.6
 _RimPower("Fresnel power",Float)=3
 _OutlineWidth("Anime rim band (0 off)",Range(0,.5))=.09
 _OutlineColor("Anime rim colour",Color)=(.008,.001,.018,1)
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _BaseMap_ST,_BaseColor,_Dark,_Energy,_Core,_OutlineColor;
 float _Intensity,_Appear,_FlowScale,_FlowSpeed,_FlowStrength,_GlowThreshold,_GlowFromAlbedo,_HaloWidth,_HaloStrength,_RimPower,_OutlineWidth;
 CBUFFER_END
 TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
 struct A {float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0;};
 struct V {float4 p:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; float2 uv:TEXCOORD2; float3 local:TEXCOORD3; float fog:TEXCOORD4;};
 float hash(float3 p) {return frac(sin(dot(p,float3(12.989,78.233,37.719)))*43758.5453);}
 float noise(float3 p) {
 float3 a=floor(p), b=frac(p); b=b*b*(3-2*b);
 return lerp(lerp(lerp(hash(a),hash(a+float3(1,0,0)),b.x),lerp(hash(a+float3(0,1,0)),hash(a+float3(1,1,0)),b.x),b.y),
 lerp(lerp(hash(a+float3(0,0,1)),hash(a+float3(1,0,1)),b.x),lerp(hash(a+float3(0,1,1)),hash(a+1),b.x),b.y),b.z); }
 float dissolve(float3 p) { return noise(p*17)-lerp(1.01,-.01,saturate(_Appear)); }
 V Vert(A a) {V o; o.local=a.p.xyz; o.w=TransformObjectToWorld(a.p.xyz); o.p=TransformWorldToHClip(o.w); o.n=TransformObjectToWorldNormal(a.n); o.uv=TRANSFORM_TEX(a.uv,_BaseMap); o.fog=ComputeFogFactor(o.p.z); return o;}
 float fres(V i) {return pow(saturate(1-abs(dot(normalize(i.n),normalize(GetWorldSpaceViewDir(i.w))))),max(.5,_RimPower));}
 ENDHLSL
 Pass {
 Name "EnergyForward" Tags {"LightMode"="UniversalForward"}
 Cull Back ZWrite On
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile_fog
 half4 Frag(V i):SV_Target {
 float d=dissolve(i.local); clip(d);
 float3 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
 float lum=dot(tex,float3(.2126,.7152,.0722));
 float lit=smoothstep(-.04,.06,dot(normalize(i.n),GetMainLight().direction));
 // Desaturation deliberately removes gold/green from the original atlas.
 float3 body=lerp(_Dark.rgb,_BaseColor.rgb,lum*.45)*lerp(.35,1,lit);
 float3 p=i.local*_FlowScale-float3(0,0,_Time.y*_FlowSpeed);
 float n=noise(p); float veins=pow(saturate(1-abs(n*2-1)),18);
 float scaleDetail=smoothstep(.04,.18,length(float2(ddx(lum),ddy(lum)))*6);
 float hot=smoothstep(_GlowThreshold,1,lum)*_GlowFromAlbedo;
 float edge=(1-smoothstep(0,.08,d))*step(_Appear,.999);
 float rim=fres(i);
 float3 color=body+_Energy.rgb*(veins*(.2+scaleDetail)*_FlowStrength+rim*.12+hot)*_Intensity;
 color+=_Core.rgb*edge*.45*_Intensity;
 float band=smoothstep(1-_OutlineWidth,1,rim)*step(.001,_OutlineWidth);
 color=lerp(color,_OutlineColor.rgb,band*.85);
 return half4(MixFog(color,i.fog),1);
 }
 ENDHLSL
 }
 // URP's second supported forward tag: silhouette halo, no renderer feature needed.
 Pass {
 Name "EnergyHalo" Tags {"LightMode"="SRPDefaultUnlit"}
 Cull Front ZWrite Off Blend One One
 HLSLPROGRAM
 #pragma vertex HaloVert
 #pragma fragment HaloFrag
 #pragma multi_compile_fog
 V HaloVert(A a) {float3 original=a.p.xyz; a.p.xyz+=a.n*_HaloWidth; V o=Vert(a); o.local=original; return o;}
 half4 HaloFrag(V i):SV_Target {
 clip(dissolve(i.local)); float f=fres(i); float alpha=f*_HaloStrength*saturate(_Appear*5);
 return half4(MixFogColor(_Energy.rgb*alpha*_Intensity,half3(0,0,0),i.fog),0);
 }
 ENDHLSL
 }
 Pass {
 Name "DepthOnly" Tags {"LightMode"="DepthOnly"}
 ZWrite On ColorMask R Cull Back
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Depth
 half4 Depth(V i):SV_Target {clip(dissolve(i.local)); return 0;}
 ENDHLSL
 }
 }
 FallBack Off
}
