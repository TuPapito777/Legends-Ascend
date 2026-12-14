// Charged sword (X): volumetric core. A tapered tube around the blade lit like a beam of energy in ONE purple hue:
// brightest at the centre of the silhouette, fading to BLACK at its rim (premultiplied blend darkens behind it),
// streaks flowing from the hilt up to the tip and a small unstable wobble. _Charge driven by SwordChargeVisual.
Shader "LegendsAscend/Sword Energy Core"
{
 Properties {
 [HDR]_Core("Centre (same purple, brighter)",Color)=(3,.35,8,1)
 [HDR]_Body("Purple",Color)=(1.3,.12,3.4,1)
 _RimDark("Black rim strength",Range(0,1))=.85
 _Intensity("Intensity",Float)=1
 _Charge("Charge / ignition flare",Float)=1
 _Speed("Flow speed",Float)=4.6
 _Wobble("Surface wobble (object units)",Float)=.012
 _Streaks("Flow streaks",Range(0,1))=.55
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+31" "RenderType"="Transparent" "IgnoreProjector"="True"}
 Pass {
 Name "EnergyCore" Tags {"LightMode"="UniversalForward"}
 Blend One OneMinusSrcAlpha ZWrite Off Cull Back
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Core,_Body; float _RimDark,_Intensity,_Charge,_Speed,_Wobble,_Streaks;
 CBUFFER_END
 struct A {float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0;};
 struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0; float3 w:TEXCOORD1; float3 n:TEXCOORD2;};
 float h21(float2 p){p=frac(p*float2(123.34,456.21));p+=dot(p,p+45.32);return frac(p.x*p.y);}
 float vn(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
  return lerp(lerp(h21(i),h21(i+float2(1,0)),f.x),lerp(h21(i+float2(0,1)),h21(i+1),f.x),f.y);}
 V Vert(A a){
  V o; float t=_Time.y*_Speed;
  float wob=(vn(float2(a.uv.x*6,a.uv.y*10-t*1.5))-.5)*2;
  float3 p=a.p.xyz+a.n*_Wobble*wob*saturate(_Charge);
  o.w=TransformObjectToWorld(p); o.p=TransformWorldToHClip(o.w); o.uv=a.uv; o.n=TransformObjectToWorldNormal(a.n); return o; }
 half4 Frag(V i):SV_Target{
  float facing=saturate(abs(dot(normalize(i.n),normalize(GetWorldSpaceViewDir(i.w)))));
  float t=_Time.y*_Speed;
  float streak=lerp(1,.55+.9*vn(float2(i.uv.x*10,i.uv.y*9-t*2.2)),_Streaks);
  float centre=pow(facing,2.2);
  float3 col=lerp(_Body.rgb,_Core.rgb,centre);
  float pulse=1+.2*sin(_Time.y*13)+.1*sin(_Time.y*31+i.uv.y*9);
  float fadeEnds=smoothstep(0,.05,i.uv.y)*smoothstep(1,.9,i.uv.y);
  float ch=max(_Charge,0);
  float lightK=smoothstep(.15,.75,facing);                       // purple glow only towards the centre
  float rim=pow(1-facing,1.4)*_RimDark*saturate(ch)*fadeEnds;    // gradient to black at the silhouette
  return half4(col*lightK*streak*pulse*_Intensity*ch*fadeEnds,rim);
 }
 ENDHLSL
 }
 }
 FallBack Off
}
