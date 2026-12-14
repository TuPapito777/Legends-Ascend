// LEGENDS ASCEND — anime lava. One sheet for lake, river and the lava sea (vertex red 0 = lake, 1 = sea).
// Cheap on purpose: a handful of baked-texture reads, flat colour bands, glowing gaps between dark crust plates.
Shader "LegendsAscend/Fuego/Lava"
{
    Properties
    {
        _MapOrigin ("Map origin (copias del menu)", Vector) = (0, 0, 0, 0)
        _PlateScale ("Plate scale", Float) = 0.062
        _Crust ("Crust", Color) = (0.05, 0.02, 0.032, 1)
        _CrustWarm ("Crust warm", Color) = (0.20, 0.055, 0.045, 1)
        [NoScaleOffset] _Noise ("Noise", 2D) = "gray" {}
        [NoScaleOffset] _Cracks ("Cracks", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile_fog
            #include "FuegoCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
        float4 _MapOrigin;
            float4 _Crust, _CrustWarm;
            float _PlateScale;
            CBUFFER_END
            struct A { float4 p : POSITION; float4 c : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float fog : TEXCOORD1; float sea : TEXCOORD2; };
            V vert(A a)
            {
                V o;
                o.wp = TransformObjectToWorld(a.p.xyz);
                o.pos = TransformWorldToHClip(o.wp);
                o.fog = ComputeFogFactor(o.pos.z);
                o.sea = a.c.r;
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                float2 p = i.wp.xz - _MapOrigin.xz;
                float t = _Time.y, sea = i.sea;
                float2 drift = float2(0.9, -0.35) * t * 0.5 * lerp(1.0, 0.5, sea);
                float2 warp = float2(Fbm(p * 0.028 + float2(t * 0.012, 0)), FbmB(p * 0.028 + float2(0, -t * 0.010))) * 16.0
                            + float2(VNoise(p * 0.14 + t * 0.06), VNoiseB(p * 0.14 - t * 0.05)) * 2.5;
                float2 q = p + warp - drift;

                // Dark crust plates separated by glowing gaps (Voronoi edges); thin crust shows lava in patches.
                float2 cq = q * _PlateScale;
                float gap = CrackLine(cq, 0, 0.06);
                float core = CrackLine(cq, 0, 0.020);
                float rim = saturate(CrackLine(cq, 0, 0.13) - gap);
                float2 fq = q * _PlateScale * 2.9 + 9;
                float fine = CrackLine(fq, 1, 0.045);
                float patch = smoothstep(0.56, 0.74, Fbm(q * 0.018 + t * 0.012)) * (1 - sea * 0.4);
                float crust = saturate((1 - gap) * (1 - patch));

                float heat = 0.20 + gap * 0.26 + core * 0.40 + patch * 0.34 + fine * 0.10 * crust + (Fbm(q * 0.09 - t * 0.05) - 0.5) * 0.22;
                heat *= 0.92 + 0.08 * sin(t * 1.7 + Fbm(p * 0.05) * 12.0);
                float3 lava = LavaRamp(Band(saturate(heat), 5.0));
                lava *= 1.0 + 0.6 * smoothstep(0.88, 1.0, heat);   // HDR core feeds the bloom

                float tone = Band(Fbm(p * 0.21 + 3), 3.0);
                float3 crustCol = lerp(_Crust.rgb, _CrustWarm.rgb, tone);
                crustCol += float3(0.70, 0.12, 0.02) * rim * 0.55 + float3(0.45, 0.07, 0.01) * fine * 0.45;
                float3 col = lerp(lava, crustCol, crust);
                return float4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vs
            #pragma fragment fs
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vs(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            float fs(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
