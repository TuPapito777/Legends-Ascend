Shader "LegendsAscend/Screen Anime FX"
{
    Properties
    {
        [HDR] _Violet("Violet", Color) = (0.65,0.035,2.4,1)
        [HDR] _FlashColor("Flash", Color) = (2.8,1.7,3.6,1)
        _Wash("Cine color wash", Color) = (0,0,0,0)
        _Black("Edge black", Color) = (0.008,0.002,0.015,1)
        _Red("Dark red accent", Color) = (0.16,0.003,0.025,1)
        _Center("Center / aspect / time", Vector) = (0.5,0.5,1.777,0)
        _Channels("Lines / flash / vignette / rays", Vector) = (0,0,0,0)
        _Detail("Impact / grain / aberration / quality", Vector) = (0,0,0,1)
        _Config("Line density", Vector) = (72,0,0,0)
        [HideInInspector] _SrcBlend("Source blend", Float) = 1
        [HideInInspector] _ImpactPass("Impact pass", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+990" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "AnimeOverlay"
            Tags { "LightMode"="SRPDefaultUnlit" }
            // Normal HDR overlay: One. Impact-only material: OneMinusDstColor.
            Blend [_SrcBlend] OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Violet, _FlashColor, _Black, _Red, _Wash;
                float4 _Center, _Channels, _Detail, _Config;
                float _SrcBlend, _ImpactPass;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = float4(v.positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1);
                o.uv = v.positionOS.xy * 0.5 + 0.5;
                // Procedural viewport coordinates, bottom-left like WorldToViewportPoint.
                // No sampled render texture: do not apply a render-texture UV flip here.
                return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1,311.7))) * 43758.5453); }
            half4 Frag(Varyings i) : SV_Target
            {
                if (_ImpactPass > 0.5)
                {
                    clip(_Detail.x - 0.0001);
                    return half4(float3(0.8,0.015,1) * _Detail.x, _Detail.x);
                }
                float2 d = i.uv - _Center.xy;
                d.x *= _Center.z;
                float r = length(d);
                float angle = atan2(d.y, d.x) * 0.15915494 + 0.5;
                float t = _Center.w;
                float a = angle * _Config.x;
                float cell = floor(a);
                float seed = Hash(float2(cell, 1));
                float width = lerp(0.02,0.16,seed);
                float stroke = 1 - smoothstep(width, width + max(fwidth(a), 0.01), abs(frac(a)-0.5));
                float travel = frac(r * 1.8 - t * (1.8 + seed) + seed);
                float lineMask = stroke * smoothstep(0.10,0.45,r) * smoothstep(0.25,0.85,travel);
                float ray = pow(saturate(sin(angle * 75.398 + sin(t * 2) * 0.3)), 12);
                if (_Detail.w > 0.5) ray += pow(saturate(sin(angle * 131.947 - t)), 24) * 0.35;
                ray *= (1 - smoothstep(0.1,1.2,r)) * smoothstep(0.02,0.12,r);
                float2 edgeUV = abs(i.uv * 2 - 1);
                float edge = smoothstep(0.25,1.15, dot(edgeUV,edgeUV));
                // Clear corridor around the hand and central silhouette except the brief flash/impact.
                float energy = lineMask * _Channels.x + ray * _Channels.w;
                float vignette = edge * _Channels.z;
                float3 color = _Violet.rgb * (energy * 0.3 + vignette * 0.12);
                color += lerp(_Black.rgb, _Red.rgb, 0.15) * vignette;
                color += _FlashColor.rgb * _Channels.y * 0.32;
                if (_Detail.w > 0.5)
                {
                    float split = sin(angle * _Config.x + _Detail.z * 1000) * _Detail.z;
                    color += float3(0.7,0.04,1.0) * abs(split) * energy;
                    color += (Hash(i.positionCS.xy + floor(t * 30)) - 0.5) * _Detail.y * saturate(energy + vignette);
                }
                float alpha = saturate(vignette + energy * 0.08 + _Channels.y * 0.4);
                color = color * (1 - _Wash.a) + _Wash.rgb * _Wash.a;
                alpha = alpha + _Wash.a * (1-alpha);
                return half4(max(color,0), alpha);
            }
            ENDHLSL
        }
    }
}
