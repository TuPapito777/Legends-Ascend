Shader "LegendsAscend/Cine/Cracks"
{
 Properties { [HDR] _Tint("Energy",Color)=(2,.02,.15,1) _Age("Cooling 0..1",Range(0,1))=0 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" }
 Pass {
 Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 Offset -1,-1
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint; float _Age;
 CBUFFER_END
 struct A { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
 struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
 V Vert(A a) { V o; o.positionCS=TransformObjectToHClip(a.positionOS.xyz); o.uv=a.uv; return o; }
 half4 Frag(V i):SV_Target {
 float2 q=(i.uv-.5)*2; float radius=length(q); float angle=atan2(q.y,q.x);
 float jag=sin(radius*29)*.09+sin(radius*67)*.025;
 float branches=abs(sin((angle+jag)*6.5));
 float forks=abs(sin(angle*13+radius*10))*1.5;
 float dist=min(branches,forks); float aa=max(fwidth(dist),.008);
 float mask=(1-smoothstep(.012,.025+aa,dist))*(1-smoothstep(.25,1,radius))*smoothstep(.015,.07,radius);
 float heat=pow(saturate(1-_Age),2);
 float3 rgb=lerp(float3(.006,.002,.01),_Tint.rgb,heat);
 return half4(rgb,mask*saturate((1-_Age)*6));
 }
 ENDHLSL
 }
 }
}
