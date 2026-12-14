Shader "LegendsAscend/Environment/Anime Grass"
{
    // Pasto anime ligero: hojas de geometría OPACA (sin textura alfa ni clip, así la GPU descarta
    // lo tapado antes de sombrear), luz calculada por vértice y dos tonos decididos por píxel.
    // Un solo shader para todos los biomas: Asteria, Hielo y Lava son solo materiales distintos.
    // Movimiento en AnimeGrassCore.hlsl (viento global compartido con los árboles).
    // No proyecta sombras (no tiene pasada ShadowCaster); sí recibe la sombra del sol.
    Properties
    {
        [Header(Color)]
        _RootColor("Raíz (reserva si no hay color de suelo)", Color) = (0.16,0.34,0.14,1)
        _GroundBlend("Raíz toma el color del suelo", Range(0,1)) = 0.85
        _GroundTint("Tinte del color de suelo", Color) = (1,1,1,1)
        _BaseColor("Cuerpo de la hoja", Color) = (0.30,0.62,0.20,1)
        _TipColor("Punta", Color) = (0.66,0.92,0.30,1)
        _TipHighlight("Brillo de la punta", Color) = (0.20,0.22,0.08,1)
        _MidHeight("Altura del cuerpo (0-1)", Range(0.1,0.9)) = 0.45
        _BladeVariation("Variación por hoja", Range(0,0.5)) = 0.12
        _EdgeDarken("Borde de hoja más oscuro", Range(0,0.6)) = 0.18
        _Saturation("Saturación final", Range(0,1.5)) = 1

        [Header(Luz anime)]
        _ShadeColor("Tono de sombra (multiplica)", Color) = (0.62,0.74,0.80,1)
        _ShadeThreshold("Umbral luz/sombra", Range(0,1)) = 0.5
        _ShadeSoftness("Suavidad del umbral", Range(0.001,0.5)) = 0.06
        _ShadeHeight("Base de la hoja en sombra", Range(0,1)) = 0.5
        _SkyFill("Relleno de cielo", Range(0,1.5)) = 0.45
        _Translucency("Translucidez a contraluz", Range(0,2)) = 0.9
        _TranslucencyColor("Color de translucidez", Color) = (1.0,0.93,0.42,1)
        _GustColor("Aclarado de ráfaga (envés)", Color) = (0.10,0.11,0.04,1)

        [Header(Manchas grandes de tono)]
        _MacroWarm("Mancha cálida", Color) = (0.86,0.92,0.36,1)
        _MacroCool("Mancha fría", Color) = (0.30,0.62,0.40,1)
        _MacroScale("Escala de manchas (1/m)", Float) = 0.028
        _MacroStrength("Fuerza de manchas", Range(0,1)) = 0.5

        [Header(Bioma)]
        _FrostColor("Escarcha de la punta", Color) = (0.95,0.98,1.0,1)
        _FrostAmount("Escarcha (parte de la hoja)", Range(0,0.8)) = 0
        _FrostSparkle("Destello de escarcha", Range(0,2)) = 0
        [HDR] _EmissionColor("Brasa (emisión)", Color) = (0,0,0,1)
        _EmissionTip("Brasa concentrada en la punta", Range(1,12)) = 4
        _EmissionPulse("Pulso de brasa (vel.)", Range(0,8)) = 0
        _EmissionScale("Manchas de brasa (1/m)", Float) = 0.15

        [Header(Movimiento)]
        _WindAmplitude("Doblado por viento", Range(0,3)) = 1.1
        _WindSpeed("Velocidad del vaivén", Range(0,5)) = 1.6
        _Stiffness("Rigidez", Range(0,1)) = 0
        _Flutter("Aleteo de hoja", Range(0,2)) = 1
        _HeatShimmer("Temblor de calor (m)", Range(0,0.1)) = 0
        _HeatShimmerSpeed("Frecuencia del temblor", Range(0,60)) = 22
        _BendStrength("Doblado al pasar el jugador (m)", Range(0,1.5)) = 0.5

        [Header(Distancia)]
        _ShrinkStart("Encoger desde (m)", Float) = 52
        _ShrinkEnd("Encoger hasta (m)", Float) = 80
        _ShrinkJitter("Variación por mata (m)", Float) = 8
        _ThinStart("Aclarar desde (m)", Float) = 18
        _ThinEnd("Aclarar hasta (m)", Float) = 60
        _ThinAmount("Fracción que se retira", Range(0,0.9)) = 0.55
        _ThinWiden("Ensanche de las que quedan", Range(0,1)) = 0.35
        _ColorFadeStart("Fundido al suelo desde (m)", Float) = 28
        _ColorFadeEnd("Fundido al suelo hasta (m)", Float) = 75
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" "IgnoreProjector"="True" }
        Cull Off ZWrite On ZTest LEqual
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AnimeGrassCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RootColor, _GroundTint, _BaseColor, _TipColor, _TipHighlight;
                half4 _ShadeColor, _TranslucencyColor, _GustColor, _MacroWarm, _MacroCool;
                half4 _FrostColor, _EmissionColor;
                half _GroundBlend, _MidHeight, _BladeVariation, _EdgeDarken, _Saturation;
                half _ShadeThreshold, _ShadeSoftness, _ShadeHeight, _SkyFill, _Translucency, _MacroStrength;
                half _FrostAmount, _FrostSparkle, _EmissionTip, _EmissionPulse;
                float _MacroScale, _EmissionScale;
                float _WindAmplitude, _WindSpeed, _Stiffness, _Flutter, _HeatShimmer, _HeatShimmerSpeed, _BendStrength;
                float _ShrinkStart, _ShrinkEnd, _ShrinkJitter, _ThinStart, _ThinEnd, _ThinAmount, _ThinWiden;
                float _ColorFadeStart, _ColorFadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0; // x lado de la hoja (0/1, punta 0.5), y altura relativa (0 raíz, 1 punta)
                float2 uv1 : TEXCOORD1; // x aleatorio por hoja, y altura de la hoja respecto a la mata
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 lit : TEXCOORD0;     // color con luz directa
                half3 shade : TEXCOORD1;   // color en sombra
                half3 frost : TEXCOORD2;   // color de escarcha iluminado
                half4 misc : TEXCOORD3;    // x altura, y factor de luz, z brasa, w niebla
                half side : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 rootWS = TransformObjectToWorld(float3(0, 0, 0));
                float tuft = AnimeGrassHash(floor(rootWS.xz * 7.0) + 0.5);
                float tuft2 = frac(tuft * 7.31 + 0.173);
                float dist = distance(rootWS.xz, _WorldSpaceCameraPos.xz);
                float widen;
                float s = AnimeGrassDistanceScale(dist, tuft, tuft2,
                    float4(_ShrinkStart, _ShrinkEnd, _ShrinkJitter, 0), float4(_ThinStart, _ThinEnd, _ThinAmount, _ThinWiden), widen);

                float3 posOS = v.positionOS.xyz * s;
                posOS.xz *= widen;
                float3 p = TransformObjectToWorld(posOS);
                float h = saturate(v.uv0.y);
                float bladeRand = v.uv1.x;

                AnimeGrassMotion m;
                m.amplitude = _WindAmplitude; m.speed = _WindSpeed; m.stiffness = _Stiffness;
                m.flutter = _Flutter; m.shimmer = _HeatShimmer; m.shimmerSpeed = _HeatShimmerSpeed;
                float gust;
                float3 offset = AnimeGrassBendOffset(rootWS, p, h, _BendStrength * (1.0 - _Stiffness * 0.5));
                offset += AnimeGrassWindOffset(rootWS, p, h, bladeRand, tuft, m, gust);
                p += offset * s; // si la mata está encogida a 0, todo queda en la raíz (triángulos nulos)
                o.positionCS = TransformWorldToHClip(p);

                // ---- Color base: raíz = suelo, cuerpo, punta; manchas grandes de tono ----
                half3 ground = AnimeGrassGroundColor(rootWS, _RootColor.rgb) * _GroundTint.rgb;
                half3 root = lerp(_RootColor.rgb, ground, _GroundBlend);
                float macro = AsteriaWindNoise(rootWS.xz * _MacroScale) * 0.65 + AsteriaWindNoise(rootWS.xz * _MacroScale * 2.7 + 31.0) * 0.35;
                half warm = smoothstep(0.55, 0.85, macro) * _MacroStrength;
                half cool = smoothstep(0.45, 0.15, macro) * _MacroStrength;
                half3 mid = _BaseColor.rgb;
                mid = lerp(mid, mid * _MacroWarm.rgb * 1.35, warm * 0.6);
                mid = lerp(mid, mid * _MacroCool.rgb * 1.35, cool * 0.6);
                half3 tip = _TipColor.rgb;
                tip = lerp(tip, _MacroWarm.rgb, warm);
                tip = lerp(tip, _MacroCool.rgb, cool);
                half3 albedo = h < _MidHeight ? lerp(root, mid, h / _MidHeight) : lerp(mid, tip, (h - _MidHeight) / (1.0 - _MidHeight));
                albedo *= 1.0 + (bladeRand - 0.5) * 2.0 * _BladeVariation + (tuft - 0.5) * _BladeVariation;

                // ---- Luz por vértice (barata): sol con sombra, cielo y translucidez ----
                float3 n = normalize(TransformObjectToWorldNormal(v.normalOS));
                Light L = GetMainLight(TransformWorldToShadowCoord(p), p, half4(1, 1, 1, 1));
                half shadow = L.shadowAttenuation;
                half ndl = dot(n, L.direction) * 0.5 + 0.5;
                half3 sky = SampleSH(float3(0, 1, 0)) * _SkyFill;
                half3 sun = L.color.rgb;
                half3 lit = albedo * (sun + sky);
                float3 V = normalize(GetWorldSpaceViewDir(p));
                half back = pow(saturate(dot(-V, L.direction)), 3.0) * h * h;
                lit += albedo * _TranslucencyColor.rgb * sun * (back * _Translucency * shadow);
                lit += _TipHighlight.rgb * sun * (h * h * h);
                half gustMix = saturate(gust * h * AsteriaGetWind().highlight * 2.0);
                lit = lerp(lit, lit * 1.15 + _GustColor.rgb * sun, gustMix);
                half3 shade = albedo * (sun + sky) * _ShadeColor.rgb;
                shade = lerp(shade, shade * 1.1 + _GustColor.rgb * sun * 0.5, gustMix);

                // Escarcha (hielo): blanca, con destello que cambia con la vista.
                half3 frost = _FrostColor.rgb * (sun * lerp(0.75, 1.0, shadow) + sky);
                half glint = pow(saturate(dot(reflect(-L.direction, n), V)), 16.0) * _FrostSparkle * shadow;
                frost += sun * glint * step(0.6, frac(bladeRand * 13.7 + tuft * 3.1));

                // Lejos, el color tiende al del suelo iluminado para que no haya salto.
                half fade = smoothstep(_ColorFadeStart, _ColorFadeEnd, dist);
                half3 groundLit = ground * (sun * saturate(L.direction.y) * lerp(0.6, 1.0, shadow) + sky * 1.4);
                lit = lerp(lit, groundLit, fade);
                shade = lerp(shade, groundLit, fade);
                frost = lerp(frost, groundLit, fade);

                half luma = dot(lit, half3(0.299, 0.587, 0.114));
                lit = lerp(luma.xxx, lit, _Saturation);
                luma = dot(shade, half3(0.299, 0.587, 0.114));
                shade = lerp(luma.xxx, shade, _Saturation);

                // Brasa (lava): manchas que laten, más fuertes en la punta.
                half ember = 0.0;
                if (_EmissionPulse > 0.0 || _EmissionColor.r + _EmissionColor.g + _EmissionColor.b > 0.0)
                {
                    float patch = AsteriaWindNoise(rootWS.xz * _EmissionScale + _Time.y * 0.15);
                    ember = saturate(patch * 1.6 - 0.3) * (0.6 + 0.4 * sin(_Time.y * _EmissionPulse + tuft * 6.2831 + bladeRand * 3.0));
                    ember *= 1.0 - fade * 0.7;
                }

                o.lit = lit;
                o.shade = shade;
                o.frost = frost;
                o.misc = half4(h, ndl * shadow * lerp(1.0 - _ShadeHeight, 1.0, h), ember, ComputeFogFactor(o.positionCS.z));
                o.side = v.uv0.x;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half h = i.misc.x;
                half tone = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, i.misc.y);
                half3 c = lerp(i.shade, i.lit, tone);
                half edge = abs(i.side * 2.0 - 1.0);
                c *= 1.0 - _EdgeDarken * edge * edge * (1.0 - h);
                half frostStart = 1.0 - _FrostAmount;
                c = lerp(c, i.frost, smoothstep(frostStart, frostStart + 0.05, h) * step(0.001, _FrostAmount));
                c += _EmissionColor.rgb * (i.misc.z * pow(max(h, 1e-4h), _EmissionTip));
                c = MixFog(c, i.misc.w);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
