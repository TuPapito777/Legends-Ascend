// Charged sword (X), after the user's reference (in purple): a huge energy blade made of a narrow, blinding core
// in ONE purple hue (brighter at the heart) wrapped by jagged spikes swept back toward the hilt. Every element fades
// from purple next to the core to black at its own edge (gradient, as in the reference). Energy flows from the hilt
// UP to the tip and pulses.
// Drawn on SwordEnergy_X (crossed strips; uv.x across, uv.y hilt -> beyond the tip).
// Pass 1 bends the scene around the flame (URP opaque texture). Pass 2: premultiplied blend = additive glow plus
// the dark spikes that actually darken what is behind (a pure additive shader cannot draw them).
// _Charge (0..1+) is driven by script for the instant ignition flare.
Shader "LegendsAscend/Sword Energy Blade"
{
 Properties {
 [HDR]_Core("Core heart (same purple, brighter)",Color)=(3,.35,8,1)
 [HDR]_Body("Purple",Color)=(1.3,.12,3.4,1)
 [HDR]_Glow("Glow and core contour",Color)=(1.6,.25,4,1)
 _Dark("Edge colour (black)",Color)=(0,0,0,1)
 _DarkAlpha("Dark spikes opacity",Range(0,1))=.82
 _Intensity("Intensity",Float)=1
 _Charge("Charge / ignition flare",Float)=1
 _Speed("Flow speed",Float)=4.6
 _CoreWidth("Core half width (0..1 of strip)",Range(.05,.6))=.22
 _Width("Spikes max half width",Range(.2,1))=.95
 _BaseGather("Fan-out length from the hilt point (0..1)",Range(.02,.6))=.32
 _SpikeFreq("Spikes along the blade",Float)=4.6
 _SpikeFlow("Spike travel speed",Float)=.6
 _SizeMin("Smallest spike",Range(0,1))=.3
 _SizeMax("Biggest spike",Range(.5,2))=1.3
 _Thickness("Spike thinness (low = thick)",Range(.3,3))=.8
 _GlowFall("Glow falloff",Float)=7
 _Distortion("Scene distortion",Range(0,.05))=.014
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" "RenderType"="Transparent" "IgnoreProjector"="True"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Core,_Body,_Glow,_Dark;
 float _BaseGather,_DarkAlpha,_Intensity,_Charge,_Speed,_CoreWidth,_Width,_SpikeFreq,_SpikeFlow,_SizeMin,_SizeMax,_Thickness,_GlowFall,_Distortion;
 CBUFFER_END
 struct A {float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; float4 c:COLOR;};
 struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0; float4 c:COLOR;};
 float h21(float2 p){p=frac(p*float2(123.34,456.21));p+=dot(p,p+45.32);return frac(p.x*p.y);}
 float vn(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
  return lerp(lerp(h21(i),h21(i+float2(1,0)),f.x),lerp(h21(i+float2(0,1)),h21(i+1),f.x),f.y);}
 float fbm(float2 p){float s=0,a=.5;for(int k=0;k<4;k++){s+=a*vn(p);p=p*2.03+17.1;a*=.5;}return s;}
 // c.g = per-plane spike phase; c.a fades a plane as it turns edge-on (no flat card look)
 V Vert(A a){V o;float3 w=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(w);o.uv=a.uv;o.c=a.c;
  float facing=abs(dot(normalize(TransformObjectToWorldNormal(a.n)),normalize(GetWorldSpaceViewDir(w))));
  o.c.a=a.c.a*smoothstep(.1,.55,facing);return o;}
 // x: 0 axis .. 1 strip edge. Returns (coreW, outerW, taper, noise)
 float4 Shape(float2 uv,float ph){
  float t=_Time.y*_Speed, y=uv.y, x=abs(uv.x*2-1);
  // everything is born from ONE point at the hilt and fans out over the first _BaseGather of the blade
  float taper=pow(smoothstep(0,_BaseGather,y),.75)*pow(saturate(1-y),.7);
  float n=fbm(float2(uv.x*3.0+ph*13.7,y*4.0-t+ph*5.1));          // flows from the hilt up to the tip; each plane differs
  float coreW=_CoreWidth*taper*(.8+.4*n);
  // each tooth widens toward the tip and ends in a cut: the sharp points aim UP (toward the sword tip); the -x
  // term slants the outer points further up
  // smooth single-octave noise for the tooth cut: fine fbm here made the cut flicker per pixel (black speckles)
  float nl=vn(float2(uv.x*1.6+ph*13.7,y*2.2-t*.5+ph*5.1));
  float e=y*_SpikeFreq-x*2.4-t*_SpikeFlow+nl*.6+ph*.5;
  float s=frac(e);
  // every tooth gets its own size (small ... big) from its index; low exponent = thick, full spikes
  // the plane phase is quantised first: the hash amplified tiny interpolation errors into per-pixel speckles
  float amp=lerp(_SizeMin,_SizeMax,h21(float2(floor(e),floor(ph*8+.5)*3.7+1.3)));
  float tooth=pow(s,_Thickness)*amp;
  float outerW=_Width*taper*(.42+.58*tooth)*(.8+.4*fbm(float2(y*3.0-t*.5,1.7+ph*9.3)));
  return float4(coreW,outerW,taper,n);
 }
 ENDHLSL
 Pass {
 Name "EnergyRefraction" Tags {"LightMode"="SRPDefaultUnlit"}
 Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 half4 Frag(V i):SV_Target{
  float4 s=Shape(i.uv,i.c.g); float x=abs(i.uv.x*2-1);
  float m=smoothstep(s.y+.12,s.y-.02,x)*saturate(s.z*4);                          // whole silhouette, soft edge
  float t=_Time.y*_Speed;
  float2 off=(float2(vn(i.uv*float2(5,9)-float2(0,t)),vn(i.uv*float2(5,9)+7.7-float2(0,t)))*2-1)*_Distortion*_Charge;
  return half4(SampleSceneColor(saturate(GetNormalizedScreenSpaceUV(i.p)+off)),m*i.c.a);
 }
 ENDHLSL
 }
 Pass {
 Name "EnergyBlade" Tags {"LightMode"="UniversalForward"}
 Blend One OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 half4 Frag(V i):SV_Target{
  float4 s=Shape(i.uv,i.c.g); float x=abs(i.uv.x*2-1); float coreW=max(s.x,1e-3), outerW=s.y;
  float core=smoothstep(coreW,coreW*.45,x);
  float hot=smoothstep(coreW*.6,0,x);
  float r=saturate(x/coreW);                                                           // 0 axis .. 1 core edge
  float coreLine=smoothstep(.72,.9,r)*(1-smoothstep(.9,1.02,r));                     // thin bright contour: defines the beam
  float spikes=smoothstep(outerW,outerW-.025,x);
  // gradient of each spike: purple next to the core -> black at its own edge
  float d=saturate((x-coreW)/max(outerW-coreW,1e-3));
  float veins=.8+.4*vn(float2(i.uv.x*4+i.c.g*7,i.uv.y*6-_Time.y*_Speed*.9));   // low frequency: no per-pixel grain      // streaks rising through the spikes
  float3 spikeCol=lerp(_Body.rgb*.5*veins,_Dark.rgb,smoothstep(.0,.7,d));
  float glow=exp(-max(x-coreW,0)*_GlowFall)*s.z*(1-smoothstep(.2,.7,d));
  float tm=_Time.y;
  float pulse=1+.22*sin(tm*13)+.12*sin(tm*29+i.uv.y*8)+.15*(s.w-.5);
  float ch=max(_Charge,0);
  // inside the core: intense heart -> purple -> deep purple at its edge, with a thin bright contour
  float3 coreCol=lerp(_Body.rgb,_Body.rgb*.35,smoothstep(.35,.95,r));
  float3 add=(_Core.rgb*hot+coreCol*core*(1-hot)+_Glow.rgb*(glow*.3+coreLine*core*1.1))*_Intensity*pulse*ch;
  float a=spikes*(1-core)*_DarkAlpha*saturate(ch)*i.c.a;
  return half4(add*i.c.a+spikeCol*_Intensity*pulse*ch*a,a);
 }
 ENDHLSL
 }
 }
 FallBack Off
}
