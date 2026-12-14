Shader "LegendsAscend/Ascension/Golden Skin Shell"
{
    // Skinned overlay shell sharing the body's bones (never edits the body mesh or material).
    // Layers, premultiplied: energy silhouette darkening, energy rim light, progressive golden accents
    // (red atlas accents -> gold) with a rising reveal front, gold rim, glowing tattoos.
    Properties
    {
        _BaseMap("Body atlas (copied at runtime)", 2D) = "white" {}
        _TattooMask("Tattoo mask", 2D) = "black" {}
        _Silhouette("Silhouette darkening", Range(0,1)) = 0
        [HDR] _EnergyLight("Energy light colour", Color) = (2.5,0.3,1.6,1)
        _EnergyLightIntensity("Energy light", Range(0,4)) = 0
        _Reveal("Golden reveal", Range(0,1)) = 0
        _BodyMinY("Body min Y (world)", Float) = 0
        _BodyHeight("Body height (world)", Float) = 1.2
        [HDR] _GoldDark("Gold shade", Color) = (0.55,0.26,0.03,1)
        [HDR] _GoldLight("Gold light", Color) = (1.6,1.12,0.35,1)
        [HDR] _GoldSpec("Gold highlight", Color) = (3.2,2.7,1.5,1)
        _AccentStrength("Accent coverage", Range(0,1)) = 1
        [HDR] _GoldRim("Gold rim", Color) = (3,1.9,0.5,1)
        _GoldRimIntensity("Gold rim intensity", Range(0,4)) = 1
        [HDR] _RevealEdge("Reveal front glow", Color) = (6,4,1.5,1)
        [HDR] _TattooColor("Tattoo glow", Color) = (6,3.4,0.8,1)
        [HDR] _TattooChargeColor("Tattoo charge glow", Color) = (5,0.3,0.6,1)
        _TattooGold("Tattoo gold blend", Range(0,1)) = 0
        _TattooStrength("Tattoo strength", Range(0,4)) = 0
        _Offset("Normal offset (m)", Float) = 0.0015
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AscensionCommon.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_TattooMask); SAMPLER(sampler_TattooMask);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _EnergyLight, _GoldDark, _GoldLight, _GoldSpec, _GoldRim, _RevealEdge, _TattooColor, _TattooChargeColor;
                float _Silhouette, _EnergyLightIntensity, _Reveal, _BodyMinY, _BodyHeight, _AccentStrength, _GoldRimIntensity, _TattooGold, _TattooStrength, _Offset;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 worldPos : TEXCOORD1; float3 normalWS : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o; float3 n = TransformObjectToWorldNormal(v.normalOS);
                o.worldPos = TransformObjectToWorld(v.positionOS.xyz) + n * _Offset;
                o.positionCS = TransformWorldToHClip(o.worldPos); o.normalWS = n; o.uv = v.uv; return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.worldPos);
                float ndv = saturate(dot(n, v));
                float fres = pow(1 - ndv, 3);
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float ink = SAMPLE_TEXTURE2D(_TattooMask, sampler_TattooMask, i.uv).r;
                float h = saturate((i.worldPos.y - _BodyMinY) / max(0.05, _BodyHeight));

                // 1) Energy silhouette: body sinks into shadow, lit from the aura (rim + under-light).
                float sil = _Silhouette;
                float3 energy = _EnergyLight.rgb * _EnergyLightIntensity * (fres * 1.3 + 0.25 * saturate(-n.y + 0.3) + 0.08);

                // 2) Golden accents: the red atlas accents become anime gold, revealed from feet upward.
                float redness = saturate((albedo.r - max(albedo.g, albedo.b)) * 4.0 - 0.15);
                float bright = saturate(dot(albedo, float3(0.3, 0.59, 0.11)) * 3);
                float noiseFront = AscNoise(i.uv * 40 + t * 0.5) * 0.12;
                float front = _Reveal * 1.25 - 0.12;
                float revealed = smoothstep(h + noiseFront - 0.02, h + noiseFront + 0.02, front);
                float edgeBand = (1 - smoothstep(0, 0.06, abs(h + noiseFront - front))) * step(0.001, _Reveal) * step(_Reveal, 0.999);
                Light main = GetMainLight();
                float ndl = dot(n, main.direction);
                float toon = smoothstep(-0.05, 0.08, ndl);
                float spec = pow(saturate(dot(n, normalize(main.direction + v))), 40);
                float specBand = smoothstep(0.45, 0.5, spec + fres * 0.25);
                float3 gold = lerp(_GoldDark.rgb, _GoldLight.rgb, toon) * (0.6 + 0.4 * bright) + _GoldSpec.rgb * specBand;
                float accent = redness * revealed * _AccentStrength;

                // 3) Gold rim (revealed region) and tattoo glow (charge colour -> gold).
                float3 rim = _GoldRim.rgb * _GoldRimIntensity * fres * revealed;
                float flow = 0.5 + 0.5 * sin((i.uv.x + i.uv.y * 0.7) * 180 - t * 9);
                float pulse = 0.82 + 0.18 * sin(t * 13);
                float3 tattoo = lerp(_TattooChargeColor.rgb, _TattooColor.rgb, _TattooGold) * ink * _TattooStrength * pulse * (0.75 + 0.5 * pow(flow, 6));

                float alpha = saturate(sil);
                float3 rgb = float3(0.004, 0.0, 0.008) * alpha;
                rgb = lerp(rgb, gold, accent);
                alpha = lerp(alpha, 1, accent);
                rgb += energy * (0.35 + 0.65 * sil) + rim + tattoo + _RevealEdge.rgb * edgeBand;
                return half4(max(rgb, 0), alpha);
            }
            ENDHLSL
        }
    }
}
