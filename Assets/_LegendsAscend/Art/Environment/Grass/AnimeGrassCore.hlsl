#ifndef LEGENDS_ANIME_GRASS_CORE_INCLUDED
#define LEGENDS_ANIME_GRASS_CORE_INCLUDED
// Núcleo reutilizable del pasto anime (Asteria, Hielo, Lava y futuros biomas).
// Movimiento: viento global compartido con los árboles (AsteriaWind.hlsl, publicado por
// LegendsAscend.World.AsteriaWind), doblado al pasar el jugador y encogimiento por distancia.
// Datos globales que publica LegendsAscend.World.AnimeGrassField (uno por mundo/escena):
//   _LA_GrassGroundTex  color del suelo horneado del terreno (la raíz toma este color)
//   _LA_GrassGroundRect xy = esquina mínima XZ del mundo, zw = 1/tamaño (z <= 0: sin textura)
//   _LA_GrassBender     xyz = posición del jugador, w = radio de doblado (0 = sin doblado)
#include "../Asteria/Rendering/AsteriaWind.hlsl"

float4 _LA_GrassGroundRect;
float4 _LA_GrassBender;
TEXTURE2D(_LA_GrassGroundTex);
SAMPLER(sampler_LA_GrassGroundTex);

float AnimeGrassHash(float2 p)
{
    return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
}

// Parámetros de movimiento por material (cada bioma es solo un material).
struct AnimeGrassMotion
{
    float amplitude;     // escala del doblado del viento global (1 = Asteria)
    float speed;         // velocidad del vaivén
    float stiffness;     // 0 flexible, 1 rígido (hielo): menos doblado, vibración más rápida
    float flutter;       // aleteo lateral de cada hoja
    float shimmer;       // temblor de calor (lava), metros en la punta
    float shimmerSpeed;  // frecuencia del temblor
};

// Desplazamiento en mundo por viento para un vértice a altura relativa h (0 raíz, 1 punta).
// gust devuelve la ráfaga 0..1 que pasa por la mata (para aclarar el color: «ola» anime).
float3 AnimeGrassWindOffset(float3 rootWS, float3 posWS, float h, float bladeRand, float tuft,
                            AnimeGrassMotion m, out float gust)
{
    AsteriaWindState w = AsteriaGetWind();
    gust = AsteriaWindGust(w, rootWS.xz);
    float flex = 1.0 - m.stiffness * 0.75;
    float t = w.time * m.speed;
    float phase = tuft * 6.2831 + bladeRand * 2.3;
    float osc = sin(t * (1.9 + m.stiffness * 1.6) + phase + dot(rootWS.xz, w.dir) * 0.35);
    float flutter = sin(t * (5.7 + m.stiffness * 4.0) + bladeRand * 12.0 + dot(posWS.xz, float2(3.1, 2.7)));
    float2 side = float2(-w.dir.y, w.dir.x);
    float2 d = w.dir * (0.25 + gust * 1.1 + osc * (0.3 + 0.35 * gust)) * flex
             + side * (osc * 0.18 * flex + flutter * 0.08 * m.flutter);
    float amount = w.sway.z * w.strength * m.amplitude * h * h;
    float3 o = float3(d.x, 0.0, d.y) * amount;
    o.y = -dot(d, d) * amount * 0.35 * h; // la punta baja al doblarse
    // Temblor de calor: vibración pequeña y rápida, independiente del viento.
    float sh = sin(_Time.y * m.shimmerSpeed + bladeRand * 40.0 + posWS.x * 4.0)
             * sin(_Time.y * m.shimmerSpeed * 1.37 + posWS.z * 5.0 + tuft * 9.0);
    o.xz += side * (sh * m.shimmer * h);
    o.y += sh * m.shimmer * 0.3 * h;
    return o;
}

// Doblado al pasar el jugador: las hojas se apartan de él y se aplastan un poco.
float3 AnimeGrassBendOffset(float3 rootWS, float3 posWS, float h, float strength)
{
    float radius = _LA_GrassBender.w;
    if (radius <= 0.0)
        return float3(0.0, 0.0, 0.0);
    float2 d = posWS.xz - _LA_GrassBender.xz;
    float dist = length(d);
    float f = saturate(1.0 - dist / radius);
    f *= saturate(1.0 - abs(rootWS.y - _LA_GrassBender.y) * 0.5);
    f = f * f * (3.0 - 2.0 * f);
    float2 dir = d / max(dist, 1e-3);
    float3 o;
    o.xz = dir * (f * strength * h);
    o.y = -f * strength * 0.7 * h * h;
    return o;
}

// Escala de la mata por distancia: se encoge en lugar de cortarse y, a media distancia, una parte
// de las matas desaparece (encogiéndose) mientras las que quedan se ensanchan para cubrir igual.
// shrink: x inicio, y fin, z variación por mata (m). thin: x inicio, y fin, z fracción que se va, w ensanche.
float AnimeGrassDistanceScale(float dist, float tuft, float tuft2, float4 shrink, float4 thin, out float widen)
{
    float d = dist + (tuft - 0.5) * 2.0 * shrink.z;
    float far = 1.0 - smoothstep(shrink.x, shrink.y, d);
    float thinT = smoothstep(thin.x, thin.y, dist);
    float keep = 1.0 - thinT * thin.z;
    float survive = saturate((keep - tuft2) * 8.0);
    widen = 1.0 + thinT * thin.w;
    return far * survive;
}

// Color del suelo bajo la mata (horneado del terreno). Sin textura publicada usa el de reserva.
half3 AnimeGrassGroundColor(float3 rootWS, half3 fallback)
{
    if (_LA_GrassGroundRect.z <= 0.0)
        return fallback;
    float2 uv = (rootWS.xz - _LA_GrassGroundRect.xy) * _LA_GrassGroundRect.zw;
    return SAMPLE_TEXTURE2D_LOD(_LA_GrassGroundTex, sampler_LA_GrassGroundTex, uv, 0).rgb;
}
#endif
