// LEGENDS ASCEND — anime ash ground for the fire biome terrain (Terrain with Draw Instanced off). Presentation only.
Shader "LegendsAscend/Fuego/Ceniza"
{
    Properties
    {
        _MapOrigin ("Map origin (copias del menu)", Vector) = (0, 0, 0, 0)
        _AshLit ("Ash lit", Color) = (0.42, 0.355, 0.375, 1)
        _AshShade ("Ash shade", Color) = (0.15, 0.09, 0.125, 1)
        _AshDeep ("Ash hollows", Color) = (0.27, 0.205, 0.23, 1)
        _Burnt ("Burnt ground", Color) = (0.13, 0.09, 0.10, 1)
        _BasaltLit ("Basalt lit", Color) = (0.30, 0.20, 0.22, 1)
        _BasaltShade ("Basalt shade", Color) = (0.06, 0.035, 0.06, 1)
        _Glow ("Lava glow", Color) = (1.0, 0.36, 0.06, 1)
        [NoScaleOffset] _Mask ("Zones R volcano G heat B shore A clearing", 2D) = "black" {}
        _MapSize ("Map size", Float) = 1400
        [NoScaleOffset] _Noise ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _Cracks ("Cracks", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-100" "TerrainCompatible"="True" }
        HLSLINCLUDE
        #include "FuegoCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MapOrigin;
        float4 _AshLit, _AshShade, _AshDeep, _Burnt, _BasaltLit, _BasaltShade, _Glow;
        float _MapSize;
        CBUFFER_END
        struct A { float4 p : POSITION; float3 n : NORMAL; };
        struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float fog : TEXCOORD2; };
        V vert(A a)
        {
            V o;
            o.wp = TransformObjectToWorld(a.p.xyz);
            o.pos = TransformWorldToHClip(o.wp);
            o.n = TransformObjectToWorldNormal(a.n);
            o.fog = ComputeFogFactor(o.pos.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
            float4 _LA_SnowPrints[128];   // HieloHuellas: x,z position, y height, w strength (shared walker footprints)
            int _LA_SnowPrintCount;

            // Wind dunes: long soft ripples.
            float Drift(float2 p)
            {
                float2 q = float2(p.x * 0.8 + p.y * 0.6, -p.x * 0.6 + p.y * 0.8);
                float warp = Fbm(q * 0.045) * 7;
                float ripple = sin(q.x * 1.6 + warp + VNoise(q * 0.21) * 3);
                return Fbm(q * float2(0.12, 0.045)) * 0.9 + ripple * 0.05 * smoothstep(0.35, 0.65, VNoise(q * 0.03));
            }

            float4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float dist = distance(_WorldSpaceCameraPos, i.wp);
                float3 mp = i.wp - _MapOrigin.xyz;   // posicion en el mapa original
                float2 p = mp.xz;
                float t = _Time.y;
                float4 mask = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, p / _MapSize + 0.5);

                float near = saturate(1 - dist / 220);
                const float e = 0.35;
                float h0 = Drift(p);
                float3 bump = float3(h0 - Drift(p + float2(e, 0)), 0, h0 - Drift(p + float2(0, e))) / e;
                float3 sn = normalize(n + bump * 0.9 * near);

                float print = 0;
                if (dist < 80)
                    for (int k = 0; k < _LA_SnowPrintCount; k++)
                    {
                        float4 s = _LA_SnowPrints[k];
                        float2 d = p - s.xz;
                        if (dot(d, d) > 0.2 || abs(i.wp.y - s.y) > 1.2) continue;
                        float inside = smoothstep(0.26, 0.17, length(d)) * s.w;
                        if (inside > print) { print = inside; sn = normalize(sn + float3(-d.x, 0, -d.y) * inside * 3.5); }
                    }

                Light L = GetMainLight(TransformWorldToShadowCoord(i.wp));
                float shadow = L.shadowAttenuation;
                float band = Cel(dot(sn, L.direction), shadow);
                float soft = saturate(dot(sn, L.direction)) * shadow;

                // Ash: pale dunes, darker hollows and burnt patches.
                float3 ashLit = _AshLit.rgb;
                float hollows = smoothstep(0.55, 0.25, Fbm(p * 0.018 + 4.7));
                ashLit = lerp(ashLit, _AshDeep.rgb, hollows * 0.5);
                float burnt = smoothstep(0.46, 0.62, Fbm(p * 0.05 + 11));
                ashLit = lerp(ashLit, _Burnt.rgb, burnt * (0.35 + 0.5 * mask.g));
                float3 ash = lerp(_AshShade.rgb, ashLit, saturate(band * 0.82 + soft * 0.18));

                // Basalt on steep slopes, painted strata and lit ridges.
                float breakup = (Fbm(p * 0.09 + mp.y * 0.05) - 0.5) * 0.20 + (VNoise(float2(p.x + p.y, mp.y * 0.35) * 0.35) - 0.5) * 0.10;
                float rock = smoothstep(0.215, 0.255, 1 - n.y + breakup - mask.r * 0.05);
                float strata = smoothstep(0.42, 0.58, VNoise(float2((p.x + p.y) * 0.012, mp.y * 0.22 + Fbm(p * 0.03) * 2)));
                float gully = VNoise(float2((p.x - p.y * 0.6) * 0.11 + Fbm(p * 0.03) * 3, mp.y * 0.025));
                float3 fn = normalize(n + (float3(VNoise(p * 0.13), 0.5, VNoise(p.yx * 0.13 + 9)) - 0.5) * 0.8);
                float facet = Cel(dot(fn, L.direction), shadow);
                float ridgeLight = smoothstep(0.50, 0.56, gully);
                float3 basalt = lerp(_BasaltShade.rgb, _BasaltLit.rgb, facet * lerp(0.45, 1.0, ridgeLight)) * lerp(0.9, 1.1, strata);
                basalt += facet * ridgeLight * float3(0.11, 0.05, 0.04);

                float3 col = lerp(ash, basalt, rock);
                col = lerp(col, col * 0.55, print * (1 - rock));
                col *= L.color * 0.72 + SampleSH(sn) * 0.55;

                // Lava glow: cracks in the ground, streams running down the volcano flanks, hot rim at the lava line.
                float pulse = 0.75 + 0.25 * sin(t * 1.4 + Fbm(p * 0.04) * 14);
                float2 warp = float2(Fbm(p * 0.03), FbmB(p * 0.03)) * 9.0;
                float heatZone = saturate(mask.g * 1.1 + mask.b * 0.8);
                float broken = smoothstep(0.42, 0.66, Fbm(p * 0.013 + 5.0));
                float crack = (CrackLine((p + warp) * 0.045, 0, 0.018) + CrackLine((p - warp) * 0.11 + 3, 1, 0.026) * 0.5 * heatZone) * heatZone * broken;
                float2 gd = n.xz; float gl = length(gd); gd = gl > 0.02 ? gd / gl : float2(1, 0);
                float across = dot(p, float2(-gd.y, gd.x)), along = dot(p, gd);
                float vein = VNoise(float2(across * 0.07 + Fbm(p * 0.02) * 2.0, along * 0.012 - t * 0.004));
                float stream = smoothstep(0.70, 0.76, vein) * smoothstep(0.12, 0.35, 1 - n.y) * mask.r * smoothstep(10, 45, mp.y);
                float rimLine = smoothstep(1.8, 0.1, mp.y + (Fbm(p * 0.12) - 0.5) * 1.1);
                float glow = (crack * 0.9 + stream * 1.1 + rimLine * 0.85) * pulse;
                col = lerp(col, col * 0.35, saturate(rimLine + crack * 0.4));   // charred next to the glow
                col += _Glow.rgb * glow * 1.35;
                col += _Glow.rgb * (heatZone * 0.045 + mask.b * 0.05) * (1 - rock * 0.5);   // warm bounce from the lava
                return float4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            float3 _LightDirection;
            float4 vs(A a) : SV_POSITION
            {
                float3 wp = TransformObjectToWorld(a.p.xyz);
                float4 c = TransformWorldToHClip(ApplyShadowBias(wp, TransformObjectToWorldNormal(a.n), _LightDirection));
                #if UNITY_REVERSED_Z
                c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return c;
            }
            float4 fs() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fs
            #pragma multi_compile_fog
            float fs(V i) : SV_Target { return i.pos.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fs
            float4 fs(V i) : SV_Target { return float4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
