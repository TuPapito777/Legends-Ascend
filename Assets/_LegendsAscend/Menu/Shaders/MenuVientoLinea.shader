Shader "Legends Ascend/Menu/VientoLinea"
{
    // Línea de viento para partículas estiradas: brillo aditivo, borde suave a lo ancho y extremos que se desvanecen.
    Properties
    {
        [HDR] _Color ("Color", Color) = (1.1, 1.15, 1.25, 1)
        [HideInInspector] _MainTex ("Textura (la pide uGUI; no se usa)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Color;

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            V vert(A a)
            {
                V o;
                o.pos = TransformObjectToHClip(a.pos.xyz);
                o.uv = a.uv;
                o.color = a.color;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float ancho = smoothstep(0.5, 0.0, abs(i.uv.y - 0.5));
                float largo = sin(saturate(i.uv.x) * 3.14159);
                float a = ancho * ancho * largo;
                return half4(_Color.rgb * i.color.rgb, a * i.color.a);
            }
            ENDHLSL
        }
    }
}
