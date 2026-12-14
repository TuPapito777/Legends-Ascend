Shader "LegendsAscend/Cine/Energy"
{
 Properties { [HDR] _Tint("Tint",Color)=(2,.04,1.8,1) _Mode("0 energy 1 glint 2 smoke 3 rock 4 veins",Float)=0 _Strength("Veins strength",Float)=0 _Age("Cooling age",Float)=0 [HideInInspector] _DstBlend("Destination blend",Float)=10 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
 Pass {
 Blend SrcAlpha [_DstBlend]
 ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint; float _Mode,_Strength,_Age,_DstBlend;
 CBUFFER_END
 struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; };
 struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 local:TEXCOORD1; half4 color:COLOR; };
 V Vert(A a) { V o; float3 world=TransformObjectToWorld(a.positionOS.xyz); if(_Mode>3.5)world+=TransformObjectToWorldNormal(a.normalOS)*.002;
 o.positionCS=TransformWorldToHClip(world); o.uv=a.uv; o.local=a.positionOS.xyz; o.color=a.color; return o; }
 half4 Frag(V i):SV_Target {
 float2 q=(i.uv-.5)*2; float r=length(q); float mask=saturate(1-r); float3 rgb=_Tint.rgb;
 if(_Mode<.5)mask=pow(saturate(1-abs(q.y)),3);
 else if(_Mode<1.5) { float star=pow(saturate(1-min(abs(q.x),abs(q.y))*20),2)*pow(saturate(1-r),2); mask=star; }
 else if(_Mode<2.5) { float noise=.7+.3*sin(q.x*13+sin(q.y*9)+_Time.y); mask=pow(saturate(1-r),2)*noise; }
 else if(_Mode<3.5)mask=1;
 else { float3 p=i.local*14; float v=abs(sin(p.x+sin(p.y*1.8)+sin(p.z*2.3))*cos(p.z+p.y*.7));
 mask=(1-smoothstep(.02,.075,v))*_Strength; rgb=lerp(float3(2.4,.015,.08),_Tint.rgb,.5+.5*sin(p.y*.3+_Time.y)); }
 return half4(rgb*i.color.rgb,mask*_Tint.a*i.color.a);
 }
 ENDHLSL
 }
 }
}
