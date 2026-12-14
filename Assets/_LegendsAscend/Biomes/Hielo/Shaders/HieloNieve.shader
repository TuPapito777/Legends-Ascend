// LEGENDS ASCEND — anime snow ground for the ice biome terrain (Terrain with Draw Instanced off). Presentation only.
Shader "LegendsAscend/Hielo/Nieve"
{
    Properties
    {
        _MapOrigin ("Map origin (copias del menu)", Vector) = (0, 0, 0, 0)
        _SnowLit ("Snow lit", Color) = (0.86, 0.92, 1.0, 1)
        _SnowShade ("Snow shade", Color) = (0.36, 0.48, 0.80, 1)
        _SnowDeep ("Snow hollows", Color) = (0.55, 0.68, 0.95, 1)
        _RockLit ("Rock lit", Color) = (0.36, 0.43, 0.60, 1)
        _RockShade ("Rock shade", Color) = (0.12, 0.15, 0.30, 1)
        _IceCliff ("Ice cliff", Color) = (0.42, 0.76, 0.90, 1)
        _ForestTint ("Forest floor", Color) = (0.62, 0.78, 0.88, 1)
        [NoScaleOffset] _Mask ("Zones R forest G mountain B shore A clearing", 2D) = "black" {}
        _MapSize ("Map size", Float) = 1400
        [NoScaleOffset] _Noise ("Noise", 2D) = "gray" {}
        _CutA0 ("Cave cut 0: origin xz, axis xz", Vector) = (0, 0, 0, 1)
        _CutB0 ("Cave cut 0: from, to, half width", Vector) = (0, 0, 0, 0)
        _CutA1 ("Cave cut 1: origin xz, axis xz", Vector) = (0, 0, 0, 1)
        _CutB1 ("Cave cut 1: from, to, half width", Vector) = (0, 0, 0, 0)
        _CutA2 ("Cave cut 2: origin xz, axis xz", Vector) = (0, 0, 0, 1)
        _CutB2 ("Cave cut 2: from, to, half width", Vector) = (0, 0, 0, 0)
        _CutA3 ("Cave cut 3: origin xz, axis xz", Vector) = (0, 0, 0, 1)
        _CutB3 ("Cave cut 3: from, to, half width", Vector) = (0, 0, 0, 0)
        _CutA4 ("Cave cut 4: origin xz, axis xz", Vector) = (0, 0, 0, 1)
        _CutB4 ("Cave cut 4: from, to, half width", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-100" "TerrainCompatible"="True" }
        HLSLINCLUDE
        #include "HieloCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _MapOrigin;
        float4 _SnowLit, _SnowShade, _SnowDeep, _RockLit, _RockShade, _IceCliff, _ForestTint;
        float _MapSize;
        CBUFFER_END
        float4 _CutA0, _CutB0, _CutA1, _CutB1, _CutA2, _CutB2, _CutA3, _CutB3, _CutA4, _CutB4;
        // Cave descents: black texels of the mask are cut out of the ground (the terrain collider has the same holes).
        // the way down of every cave: exact boxes (the terrain's own holes, coarser, only remove the collision)
        void CutBox(float2 p, float4 a, float4 b)
        {
            float2 d = p - a.xy;
            float t = dot(d, a.zw), across = dot(d, float2(-a.w, a.z));
            if (b.z > 0 && t > b.x && t < b.y && abs(across) < b.z) clip(-1);
        }
        void ClipHole(float3 wp)
        {
            wp -= _MapOrigin.xyz;
            CutBox(wp.xz, _CutA0, _CutB0); CutBox(wp.xz, _CutA1, _CutB1); CutBox(wp.xz, _CutA2, _CutB2); CutBox(wp.xz, _CutA3, _CutB3); CutBox(wp.xz, _CutA4, _CutB4);
        }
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
            float4 _LA_SnowPrints[128];   // HieloHuellas: x,z position, y height, w strength
            int _LA_SnowPrintCount;

            // Wind drifts: long soft ripples stretched along the wind.
            float Drift(float2 p)
            {
                float2 q = float2(p.x * 0.8 + p.y * 0.6, -p.x * 0.6 + p.y * 0.8);
                float warp = Fbm(q * 0.045) * 7;
                float ripple = sin(q.x * 1.35 + warp + VNoise(q * 0.21) * 3);
                return Fbm(q * float2(0.12, 0.045)) * 0.9 + ripple * 0.045 * smoothstep(0.35, 0.65, VNoise(q * 0.03));
            }

            float4 frag(V i) : SV_Target
            {
                ClipHole(i.wp);
                float3 n = normalize(i.n);
                float3 V3 = normalize(_WorldSpaceCameraPos - i.wp);
                float dist = distance(_WorldSpaceCameraPos, i.wp);
                float3 mp = i.wp - _MapOrigin.xyz;   // posicion en el mapa original
                float2 p = mp.xz;
                float4 mask = SAMPLE_TEXTURE2D(_Mask, sampler_Mask, p / _MapSize + 0.5);

                float near = saturate(1 - dist / 220);
                const float e = 0.35;
                float h0 = Drift(p);
                float3 bump = float3(h0 - Drift(p + float2(e, 0)), 0, h0 - Drift(p + float2(0, e))) / e;
                float3 sn = normalize(n + bump * 0.9 * near);

                float print = 0, rim = 0;
                if (dist < 80)
                    for (int k = 0; k < _LA_SnowPrintCount; k++)
                    {
                        float4 s = _LA_SnowPrints[k];
                        float2 d = p - s.xz;
                        if (dot(d, d) > 0.2 || abs(i.wp.y - s.y) > 1.2) continue;
                        float r = length(d);
                        float inside = smoothstep(0.26, 0.17, r) * s.w;
                        if (inside > print) { print = inside; sn = normalize(sn + float3(-d.x, 0, -d.y) * inside * 3.5); }
                        rim = max(rim, smoothstep(0.08, 0.0, abs(r - 0.30)) * s.w);
                    }

                Light L = GetMainLight(TransformWorldToShadowCoord(i.wp));
                float shadow = L.shadowAttenuation;
                float band = Cel(dot(sn, L.direction), shadow);
                float soft = saturate(dot(sn, L.direction)) * shadow;

                float3 snowLit = _SnowLit.rgb, snowShade = _SnowShade.rgb;
                float hollows = smoothstep(0.55, 0.25, Fbm(p * 0.018 + 4.7));
                snowLit = lerp(snowLit, _SnowDeep.rgb, hollows * 0.45);
                float patches = smoothstep(0.46, 0.62, Fbm(p * 0.07));
                snowLit = lerp(snowLit, _ForestTint.rgb, mask.r * (0.45 + 0.55 * patches));
                snowShade = lerp(snowShade, snowShade * float3(0.82, 0.92, 0.92), mask.r);
                // Frost blending into the ice sheet at the water line.
                float shore = smoothstep(1.7, 0.1, mp.y + (Fbm(p * 0.12) - 0.5) * 1.2);
                snowLit = lerp(snowLit, float3(0.55, 0.86, 0.98), max(shore, mask.b * 0.35));
                float3 snow = lerp(snowShade, snowLit, saturate(band * 0.82 + soft * 0.18));

                // Rock on steep slopes with painted strata; snow clings in streaks.
                float breakup = (Fbm(p * 0.09 + mp.y * 0.05) - 0.5) * 0.20 + (VNoise(float2(p.x + p.y, mp.y * 0.35) * 0.35) - 0.5) * 0.10;
                // High peaks hold more snow, running down in gullies.
                float gully = VNoise(float2((p.x - p.y * 0.6) * 0.11 + Fbm(p * 0.03) * 3, mp.y * 0.025));
                float cap = smoothstep(45, 115, mp.y + (Fbm(p * 0.04) - 0.5) * 45);
                float rock = smoothstep(0.235, 0.265, 1 - n.y + breakup - cap * (0.10 + smoothstep(0.45, 0.75, gully) * 0.42));
                float strata = smoothstep(0.42, 0.58, VNoise(float2((p.x + p.y) * 0.012, mp.y * 0.22 + Fbm(p * 0.03) * 2)));
                float3 fn = normalize(n + (float3(VNoise(p * 0.13), 0.5, VNoise(p.yx * 0.13 + 9)) - 0.5) * 0.8);
                float facet = Cel(dot(fn, L.direction), shadow);
                float ridgeLight = smoothstep(0.50, 0.56, gully);
                float3 rockCol = lerp(_RockShade.rgb, _RockLit.rgb, facet * lerp(0.45, 1.0, ridgeLight)) * lerp(0.90, 1.07, strata);
                rockCol += facet * ridgeLight * float3(0.07, 0.11, 0.17);
                float cliffIce = smoothstep(9, 2, mp.y);
                rockCol = lerp(rockCol, _IceCliff.rgb * lerp(0.55, 1.05, facet), cliffIce);

                float3 col = lerp(snow, rockCol, rock);
                col = lerp(col, col * float3(0.58, 0.68, 0.88), print * (1 - rock));
                col += rim * (1 - rock) * 0.07;

                col *= L.color * 0.72 + SampleSH(sn) * 0.55;
                col += Glitter(p, V3, 7.0) * (1 - rock) * (0.55 + band) * 1.6 * float3(0.8, 0.95, 1);
                col += pow(1 - saturate(dot(n, V3)), 4) * (1 - rock) * float3(0.05, 0.15, 0.17);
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
            struct SV { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; };
            SV vs(A a)
            {
                float3 wp = TransformObjectToWorld(a.p.xyz);
                float4 c = TransformWorldToHClip(ApplyShadowBias(wp, TransformObjectToWorldNormal(a.n), _LightDirection));
                #if UNITY_REVERSED_Z
                c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                SV o; o.pos = c; o.wp = wp; return o;
            }
            float4 fs(SV i) : SV_Target { ClipHole(i.wp); return 0; }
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
            float fs(V i) : SV_Target { ClipHole(i.wp); return i.pos.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fs
            float4 fs(V i) : SV_Target { ClipHole(i.wp); return float4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
