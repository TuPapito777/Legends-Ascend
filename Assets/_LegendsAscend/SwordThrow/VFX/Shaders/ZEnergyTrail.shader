Shader "LegendsAscend/Z Energy Trail"
{
 Properties {
 [HDR]_Energy("Energy",Color)=(2.3,.12,5,1)
 [HDR]_Core("Core",Color)=(4,2.5,6,1)
 _Dark("Dark edges",Color)=(.018,.002,.045,.8)
 _Intensity("Intensity",Float)=1
 _NoiseScale("Noise scale",Float)=20
 _Scroll("Scroll",Float)=3
 [Toggle(_BLADE_WIND)] _BladeWind("Refract air along blade", Float)=0
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass {
 Tags {"LightMode"="SRPDefaultUnlit"}
 Blend One OneMinusSrcAlpha
 ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma shader_feature_local_fragment _BLADE_WIND
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#if defined(_BLADE_WIND)
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#endif
 CBUFFER_START(UnityPerMaterial)
 float4 _Energy,_Core,_Dark;
 float _Intensity,_NoiseScale,_Scroll;
 CBUFFER_END
 struct A {float4 p:POSITION; float2 uv:TEXCOORD0; float4 c:COLOR;};
 struct V {float4 p:SV_POSITION; float2 uv:TEXCOORD0; float4 c:COLOR;};
 V Vert(A a) {V o; o.p=TransformObjectToHClip(a.p.xyz); o.uv=a.uv; o.c=a.c; return o;}
 half4 Frag(V i):SV_Target {
 float width=abs(i.uv.y*2-1);
 float noise=.75+.25*sin(i.uv.x*_NoiseScale-_Time.y*_Scroll+sin(i.uv.x*37+_Time.y*2));
 float hot=pow(saturate(1-width),22)*noise;
 float3 color=lerp(_Dark.rgb,_Energy.rgb,smoothstep(.15,.7,1-width));
 color=lerp(color,_Core.rgb,hot);
 float alpha=pow(saturate(1-width*width),2)*i.c.a*_Dark.a;
 float3 rgb=color*_Intensity*alpha;
 #if defined(_BLADE_WIND)
 float2 screenUV=GetNormalizedScreenSpaceUV(i.p);
 float2 across=float2(ddx(i.uv.y),ddy(i.uv.y));
 across/=max(length(across),.00001);
 float slope=sin(i.uv.y*6.283)*i.c.a*noise;
 float2 shifted=saturate(screenUV+across*(_ScaledScreenParams.zw-1.0)*2.5*slope);
 rgb+=(SampleSceneColor(shifted)-SampleSceneColor(screenUV))*i.c.a*(1-width);
 #endif
 return half4(rgb,alpha);
 }
 ENDHLSL
 }
 }
}

