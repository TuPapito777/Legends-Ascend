Shader "Legends Ascend/AuraDark Silhouette" {
 Properties { _Strength("Intensity",Range(0,1))=0 _TattooMask("Optional tattoo mask",2D)="black"{} _UseTattoo("Use tattoo",Float)=0 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+15" "RenderType"="Opaque" }
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back Offset -1,-1
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_TattooMask); SAMPLER(sampler_TattooMask);
 CBUFFER_START(UnityPerMaterial)
 float _Strength, _UseTattoo;
 CBUFFER_END
 struct A {float4 pos:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;};
 struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 local:TEXCOORD1;float3 normalWS:TEXCOORD2;};
 V Vert(A a){V o;o.pos=TransformObjectToHClip(a.pos.xyz+a.normal*.00008);o.uv=a.uv;o.local=a.pos.xyz;o.normalWS=TransformObjectToWorldNormal(a.normal);return o;}
 half4 Frag(V i):SV_Target {
  clip(_Strength-.001);
  // Angular branched vein paths in UV space; no animated sliding over the body.
  float v=abs(frac(i.uv.x*17+abs(frac(i.uv.y*9)*2-1)*.7)-.5);
  float vein=1-step(.025,v);
  vein=lerp(vein,step(.45,SAMPLE_TEXTURE2D(_TattooMask,sampler_TattooMask,i.uv).r),_UseTattoo);
  float shade=saturate(dot(normalize(i.normalWS),normalize(float3(-.4,.7,.5))));
  half3 skin=half3(.009,.002,.018)+half3(.027,.008,.035)*shade;
  return half4(lerp(skin,half3(1.15,.003,.025),vein)*lerp(.7,1,_Strength),_Strength*.28);
 }
 ENDHLSL
 }
 }
}
