// LEGENDS ASCEND — shared helpers for the fire biome shaders. Presentation only.
#ifndef LA_FUEGO_COMMON
#define LA_FUEGO_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float H21(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float2 H22(float2 p) { float n = H21(p); return float2(n, H21(p + n + 7.31)); }
// Pre-baked noise (HieloTextures.BuildNoise): R value noise, G fbm, B value noise 2, A fbm 2. Tile = 32 units.
TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
TEXTURE2D(_Cracks); SAMPLER(sampler_Cracks);
float VNoise(float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * (1.0 / 32.0)).r; }
float Fbm(float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * (1.0 / 32.0)).g; }
float VNoiseB(float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * (1.0 / 32.0)).b; }
float FbmB(float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p * (1.0 / 32.0)).a; }
// Crack lines from the baked Voronoi edge distance. cells: one cell = 1, channel 0..2.
float CrackLine(float2 cells, int ch, float width)
{
    float3 e = SAMPLE_TEXTURE2D(_Cracks, sampler_Cracks, cells * (1.0 / 16.0)).rgb * 0.5;
    float d = ch == 0 ? e.r : (ch == 1 ? e.g : e.b);
    float w = max(fwidth(d) * 1.2, 0.0015);
    return (1 - smoothstep(width, width + w, d)) * saturate(width * 2.5 / w);
}
// Anime two-band light.
float Cel(float ndl, float shadow) { return smoothstep(0.02, 0.16, ndl) * smoothstep(0.35, 0.65, shadow); }
// Soft-edged posterisation: n flat steps over 0..1.
float Band(float x, float steps) { float f = x * steps; return (floor(f) + smoothstep(0.30, 0.70, frac(f))) / steps; }
// Lava colour by heat 0..1: dark red, red, orange, hot yellow.
float3 LavaRamp(float h)
{
    float3 c0 = float3(0.28, 0.018, 0.02), c1 = float3(0.90, 0.17, 0.025), c2 = float3(1.0, 0.50, 0.05), c3 = float3(1.0, 0.86, 0.36);
    h = saturate(h) * 3.0;
    return h < 1.0 ? lerp(c0, c1, h) : (h < 2.0 ? lerp(c1, c2, h - 1.0) : lerp(c2, c3, h - 2.0));
}
#endif
