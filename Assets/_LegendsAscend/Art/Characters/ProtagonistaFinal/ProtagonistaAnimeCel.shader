// LEGENDS ASCEND - Protagonista final: anime cel-shaded shader for URP 17 (Forward / Forward+, main light).
// Appearance policy: the lit band returns the atlas colour unchanged (BaseColor white, light colour
// influence 0). A soft two-band cel step multiplies a shadow tint; rim and inverted-hull outline are
// optional presentation. One material / one atlas for the whole character. Presentation only.
Shader "LegendsAscend/Protagonista Anime Cel URP"
{
    Properties
    {
        [MainTexture]_BaseMap("Atlas (sRGB, no alpha)", 2D) = "white" {}
        [MainColor]_BaseColor("Tint (keep white to preserve colours)", Color) = (1,1,1,1)
        _ShadowColor("Shadow tint", Color) = (0.70,0.66,0.78,1)
        _ShadowThreshold("Cel threshold (N.L)", Range(-1,1)) = 0.05
        _ShadowSoftness("Cel edge softness", Range(0.001,0.5)) = 0.035
        _ReceiveShadowStrength("Cast shadow strength", Range(0,1)) = 1
        _AmbientFill("Ambient fill in shadow", Range(0,1)) = 0.25
        _LightColorInfluence("Light colour influence", Range(0,1)) = 0
        _RimColor("Rim colour", Color) = (1,0.93,0.85,1)
        _RimStrength("Rim strength", Range(0,1)) = 0.16
        _RimPower("Rim power", Range(1,12)) = 5
        _OutlineColor("Outline colour (multiplied by atlas)", Color) = (0.20,0.16,0.18,1)
        _OutlineWidth("Outline width (pixels at 1080p)", Range(0,6)) = 1.4
        [Toggle]_UseOutlineMask("Use vertex alpha for inner clothing outline", Float) = 0
        _OutlineMaxDistance("Outline fade distance", Float) = 30
        _AdditionalLightStrength("Additional point/spot lights (0 = ignore, as before)", Range(0,2)) = 0
        [Enum(UnityEngine.Rendering.CullMode)]_Cull("Cull (Back = protagonist; Off = open shells, e.g. Tripo enemies)", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
        // Identical CBUFFER in every pass: SRP Batcher compatible.
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half4 _ShadowColor;
        half _ShadowThreshold;
        half _ShadowSoftness;
        half _ReceiveShadowStrength;
        half _AmbientFill;
        half _LightColorInfluence;
        half4 _RimColor;
        half _RimStrength;
        half _RimPower;
        half4 _OutlineColor;
        half _OutlineWidth;
        float _OutlineMaxDistance;
        half _UseOutlineMask;
        half _AdditionalLightStrength;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        float3 _LightDirection;
        float3 _LightPosition;

        struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; half fog:TEXCOORD3; half outlineMask:TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };

        Varyings Vertex(Attributes input)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input); UNITY_TRANSFER_INSTANCE_ID(input, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            o.outlineMask = lerp(1.0h, input.color.a, _UseOutlineMask);
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "CelForward"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            half4 Fragment(Varyings input, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half3 n = normalize(input.normalWS);
                n = frontFace ? n : -n;   // back faces (Cull Off) are lit from their own side
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half ndl = dot(n, light.direction);
                half lit = smoothstep(_ShadowThreshold - _ShadowSoftness, _ShadowThreshold + _ShadowSoftness, ndl);
                half cast = lerp(1.0h, light.shadowAttenuation, _ReceiveShadowStrength);
                lit *= smoothstep(0.35h, 0.65h, cast);
                // Normalise light colour so intensity never washes out the atlas colours.
                half3 lc = light.color / max(max(light.color.r, max(light.color.g, light.color.b)), 1e-3h);
                half3 lightTint = lerp(half3(1,1,1), lc, _LightColorInfluence);
                // Shadow band: tint, slightly lifted by the scene ambient so dark clothing keeps readable form.
                half3 ambient = SampleSH(n);
                half3 shadowBand = _ShadowColor.rgb * lerp(1.0h, saturate(ambient * 1.6h + 0.35h), _AmbientFill);
                half3 color = albedo * lerp(shadowBand, lightTint, lit);
                half3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(saturate(1.0h - dot(n, v)), _RimPower) * _RimStrength * (0.35h + 0.65h * lit);
                color += albedo * _RimColor.rgb * rim;
                // Luces puntuales/foco (p. ej. iluminación de ataques): misma banda cel, aditiva sobre el atlas.
                #if defined(_ADDITIONAL_LIGHTS)
                if (_AdditionalLightStrength > 0.001h)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint lightCount = GetAdditionalLightsCount();
                    half3 extra = 0;
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light al = GetAdditionalLight(lightIndex, input.positionWS);
                        half band = smoothstep(_ShadowThreshold - _ShadowSoftness, _ShadowThreshold + _ShadowSoftness, dot(n, al.direction));
                        extra += al.color * (al.distanceAttenuation * band);
                    LIGHT_LOOP_END
                    color += albedo * extra * _AdditionalLightStrength;
                }
                #endif
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        // Inverted-hull outline. URP draws SRPDefaultUnlit passes in its opaque forward queue.
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            Varyings OutlineVertex(Attributes input)
            {
                Varyings o = Vertex(input);
                float3 nCS = mul((float3x3)UNITY_MATRIX_VP, (float3)o.normalWS);
                float2 dir = nCS.xy; float len = length(dir);
                dir = len > 1e-5 ? dir / len : float2(0, 0);
                float distanceFade = saturate(1.0 - distance(_WorldSpaceCameraPos, o.positionWS) / max(_OutlineMaxDistance, 0.01));
                float2 offset = dir * (_OutlineWidth * o.outlineMask * distanceFade * 2.0 / 1080.0) * o.positionCS.w;
                offset.x *= _ScreenParams.y / _ScreenParams.x;
                o.positionCS.xy += offset;
                return o;
            }
            half4 OutlineFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                if (_OutlineWidth <= 0.001h || input.outlineMask <= 0.001h) discard;
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                return half4(MixFog(albedo * _OutlineColor.rgb, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            Varyings ShadowVertex(Attributes input)
            {
                Varyings o = Vertex(input);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 dir = normalize(_LightPosition - o.positionWS);
                #else
                float3 dir = _LightDirection;
                #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, dir));
                #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE * o.positionCS.w);
                #else
                o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE * o.positionCS.w);
                #endif
                return o;
            }
            half4 ShadowFragment(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            half4 DepthFragment(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 NormalsFragment(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                float2 e = PackNormalOctQuadEncode(n) * 0.5 + 0.5;
                return half4(PackFloat2To888(saturate(e)), 0);
                #else
                return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
