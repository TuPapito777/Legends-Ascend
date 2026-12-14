Shader "LegendsAscend/Locomotion Shield URP" {
 Properties { _Opacity("Opacity",Range(0,1))=1 [HDR]_Tint("Rim color",Color)=(.38,.3,1.3,1) _Fill("Fill alpha",Range(0,1))=.025 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass { Tags {"LightMode"="SRPDefaultUnlit"} Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float _Opacity,_Fill;float4 _Tint;
 CBUFFER_END
 struct A {float4 p:POSITION;float3 n:NORMAL;};
 struct V {float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;};
 V Vert(A a){V o;o.w=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(a.n);return o;}
 half4 Frag(V i):SV_Target {
 float rim=pow(1-saturate(abs(dot(normalize(i.n),GetWorldSpaceNormalizeViewDir(i.w)))),2.5);
 float ripple=.85+.15*sin(i.w.y*16-_Time.y*2);
 return half4(lerp(float3(.025,.015,.1),_Tint.rgb,rim),(_Fill+rim*.62)*_Opacity*ripple);
 }
 ENDHLSL
 } } }

