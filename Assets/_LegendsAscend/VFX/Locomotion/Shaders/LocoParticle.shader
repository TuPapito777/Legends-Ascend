Shader "LegendsAscend/Locomotion Particle URP" {
 Properties { _MainTex("Texture",2D)="white"{} _Tint("Tint",Color)=(1,1,1,1) _Angular("Rock silhouette",Range(0,1))=0 _EnergyMode("Energy",Range(0,1))=0 _Glow("Glow",Float)=1 _Flame("Flame",Range(0,1))=0 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass { Tags {"LightMode"="SRPDefaultUnlit"} Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
 CBUFFER_START(UnityPerMaterial)
 float4 _MainTex_ST,_Tint;float _Angular,_EnergyMode,_Glow,_Flame;
 CBUFFER_END
 struct A {float4 p:POSITION;float2 uv:TEXCOORD0;float4 c:COLOR;};
 struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float4 c:COLOR;};
 V Vert(A a){V o;o.p=TransformObjectToHClip(a.p.xyz);o.uv=TRANSFORM_TEX(a.uv,_MainTex);o.c=a.c;return o;}
 half4 Frag(V i):SV_Target {
 float2 q=i.uv*2-1;
 float2 flame=q;
 flame.x+=sin(q.y*9+_Time.y*7)*.16*(1-q.y*q.y);
 flame.x/=max(.18,1-(q.y+1)*.35);
 q=lerp(q,flame,_Flame);
 float r=lerp(length(q),abs(q.x)*.8+abs(q.y),_Angular);
 float mask=1-smoothstep(lerp(.28,.65,_Angular),1,r);
 half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
 half4 c=tex*_Tint*i.c;
 float core=pow(saturate(1-r*3.5),3);
 float3 energy=lerp(float3(.018,.004,.04),c.rgb*_Glow,(1-smoothstep(.3,.9,r)));
 energy=lerp(energy,float3(2.8,2.2,3.2),core);
 return half4(lerp(c.rgb,energy,_EnergyMode),c.a*mask);
 }
 ENDHLSL
 } } }


