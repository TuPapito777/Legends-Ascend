// Ribbon energy (bolts, beams, rings, force waves). uv.x = along, uv.y = across. HDR tint by property block.
// White clipped core + saturated halo, optional scrolling breaks (lightning flicker) and parallel wind lines.
Shader "LegendsAscend/ReferenceEfectos/Energy"
{
    Properties
    {
        [HDR]_Tint("Halo (HDR)", Color) = (2.6,0.3,5.4,1)
        [HDR]_Core("Core (HDR)", Color) = (8.5,6.5,10,1)
        _CoreWidth("Core width", Range(0,1)) = 0.35
        _HaloPow("Halo falloff", Range(0.3,6)) = 1.6
        _Breaks("Breaks along", Range(0,1)) = 0
        _BreakScale("Break scale", Float) = 9
        _Scroll("Scroll", Float) = 0
        _Lines("Wind lines", Range(0,1)) = 0
        _LineCount("Line count", Float) = 14
        _EndTaper("End taper", Float) = 0
        _Fade("Fade", Range(0,1)) = 1
        _Seed("Seed", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)]_Src("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)]_Dst("Dst", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend [_Src] [_Dst]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Core;
                float _CoreWidth, _HaloPow, _Breaks, _BreakScale, _Scroll, _Lines, _LineCount, _EndTaper, _Fade, _Seed;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            V Vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; o.color = v.color; return o; }
            float H1(float x) { return frac(sin(x * 127.1 + 311.7) * 43758.5453); }
            float N1(float x) { float i = floor(x); float f = frac(x); f = f * f * (3 - 2 * f); return lerp(H1(i), H1(i + 1), f); }
            half4 Frag(V i) : SV_Target
            {
                float across = abs(i.uv.y * 2 - 1);
                float halo = pow(saturate(1 - across), _HaloPow);
                float core = smoothstep(1 - _CoreWidth, 1, 1 - across);
                float along = i.uv.x;
                float taper = _EndTaper > 0 ? saturate(min(along, 1 - along) * _EndTaper) : 1;
                float b = N1(along * _BreakScale - _Time.y * _Scroll + _Seed * 13.7) * 0.7 + N1(along * _BreakScale * 3.1 + _Seed * 5.3) * 0.3;
                float breaks = lerp(1, smoothstep(0.32, 0.62, b), _Breaks);
                float ln = N1(i.uv.y * _LineCount + _Seed * 7.1) * 0.75 + N1(i.uv.y * _LineCount * 2.7 + along * 3 - _Time.y * _Scroll * 0.2) * 0.25;
                float lines = lerp(1, smoothstep(0.42, 0.85, ln) * 1.6, _Lines);
                float k = taper * breaks * lines * _Fade * i.color.a;
                half3 c = (_Tint.rgb * halo + _Core.rgb * core) * k;
                return half4(c, saturate(max(halo, core) * k));
            }
            ENDHLSL
        }
    }
}
