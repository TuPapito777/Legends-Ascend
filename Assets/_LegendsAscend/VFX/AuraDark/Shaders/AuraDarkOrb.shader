Shader "Legends Ascend/AuraDark Orb" {
 Properties {
 [HDR]_Tint("Energy tint",Color)=(1,.003,.045,1)
 _Intensity("Intensity",Range(0,1))=1
 [HideInInspector]_BodyCenter("Body center",Vector)=(0,0,0,1)
 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent"}
 Pass { Tags {"LightMode"="SRPDefaultUnlit"} Blend One OneMinusSrcAlpha ZWrite Off Cull Back
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint, _BodyCenter; float _Intensity;
 CBUFFER_END
 struct A {float4 pos:POSITION;float3 normal:NORMAL;};
 struct V {float4 pos:SV_POSITION;float3 local:TEXCOORD0;float3 world:TEXCOORD1;float3 normal:TEXCOORD2;};
 V Vert(A a){V o;o.world=TransformObjectToWorld(a.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.local=a.pos.xyz;o.normal=TransformObjectToWorldNormal(a.normal);return o;}
 float Hash3(float3 p){p=frac(p*.3183099+.1);p*=17;return frac(p.x*p.y*p.z*(p.x+p.y+p.z));}
 float Noise3(float3 p){float3 g=floor(p),f=frac(p);f=f*f*(3-2*f);
 return lerp(lerp(lerp(Hash3(g),Hash3(g+float3(1,0,0)),f.x),lerp(Hash3(g+float3(0,1,0)),Hash3(g+float3(1,1,0)),f.x),f.y),lerp(lerp(Hash3(g+float3(0,0,1)),Hash3(g+float3(1,0,1)),f.x),lerp(Hash3(g+float3(0,1,1)),Hash3(g+1),f.x),f.y),f.z);}
 half4 Frag(V i):SV_Target {
  float3 n=normalize(i.normal),v=GetWorldSpaceNormalizeViewDir(i.world);
  float nv=saturate(dot(n,v));float rim=pow(1-nv,2.6);
  float3 p=i.local*6+float3(0,_Time.y*.17,0);
  float warp=Noise3(p*1.7+13.2);
  float field=Noise3(p+warp*.8);
  float dist=abs(field-.5);float aa=max(fwidth(dist),.004);
  float vein=1-smoothstep(.024-aa,.024+aa,dist);
  float veinLip=(1-smoothstep(.024,.065,dist))*(1-vein);
  // Stable broad highlight and sharp glint respond to camera and real spherical normals.
  float3 key=normalize(float3(-.45,.75,-.5));
  float spec=pow(saturate(dot(n,normalize(v+key))),100);
  float glint=pow(saturate(dot(n,normalize(v+float3(.6,.8,.3)))),220);
  float body=pow(nv,.65)*(.16+.18*Noise3(p*.6-_Time.y*.1));
  float pulse=1+.1*sin(_Time.y*3.4+i.world.y*2);
  half3 rgb=_Tint.rgb*(body+rim*7+veinLip*.7)*pulse;
  rgb=lerp(rgb,half3(.008,.001,.018),vein*.96);
  rgb+=half3(1,.72,.86)*(spec*4+glint*2);
  float alpha=lerp(.88,.98,saturate(rim+vein+spec));
  return half4(rgb*alpha*_Intensity,alpha*_Intensity);
 }
 ENDHLSL
 } }
}
