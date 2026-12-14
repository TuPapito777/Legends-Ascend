Shader "LegendsAscend/SkillV/Energy Slash"
{
    // Straight or curved sword cut on a LineRenderer (uv.x along the cut, uv.y across, Stretch mode).
    // The cut is "drawn" from start to end (_Head) like a blade swipe, with a hot leading tip; it then lingers
    // and fades (_Fade). White-hot core, purple halo, and refraction of the scene across the cut
    // (_CameraOpaqueTexture, enabled in PC_RPAsset). Premultiplied output.
    Properties
    {
        [HDR] _Halo("Halo", Color) = (1.8,0.25,4.2,1)
        [HDR] _Core("Core", Color) = (3.6,2.8,4.6,1)
        _Intensity("Intensity", Range(0,10)) = 2
        _Head("Drawn fraction", Range(0,1)) = 1
        _Fade("Fade", Range(0,1)) = 1
        _CoreWidth("Core width", Range(0.02,0.6)) = 0.14
        _Distort("Refraction", Range(0,0.1)) = 0.02
        _Seed("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+60" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Assets/_LegendsAscend/VFX/Ascension/Shaders/AscensionCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Halo, _Core; float _Intensity, _Head, _Fade, _CoreWidth, _Distort, _Seed;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float4 screen : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; o.color = v.color;
                o.screen = ComputeScreenPos(o.positionCS); return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float x = i.uv.x, y = i.uv.y;
                float across = abs(y - 0.5) * 2;
                // Drawn part only, with a soft tail at the start and a hot tip at the head while drawing.
                float drawn = 1 - smoothstep(_Head - 0.02, _Head, x);
                float ends = smoothstep(0.0, 0.06, x) * (1 - smoothstep(0.94, 1.0, x));
                float taper = lerp(0.35, 1.0, sin(saturate(x) * 3.14159));          // thicker in the middle
                float flick = 0.85 + 0.15 * AscNoise(float2(x * 40 + _Seed * 13, _Time.y * 30));
                float coreW = _CoreWidth * taper;
                float core = 1 - smoothstep(coreW * 0.5, coreW, across);
                float halo = pow(saturate(1 - across / max(0.05, taper)), 2.2);
                float tip = (_Head < 0.999) ? exp(-pow((x - _Head) * 18, 2)) : 0;
                float m = drawn * ends * _Fade;
                float3 emit = (_Halo.rgb * halo + _Core.rgb * core * (1 + 2.5 * tip)) * m * flick * _Intensity * i.color.a;
                // Refraction across the cut: offset perpendicular to the line in screen space.
                float2 g = float2(ddx(y), ddy(y));
                float2 n = g / max(1e-5, length(g));
                float dmask = halo * m * saturate(_Distort * 40);
                float2 suv = i.screen.xy / i.screen.w + n * (y - 0.5) * _Distort * m;
                float3 refr = SampleSceneColor(suv);
                return half4(refr * dmask + emit, dmask);
            }
            ENDHLSL
        }
    }
}
