Shader "LegendsAscend/Ascension Aura Shell Dark"
{
    Properties
    {
        [NoScaleOffset] _NoiseTex("Grayscale Noise (R)", 2D) = "gray" {}
        _NoiseScale("Noise Scale (XY)", Vector) = (6, 3.5, 0, 0)
        _RiseSpeed("Rise Speed", Float) = 1.6
        _Inflate("Inflate (World Meters)", Float) = 0.035
        _InflateBottom("Bottom Inflation Multiplier", Float) = 0.4
        _InflateNoise("Inflation Noise", Float) = 0.6
        _Drift("World Drift (XYZ Meters)", Vector) = (0, 0, 0, 0)
        _DriftAmount("Drift Multiplier", Float) = 1
        _DriftCurve("Drift Height Curve", Float) = 1.5
        _BodyBase("Body Base (World Y)", Float) = 0
        _BodyHeight("Body Height (World Meters)", Float) = 1.2
        _FresnelPower("Fresnel Power", Float) = 2.2
        _FresnelBoost("Fresnel Boost", Float) = 1.3
        _NoiseAmp("Flame Noise Amplitude", Float) = 0.9
        _HeightFade("Bottom Fade", Float) = 0.6
        _Threshold("Flame Threshold", Float) = 0.7
        _Softness("Threshold Softness", Float) = 0.05
        _Range("Ramp Range", Float) = 0.6
        _Bands("Anime Bands", Float) = 3
        _Intensity("Intensity", Float) = 1.4
        [HDR] _EdgeColor("Edge Color", Color) = (0.12, 0.01, 0.3, 1)
        [HDR] _MidColor("Mid Color", Color) = (0.65, 0.08, 1.3, 1)
        [HDR] _CoreColor("Core Color", Color) = (1.1, 0.9, 1.4, 1)
        _SmokeColor("Smoke Color", Color) = (0.03, 0.01, 0.05, 1)
        [HDR] _RimColor("Rim Color", Color) = (0.65, 0.08, 1.3, 1)
        _RimWidth("Rim Width", Range(0, 0.3)) = 0.08
        _Opacity("Opacity", Range(0, 1)) = 0.85
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "ShellDarkUnlit"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShellVert
            #pragma fragment ShellDarkFrag
            #pragma multi_compile_instancing
            #include "AscensionAuraShell.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
