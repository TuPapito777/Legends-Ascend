Shader "LegendsAscend/Ascension Aura Smoke"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Smoke Shape (Alpha x Luminance)", 2D) = "white" {}
        [NoScaleOffset] _NoiseTex("Grayscale Noise", 2D) = "white" {}
        _NoiseScale("Noise Scale", Float) = 1.2
        _NoiseScroll("Noise Scroll (UV/s)", Vector) = (0.05, 0.6, 0, 0)
        _SmokeColor("Smoke Color", Color) = (0.03, 0.01, 0.05, 1)
        [HDR] _RimColor("Rim Color", Color) = (0.65, 0.08, 1.3, 1)
        _RimWidth("Rim Width", Range(0, 0.3)) = 0.08
        _Opacity("Opacity", Range(0, 1)) = 0.85
        _Erosion("Life Erosion", Range(0, 1)) = 0.5
        _EdgeSoftness("Edge Softness", Range(0.005, 0.2)) = 0.03
        [Toggle(_CUSTOM1_SEED)] _UseCustom1Seed("Use Custom1.xy Seed", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "SmokeUnlit"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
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
                float4 _SmokeColor;
                float4 _RimColor;
                float _NoiseScale;
                float _RimWidth;
                float _Opacity;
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
                    float2 uv : TEXCOORD0;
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
                float lifeAlpha = saturate(input.color.a);
                float lifeLoss = 1.0 - lifeAlpha;
                float threshold = lifeLoss * _Erosion + lifeLoss * 0.5;
                float softness = max(_EdgeSoftness, 0.00001);
                float alpha = smoothstep(threshold, threshold + softness, v);

                // Narrow band inside the surviving shape; width zero disables it.
                // Limit feathering to half the band so a narrow rim stays distinct.
                float width = max(_RimWidth, 0.0);
                float rimFeather = max(min(softness, width * 0.5), 0.00001);
                float distanceToEdge = v - threshold;
                float rimEnd = max(width, 0.00002);
                float rimMask = step(0.00001, width) * step(0.0, distanceToEdge)
                    * (1.0 - smoothstep(max(rimEnd - rimFeather, 0.0), rimEnd, distanceToEdge));

                float3 color = lerp(_SmokeColor.rgb, _RimColor.rgb, rimMask) * input.color.rgb;
                return float4(color, alpha * _Opacity * sqrt(lifeAlpha));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
