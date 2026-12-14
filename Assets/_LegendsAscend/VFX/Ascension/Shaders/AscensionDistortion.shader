Shader "LegendsAscend/Ascension/Energy Distortion"
{
    // Heat-haze / shockwave refraction from URP _CameraOpaqueTexture (enabled in PC_RPAsset).
    // Rim glow is added on top. Premultiplied: only refracted pixels are replaced.
    Properties
    {
        _Strength("Refraction strength", Range(0,0.08)) = 0.02
        _NoiseScale("Noise scale", Float) = 6
        _Speed("Upward speed", Float) = 1.5
        [HDR] _Rim("Rim glow", Color) = (1,0.6,2,1)
        _RimPower("Rim power", Range(0.5,8)) = 3
        _RimIntensity("Rim intensity", Range(0,4)) = 0
        _Fade("Fade", Range(0,1)) = 1
        _BodyCenter("Body centre xyz / scale", Vector) = (0,1,0,1)
        _Corridor("Front corridor fade", Range(0,1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "AscensionCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Rim, _BodyCenter; float _Strength, _NoiseScale, _Speed, _RimPower, _RimIntensity, _Fade, _Corridor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 worldPos : TEXCOORD1; float3 normalWS : TEXCOORD2; float4 screen : TEXCOORD3; };
            Varyings Vert(Attributes v)
            {
                Varyings o; o.worldPos = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.worldPos);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS); o.uv = v.uv; o.screen = ComputeScreenPos(o.positionCS); return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.worldPos);
                float facing = saturate(dot(n, v));
                float rim = pow(1 - facing, _RimPower);
                float t = _Time.y;
                float2 q = float2(i.uv.x * _NoiseScale * 2, i.uv.y * _NoiseScale - t * _Speed);
                float2 offs = float2(AscNoiseWrap(q, _NoiseScale * 2), AscNoiseWrap(q + 17.3, _NoiseScale * 2)) - 0.5;
                float vis = AscCorridor(i.worldPos, _BodyCenter, 0.45, _Corridor);
                float mask = saturate((0.35 + 0.65 * rim) * _Fade * vis) * smoothstep(0, 0.08, i.uv.y);
                float2 suv = i.screen.xy / i.screen.w;
                float2 duv = suv + offs * _Strength * mask;
                float3 refr = SampleSceneColor(duv);
                float3 rgb = refr * mask + _Rim.rgb * rim * _RimIntensity * _Fade * vis;
                return half4(rgb, mask);
            }
            ENDHLSL
        }
    }
}
