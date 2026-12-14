#ifndef LEGENDS_ASCENSION_COMMON
#define LEGENDS_ASCENSION_COMMON
// Shared procedural helpers for the Ascension (V4 golden transformation) shaders. Texture-free.

float AscHash11(float p) { p = frac(p * 0.1031); p *= p + 33.33; p *= p + p; return frac(p); }
float AscHash21(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }
float2 AscHash22(float2 p) { float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973)); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.xx + p3.yz) * p3.zy); }

float AscNoise(float2 p)
{
    float2 i = floor(p); float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = AscHash21(i), b = AscHash21(i + float2(1, 0)), c = AscHash21(i + float2(0, 1)), d = AscHash21(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// Periodic in x with period `period` (integer) so cylinders have no seam.
float AscNoiseWrap(float2 p, float period)
{
    float2 i = floor(p); float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float x0 = fmod(i.x, period), x1 = fmod(i.x + 1, period);
    float a = AscHash21(float2(x0, i.y)), b = AscHash21(float2(x1, i.y));
    float c = AscHash21(float2(x0, i.y + 1)), d = AscHash21(float2(x1, i.y + 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float AscFbmWrap(float2 p, float period)
{
    float v = 0, a = 0.55;
    [unroll] for (int k = 0; k < 4; k++) { v += a * AscNoiseWrap(p, period); p = p * 2.0 + float2(0, 3.1); period *= 2; a *= 0.5; }
    return v;
}

float AscFbm(float2 p)
{
    float v = 0, a = 0.55;
    [unroll] for (int k = 0; k < 4; k++) { v += a * AscNoise(p); p = p * 2.03 + float2(1.7, 9.2); a *= 0.5; }
    return v;
}

// Distance to the closest cell border (crack lines).
float AscVoronoiEdge(float2 p)
{
    float2 n = floor(p); float2 f = frac(p);
    float2 mg, mr; float md = 8.0;
    [unroll] for (int j = -1; j <= 1; j++) [unroll] for (int i = -1; i <= 1; i++)
    {
        float2 g = float2(i, j); float2 o = AscHash22(n + g); float2 r = g + o - f; float d = dot(r, r);
        if (d < md) { md = d; mr = r; mg = g; }
    }
    md = 8.0;
    [unroll] for (int j2 = -2; j2 <= 2; j2++) [unroll] for (int i2 = -2; i2 <= 2; i2++)
    {
        float2 g = mg + float2(i2, j2); float2 o = AscHash22(n + g); float2 r = g + o - f;
        if (dot(mr - r, mr - r) > 0.00001) md = min(md, dot(0.5 * (mr + r), normalize(r - mr)));
    }
    return md;
}

// Three-stop energy palette (edge -> mid -> core), blended toward the golden palette.
float3 AscPalette(float x, float3 edge, float3 mid, float3 core, float3 gEdge, float3 gMid, float3 gCore, float gold)
{
    float3 a = lerp(edge, mid, saturate(x * 2.0));
    a = lerp(a, core, saturate(x * 2.0 - 1.0));
    float3 b = lerp(gEdge, gMid, saturate(x * 2.0));
    b = lerp(b, gCore, saturate(x * 2.0 - 1.0));
    return lerp(a, b, gold);
}

// Fade out geometry between camera and body so face/silhouette stay readable (w = body scale).
float AscCorridor(float3 worldPos, float4 bodyCenter, float radius, float strength)
{
    float3 view = normalize(_WorldSpaceCameraPos - bodyCenter.xyz);
    float3 delta = worldPos - bodyCenter.xyz;
    float along = dot(delta, view);
    float3 right = normalize(cross(float3(0, 1, 0), view) + float3(0.00001, 0, 0));
    float3 up = cross(view, right);
    float lateral = length(float2(dot(delta, right), dot(delta, up) * 0.45));
    float window = smoothstep(radius * 0.55 * bodyCenter.w, radius * bodyCenter.w, lateral);
    float front = smoothstep(-0.05 * bodyCenter.w, 0.15 * bodyCenter.w, along);
    return lerp(1.0, lerp(1.0, window, strength), front);
}
#endif
