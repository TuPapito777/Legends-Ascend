// LEGENDS ASCEND — apocalypse skybox: burning horizon, dark smoke clouds lit from below, an eclipsed red sun.
// Cheap: two baked-noise reads per cloud layer, everything else is arithmetic. Presentation only.
Shader "LegendsAscend/Fuego/Cielo Apocalipsis"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.030, 0.008, 0.035, 1)
        _Mid ("Middle", Color) = (0.24, 0.035, 0.055, 1)
        _Horizon ("Horizon", Color) = (0.95, 0.27, 0.05, 1)
        _CloudDark ("Cloud body", Color) = (0.055, 0.014, 0.03, 1)
        _CloudLit ("Cloud lit edge", Color) = (1.0, 0.36, 0.08, 1)
        _SunGlow ("Sun glow", Color) = (1.0, 0.30, 0.06, 1)
        _SunDir ("Sun direction", Vector) = (-0.82, 0.20, 0.14, 0)
        [NoScaleOffset] _Noise ("Noise", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            #include "UnityCG.cginc"
            float4 _Zenith, _Mid, _Horizon, _CloudDark, _CloudLit, _SunGlow, _SunDir;
            sampler2D _Noise;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.dir = v.xyz; return o; }

            float cloud(float2 uv, float lod, int ch)
            {
                float4 n = tex2Dlod(_Noise, float4(uv * (1.0 / 32.0), 0, lod));
                return ch == 0 ? n.g : n.a;
            }
            // Two layers of smoke, moving at different speeds.
            float density(float2 g, float lod)
            {
                float t = _Time.y;
                float a = cloud(g * 0.20 + float2(t * 0.012, t * 0.004), lod, 0);
                float b = cloud(g * 0.52 + float2(t * 0.025, -t * 0.006) + 7.0, lod, 1);
                return a * 0.62 + b * 0.38;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float y = saturate(dir.y);
                float3 col = lerp(_Horizon.rgb, _Mid.rgb, smoothstep(0.0, 0.17, y));
                col = lerp(col, _Zenith.rgb, smoothstep(0.12, 0.78, y));

                // Eclipsed sun: dark disc, thin fiery corona, hot haze.
                float3 s = normalize(_SunDir.xyz);
                float ang = acos(clamp(dot(dir, s), -1, 1));
                col += _SunGlow.rgb * (exp(-ang * 5.0) * 0.55 + exp(-ang * 16) * 0.55);
                float ring = smoothstep(0.108, 0.088, ang) * smoothstep(0.066, 0.082, ang);
                col += float3(1.0, 0.62, 0.20) * ring * 2.4;
                col = lerp(col, float3(0.020, 0.0, 0.012), smoothstep(0.084, 0.074, ang));

                // Smoke layers on a flat plane so they pile up toward the horizon.
                float2 g = dir.xz / (dir.y + 0.07);
                float lod = saturate(1 - y * 22) * 3.0;
                float d = density(g, lod);
                float fade = smoothstep(0.0, 0.035, dir.y);
                float mask = smoothstep(0.495, 0.525, d) * fade;
                float2 toSun = normalize(s.xz + 1e-4) * 0.035;
                float lit = smoothstep(0.495, 0.525, density(g + toSun / max(y + 0.07, 0.07) * 0.5, lod));
                float edge = saturate(mask - lit * mask);
                float glowBelow = pow(1 - y, 3.0);
                float facing = saturate(dot(dir, s) * 0.5 + 0.55);
                float3 body = _CloudDark.rgb + _CloudLit.rgb * (0.05 + 0.20 * glowBelow);
                col = lerp(col, body, mask * 0.93);
                col = lerp(col, _CloudLit.rgb * (0.65 + 0.9 * facing), edge * 0.9);
                // Furnace light on the underside of the low smoke.
                col += _CloudLit.rgb * mask * glowBelow * 0.10;
                // Glow of the volcano range on the northern horizon.
                float north = pow(saturate(normalize(dir.xz + 1e-5).y), 3.0);
                col += _Horizon.rgb * north * exp(-y * 9.0) * 0.38;

                col = lerp(col, _Horizon.rgb * 0.85, smoothstep(0.03, -0.03, dir.y));
                return float4(col, 1);
            }
            ENDCG
        }
    }
}
