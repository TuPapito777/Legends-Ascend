Shader "LegendsAscend/Locomotion Afterimage URP" {
 Properties { _Tint("Tint",Color)=(.28,.015,.38,.45) }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass { Tags {"LightMode"="SRPDefaultUnlit"} Blend One OneMinusSrcAlpha ZWrite Off Cull Back
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint;
 CBUFFER_END
 struct A {float4 p:POSITION;float3 n:NORMAL;};struct V {float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 w:TEXCOORD1;};
 V Vert(A a){V o;o.w=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(o.w);o.n=TransformObjectToWorldNormal(a.n);return o;}
 half4 Frag(V i):SV_Target {float rim=pow(1-saturate(abs(dot(normalize(i.n),GetWorldSpaceNormalizeViewDir(i.w)))),2);float a=_Tint.a*(.08+rim*.45);float3 dark=float3(.008,.001,.012);float3 red=float3(.25,.004,.018);float3 c=lerp(dark,lerp(red,_Tint.rgb,rim),rim);return half4(c*a,a);}
 ENDHLSL
 } } }
