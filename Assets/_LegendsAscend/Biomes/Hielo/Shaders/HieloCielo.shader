// LEGENDS ASCEND — anime polar night skybox with aurora curtains, stars and moon. Presentation only.
Shader "LegendsAscend/Hielo/Cielo Aurora"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.015, 0.035, 0.14, 1)
        _Mid ("Middle", Color) = (0.07, 0.15, 0.40, 1)
        _Horizon ("Horizon", Color) = (0.07, 0.17, 0.44, 1)
        _AuroraLow ("Aurora base", Color) = (0.15, 1.0, 0.62, 1)
        _AuroraMid ("Aurora middle", Color) = (0.12, 0.72, 0.95, 1)
        _AuroraHigh ("Aurora top", Color) = (0.62, 0.25, 0.95, 1)
        _AuroraPower ("Aurora brightness", Range(0,3)) = 1.25
        _AuroraSpeed ("Aurora speed", Range(0,3)) = 1
        [NoScaleOffset] _Noise ("Noise", 2D) = "gray" {}
        _MoonDir ("Moon direction", Vector) = (-0.53, 0.52, -0.68, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        CGINCLUDE
            #include "HieloAurora.cginc"
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.0
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 v : POSITION) { v2f o; o.pos = UnityObjectToClipPos(v); o.dir = v.xyz; return o; }
            float4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float y = saturate(dir.y);
                float3 col = lerp(_Horizon.rgb, _Mid.rgb, smoothstep(0.0, 0.22, y));
                col = lerp(col, _Zenith.rgb, smoothstep(0.18, 0.75, y));

                float3 a = _LA_AuroraBakeOn > 0.5 ? tex2Dlod(_LA_AuroraBake, float4(BakeUV(dir), 0, 0)).rgb * smoothstep(0.015, 0.05, dir.y) : aurora(dir);
                float cover = saturate(dot(a, float3(0.4, 0.6, 0.4)));
                float sf = smoothstep(0.04, 0.25, y) * (1 - cover * 0.7);
                col += (stars(dir, 190, 0.035) * 1.1 + stars(dir, 75, 0.012) * 2.2) * sf * float3(0.85, 0.93, 1);
                col += a;

                float3 m = normalize(_MoonDir.xyz);
                float ang = acos(clamp(dot(dir, m), -1, 1));
                float disc = smoothstep(0.043, 0.040, ang);
                float seas = ang < 0.05 ? smoothstep(0.45, 0.62, fbm((dir.xy - m.xy) * 60 + 3)) : 0.0;
                col = lerp(col, lerp(float3(1.35, 1.4, 1.5), float3(0.92, 1.0, 1.2), seas), disc);
                col += float3(0.35, 0.5, 0.8) * (exp(-ang * 22) * 0.55 + exp(-ang * 5) * 0.16) * (1 - disc);

                col = lerp(col, _Horizon.rgb, smoothstep(0.05, -0.02, dir.y));
                return float4(col, 1);
            }
            ENDCG
        }
    }
}
