Shader "LegendsAscend/Ascension/Ground Energy"
{
    // Flat quad on the ground (uv centred at 0.5). Molten crack network + radial glow pool. Additive HDR.
    Properties
    {
        [HDR] _Glow("Pool glow", Color) = (2.4,0.15,0.9,1)
        [HDR] _Crack("Cracks", Color) = (4,0.3,0.6,1)
        _Intensity("Intensity", Range(0,6)) = 1
        _Radius("Pool radius (0-0.5)", Range(0,0.5)) = 0.3
        _CrackReach("Crack reach (0-0.5)", Range(0,0.5)) = 0.45
        _CrackScale("Crack scale", Float) = 9
        _Pulse("Pulse", Range(0,1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One One ZWrite Off ZTest LEqual Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AscensionCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Glow, _Crack; float _Intensity, _Radius, _CrackReach, _CrackScale, _Pulse;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.uv - 0.5;
                float r = length(p);
                float pool = pow(saturate(1 - r / max(0.001, _Radius)), 1.6);
                float2 warp = float2(AscFbm(p * 6 + t * 0.2), AscFbm(p * 6 - t * 0.17)) - 0.5;
                float edge = AscVoronoiEdge((p + warp * 0.05) * _CrackScale);
                float crack = 1 - smoothstep(0.006, 0.03, edge);
                float reach = 1 - smoothstep(_CrackReach * 0.6, _CrackReach, r + (AscNoise(p * 14) - 0.5) * 0.06);
                float flicker = 1 + _Pulse * (AscNoise(float2(t * 7, r * 9)) - 0.5) * 2;
                float outer = 1 - smoothstep(0.42, 0.5, r);
                float3 rgb = (_Glow.rgb * pool * 0.7 + _Crack.rgb * crack * reach * (0.45 + 0.55 * pool)) * flicker * outer;
                return half4(max(rgb * _Intensity, 0), 0);
            }
            ENDHLSL
        }
    }
}
