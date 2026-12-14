Shader "LegendsAscend/Ascension/Dark Lightning"
{
    // LineRenderer ray with a BLACK core and a violet halo (premultiplied), for the dark rays bursting from the body.
    Properties
    {
        [HDR] _Tint("Halo", Color) = (1.6,0.2,3.4,1)
        _Intensity("Intensity", Range(0,6)) = 1
        _CoreWidth("Core width", Range(0.05,0.8)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+42" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Intensity, _CoreWidth;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; o.color = v.color; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float d = abs(i.uv.y - 0.5) * 2;
                float core = 1 - smoothstep(_CoreWidth * 0.6, _CoreWidth, d);
                float halo = pow(saturate(1 - d), 2) * (1 - core);
                // Tapered tip toward the end of the ray.
                float taper = 1 - smoothstep(0.7, 1.0, i.uv.x);
                float k = saturate(_Intensity) * i.color.a * taper;
                float3 rgb = _Tint.rgb * halo * _Intensity * i.color.a * taper;
                return half4(rgb, core * k);
            }
            ENDHLSL
        }
    }
}
