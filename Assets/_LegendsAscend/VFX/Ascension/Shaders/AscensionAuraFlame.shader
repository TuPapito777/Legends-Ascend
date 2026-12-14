Shader "LegendsAscend/Ascension Aura Flame"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Flame Shape (Alpha x Luminance)", 2D) = "white" {}
        [NoScaleOffset] _NoiseTex("Grayscale Noise", 2D) = "white" {}
        _NoiseScale("Noise Scale", Float) = 1.6
        _NoiseScroll("Noise Scroll (UV/s)", Vector) = (0.15, 1.8, 0, 0)
        [HDR] _CoreColor("Core Color", Color) = (1.1, 0.9, 1.4, 1)
        [HDR] _MidColor("Mid Color", Color) = (0.65, 0.08, 1.3, 1)
        [HDR] _EdgeColor("Edge Color", Color) = (0.12, 0.01, 0.3, 1)
        _Intensity("Intensity", Float) = 2
        _Bands("Anime Bands", Float) = 3
        _Erosion("Life Erosion", Range(0, 1)) = 0.45
        _EdgeSoftness("Edge Softness", Range(0.005, 0.2)) = 0.04
        [Toggle(_CUSTOM1_SEED)] _UseCustom1Seed("Use Custom1.xy Seed", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "FlameUnlit"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ _CUSTOM1_SEED
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseScroll;
                float4 _CoreColor;
                float4 _MidColor;
                float4 _EdgeColor;
                float _NoiseScale;
                float _Intensity;
                float _Bands;
                float _Erosion;
                float _EdgeSoftness;
                float _UseCustom1Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                #if defined(_CUSTOM1_SEED)
                    float4 uv : TEXCOORD0; // xy: UV; zw: Custom1.xy (not UV2).
                #else
                    float2 uv : TEXCOORD0; // No missing components are read.
                #endif
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float4 uvAndSeed : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uvAndSeed = float4(input.uv.xy, 0.0, 0.0);
                #if defined(_CUSTOM1_SEED)
                    output.uvAndSeed.zw = input.uv.zw;
                #endif
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uvAndSeed.xy;
                float2 noiseUV = uv * _NoiseScale + _NoiseScroll.xy * _Time.y + input.uvAndSeed.zw;
                float4 shapeSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float shape = saturate(shapeSample.a * dot(shapeSample.rgb, float3(0.2126, 0.7152, 0.0722)));
                float noise = saturate(SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUV).r);
                float v = shape * noise;
                float lifeLoss = 1.0 - saturate(input.color.a);
                float threshold = lifeLoss * _Erosion + lifeLoss * 0.5;
                float alpha = smoothstep(threshold, threshold + max(_EdgeSoftness, 0.00001), v);

                float bands = max(_Bands, 1.0);
                float value = floor(v * bands) / bands;
                float3 color = lerp(_EdgeColor.rgb, _MidColor.rgb, saturate(value * 2.0));
                color = lerp(color, _CoreColor.rgb, saturate(value * 2.0 - 1.0));
                return float4(color * _Intensity * alpha * input.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
