Shader "LegendsAscend/Ascension/Screen Overlay"
{
    // Full-screen quad written directly in clip space (same approach as ScreenAnimeFx).
    // Normal pass (premultiplied): edge darkening, diagonal energy slashes, radial speed lines, flash.
    // Impact pass (Blend OneMinusDstColor Zero): two-tone inverted impact frame.
    Properties
    {
        _Center("Center xy / aspect / time", Vector) = (0.5,0.5,1.77,0)
        _A("Vignette / flash / lines / slashes", Vector) = (0,0,0,0)
        _B("Impact / line darkness / beam / unused", Vector) = (0,0,0,0)
        [HDR] _FlashColor("Flash", Color) = (3,2.6,2.2,1)
        [HDR] _SlashColor("Slash", Color) = (0.6,0.9,3.2,1)
        [HDR] _BeamColor("Beam", Color) = (4,0.4,0.5,1)
        _EdgeColor("Edge", Color) = (0.01,0,0.02,1)
        [HideInInspector] _SrcBlend("Src", Float) = 1
        [HideInInspector] _DstBlend("Dst", Float) = 10
        [HideInInspector] _ImpactPass("Impact pass", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+995" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AscensionCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Center, _A, _B, _FlashColor, _SlashColor, _BeamColor, _EdgeColor;
                float _SrcBlend, _DstBlend, _ImpactPass;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o; o.positionCS = float4(v.positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1);
                o.uv = v.positionOS.xy * 0.5 + 0.5; return o;
            }
            float RadialLines(float2 uv, float t, float density, float inner)
            {
                float2 d = uv - _Center.xy; d.x *= _Center.z;
                float r = length(d);
                float ang = atan2(d.y, d.x) * 0.15915494 + 0.5;
                float a = ang * density;
                float cell = floor(a);
                float seed = AscHash11(cell + floor(t * 24) * 0.37);
                float w = lerp(0.05, 0.45, seed);
                float stroke = 1 - smoothstep(w, w + 0.08, abs(frac(a) - 0.5) * 2);
                float start = inner + seed * 0.25;
                return stroke * smoothstep(start, start + 0.15, r) * step(0.35, seed);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Center.w;
                float2 uv = i.uv;
                if (_ImpactPass > 0.5)
                {
                    clip(_B.x - 0.001);
                    return half4(_B.xxx, 1);
                }
                // Edge darkening: anime "energy tunnel" vignette.
                float2 e = (uv - 0.5) * float2(_Center.z, 1) * 1.15;
                float vig = smoothstep(0.35, 1.05, length(e)) * _A.x;
                // Radial speed lines: dark during charge, used over the inverted impact frame too.
                float lines = RadialLines(uv, t, 110, 0.12) * _A.z;
                // Diagonal energy slashes sweeping across the frame.
                float2 s = float2(uv.x * _Center.z, uv.y);
                float diag = dot(s, normalize(float2(0.42, 1))) * 5 + t * 0.9;
                float band = frac(diag);
                float bandId = floor(diag);
                float bandOn = step(0.55, AscHash11(bandId * 3.7));
                float slashN = AscNoise(float2(dot(s, normalize(float2(1, -0.42))) * 9 - t * 6, bandId));
                float slash = (1 - smoothstep(0.0, 0.035, abs(band - 0.5))) * bandOn * smoothstep(0.35, 0.75, slashN) * _A.w;
                // Vertical beam through the character at the explosion.
                float bx = abs((uv.x - _Center.x) * _Center.z);
                float beam = (1 - smoothstep(0.0, 0.012 + 0.008 * AscNoise(float2(uv.y * 30, t * 20)), bx)) * _B.z;
                float3 rgb = _EdgeColor.rgb * vig;
                float alpha = saturate(vig * 0.92 + lines * _B.y);
                rgb *= 1;
                rgb = lerp(rgb, float3(0, 0, 0), saturate(lines * _B.y));
                float2 fc = (uv - _Center.xy) * float2(_Center.z, 1);
                float flashShape = exp(-dot(fc, fc) * 12.0);
                float flash = _A.y * flashShape;
                rgb += _SlashColor.rgb * slash + _BeamColor.rgb * beam + _FlashColor.rgb * flash;
                alpha = saturate(alpha + flash * 0.85);
                return half4(max(rgb, 0), alpha);
            }
            ENDHLSL
        }
    }
}
