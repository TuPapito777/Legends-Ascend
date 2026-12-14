Shader "LegendsAscend/Ascension/Energy Particle"
{
    // Texture-free particle: _Shape 0 = tapered streak (stretched billboards), 1 = soft mist blob,
    // 2 = spark. Vertex colour drives tint/alpha; HDR via _Intensity. Premultiplied.
    Properties
    {
        _Intensity("Intensity", Range(0,8)) = 2
        _Shape("Shape", Range(0,2)) = 0
        _Occlude("Dark backing alpha", Range(0,1)) = 0
        _EdgeGlow("Mist: colour only on the fringe (black core)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+35" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AscensionCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Intensity, _Shape, _Occlude, _EdgeGlow;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; o.color = v.color; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float m; float edge = 0;
                if (_Shape < 0.5)
                {
                    // Stretched billboard: soft ellipse in quad space becomes a streak with tapered ends on either axis.
                    float r = length(p);
                    m = pow(saturate(1 - r), 1.6) * (0.6 + 0.4 * (1 - smoothstep(0.0, 0.35, min(abs(p.x), abs(p.y)))));
                }
                else if (_Shape < 1.5)
                {
                    float r = length(p);
                    float n = AscNoise(i.uv * 4 + i.color.a * 13);
                    if (_EdgeGlow > 0.001)
                    {
                        // Ragged smoke: noisy silhouette and a broken purple fringe (no clean "bubble" rings).
                        float n2 = AscFbm(i.uv * 5 + i.color.a * 7);
                        m = pow(saturate(1 - r + (n2 - 0.5) * 0.5), 2) * (0.6 + 0.4 * n);
                        edge = smoothstep(0.03, 0.12, m) * (1 - smoothstep(0.12, 0.3, m)) * smoothstep(0.35, 0.75, AscNoise(i.uv * 9 + i.color.a * 5));
                    }
                    else m = pow(saturate(1 - r), 2) * (0.55 + 0.45 * n);
                    m = saturate(m * (1 + 2.0 * _EdgeGlow)); // fringe mode = dense black smoke
                }
                else
                {
                    float r = length(p);
                    m = pow(saturate(1 - r), 6) + 0.6 * pow(saturate(1 - abs(p.x) * 6), 2) * pow(saturate(1 - abs(p.y)), 2);
                }
                m *= i.color.a;
                float3 rgb = i.color.rgb * _Intensity * (m * (1 - _EdgeGlow) + edge * i.color.a * _EdgeGlow);
                return half4(rgb, saturate(m * _Occlude));
            }
            ENDHLSL
        }
    }
}
