Shader "LegendsAscend/Ascension/Lightning"
{
    // LineRenderer bolt: uv.x along, uv.y across. White-hot core with coloured halo. Additive HDR.
    Properties
    {
        [HDR] _Tint("Halo", Color) = (0.4,0.3,3.5,1)
        [HDR] _CoreColor("Core", Color) = (3,3,4,1)
        _Intensity("Intensity", Range(0,6)) = 1
        _CoreWidth("Core width", Range(0.02,0.6)) = 0.16
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+40" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _CoreColor; float _Intensity, _CoreWidth;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; o.color = v.color; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float d = abs(i.uv.y - 0.5) * 2;
                float core = 1 - smoothstep(_CoreWidth * 0.5, _CoreWidth, d);
                float halo = pow(saturate(1 - d), 2.2);
                float3 rgb = (_Tint.rgb * i.color.rgb * halo + _CoreColor.rgb * core) * i.color.a * _Intensity;
                return half4(rgb, 0);
            }
            ENDHLSL
        }
    }
}
