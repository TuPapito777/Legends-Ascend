// Agua anime clara de Asteria (decisión del usuario 05-12-2026, referencia ArtSource/Referencias/Agua):
// agua turquesa transparente con el fondo visible y refractado, cáusticas sobre el fondo, absorción por
// profundidad, reflejo del cielo con fresnel, brillo de sol escalonado, espuma de orilla y anillos de onda del
// jugador (simulación AsteriaWaterRipples → _LA_RippleTex) dibujados con línea clara estilo anime.
// Requiere Depth Texture y Opaque Texture del URP (activas en PC_RPAsset). Sin texturas propias.
Shader "LegendsAscend/Asteria Water Anime"
{
    Properties
    {
        [HideInInspector] _SeaLakeRect ("Recorte costero XZ (centro, semiejes)", Vector) = (0,0,0,0)
        _ShallowTint ("Tinte poco profundo", Color) = (0.55, 0.95, 0.98, 1)
        _DeepColor ("Color profundo", Color) = (0.05, 0.42, 0.62, 1)
        _Absorption ("Absorción (1/m)", Float) = 0.55
        _Turbidity ("Turbidez (1/m)", Float) = 0.22
        _ScatterColor ("Color del agua (dispersión)", Color) = (0.12, 0.62, 0.66, 1)
        _Scatter ("Dispersión (1/m)", Float) = 0.55
        _LightTone ("Tono claro del fondo", Color) = (0.42, 0.93, 1.0, 1)
        _DarkTone ("Tono oscuro del fondo", Color) = (0.0, 0.2, 0.5, 1)
        _Stylize ("Estilización del fondo (vídeo)", Range(0, 1)) = 0.82
        _Mottle ("Manchas del fondo", Range(0, 1)) = 0.55
        _MottleScale ("Escala de manchas (1/m)", Float) = 0.05
        _Refraction ("Refracción", Range(0, 0.1)) = 0.035
        _WaveScale ("Escala de olas (1/m)", Float) = 0.32
        _WaveSpeed ("Velocidad de olas", Float) = 0.45
        _WaveStrength ("Intensidad de olas", Range(0, 1)) = 0.35
        [Toggle] _FlowUV ("Corriente según UV (río)", Float) = 0
        _FlowSpeed ("Velocidad de corriente (m/s)", Float) = 1.4
        _FlowWidth ("Ancho del cauce (m)", Float) = 9
        _CausticScale ("Escala de cáusticas (1/m)", Float) = 0.5
        _CausticStrength ("Intensidad de cáusticas", Range(0, 3)) = 0.55
        _CausticDepth ("Profundidad máx. de cáusticas (m)", Float) = 3.5
        _CausticColor ("Color de cáusticas", Color) = (0.75, 1, 1, 1)
        _ReflectionStrength ("Reflejo del cielo", Range(0, 1)) = 0.45
        _FresnelPower ("Fresnel", Range(1, 8)) = 5
        _Gloss ("Brillo del sol", Range(16, 1024)) = 700
        _HighlightStep ("Corte del brillo anime", Range(0, 1)) = 0.75
        _ShoreFade ("Desvanecido de orilla (m)", Float) = 0.12
        _ShoreFoam ("Ancho de espuma de orilla (m)", Float) = 0.45
        _FoamColor ("Color de espuma", Color) = (0.92, 1, 1, 1)
        _RippleNormal ("Relieve de anillos", Range(0, 8)) = 2.4
        _RippleLine ("Línea clara de anillos", Range(0, 2)) = 0.9
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardWaterAnime"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            // Doble cara: al vadear el río o el lago y mirar hacia arriba la cámara queda bajo la superficie;
            // con Cull Back el agua desaparecía (QA 08-12-2026). La cara inferior tiene su propio color en Frag.
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SeaLakeRect;
                half4 _ShallowTint;
                half4 _DeepColor;
                float _Absorption;
                float _Turbidity;
                half4 _ScatterColor;
                float _Scatter;
                half4 _LightTone;
                half4 _DarkTone;
                float _Stylize;
                float _Mottle;
                float _MottleScale;
                float _Refraction;
                float _WaveScale;
                float _WaveSpeed;
                float _WaveStrength;
                float _FlowUV;
                float _FlowSpeed;
                float _FlowWidth;
                float _CausticScale;
                float _CausticStrength;
                float _CausticDepth;
                half4 _CausticColor;
                float _ReflectionStrength;
                float _FresnelPower;
                float _Gloss;
                float _HighlightStep;
                float _ShoreFade;
                float _ShoreFoam;
                half4 _FoamColor;
                float _RippleNormal;
                float _RippleLine;
            CBUFFER_END

            // Simulación de anillos (AsteriaWaterRipples): R = altura. Área (centroX, centroZ, 1/tamaño, metros por texel).
            TEXTURE2D(_LA_RippleTex); SAMPLER(sampler_LA_RippleTex);
            float4 _LA_RippleArea;
            float4 _LA_SkyState;   // AsteriaDayNight: x noche, y atardecer

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float fog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = v.uv;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float2 Hash2(float2 p) { float n = Hash(p); return float2(n, Hash(p + n + 17.1)); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }
            float Waves(float2 p, float t)
            {
                return Noise(p + float2(t, t * 0.6)) * 0.6 + Noise(p * 2.1 - float2(t * 0.8, -t * 1.1)) * 0.3 + Noise(p * 4.3 + float2(-t * 1.6, t)) * 0.1;
            }
            // Cáusticas: borde de Voronoi animado (F2 - F1), dos capas cruzadas → red de líneas claras.
            float Voronoi(float2 p, float t)
            {
                float2 i = floor(p), f = frac(p);
                float d1 = 8, d2 = 8;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = Hash2(i + g);
                    o = 0.5 + 0.42 * sin(t + 6.2831 * o);
                    float d = length(g + o - f);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                return d2 - d1;
            }
            float Caustics(float2 xz, float t)
            {
                // Líneas suaves y onduladas (dominio deformado), como la luz del vídeo de referencia.
                float2 w = xz * _CausticScale;
                w += (float2(Noise(w * 0.45 + t * 0.12), Noise(w * 0.45 + 7.3 - t * 0.1)) - 0.5) * 1.3;
                float a = Voronoi(w, t * 0.8);
                float b = Voronoi(w * 1.31 + 3.1, -t * 0.6);
                float ca = 1 - smoothstep(0.0, 0.2, a);
                float cb = 1 - smoothstep(0.0, 0.24, b);
                // Manchas irregulares de luz (como en la referencia), no una red uniforme.
                float patch = smoothstep(0.3, 0.85, Noise(xz * 0.07 + t * 0.04)) * 0.8 + smoothstep(0.45, 0.9, Noise(xz * 0.21 - t * 0.06)) * 0.4;
                return saturate(max(ca, cb * 0.75) * (0.35 + patch));
            }
            float Ripple(float2 xz)
            {
                if (_LA_RippleArea.z <= 0) return 0;
                float2 uv = (xz - _LA_RippleArea.xy) * _LA_RippleArea.z + 0.5;
                float2 edge = min(uv, 1 - uv);
                if (min(edge.x, edge.y) <= 0.01) return 0;
                float fade = saturate(min(edge.x, edge.y) * 12);
                return SAMPLE_TEXTURE2D_LOD(_LA_RippleTex, sampler_LA_RippleTex, uv, 0).r * fade;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = _Time.y;
                float3 posWS = i.positionWS;
                // El material costero termina bajo la cresta que separa lago y playa.
                if (_SeaLakeRect.z > 0)
                {
                    float2 inside = _SeaLakeRect.zw - abs(posWS.xz - _SeaLakeRect.xy);
                    clip(min(inside.x, inside.y));
                }
                float3 viewDir = normalize(_WorldSpaceCameraPos - posWS);

                // ---- cara inferior: la cámara está bajo la superficie. El cálculo normal usa la profundidad
                // de la escena detrás del agua (desde abajo sería el cielo) y daría alfa 0, así que se pinta
                // aparte: cuerpo de agua turquesa y, mirando casi en vertical, la ventana clara hacia el cielo.
                if (!IS_FRONT_VFACE(facing, true, false))
                {
                    float up = saturate(-GetWorldSpaceNormalizeViewDir(posWS).y);
                    float window = smoothstep(0.62, 0.86, up);
                    Light sunU = GetMainLight();
                    half3 sunColU = sunU.color * sunU.distanceAttenuation;
                    half3 ambU = SampleSH(float3(0, 1, 0));
                    half3 under = lerp(_DeepColor.rgb * (ambU * 0.9 + sunColU * 0.35),
                                       _ScatterColor.rgb * (ambU * 0.75 + sunColU * 0.45), 0.5);
                    half3 skyU = _ShallowTint.rgb * (ambU * 1.1 + sunColU * 0.5);
                    half3 colU = MixFog(lerp(under, skyU, window), i.fog);
                    return half4(colU, lerp(0.7, 0.4, window));
                }

                // ---- normal: olas procedurales (+ corriente del río) y anillos del jugador
                float2 wp = _FlowUV > 0.5 ? float2(i.uv.x - t * _FlowSpeed, i.uv.y * _FlowWidth) : posWS.xz;
                float2 wq = wp * _WaveScale;
                float ws = t * _WaveSpeed;
                float e = 0.15;
                float h0 = Waves(wq, ws);
                float2 grad = float2(Waves(wq + float2(e, 0), ws) - h0, Waves(wq + float2(0, e), ws) - h0) / e;
                if (_FlowUV > 0.5) grad.x *= 0.45;     // cauce: ondas alargadas en la dirección de la corriente
                grad *= _WaveStrength;
                float rt = max(_LA_RippleArea.w, 1e-3);
                float rc = Ripple(posWS.xz);
                float2 rg = float2(Ripple(posWS.xz + float2(rt, 0)) - Ripple(posWS.xz - float2(rt, 0)),
                                   Ripple(posWS.xz + float2(0, rt)) - Ripple(posWS.xz - float2(0, rt))) / (2 * rt);
                grad += rg * _RippleNormal;
                float3 n = normalize(float3(-grad.x, 1, -grad.y));

                // ---- profundidad bajo la superficie (vertical) y refracción del fondo
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float surfEye = i.screenPos.w;
                float sceneEye0 = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float depthV0 = max(0, posWS.y - (_WorldSpaceCameraPos + (posWS - _WorldSpaceCameraPos) * (sceneEye0 / surfEye)).y);
                float2 ruv = suv + n.xz * _Refraction * saturate(depthV0 * 0.8);
                float eyeR = LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams);
                if (eyeR < surfEye) { ruv = suv; eyeR = sceneEye0; }
                float3 bedWS = _WorldSpaceCameraPos + (posWS - _WorldSpaceCameraPos) * (eyeR / surfEye);
                float depthV = max(0, posWS.y - bedWS.y);
                float viewLen = max(0, eyeR - surfEye) * length(posWS - _WorldSpaceCameraPos) / surfEye;

                Light sun = GetMainLight(TransformWorldToShadowCoord(posWS));
                half3 sunCol = sun.color * sun.distanceAttenuation;
                half3 ambient = SampleSH(float3(0, 1, 0));
                float lightAmt = saturate(dot(sunCol, half3(0.3, 0.5, 0.2))) * (1 - 0.85 * saturate(_LA_SkyState.x));

                // ---- fondo: opaco refractado + cáusticas, atenuado por la columna de agua
                half3 bedCol = SampleSceneColor(ruv);
                // Estilo del vídeo: el fondo se lee en una rampa azul oscuro → cian claro según su luz,
                // con manchas grandes oscuras y grano fino (sea hierba, grava o barro).
                float lum = dot(bedCol, half3(0.3, 0.55, 0.15));
                float mott = smoothstep(0.32, 0.78, Noise(bedWS.xz * _MottleScale) * 0.65 + Noise(bedWS.xz * _MottleScale * 2.7 + 5.1) * 0.35);
                float grain = Noise(bedWS.xz * 7.0) - 0.5;
                float tone = saturate(lum * 1.7 * lerp(1, lerp(0.45, 1.15, mott), _Mottle) + grain * 0.12);
                half3 anime = lerp(_DarkTone.rgb, _LightTone.rgb, tone) * saturate(lum * 3.5 + 0.15);
                bedCol = lerp(bedCol, anime, _Stylize);
                float caus = Caustics(bedWS.xz + n.xz * 0.6, t) * saturate(1 - depthV / max(_CausticDepth, 0.01));
                bedCol += _CausticColor.rgb * caus * _CausticStrength * lightAmt * sun.shadowAttenuation * saturate(depthV * 3);
                float3 trans = exp(-viewLen * _Absorption * (1.15 - _ShallowTint.rgb));
                half3 deep = _DeepColor.rgb * (ambient * 0.9 + sunCol * 0.35);
                float murk = 1 - exp(-viewLen * _Turbidity);
                half3 col = lerp(bedCol * trans * _ShallowTint.rgb, deep, murk);
                // Cuerpo turquesa del agua clara: se nota aunque el fondo sea oscuro o verde.
                float body = 1 - exp(-(viewLen + 0.35) * _Scatter);
                col = lerp(col, _ScatterColor.rgb * (ambient * 0.75 + sunCol * 0.45), body * 0.55 * (1 - murk));

                // ---- superficie: reflejo con fresnel y brillo de sol anime
                float fres = pow(1 - saturate(dot(n, viewDir)), _FresnelPower);
                float3 rdir = reflect(-viewDir, n);
                // Sin sonda de reflexión el entorno devuelve negro: usar como mínimo el cielo ambiental.
                half3 refl = max(GlossyEnvironmentReflection(rdir, posWS, 0.08h, 1.0h), SampleSH(float3(rdir.x, abs(rdir.y), rdir.z)) * 1.25);
                col = lerp(col, refl, saturate(fres * _ReflectionStrength * 1.6));
                float3 hdir = normalize(sun.direction + viewDir);
                float spec = pow(saturate(dot(n, hdir)), _Gloss);
                col += sunCol * smoothstep(_HighlightStep - 0.05, _HighlightStep + 0.05, spec) * sun.shadowAttenuation * 1.2;

                // ---- anillos del jugador: línea clara en las crestas (estilo anime)
                // Solo una línea fina y brillante donde la onda es más empinada; el resto es refracción.
                float slopeR = length(rg);
                float ringLine = smoothstep(0.55, 1.1, slopeR) * (1 - smoothstep(2.2, 3.5, slopeR) * 0.5);
                col += _FoamColor.rgb * ringLine * _RippleLine * (ambient * 0.6 + sunCol * 0.5) * 0.45;

                // ---- espuma de orilla
                float foamN = Noise(posWS.xz * 1.7 + t * 0.35);
                float foam = 1 - smoothstep(0, _ShoreFoam * (0.6 + foamN * 0.8), depthV);
                col = lerp(col, _FoamColor.rgb * (ambient + sunCol * 0.7), foam * 0.55);

                float alpha = saturate(depthV / max(_ShoreFade, 0.001));
                col = MixFog(col, i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
