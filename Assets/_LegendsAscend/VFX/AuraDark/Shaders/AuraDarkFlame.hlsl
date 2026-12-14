#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
TEXTURE2D(_Atlas); SAMPLER(sampler_Atlas);
CBUFFER_START(UnityPerMaterial)
float4 _Black, _Violet, _Crimson, _Rim, _BodyCenter;
float _Intensity, _Grid, _FPS, _Scroll, _Distort, _ParticleUV, _Additive;
CBUFFER_END
struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float4 color:COLOR; };
struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 worldPos:TEXCOORD1; float3 normalWS:TEXCOORD2; float4 color:COLOR; };
Varyings Vert(Attributes v) {
 Varyings o; o.worldPos=TransformObjectToWorld(v.positionOS.xyz); o.positionCS=TransformWorldToHClip(o.worldPos);
 o.normalWS=TransformObjectToWorldNormal(v.normalOS); o.uv=v.uv; o.color=v.color; return o;
}
half4 Frag(Varyings i):SV_Target {
 // Camera-facing corridor is removed in BOTH layers, including world-space particles.
 float3 view=normalize(_WorldSpaceCameraPos-_BodyCenter.xyz);
 float3 delta=i.worldPos-_BodyCenter.xyz;
 float along=dot(delta,view);
 float3 right=normalize(cross(float3(0,1,0),view)+float3(.00001,0,0));
 float3 up=cross(view,right);
 float corridor=length(float2(dot(delta,right),dot(delta,up)*.25));
 float window=smoothstep(.28*_BodyCenter.w,.46*_BodyCenter.w,corridor);
 float front=smoothstep(-.08*_BodyCenter.w,.08*_BodyCenter.w,along);
 float visibility=lerp(1,window,front);
 float2 localUV=i.uv;
 float2 uv=localUV;
 if(_ParticleUV<.5) {
  uv.x+=sin(uv.y*11-_Time.y*6)*_Distort;
  if(_Scroll>0) uv.y=frac(uv.y-_Time.y*_Scroll);
  localUV=clamp(uv,.016,.984);
  float idx=fmod(floor(_Time.y*_FPS),_Grid*_Grid);
  uv=(localUV+float2(fmod(idx,_Grid),_Grid-1-floor(idx/_Grid)))/_Grid;
 } else {
  // Recover frame-local UV, so every sprite fades before its bottom edge.
  localUV=frac(uv*_Grid);
 }
 half4 data=SAMPLE_TEXTURE2D(_Atlas,sampler_Atlas,uv);
 float baseFade=smoothstep(.02,.22,localUV.y)*(1-smoothstep(.94,.99,localUV.y));
 float alpha=data.a*baseFade*visibility*i.color.a*_Intensity;
 clip(alpha-.002);
 float facing=1-abs(dot(normalize(i.normalWS),GetWorldSpaceNormalizeViewDir(i.worldPos)));
 half3 rgb=lerp(_Black.rgb,_Violet.rgb,data.b);
 rgb=lerp(rgb,_Crimson.rgb,data.g);
 rgb+=_Rim.rgb*data.g*(.08+.18*facing);
 // Premultiplied output. HDR bounded per layer; no broad white cores.
 // Retain the original green cap for violet fire, allow neutral materials to stay gray.
 half greenLimit=clamp(_Crimson.g+.26*_Rim.g,.08,1.1);
 return half4(min(rgb,half3(1.4,greenLimit,1.1))*alpha*i.color.rgb,alpha);
}
