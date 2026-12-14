// LEGENDS ASCEND — shared helpers for the ice biome shaders. Presentation only.
#ifndef LA_HIELO_COMMON
#define LA_HIELO_COMMON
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
// Crack lines from the baked Voronoi edge distance. uv in cells (one cell = 1), channel 0..2.
float CrackLine(float2 cells, int ch, float width)
{
    float3 e = SAMPLE_TEXTURE2D(_Cracks, sampler_Cracks, cells * (1.0 / 16.0)).rgb * 0.5;
    float d = ch == 0 ? e.r : (ch == 1 ? e.g : e.b);
    float w = max(fwidth(d) * 1.2, 0.0015);
    return (1 - smoothstep(width, width + w, d)) * saturate(width * 2.5 / w);
}
// Anime two-band light with a soft cool terminator.
float Cel(float ndl, float shadow) { return smoothstep(0.02, 0.16, ndl) * smoothstep(0.35, 0.65, shadow); }
// Twinkling glitter points on snow / ice.
float Glitter(float2 wp, float3 V, float scale)
{
    float2 p = wp * scale, i = floor(p), f = frac(p) - 0.5;
    float2 r = H22(i);
    float dotShape = smoothstep(0.16, 0.02, length(f - (r - 0.5) * 0.6));
    float tw = pow(saturate(0.5 + 0.5 * sin(dot(V, float3(r.x, r.y, 1 - r.x)) * 60 + r.y * 40 + _Time.y * 1.3)), 12);
    float fade = saturate(1 - length(fwidth(p)) * 0.9);
    return dotShape * tw * step(0.86, H21(i + 3.7)) * fade;
}
#endif
