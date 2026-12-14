Shader "LegendsAscend/Asteria/Grass Anime Wind"
{
    Properties
    {
        [MainTexture] _BaseMap("Blade alpha", 2D) = "white" {}
        [MainColor] _BaseColor("Texture tint", Color) = (1,1,1,1)
        _RootColor("Root teal", Color) = (0.08,0.31,0.18,1)
        _TipColor("Tip lime", Color) = (0.77,1.0,0.29,1)
        _Cutoff("Alpha cutoff", Range(0,1)) = 0.38
        _WindAmplitude("Wind bend", Range(0,1)) = 0.32
        _WindSpeed("Wind speed", Range(0,5)) = 1.5
        _WindScale("Wind wave scale", Range(0.001,1)) = 0.065
        _RimStrength("Soft rim", Range(0,1)) = 0.22
        _TextureColorWeight("Texture colour weight", Range(0,1)) = 1
        [Header(Anime meadow)]
        _MacroWarm("Macro patch warm (yellow-green)", Color) = (0.86,0.92,0.36,1)
        _MacroCool("Macro patch cool (blue-green)", Color) = (0.30,0.62,0.40,1)
        _MacroScale("Macro patch scale (1/m)", Float) = 0.028
        _MacroStrength("Macro patch strength", Range(0,1)) = 0.55
        _TuftVariation("Per-tuft brightness variation", Range(0,0.5)) = 0.16
        _Translucency("Back-light translucency", Range(0,2)) = 0.85
        _TranslucencyColor("Translucency colour", Color) = (1.0,0.93,0.42,1)
        _SkyFill("Sky ambient fill", Range(0,1.5)) = 0.55
        _Saturation("Final saturation", Range(0,1.5)) = 0.86
        [Header(Distance fade)]
        _ColorFadeStart("Colour fade start (m)", Float) = 20
        _FadeStart("Fade start (m)", Float) = 45
        _FadeEnd("Fade end (m)", Float) = 85
        _FadeJitter("Per-tuft fade jitter (m)", Float) = 15
        _FarColor("Far colour (terrain match)", Color) = (0.42,0.66,0.24,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off ZWrite On
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AsteriaWind.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _RootColor, _TipColor, _FarColor;
                half _Cutoff, _WindAmplitude, _WindSpeed, _WindScale, _RimStrength, _TextureColorWeight;
                float _ColorFadeStart, _FadeStart, _FadeEnd, _FadeJitter;
                half4 _MacroWarm, _MacroCool, _TranslucencyColor;
                float _MacroScale;
                half _MacroStrength, _TuftVariation, _Translucency, _SkyFill, _Saturation;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half height : TEXCOORD3;
                half fog : TEXCOORD4;
                half far : TEXCOORD5;
                half gust : TEXCOORD6;
                float3 rootWS : TEXCOORD7;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float Wave(float2 p)
            {
                float2 c = floor(p), f = frac(p);
                f = f*f*(3.0-2.0*f);
                float a = frac(sin(dot(c, float2(127.1,311.7)))*43758.5453);
                float b = frac(sin(dot(c+float2(1,0), float2(127.1,311.7)))*43758.5453);
                float d = frac(sin(dot(c+float2(0,1), float2(127.1,311.7)))*43758.5453);
                float e = frac(sin(dot(c+1, float2(127.1,311.7)))*43758.5453);
                return lerp(lerp(a,b,f.x),lerp(d,e,f.x),f.y);
            }
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Fundido por distancia: cada mata se encoge hacia su raíz a una distancia
                // ligeramente distinta (hash de su posición), así el límite de dibujado
                // de los detalles del terreno no forma un borde recto ("muralla").
                float3 rootWS = TransformObjectToWorld(float3(0,0,0));
                float tuft = frac(sin(dot(floor(rootWS.xz*7.0), float2(12.9898,78.233)))*43758.5453);
                float dist = distance(rootWS.xz, _WorldSpaceCameraPos.xz) + (tuft-0.5)*2.0*_FadeJitter;
                float far = smoothstep(_FadeStart, _FadeEnd, dist);
                float3 posOS = v.positionOS.xyz * (1.0 - far);
                float3 p = TransformObjectToWorld(posOS);
                float h = saturate(v.uv.y);
                float bend = h*h;
                // Viento global (AsteriaWind): ráfagas que recorren el campo + vaivén propio.
                // _WindAmplitude/_WindSpeed del material escalan el viento global.
                AsteriaWindState w = AsteriaGetWind();
                float gust = AsteriaWindGust(w, rootWS.xz);
                float t = w.time * _WindSpeed;
                float tuftPhase = tuft * 6.2831;
                float osc = sin(t * 1.9 + tuftPhase + dot(rootWS.xz, w.dir) * 0.35);
                float flutter = sin(t * 5.7 + dot(p.xz, float2(3.1, 2.7)));
                float2 side = float2(-w.dir.y, w.dir.x);
                float2 dirOffset = w.dir * (0.25 + gust * 1.1 + osc * (0.3 + 0.35 * gust)) + side * (osc * 0.18 + flutter * 0.08);
                float amount = w.sway.z * w.strength * (_WindAmplitude / 0.32) * bend;
                p.xz += dirOffset * amount;
                p.y -= dot(dirOffset, dirOffset) * amount * 0.35 * h; // la punta baja al doblarse
                o.gust = gust * h;
                o.rootWS = float3(rootWS.xz, tuft).xzy;
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv,_BaseMap);
                o.height = h;
                o.far = smoothstep(_ColorFadeStart, _FadeEnd, dist);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                clip(tex.a*_BaseColor.a - _Cutoff);
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                // Las matas son tarjetas: iluminar con una normal "de pradera" (casi hacia arriba)
                // da el sombreado suave y uniforme del anime en lugar de tarjetas claras/oscuras.
                float3 nMeadow = normalize(lerp(n * (dot(n, light.direction) < 0 ? -1 : 1), float3(0,1,0), 0.7));
                half ndl = saturate(dot(nMeadow, light.direction) * 0.5 + 0.5);
                half shadow = lerp(0.55, 1.0, light.shadowAttenuation);
                half lit = smoothstep(0.25, 0.85, ndl) * shadow;
                half diffuse = lerp(0.62, 1.0, lit);

                // Macro-variación: manchas grandes de tono por ruido de mundo (cálidas/frías).
                float2 xz = i.rootWS.xz;
                float macro = AsteriaWindNoise(xz * _MacroScale) * 0.65 + AsteriaWindNoise(xz * _MacroScale * 2.7 + 31.0) * 0.35;
                half3 tip = _TipColor.rgb;
                tip = lerp(tip, _MacroWarm.rgb, smoothstep(0.55, 0.85, macro) * _MacroStrength);
                tip = lerp(tip, _MacroCool.rgb, smoothstep(0.45, 0.15, macro) * _MacroStrength);
                half tuftShade = 1.0 + (i.rootWS.y - 0.5) * 2.0 * _TuftVariation;

                half3 gradient = lerp(_RootColor.rgb, tip, smoothstep(0.0, 0.78, i.height)) * tuftShade;
                half3 albedo = gradient * lerp(half3(1,1,1), tex.rgb, _TextureColorWeight) * _BaseColor.rgb;
                half3 sky = SampleSH(float3(0,1,0)) * _SkyFill;
                half3 color = albedo * (diffuse * light.color.rgb + sky);

                // Translucidez: a contraluz las puntas se iluminan (hierba "encendida" por el sol).
                half back = pow(saturate(dot(-v, light.direction)), 3.0) * i.height * i.height;
                color += albedo * _TranslucencyColor.rgb * light.color.rgb * back * _Translucency * shadow;
                half rim = pow(1 - saturate(abs(dot(n, v))), 2) * _RimStrength;
                color += gradient * rim * 0.6;
                // Frente de ráfaga: el pasto doblado enseña el envés claro (efecto "ola" anime).
                color = lerp(color, color * 1.15 + half3(0.09, 0.10, 0.03) * light.color.rgb, saturate(i.gust * AsteriaGetWind().highlight * 2.0));
                half luma = dot(color, half3(0.299, 0.587, 0.114));
                color = lerp(luma.xxx, color, _Saturation);
                // Al alejarse, el color tiende al del terreno lejano para que no haya salto.
                color = lerp(color, _FarColor.rgb * light.color.rgb, saturate(i.far*1.35));
                color = MixFog(color,i.fog);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
