Shader "LegendsAscend/Ascension/Dark Energy Pool"
{
    // Ground quad (uv centred). A swirling dark mass at the aura's base so the flames rise from a source.
    // Premultiplied: darkens what is below it, with a thin violet rim glowing around the dark core.
    Properties
    {
        _Darkness("Darkness", Range(0,1)) = 0.85
        _Radius("Core radius (0-0.5)", Range(0,0.5)) = 0.32
        [HDR] _Rim("Rim glow", Color) = (1.2,0.15,2.6,1)
        _RimIntensity("Rim intensity", Range(0,4)) = 1
        _Tint("Core tint", Color) = (0.03,0.0,0.06,1)
        _Swirl("Swirl speed", Float) = 0.6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+6" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AscensionCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Rim, _Tint; float _Darkness, _Radius, _RimIntensity, _Swirl;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.uv - 0.5;
                float r = length(p);
                float ang = atan2(p.y, p.x);
                // Swirling, ragged edge: spiral arms of smoke drawn inward.
                float spiral = AscFbm(float2(ang * 1.6 + r * 9 - t * _Swirl, r * 6 - t * 0.4));
                float edge = _Radius * (0.78 + 0.45 * spiral);
                float core = 1 - smoothstep(edge * 0.55, edge, r);
                float wisps = smoothstep(0.55, 0.8, AscFbm(float2(ang * 3 + t * _Swirl * 1.5, r * 14 - t))) * (1 - smoothstep(edge, edge * 1.6, r));
                float alpha = saturate((core + wisps * 0.5) * _Darkness);
                float rim = smoothstep(edge * 0.6, edge * 0.92, r) * (1 - smoothstep(edge * 0.92, edge * 1.15, r));
                float3 rgb = _Tint.rgb * alpha + _Rim.rgb * rim * _RimIntensity * (0.6 + 0.4 * spiral);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
