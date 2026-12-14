Shader "LegendsAscend/Ascension/Impact Backdrop"
{
    // Anime impact frame: full-screen camera-facing quad (ZTest Always) drawn before the skin shell (queue +4),
    // which then depth-tests against the body and paints it as a black silhouette over a white field with black,
    // jagged radial strokes. Opaque write, no depth write.
    Properties
    {
        _Paper("Paper", Color) = (1,0.98,0.95,1)
        _Ink("Ink", Color) = (0,0,0,1)
        _Density("Stroke density", Float) = 70
        _Seed("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One Zero ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AscensionCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Paper, _Ink; float _Density, _Seed;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 d = i.uv - 0.5;
                float r = length(d);
                float ang = atan2(d.y, d.x) * 0.15915494 + 0.5;
                float a = ang * _Density;
                float cell = floor(a);
                float seed = AscHash11(cell + _Seed * 17.1);
                // Jagged stroke: width modulated along the radius, starting at a random distance from the centre.
                float jag = AscNoise(float2(cell * 3.1 + _Seed, r * 38));
                float w = lerp(0.08, 0.5, seed) * (0.55 + 0.9 * jag);
                float stroke = 1 - smoothstep(w, w + 0.06, abs(frac(a) - 0.5) * 2);
                float start = 0.06 + seed * 0.22;
                float ink = stroke * smoothstep(start, start + 0.04, r) * step(0.42, seed);
                // Heavy black masses at the frame edge.
                ink = max(ink, smoothstep(0.42, 0.55, r + (AscNoise(float2(ang * 40, _Seed)) - 0.5) * 0.12));
                return half4(lerp(_Paper.rgb, _Ink.rgb, saturate(ink)), 1);
            }
            ENDHLSL
        }
    }
}
