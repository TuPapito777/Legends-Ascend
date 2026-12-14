Shader "Legends Ascend/AuraDark Flame" {
 Properties {
 _Atlas("Packed atlas",2D)="white"{}
 _Black("Black",Color)=(0,0,0,1)
 [HDR]_Violet("Violet",Color)=(.018,.001,.045,1)
 [HDR]_Crimson("Crimson",Color)=(.85,.002,.035,1)
 [HDR]_Rim("Violet rim",Color)=(.24,.002,.6,1)
 [HideInInspector]_BodyCenter("Body center and scale",Vector)=(0,0,0,1)
 _Intensity("Intensity",Range(0,1))=1
 _Grid("Grid",Float)=6 _FPS("FPS",Float)=30 _Scroll("Vertical scroll",Float)=0
 _Distort("Angular distortion",Float)=.025 _ParticleUV("Particle sheet UV",Float)=0
 [HideInInspector]_Additive("Additive",Float)=0
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass {
 Tags {"LightMode"="SRPDefaultUnlit"}
 Blend One OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #include "AuraDarkFlame.hlsl"
 ENDHLSL
 }
 }
}
