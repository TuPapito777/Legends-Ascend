// Distorsión de pantalla localizada para CombatFX (02-12-2026): onda expansiva con refracción, desenfoque radial
// centrado en el impacto y franjas RGB (aberración cromática) solo donde hay efecto. Muestrea _CameraOpaqueTexture
// (activado en PC_RPAsset). Se dibuja en la cola 2501, antes del resto de transparentes, sobre un quad en espacio de
// recorte; fuera de las zonas activas devuelve alfa 0, así que no altera la imagen. Valores provisionales.
// Límites: se dibuja antes de los transparentes, así que humo/agua transparentes detrás del impacto no se distorsionan;
// el quad hereda la capa de la cámara principal (otra cámara que renderice esa capa también lo dibujaría).
Shader "LegendsAscend/CombatFX/ScreenWarp"
{
    Properties { }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-499" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "CombatFxScreenWarp"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            #define MAX_WARPS 4
            // A: centro (viewport xy), radio del anillo, grosor del anillo (en altura de pantalla)
            // B: fuerza de refracción, fuerza de desenfoque radial, aberración cromática, radio del desenfoque
            // C: color del borde (rgb HDR) y su intensidad (a)
            float4 _WarpA[MAX_WARPS];
            float4 _WarpB[MAX_WARPS];
            float4 _WarpC[MAX_WARPS];
            float _WarpCount;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = float4(v.positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1);
                return o;
            }

            float3 SampleScene(float2 uv) { return SampleSceneColor(saturate(uv)); }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 toAspect = float2(aspect, 1);

                float2 offset = 0;
                float mask = 0, chroma = 0;
                float blur = 0; float2 blurCenter = 0.5;
                float3 rim = 0;
                float2 chromaDir = 0;

                [unroll] for (int k = 0; k < MAX_WARPS; k++)
                {
                    if (k < (int)_WarpCount) {
                    float4 a = _WarpA[k]; float4 b = _WarpB[k]; float4 c = _WarpC[k];
                    float2 d = (uv - a.xy) * toAspect;
                    float r = length(d);
                    float2 dir = d / max(r, 1e-4);
                    float2 dirUV = dir / toAspect;

                    // Onda: perfil de lente (empuja hacia fuera por delante del frente, hacia dentro por detrás).
                    float thick = max(a.w, 1e-3);
                    float s = (r - a.z) / thick;
                    float band = exp(-s * s * 2.2);
                    float lens = s * exp(-s * s * 1.6);
                    // ruido angular: el frente no es un círculo perfecto
                    float ang = atan2(d.y, d.x);
                    float wobble = 0.75 + 0.25 * sin(ang * 7 + a.z * 23) * sin(ang * 13 - a.z * 31);
                    offset -= dirUV * lens * b.x * wobble;
                    mask = max(mask, band * step(1e-4, b.x + c.a + b.z));
                    chroma += band * b.z; chromaDir += dirUV * band * b.z;
                    rim += c.rgb * c.a * pow(band, 3) * wobble;

                    // Desenfoque radial localizado (zoom hacia el centro del impacto), cae con la distancia.
                    float br = max(b.w, 1e-3);
                    float bw = b.y * saturate(1 - r / br);
                    bw *= bw;
                    if (bw > blur) { blur = bw; blurCenter = a.xy; }
                    mask = max(mask, saturate(bw * 6));
                    chroma += bw * b.z * 0.6; chromaDir += dirUV * bw * b.z * 0.6;
                    }
                }

                if (mask <= 0.001) return half4(0, 0, 0, 0);

                float2 baseUV = uv + offset;
                float3 col = 0;
                if (blur > 0.001)
                {
                    const int N = 12;
                    float2 toC = (baseUV - blurCenter);
                    float wsum = 0;
                    [unroll] for (int n = 0; n < N; n++)
                    {
                        float t = n / (float)(N - 1);
                        float w = 1 - t * 0.6;
                        col += SampleScene(baseUV - toC * t * blur * 0.35) * w;
                        wsum += w;
                    }
                    col /= wsum;
                }
                else col = SampleScene(baseUV);

                // Franjas RGB a lo largo de la dirección radial.
                if (chroma > 0.0001)
                {
                    float2 cd = chromaDir * 0.012 / max(length(chromaDir), 1e-4) * saturate(chroma);
                    float rC = SampleScene(baseUV + cd).r;
                    float bC = SampleScene(baseUV - cd).b;
                    col.r = lerp(col.r, rC, saturate(chroma * 1.5));
                    col.b = lerp(col.b, bC, saturate(chroma * 1.5));
                }

                col += rim;
                // Alfa según la magnitud real del efecto (no la banda): donde casi no hay desplazamiento se ve la
                // imagen nítida original y no la copia opaca a media resolución (OpaqueDownsampling 2x).
                float strength = length(offset) * 90 + blur * 4 + saturate(chroma) * 2 + dot(rim, 0.33) * 2;
                return half4(col, saturate(strength) * saturate(mask * 3));
            }
            ENDHLSL
        }
    }
}
