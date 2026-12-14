#ifndef LEGENDS_ASTERIA_TREE_TOON_INCLUDED
#define LEGENDS_ASTERIA_TREE_TOON_INCLUDED
// Pase anime de los árboles de Asteria (05-12-2026). Requiere LitInput.hlsl incluido antes
// (mismo CBUFFER UnityPerMaterial que los demás pases → compatible con SRP Batcher).
// Vertex color R = flex (0 tronco, 1 copa). Sin parámetros nuevos de material: los ajustes
// están aquí como constantes para mantener la compatibilidad de los materiales existentes.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif
#include "AsteriaTreeWind.hlsl"

#define TOON_CROWN_BLEND   0.78   // cuánto manda la normal esférica de la copa sobre la normal de la hoja
#define TOON_BAND_LO      -0.08   // borde de la banda de luz (suave, estilo anime)
#define TOON_BAND_HI       0.22
#define TOON_SHADOW_TINT   half3(0.62, 0.74, 0.98)   // sombras frías, nunca negras
#define TOON_TRANSLUCENCY  half3(1.00, 0.92, 0.45)
#define TOON_RIM           0.32

struct ToonAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 uv         : TEXCOORD0;
    half4  color      : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct ToonVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3  normalWS   : TEXCOORD2;
    half3  crownN     : TEXCOORD3;
    half4  data       : TEXCOORD4; // x flex, y exterior de la copa 0..1, z tono por árbol, w niebla
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

ToonVaryings AsteriaToonVertex(ToonAttributes v)
{
    ToonVaryings o = (ToonVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    float3 restWS = TransformObjectToWorld(v.positionOS.xyz);
    float3 posOS = FlexTree(v.positionOS.xyz, v.color.r);
    float3 ws = TransformObjectToWorld(posOS);
    float3 root = TransformObjectToWorld(float3(0, 0, 0));

    // Centro de la copa: límites del renderer (por dibujo). Si no son válidos, estimar desde la raíz.
    float3 bmin = unity_RendererBounds_Min.xyz, bmax = unity_RendererBounds_Max.xyz;
    bool boundsOk = all(bmax > bmin) && (bmax.y - bmin.y) < 80.0;
    float height = boundsOk ? (bmax.y - root.y) : 10.0;
    float3 centre = float3(root.x, root.y + height * 0.64, root.z);
    float3 radius = boundsOk ? max(float3(1, 1, 1), float3((bmax.x - bmin.x) * 0.5, height * 0.36, (bmax.z - bmin.z) * 0.5)) : float3(4, 3.6, 4);
    float3 rel = (restWS - centre) / radius;

    o.positionWS = ws;
    o.positionCS = TransformWorldToHClip(ws);
    o.normalWS = TransformObjectToWorldNormal(v.normalOS);
    o.crownN = normalize(rel + float3(0, 0.25, 0));
    o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
    float tone = AsteriaWindHash(floor(root.xz * 0.5));
    o.data = half4(v.color.r, saturate(length(rel) * 0.85), tone, ComputeFogFactor(o.positionCS.z));
    return o;
}

half3 ToonAdditional(Light l, half3 N, half3 albedo, half leaf)
{
    half ndl = dot(N, l.direction) * 0.5 + 0.5;
    half band = smoothstep(0.25, 0.55, ndl) * 0.75 + 0.25 * leaf;
    return albedo * l.color * (l.distanceAttenuation * l.shadowAttenuation * band);
}

half4 AsteriaToonFragment(ToonVaryings i, bool front : SV_IsFrontFace) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(i.positionCS);
#endif
    half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
#if defined(_ALPHATEST_ON)
    clip(tex.a - _Cutoff);
#endif
    half leaf = smoothstep(0.06, 0.32, i.data.x);
    half3 n = normalize(i.normalWS) * (front ? 1 : -1);
    half3 N = normalize(lerp(n, normalize(i.crownN), leaf * TOON_CROWN_BLEND));
    half3 V = normalize(GetWorldSpaceViewDir(i.positionWS));

    // Variación de tono por árbol (ligera) para que el bosque no sea una copia.
    half3 albedo = tex.rgb * lerp(0.92, 1.08, i.data.z);
    albedo = lerp(albedo, albedo * half3(1.06, 1.02, 0.86), leaf * saturate(i.data.z * 2 - 1));

    Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
    half ndl = dot(N, mainLight.direction);
    half band = smoothstep(TOON_BAND_LO, TOON_BAND_HI, ndl);
    half shadow = smoothstep(0.2, 0.8, mainLight.shadowAttenuation);
    half lit = band * shadow;

    // Oclusión: interior de la copa y base del tronco más oscuros.
    half occlusion = lerp(lerp(0.78, 1.0, saturate(i.positionWS.y - TransformObjectToWorld(float3(0,0,0)).y)), lerp(0.55, 1.0, i.data.y), leaf);

    half3 ambient = SampleSH(N);
    half3 shadowSide = albedo * (ambient * lerp(0.85, 1.1, leaf) + mainLight.color * 0.12) * TOON_SHADOW_TINT;
    // Envés de la hoja: la luz del sol atraviesa el follaje (verde-amarillo suave, no negro).
    shadowSide += albedo * TOON_TRANSLUCENCY * mainLight.color * saturate(-ndl) * leaf * 0.28 * lerp(0.5, 1.0, mainLight.shadowAttenuation);
    half3 litSide = albedo * (mainLight.color * 1.0 + ambient * 0.35);
    half3 color = lerp(shadowSide, litSide, lit) * occlusion;

    // Hojas a contraluz: el sol atraviesa la copa (amarillo cálido) en el borde exterior.
    half back = pow(saturate(dot(-V, mainLight.direction)), 4.0) * leaf * (0.35 + 0.65 * i.data.y);
    color += albedo * TOON_TRANSLUCENCY * mainLight.color * back * shadow * 0.9;
    // Borde de cielo suave (silueta anime).
    half rim = pow(1.0 - saturate(dot(N, V)), 4.0) * TOON_RIM * (0.4 + 0.6 * lit);
    color += SampleSH(half3(0, 1, 0)) * albedo * rim * 2.0;

    // Luces adicionales (destellos de habilidades, antorchas).
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = i.positionWS;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
    uint lightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
        color += ToonAdditional(GetAdditionalLight(li, i.positionWS, half4(1,1,1,1)), N, albedo, leaf);
    #endif
    LIGHT_LOOP_BEGIN(lightCount)
        color += ToonAdditional(GetAdditionalLight(lightIndex, i.positionWS, half4(1,1,1,1)), N, albedo, leaf);
    LIGHT_LOOP_END
#endif
    color = MixFog(color, i.data.w);
    return half4(color, 1);
}
#endif
