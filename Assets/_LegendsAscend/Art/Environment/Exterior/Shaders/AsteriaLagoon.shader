// Large stylized lagoon for Asteria's exterior (URP forward, transparent, no textures).
// World-space ripples in two directions, depth-based colour (scene depth texture, already required by the
// URP asset), soft shoreline, sky reflection with fresnel and a stepped anime sun highlight. Cheap enough for a
// surface larger than the city: a few value-noise taps per pixel, one depth sample, no grab pass.
Shader "LegendsAscend/Asteria Lagoon"
{
    Properties
    {
        _ShallowColor ("Color orilla", Color) = (0.20, 0.40, 0.40, 0.55)
        _DeepColor ("Color profundo", Color) = (0.03, 0.12, 0.18, 0.92)
        _DepthRange ("Profundidad hasta color profundo (m)", Float) = 2.6
        _ShoreFade ("Desvanecido de orilla (m)", Float) = 0.35
        _ShoreLine ("Línea de espuma de orilla", Range(0, 1)) = 0.35
        _RippleScale ("Escala de ondas (1/m)", Float) = 0.28
        _RippleSpeed ("Velocidad de ondas", Float) = 0.35
        _RippleStrength ("Intensidad de ondas", Range(0, 1)) = 0.4
        _ReflectionStrength ("Reflejo del cielo", Range(0, 1)) = 0.55
        _FresnelPower ("Fresnel", Range(1, 8)) = 4
        _Gloss ("Brillo del sol", Range(16, 1024)) = 260
        _HighlightStep ("Corte del brillo anime", Range(0, 1)) = 0.55
        _HighlightColor ("Color del brillo", Color) = (1, 0.97, 0.9, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLagoon"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _DepthRange;
                float _ShoreFade;
                float _ShoreLine;
                float _RippleScale;
                float _RippleSpeed;
                float _RippleStrength;
                float _ReflectionStrength;
                float _FresnelPower;
                float _Gloss;
                float _HighlightStep;
                half4 _HighlightColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            // two wave trains crossing at an angle: calm, natural, no visible tiling over hundreds of metres
            float Waves(float2 p, float t)
            {
                return Noise(p + float2(t, t * 0.6)) * 0.5
                     + Noise(p * 2.3 + float2(-t * 1.3, t * 0.9) + 7.1) * 0.32
                     + Noise(p * 5.1 + float2(t * 2.1, -t * 1.7) + 3.7) * 0.18;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _RippleSpeed;
                float2 q = i.positionWS.xz * _RippleScale;
                const float e = 0.08;
                float h = Waves(q, t), hx = Waves(q + float2(e, 0), t), hz = Waves(q + float2(0, e), t);
                float s = _RippleStrength;
                float3 n = normalize(float3(-(hx - h) / e * s, 1.0, -(hz - h) / e * s));

                // water thickness behind the surface (metres along the view ray, linear eye depth)
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float rawDepth = SampleSceneDepth(suv);
                float sceneEye = IsPerspectiveProjection() ? LinearEyeDepth(rawDepth, _ZBufferParams)
                                                           : LinearDepthToEyeDepth(rawDepth);
                float surfEye = -TransformWorldToView(i.positionWS).z;
                float thick = max(0.0, sceneEye - surfEye);
                float deep = saturate(thick / max(0.01, _DepthRange));
                half4 water = lerp(_ShallowColor, _DeepColor, deep);

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = lerp(0.55, 1.0, sun.shadowAttenuation);
                float ndl = saturate(dot(n, sun.direction));
                float fresnel = pow(1.0 - saturate(dot(n, viewDir)), _FresnelPower);
                float3 reflection = GlossyEnvironmentReflection(reflect(-viewDir, n), 0.08h, 1.0h);
                // anime highlight: hard-edged sun glints instead of a smooth specular lobe
                float spec = pow(saturate(dot(n, normalize(sun.direction + viewDir))), _Gloss);
                float glint = smoothstep(_HighlightStep - 0.04, _HighlightStep + 0.04, spec) * shadow;

                float3 color = water.rgb * (sun.color * (0.3 + 0.45 * ndl) * shadow + SampleSH(n) * 0.55)
                             + reflection * fresnel * _ReflectionStrength
                             + glint * _HighlightColor.rgb * sun.color;

                float shore = saturate(thick / max(0.01, _ShoreFade));          // 0 on the bank line
                float foam = (1.0 - smoothstep(0.0, 0.9, thick / max(0.01, _ShoreFade * 3.0))) * _ShoreLine;
                color += foam * 0.6;
                float alpha = saturate(water.a + fresnel * 0.3 + glint + foam * 0.5) * shore;
                color = MixFog(color, i.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
