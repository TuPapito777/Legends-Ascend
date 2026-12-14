Shader "LegendsAscend/Ascension/Aura Flames"
{
    // Vertical streak flames on an open procedural cylinder (uv.x around, uv.y up). Premultiplied HDR.
    Properties
    {
        [HDR] _Edge("Charge edge", Color) = (0.25,0.12,2.6,1)
        [HDR] _Mid("Charge mid", Color) = (2.6,0.12,1.4,1)
        [HDR] _Core("Charge core", Color) = (4.0,0.9,1.4,1)
        [HDR] _GoldEdge("Gold edge", Color) = (1.6,0.35,0.02,1)
        [HDR] _GoldMid("Gold mid", Color) = (3.2,1.6,0.25,1)
        [HDR] _GoldCore("Gold core", Color) = (5.0,4.0,1.8,1)
        _Gold("Gold blend", Range(0,1)) = 0
        _Intensity("Intensity", Range(0,4)) = 1
        _Columns("Streak columns", Float) = 22
        _Scroll("Upward scroll", Float) = 1.6
        _Height("Flame reach (0-1)", Range(0,1.2)) = 0.85
        _Ragged("Top raggedness", Range(0,1)) = 0.55
        _Occlude("Dark backing alpha", Range(0,1)) = 0.35
        _Seed("Seed", Float) = 0
        _Fill("Interior glow (charge)", Range(0,1)) = 0.08
        _BaseDark("Dark root at the base", Range(0,1)) = 0.9
        _Envelope("Body envelope morph", Range(0,1)) = 0
        _BodyCenter("Body centre xyz / scale", Vector) = (0,1,0,1)
        _Corridor("Front corridor fade", Range(0,1)) = 0.8
        _CorridorRadius("Corridor radius", Float) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "AscensionAura"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AscensionCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Edge, _Mid, _Core, _GoldEdge, _GoldMid, _GoldCore, _BodyCenter;
                float _Gold, _Intensity, _Columns, _Scroll, _Height, _Ragged, _Occlude, _Seed, _Corridor, _CorridorRadius, _Fill, _BaseDark, _Envelope;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 worldPos : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                // Envelope morph: the flared eruption cylinder becomes a body-hugging flame shape (narrow at the feet,
                // widest around the torso, closing above the head) for the persistent aura.
                float y = v.uv.y;
                float rFlare = 0.72 + 0.55 * y + 0.06 * sin(y * 3.14159);
                float rEnv = 0.42 + 0.62 * sin(saturate(y * 1.12) * 3.14159 * 0.92) - 0.25 * saturate((y - 0.75) * 4);
                float3 pos = v.positionOS.xyz;
                pos.xz *= lerp(1.0, max(0.12, rEnv) / rFlare, _Envelope);
                Varyings o; o.worldPos = TransformObjectToWorld(pos);
                o.positionCS = TransformWorldToHClip(o.worldPos); o.uv = v.uv; return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float cols = max(4, floor(_Columns));
                float2 uv = i.uv;
                // Lateral sway that grows with height: flames lick and bend.
                float sway = (AscNoiseWrap(float2(uv.x * 5 + _Seed, uv.y * 2.2 - t * 1.3), 5) - 0.5) * 0.09 * uv.y;
                float u = frac(uv.x + sway);
                // Vertical streaks: noise stretched along y, scrolling upward fast.
                float streak = AscFbmWrap(float2(u * cols + _Seed * 7, uv.y * 1.35 - t * _Scroll), cols);
                float fine = AscNoiseWrap(float2(u * cols * 3 + _Seed, uv.y * 3.0 - t * _Scroll * 1.8), cols * 3);
                // Per-column reach makes the irregular jagged silhouette of the aura.
                float reach = _Height * (1 - _Ragged + _Ragged * AscNoiseWrap(float2(u * cols * 0.5 + _Seed * 3, t * 0.9), cols * 0.5));
                float topFade = 1 - smoothstep(reach * 0.55, reach, uv.y + (fine - 0.5) * 0.18);
                float bottomFade = smoothstep(0.0, lerp(0.02, 0.14, _Envelope), uv.y);
                // Flames rise out of a dark root: the base is a solid dark mass, colour ignites higher up.
                float colorRise = smoothstep(0.03, 0.28, uv.y);
                float baseDark = 1 - smoothstep(0.02, 0.24, uv.y);
                float threshold = lerp(0.42, 0.62, saturate(uv.y / max(0.05, reach)));
                float s = streak * 0.8 + fine * 0.35;
                float body = smoothstep(threshold, threshold + 0.05, s);
                float mask = saturate(body * topFade * bottomFade);
                // Reference look: dark tongues outlined by narrow saturated rims (outer cool, inner hot).
                float rimOuter = body * (1 - smoothstep(threshold + lerp(0.02, 0.012, _Envelope), threshold + lerp(0.07, 0.04, _Envelope), s));
                float rimInner = smoothstep(threshold + 0.06, threshold + 0.09, s) * (1 - smoothstep(threshold + 0.09, threshold + 0.14, s));
                float tips = (1 - smoothstep(0.0, 0.18, abs(uv.y + (fine - 0.5) * 0.18 - reach * 0.78))) * body;
                float fill = smoothstep(threshold + 0.2, threshold + 0.5, s);
                float3 cool = lerp(_Edge.rgb, _GoldEdge.rgb, _Gold);
                float3 hot = lerp(_Mid.rgb, _GoldMid.rgb, _Gold);
                float3 core = lerp(_Core.rgb, _GoldCore.rgb, _Gold);
                float3 rgb = cool * rimOuter * (1 + 0.6 * _Envelope) + hot * rimInner * 0.9 * (1 - 0.75 * _Envelope) + core * fill * (_Fill + 0.25 * _Gold) + hot * tips * 0.10;
                rgb *= topFade * bottomFade * colorRise;
                float vis = AscCorridor(i.worldPos, _BodyCenter, _CorridorRadius, _Corridor);
                rgb *= vis * _Intensity;
                float a = mask * vis * saturate(_Intensity * 2) * max(_Occlude, baseDark * _BaseDark);
                return half4(max(rgb, 0), saturate(a));
            }
            ENDHLSL
        }
    }
}
