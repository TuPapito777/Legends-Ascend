Shader "LegendsAscend/Ascension/Energy Ring"
{
    // Flat annulus (uv.x angle 0-1, uv.y inner->outer). Orbit rings use broken arcs that rotate,
    // shockwaves use a solid leading edge with eroded noise and an inner trailing glow. Additive HDR.
    Properties
    {
        [HDR] _Color("Colour", Color) = (1.2,1.6,3.5,1)
        [HDR] _Hot("Leading edge", Color) = (4,3,4,1)
        _Intensity("Intensity", Range(0,6)) = 1
        _Arcs("Arc count (0 = solid ring)", Float) = 3
        _ArcFill("Arc fill", Range(0,1)) = 0.55
        _Spin("Spin", Float) = 0.35
        _Erode("Noise erosion", Range(0,1)) = 0.3
        _Trail("Inner trail", Range(0,1)) = 0.4
        _Seed("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AscensionCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _Hot; float _Intensity, _Arcs, _ArcFill, _Spin, _Erode, _Trail, _Seed;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float a = frac(i.uv.x + t * _Spin + _Seed * 0.13);
                float r = i.uv.y;
                // Leading (outer) edge bright, soft trailing glow toward inside.
                float edge = smoothstep(0.55, 0.88, r) * (1 - smoothstep(0.9, 1.0, r));
                float trail = smoothstep(0.0, 0.85, r) * (1 - smoothstep(0.85, 1.0, r)) * _Trail;
                float n = AscNoiseWrap(float2(a * 48 + _Seed * 11, r * 3 - t * 2), 48);
                float erosion = smoothstep(_Erode - 0.1, _Erode + 0.1, n * 0.6 + 0.4 * AscNoiseWrap(float2(a * 12 + _Seed, t * 0.7), 12));
                float arcs = 1;
                if (_Arcs > 0.5)
                {
                    float seg = frac(a * floor(_Arcs));
                    float len = _ArcFill * (0.6 + 0.4 * AscHash11(floor(a * floor(_Arcs)) + _Seed));
                    arcs = smoothstep(0, 0.08, seg) * (1 - smoothstep(len - 0.12, len, seg));
                    arcs *= lerp(0.55, 1, seg / max(0.01, len)); // brighter head, fading tail
                }
                float m = (edge + trail) * erosion * arcs;
                float3 rgb = lerp(_Color.rgb, _Hot.rgb, edge * erosion) * m * _Intensity;
                return half4(max(rgb, 0), 0);
            }
            ENDHLSL
        }
    }
}
