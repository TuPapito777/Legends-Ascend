Shader "LegendsAscend/Ren Cuerpo Cel URP"
{
    Properties
    {
        [MainTexture]_BaseMap("Atlas (sRGB, no alpha)", 2D) = "white" {}
        _FaceAtlas("Face atlas (eyes rows | mouth rows, straight alpha)", 2D) = "white" {}
        [PerRendererData]_FaceFrames("Eye and mouth frames", Vector) = (0,0,0,0)
        [Header(Face layout (defaults are Ren))]
        _FaceBasisU("Face px X = dot(uv, xy) + z", Vector) = (-2350, 328, 1923, 0)
        _FaceBasisV("Face px Y = dot(uv, xy) + z", Vector) = (582, 1360, -232, 0)
        _EyeRegion("Eyes: face origin XY, scale Z", Vector) = (265, 354, 2, 0)
        _EyeTile("Eyes: atlas X, Y, frame width, frame height", Vector) = (0, 0, 384, 160)
        _MouthRegion("Mouth: face origin XY, scale Z", Vector) = (317, 423, 1.65, 0)
        _MouthTile("Mouth: atlas X, Y, frame width, frame height", Vector) = (384, 0, 128, 80)
        _FaceFadeFootprint("Fade to base texture (face px per screen px: start, end)", Vector) = (2, 5, 0, 0)
        [MainColor]_BaseColor("Tint (keep white to preserve colours)", Color) = (1,1,1,1)
        _ShadowColor("Shadow tint", Color) = (0.70,0.66,0.78,1)
        _ShadowThreshold("Cel threshold (N.L)", Range(-1,1)) = 0.05
        _ShadowSoftness("Cel edge softness", Range(0.001,0.5)) = 0.005
        _ReceiveShadowStrength("Cast shadow strength", Range(0,1)) = 1
        _AmbientFill("Ambient fill in shadow", Range(0,1)) = 0.25
        _LightColorInfluence("Light colour influence", Range(0,1)) = 0
        _RimColor("Rim colour", Color) = (1,0.93,0.85,1)
        _RimStrength("Rim strength", Range(0,1)) = 0.06
        _RimPower("Rim power", Range(1,12)) = 5
        _OutlineColor("Outline colour", Color) = (0.075,0.065,0.09,1)
        _OutlineWidth("Outline width (render pixels)", Range(0,6)) = 1.75
        [ToggleUI] _SmoothHull("Use baked tangent-space normals in UV2", Float) = 0
        [NoScaleOffset] _HairMask("Hair mask (red channel, linear)", 2D) = "black" {}
        _HairSpecular("Hair highlight strength", Range(0,1)) = 0
        _HairThreshold("Hair highlight threshold (N.H)", Range(0,1)) = 0.94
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
        // All passes share this material layout.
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
        float _SmoothHull;
        half _HairSpecular, _HairThreshold;
        half _AdditionalLightStrength;


        float4 _FaceFrames;
        float4 _FaceBasisU, _FaceBasisV;
        float4 _EyeRegion, _EyeTile, _MouthRegion, _MouthTile;
        float4 _FaceFadeFootprint;
        float4 _FaceAtlas_TexelSize;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_FaceAtlas); SAMPLER(sampler_FaceAtlas);
        TEXTURE2D(_HairMask); SAMPLER(sampler_HairMask);
        float3 _LightDirection, _LightPosition;
        #include "Assets/_LegendsAscend/Art/Rendering/CelOutlinePixels.hlsl"

        half3 SampleFaceRegion(half3 baseColor, float2 pixel, float2 size, float2 tile,
                               float2 dx, float2 dy, half visibility)
        {
            UNITY_BRANCH
            if (visibility > 0.0h && all(pixel >= 0.0) && all(pixel < size))
            {
                // Atlas pixels are measured from the top-left corner.
                float2 texelSize = _FaceAtlas_TexelSize.xy;
                float2 uv = float2((pixel.x + tile.x) * texelSize.x, 1.0 - (pixel.y + tile.y) * texelSize.y);
                // Fade to the original atlas at distance and cap the mip footprint at four texels.
                // Explicit gradients keep sampling stable across the region and frame boundaries.
                float footprint = max(length(dx), length(dy));
                float2 gradient = float2(texelSize.x, -texelSize.y) * min(1.0, 4.0 / max(footprint, 0.001));
                half4 face = SAMPLE_TEXTURE2D_GRAD(_FaceAtlas, sampler_FaceAtlas, uv, dx * gradient, dy * gradient);
                return lerp(baseColor, face.rgb, face.a * visibility);
            }
            return baseColor;
        }

        half3 PaintFace(half3 baseColor, float2 uv)
        {
            // Affine map from the mesh UV0 (identity tiling) to face-layout pixels, set per character material.
            float2 q = float2(dot(uv, _FaceBasisU.xy) + _FaceBasisU.z,
                              dot(uv, _FaceBasisV.xy) + _FaceBasisV.z);
            float2 dx = ddx(q);
            float2 dy = ddy(q);
            half visibility = 1.0h - smoothstep(_FaceFadeFootprint.x, _FaceFadeFootprint.y, max(length(dx), length(dy)));
            float2 frames = floor(_FaceFrames.xy + 0.5);
            baseColor = SampleFaceRegion(baseColor, (q - _EyeRegion.xy) * _EyeRegion.z, _EyeTile.zw,
                                         _EyeTile.xy + float2(0, frames.x * _EyeTile.w),
                                         dx * _EyeRegion.z, dy * _EyeRegion.z, visibility);
            return SampleFaceRegion(baseColor, (q - _MouthRegion.xy) * _MouthRegion.z, _MouthTile.zw,
                                    _MouthTile.xy + float2(0, frames.y * _MouthTile.w),
                                    dx * _MouthRegion.z, dy * _MouthRegion.z, visibility);
        }

        struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; float3 smoothTS:TEXCOORD1; float4 tangentOS:TANGENT; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; float2 uv:TEXCOORD2; half fog:TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };

        Varyings Vertex(Attributes input)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input); UNITY_TRANSFER_INSTANCE_ID(input, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(input.normalOS);
            o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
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
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            half4 Fragment(Varyings input, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 albedo = PaintFace(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb, input.uv) * _BaseColor.rgb;
                half3 n = normalize(input.normalWS);
                n = frontFace ? n : -n;   // back faces (Cull Off) are lit from their own side
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                Light light = GetMainLight(float4(GetNormalizedScreenSpaceUV(input.positionCS), 0, 1));
                #else
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                #endif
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
                if (_HairSpecular > 0)
                {
                    half mask = SAMPLE_TEXTURE2D(_HairMask, sampler_HairMask, input.uv).r;
                    half nh = saturate(dot(n, SafeNormalize(light.direction + v)));
                    color += light.color * (mask * _HairSpecular * step(_HairThreshold, nh) * lit);
                }
                // Luces puntuales/foco (p. ej. iluminación de ataques): misma banda cel, aditiva sobre el atlas.
                #if defined(_ADDITIONAL_LIGHTS)
                if (_AdditionalLightStrength > 0.001h)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint lightCount = GetAdditionalLightsCount();
                    half3 extra = 0;
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint i = 0; i < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++i)
                    {
                        uint lightIndex = i;
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light al = GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1));
                        extra += al.color * al.shadowAttenuation * step(_ShadowThreshold, dot(n, al.direction)) * al.distanceAttenuation;
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light al = GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1));
                        half band = smoothstep(_ShadowThreshold - _ShadowSoftness, _ShadowThreshold + _ShadowSoftness, dot(n, al.direction));
                        extra += al.color * (al.distanceAttenuation * al.shadowAttenuation * band);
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
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            Varyings OutlineVertex(Attributes input)
            {
                Varyings o = Vertex(input);
                float3 normalOS = input.normalOS;
                if (_SmoothHull > 0.5 && dot(input.smoothTS, input.smoothTS) > 0.25)
                {
                    float3 n = normalize(input.normalOS);
                    float3 t = normalize(input.tangentOS.xyz - n * dot(n, input.tangentOS.xyz));
                    float3 b = cross(n, t) * input.tangentOS.w;
                    normalOS = mul(input.smoothTS, float3x3(t, b, n));
                }
                o.positionCS = CelOutlinePosition(o.positionCS, TransformObjectToWorldNormal(normalOS), _OutlineWidth);
                return o;
            }
            half4 OutlineFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return half4(MixFog(_OutlineColor.rgb, input.fog), 1);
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
