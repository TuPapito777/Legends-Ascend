Shader "Legends Ascend/AuraDark Bolt" {
 Properties { [HDR]_Tint("Tint",Color)=(1,.005,.1,1) _Intensity("Intensity",Float)=1 }
 SubShader { Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10"}
 Pass { Blend One One ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint; float _Intensity;
 CBUFFER_END
 struct A {float4 pos:POSITION;float4 color:COLOR;};struct V{float4 pos:SV_POSITION;float4 color:COLOR;};
 V Vert(A a){V o;o.pos=TransformObjectToHClip(a.pos.xyz);o.color=a.color;return o;}
 half4 Frag(V i):SV_Target{return half4(_Tint.rgb*i.color.rgb*i.color.a*_Intensity,1);}
 ENDHLSL
 }
 }
}
