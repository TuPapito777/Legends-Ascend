// LEGENDS ASCEND — anime snow tree: banded light with cool shade, soft wind sway, GPU instancing for terrain trees.
Shader "LegendsAscend/Hielo/Arbol"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade tint", Color) = (0.36, 0.46, 0.78, 1)
        _Sway ("Sway (object units)", Float) = 0.014
        _TunnelA ("Cave gate: origin xz, axis xz", Vector) = (0, 0, 0, 1)
        _TunnelB ("Cave gate: half width, length, top, bottom", Vector) = (0, 0, 0, 0)
        _FloorClip ("Model floor hidden below this height (m)", Float) = -100000
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "HieloCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BaseColor, _ShadeColor;
        float _Sway;
        float4 _TunnelA, _TunnelB;
        float _FloorClip;
        CBUFFER_END
        // Only the cave mountains use it: their model floor is removed over the way down (same mask as the terrain).
        // the mountain's own geometry is cut where the cave gate goes through it (disabled while the width is 0)
        void ClipHole(float3 wp)
        {
            // the model's own floor fights the snow in patches: hide its flat parts near the ground
            if (wp.y < _FloorClip && abs(normalize(cross(ddy(wp), ddx(wp))).y) > 0.75) clip(-1);
            float2 d = wp.xz - _TunnelA.xy;
            float t = dot(d, _TunnelA.zw), across = dot(d, float2(-_TunnelA.w, _TunnelA.z));
            if (t > -0.4 && t < _TunnelB.y && abs(across) < _TunnelB.x && wp.y < _TunnelB.z && wp.y > _TunnelB.w) clip(-1);
            // thin ribs of the model hanging across the way just before the gate (its walls are farther out)
            if (t > -10 && t <= -0.4 && abs(across) < _TunnelB.x - 1.0 && wp.y < _TunnelB.z && wp.y > _TunnelB.w) clip(-1);
        }
        struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };
        float3 Sway(float3 p)
        {
            float3 root = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            float t = _Time.y * 1.1 + root.x * 0.21 + root.z * 0.17;
            float h = saturate(p.y);
            p.x += (sin(t) * 0.7 + sin(t * 2.3 + p.z * 9) * 0.3) * _Sway * h * h;
            p.z += cos(t * 0.8 + 1.3) * _Sway * 0.6 * h * h;
            return p;
        }
        V vert(A a)
        {
            UNITY_SETUP_INSTANCE_ID(a);
            V o;
            o.wp = TransformObjectToWorld(Sway(a.p.xyz));
            o.pos = TransformWorldToHClip(o.wp);
            o.n = TransformObjectToWorldNormal(a.n);
            o.uv = a.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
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
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            float4 frag(V i) : SV_Target
            {
                ClipHole(i.wp);
                float3 n = normalize(i.n);
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                Light L = GetMainLight(TransformWorldToShadowCoord(i.wp));
                float ndl = dot(n, L.direction);
                float band = Cel(ndl, L.shadowAttenuation);
                float soft = saturate(ndl * 0.5 + 0.5);
                float3 shade = albedo * _ShadeColor.rgb * 1.25;
                float3 col = lerp(shade, albedo, saturate(band * 0.8 + soft * 0.2 * L.shadowAttenuation));
                col *= L.color * 0.75 + SampleSH(n) * 0.6;
                float3 V3 = normalize(_WorldSpaceCameraPos - i.wp);
                col += pow(1 - saturate(dot(n, V3)), 3) * float3(0.10, 0.22, 0.30) * 0.35;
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
            #pragma multi_compile_instancing
            float3 _LightDirection;
            struct SV { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; };
            SV vs(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                float3 wp = TransformObjectToWorld(Sway(a.p.xyz));
                float4 c = TransformWorldToHClip(ApplyShadowBias(wp, TransformObjectToWorldNormal(a.n), _LightDirection));
                #if UNITY_REVERSED_Z
                c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                SV o; o.pos = c; o.wp = wp;
                return o;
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
            #pragma multi_compile_instancing
            float fs(V i) : SV_Target { ClipHole(i.wp); return i.pos.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fs
            #pragma multi_compile_instancing
            float4 fs(V i) : SV_Target { ClipHole(i.wp); return float4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
