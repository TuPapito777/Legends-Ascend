// LEGENDS ASCEND — ice cave interior: rock, frost and frozen floor. Almost black on its own (only faint hints baked into the
// around the lit crystal clusters (their light is baked: rgb = lamp light, a = ambient occlusion, uv0.x = daylight at the gate);
// the rest is read with the light waves of the Z ability (HieloRevelado.hlsl) in
// flat anime tones. It ignores the moon and every real light on purpose (cheap, and nothing leaks in). Presentation only.
Shader "LegendsAscend/Asteria/Cueva Piedra"
{
    Properties
    {
        _RockDark ("Rock shade", Color) = (0.10, 0.085, 0.07, 1)
        _RockLit ("Rock lit", Color) = (0.43, 0.39, 0.32, 1)
        _FrostShade ("Frost shade", Color) = (0.12, 0.16, 0.08, 1)
        _FrostLit ("Frost lit", Color) = (0.28, 0.33, 0.16, 1)
        _Ambient ("Ambient", Color) = (0.018, 0.016, 0.012, 1)
        _Lamp ("Crystal light", Float) = 1.15
        _Surface ("Surface level (daylight above)", Float) = 0
        _Haze ("Haze colour", Color) = (0.009, 0.008, 0.006, 1)
        [NoScaleOffset] _Noise ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _Cracks ("Cracks", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "HieloCommon.hlsl"
        #include "HieloRevelado.hlsl"
        #include "HieloRacimos.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _RockDark, _RockLit, _FrostShade, _FrostLit, _Ambient, _Haze;
        float _Lamp, _Surface;
        CBUFFER_END
        struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; float2 uv : TEXCOORD0; };
        struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float4 c : TEXCOORD2; float day : TEXCOORD3; };
        V vert(A a)
        {
            V o;
            o.wp = TransformObjectToWorld(a.p.xyz);
            o.pos = TransformWorldToHClip(o.wp);
            o.n = TransformObjectToWorldNormal(a.n);
            o.c = a.c;
            o.day = a.uv.x;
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

            float Tri(float3 wp, float3 w, float s)
            {
                return Fbm(wp.zy * s) * w.x + Fbm(wp.xz * s + 7.3) * w.y + Fbm(wp.xy * s + 3.1) * w.z;
            }

            float BedHash(float v) { return frac(sin(v * 91.345 + 17.13) * 47453.5453); }

            float4 frag(V i) : SV_Target
            {
                float3 smoothN = normalize(i.n);
                float3 wp = i.wp;
                // faceted rock: mostly the flat triangle normal, so the light breaks into planes like painted stone
                float3 flatN = normalize(cross(ddy(wp), ddx(wp)));
                if (dot(flatN, smoothN) < 0) flatN = -flatN;
                float3 n = normalize(lerp(smoothN, flatN, 0.65));
                float3 V3 = normalize(_WorldSpaceCameraPos - wp);
                float dist = distance(_WorldSpaceCameraPos, wp);
                float3 w = pow(abs(smoothN), 4); w /= (w.x + w.y + w.z);

                float big = Tri(wp, w, 0.05);
                float mid = Tri(wp, w, 0.21);
                float fine = Tri(wp, w, 0.9);
                // painted strata: crisp horizontal beds with a bright lip
                float bed = wp.y * 0.62 + big * 3.2 + mid * 1.9;
                float tone = BedHash(floor(bed));
                float lip = smoothstep(0.84, 0.95, frac(bed)) * saturate(1 - abs(smoothN.y) * 1.4);

                float3 rock = lerp(_RockDark.rgb, _RockLit.rgb, saturate(tone * 0.55 + smoothstep(0.40, 0.60, mid) * 0.45));
                rock = lerp(rock, _FrostShade.rgb, lip * 0.75);
                rock *= 0.9 + 0.2 * fine;

                // frosted tops (the platforms read at a glance) and ice patches creeping up the walls
                float up = smoothstep(0.55, 0.78, smoothN.y);
                float streak = Fbm(float2((wp.x + wp.z) * 1.3, wp.y * 0.12));
                float drip = smoothstep(0.55, 0.62, streak) * smoothstep(0.45, 0.95, frac(bed)) * saturate(1 - abs(smoothN.y) * 1.6);
                float frost = saturate(up + drip * 0.6);
                float3 ice = lerp(_FrostShade.rgb, _FrostLit.rgb, smoothstep(0.38, 0.62, mid * 0.7 + fine * 0.4));
                float3 albedo = lerp(rock, ice, frost);
                // long irregular cracks, only here and there
                float crack = CrackLine(wp.xz * 0.19 + float2(big, mid) * 1.7, 1, 0.012) * up * smoothstep(0.44, 0.62, Fbm(wp.xz * 0.11 + 19.0));
                albedo = lerp(albedo, float3(0.18, 0.14, 0.10), crack * 0.5);

                float ao = i.c.a;
                float3 baked = i.c.rgb * 2.0;
                float lum = dot(baked, float3(0.33, 0.34, 0.33));

                float light, ring, seen;
                HieloReveal(wp, n, light, ring, seen);
                // daylight on the outer face of the arch and a few metres into it
                float day = i.day;
                // crystal light, in soft anime steps: a bright core around each cluster and a wide halo
                float amount = saturate(lum * 1.15);
                float stepped = smoothstep(0.05, 0.15, amount) * 0.30 + smoothstep(0.20, 0.30, amount) * 0.30 + smoothstep(0.52, 0.64, amount) * 0.40;
                float lampLight = lerp(amount, stepped, 0.45);
                float3 lampHue = baked / max(lum, 0.001) * float3(1.0, 1.0, 1.0);

                float3 dark = _Ambient.rgb * (0.55 + 0.45 * saturate(smoothN.y * 0.5 + 0.5)) * ao;
                float3 col = albedo * dark * 2.0;
                float3 lampAlbedo = lerp(albedo, float3(0.85, 0.76, 0.55), 0.18);
                col += lampAlbedo * lampHue * lampLight * (0.45 + 0.55 * ao) * _Lamp;
                col += lampHue * smoothstep(0.62, 0.9, amount) * 0.10;                         // glow right next to the crystals
                float ndv = saturate(dot(n, V3));
                float aoSoft = 0.35 + 0.65 * ao;
                col += albedo * light * aoSoft * float3(1.05, 1.0, 0.85) * 1.18;
                // outside: hard two-tone daylight per facet and snow lying on what faces up, like the mountain around it
                float sun = smoothstep(-0.05, 0.12, dot(n, _MainLightPosition.xyz)) * 0.65 + smoothstep(0.45, 0.60, dot(n, _MainLightPosition.xyz)) * 0.35;
                float snowCap = smoothstep(0.50, 0.62, n.y + (VNoise(wp.xz * 2.5) - 0.5) * 0.35) * smoothstep(_Surface - 0.3, _Surface + 0.2, wp.y) * day;
                float3 dayAlbedo = lerp(albedo, float3(0.3, 0.34, 0.18), snowCap);
                col += dayAlbedo * day * float3(1.0, 0.94, 0.8) * aoSoft * (0.30 + 0.75 * sun + 0.20 * saturate(n.y));
                col += smoothstep(0.55, 0.85, 1 - ndv) * float3(0.8, 0.6, 0.3) * 0.35 * lampLight * aoSoft;   // blue rim under the lamps
                // cold rim on every revealed edge, veins that answer the wave, and the wave front itself
                col += smoothstep(0.58, 0.82, 1 - ndv) * float3(0.9, 0.7, 0.4) * 0.38 * seen * aoSoft;
                float vein = CrackLine(float2(wp.x + wp.y * 0.6, wp.z - wp.y * 0.4) * 0.16 + mid, 1, 0.006) * smoothstep(0.55, 0.72, big);
                col += vein * float3(0.9, 0.7, 0.3) * (seen * 1.3 + 0.045 + lampLight * 0.55);
                col += crack * float3(1.0, 0.8, 0.4) * seen * 0.35;
                // Ordinary stone: no ice glitter.
                col += ring * float3(1.25, 1.05, 0.65) * (0.55 + 0.45 * saturate(fine * 1.6)) * 0.9;

                // clusters woken by blows: their own blue light plus a general lift of the whole cave as more of them wake
                float woke = HieloClusterLight(wp, n);
                float3 wokeAlbedo = lerp(albedo, float3(0.85, 0.76, 0.55), 0.15);
                col += wokeAlbedo * float3(1.15, 0.85, 0.4) * woke * aoSoft * 1.7;
                col += wokeAlbedo * float3(0.28, 0.21, 0.12) * _HieloClusterWake * aoSoft * (0.6 + 0.4 * saturate(n.y * 0.5 + 0.5));

                float haze = 1 - exp(-dist * 0.011);
                col = lerp(col, _Haze.rgb, haze * 0.7 * (1 - ring) * (1 - 0.65 * _HieloClusterWake));
                return float4(col, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fs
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
