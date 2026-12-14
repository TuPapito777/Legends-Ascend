// LEGENDS ASCEND — anime ice. One continuous sheet: calm lake and river (vertex red 0) blend into the
// frozen sea (vertex red 1). Three parallax layers fake cracks and bubbles inside the ice. Presentation only.
Shader "LegendsAscend/Hielo/Hielo"
{
    Properties
    {
        _MapOrigin ("Map origin (copias del menu)", Vector) = (0, 0, 0, 0)
        _Deep ("Lake deep", Color) = (0.025, 0.16, 0.36, 1)
        _Shallow ("Lake light", Color) = (0.16, 0.60, 0.74, 1)
        _SeaDeep ("Sea deep", Color) = (0.018, 0.11, 0.29, 1)
        _SeaShallow ("Sea light", Color) = (0.13, 0.46, 0.70, 1)
        _Snow ("Snow cover", Color) = (0.82, 0.90, 1.0, 1)
        _Crack ("Cracks", Color) = (0.74, 0.96, 1.0, 1)
        _Reflect ("Sky reflection", Color) = (0.24, 0.85, 0.68, 1)
        _ReflectViolet ("Sky reflection 2", Color) = (0.52, 0.34, 0.92, 1)
        _CrackScale ("Crack scale", Float) = 0.055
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "HieloCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
        float4 _MapOrigin;
            float4 _Deep, _Shallow, _SeaDeep, _SeaShallow, _Snow, _Crack, _Reflect, _ReflectViolet;
            float _CrackScale;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 c : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float fog : TEXCOORD2; float sea : TEXCOORD3; };
            V vert(A a)
            {
                V o;
                o.wp = TransformObjectToWorld(a.p.xyz);
                o.pos = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(a.n);
                o.fog = ComputeFogFactor(o.pos.z);
                o.sea = a.c.r;
                return o;
            }
            float4 frag(V i) : SV_Target
            {
                float3 V3 = normalize(_WorldSpaceCameraPos - i.wp);
                float3 flatN = normalize(cross(ddy(i.wp), ddx(i.wp)));
                if (flatN.y < 0) flatN = -flatN;
                float sea = i.sea;
                float3 n = normalize(lerp(normalize(i.n), flatN, sea * 0.85));
                float2 p = i.wp.xz - _MapOrigin.xz;

                float tone = smoothstep(0.34, 0.70, Fbm(p * 0.017));
                float3 col = lerp(lerp(_Deep.rgb, _SeaDeep.rgb, sea), lerp(_Shallow.rgb, _SeaShallow.rgb, sea), tone);

                float2 par = V3.xz / max(V3.y, 0.28);
                float2 warp = float2(Fbm(p * 0.045), FbmB(p * 0.045)) * 16.0 + float2(VNoise(p * 0.23), VNoiseB(p * 0.23)) * 1.8;
                // Fractures come and go in broad areas instead of tiling the whole sheet.
                float broken = smoothstep(0.34, 0.62, Fbm(p * 0.011 + 8.3));
                float2 wp2 = p + warp;
                // Layer 3 (deepest): wide dim fracture planes.
                col = lerp(col, col * 1.7 + 0.015, CrackLine((wp2 - par * 2.6) * _CrackScale * 1.2 + 41, 2, 0.022) * 0.30);
                // Layer 2: finer cracks and trapped bubbles.
                col = lerp(col, _Shallow.rgb * 1.3, CrackLine((wp2 - par * 1.4) * _CrackScale * 2.2 + 13, 1, 0.012) * 0.45 * (1 - broken * 0.6));
                float2 bp = (p - par * 1.1) * 0.6, bi = floor(bp);
                float bubble = smoothstep(0.20, 0.11, length(frac(bp) - 0.2 - H22(bi) * 0.6)) * step(0.86, H21(bi + 5));
                col += bubble * 0.17 * saturate(1 - length(fwidth(bp))) * saturate(Fbm(p * 0.05) * 2 - 0.6);
                // Layer 1: bright surface cracks with a soft glow beside them.
                float2 sp = wp2 * _CrackScale;
                col = lerp(col, _Shallow.rgb * 1.2, CrackLine(sp, 0, 0.032) * 0.22 * broken);
                col = lerp(col, _Crack.rgb, max(CrackLine(sp, 0, 0.0055) * (0.20 + 0.75 * broken), CrackLine(sp * 3.7 + 5, 1, 0.006) * 0.35 * broken));

                // Wind blown snow lying on the ice, plus snow on the frozen wave crests.
                float2 q = float2(p.x * 0.8 + p.y * 0.6, -p.x * 0.6 + p.y * 0.8);
                float drift = Fbm(q * float2(0.022, 0.07)) + Fbm(p * 0.19) * 0.18;
                float cut = lerp(0.72, 0.69, sea);
                float snow = smoothstep(cut, cut + 0.035, drift);
                snow = max(snow, smoothstep(1.1, 2.4, i.wp.y - _MapOrigin.y + (Fbm(p * 0.09) - 0.5) * 1.6) * sea);

                Light L = GetMainLight(TransformWorldToShadowCoord(i.wp));
                float band = Cel(dot(n, L.direction), L.shadowAttenuation);
                float3 amb = SampleSH(n);
                float3 ice = col * (lerp(0.55, 0.95, band) * L.color * 0.8 + amb * 0.55);
                float3 snowCol = lerp(float3(0.40, 0.54, 0.84), _Snow.rgb, band) * (L.color * 0.7 + amb * 0.55);

                // Painted aurora reflection: soft ribbons seen at grazing angles.
                float3 R = reflect(-V3, n);
                float fres = pow(1 - saturate(dot(V3, n)), 3);
                float2 rp = R.xz / (abs(R.y) + 0.35);
                float ribbon = smoothstep(0.46, 0.80, Fbm(float2(rp.x * 1.7 + Fbm(rp * 0.9 + _Time.y * 0.015) * 2.4, rp.y * 0.5)));
                float3 refl = lerp(_Reflect.rgb, _ReflectViolet.rgb, VNoiseB(rp * 0.8 + 3));
                ice = lerp(ice, unity_FogColor.rgb, fres * 0.5);
                ice += refl * ribbon * (0.04 + fres * 0.65);

                float3 H = normalize(L.direction + V3);
                ice += pow(saturate(dot(n, H)), 180) * smoothstep(0.45, 0.75, VNoise(p * float2(0.9, 0.9))) * L.color * 0.45 * L.shadowAttenuation;

                float3 c = lerp(ice, snowCol, snow);
                c += Glitter(p, V3, 5.0) * (0.25 + snow) * float3(0.8, 0.95, 1);
                return float4(MixFog(c, i.fog), 1);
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
