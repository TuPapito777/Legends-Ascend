// LEGENDS ASCEND — renders the skybox aurora into a small texture (see HieloAuroraBake). Presentation only.
Shader "Hidden/LegendsAscend/Hielo/AuroraBake"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.015, 0.035, 0.14, 1)
        _Mid ("Middle", Color) = (0.07, 0.15, 0.40, 1)
        _Horizon ("Horizon", Color) = (0.27, 0.47, 0.69, 1)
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
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vertB
            #pragma fragment fragB
            #pragma target 4.0
            #include "HieloAurora.cginc"
            struct vi { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct vo { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            vo vertB(vi v) { vo o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
            float4 fragB(vo i) : SV_Target { return float4(aurora(BakeDir(i.uv)), 0); }
            ENDCG
        }
    }
}
