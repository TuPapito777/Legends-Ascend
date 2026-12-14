// LEGENDS ASCEND — light of the dark ice caves. The globals are written by HieloReveal (up to 8 sources: faint aura, thrown
// sword lantern, Z pulses and the lit blue flame). xyz = source, w = reach of the wave front; data x = strength, y = ring.
#ifndef HIELO_REVELADO_INCLUDED
#define HIELO_REVELADO_INCLUDED
float4 _HieloPulsePos[8];
float4 _HieloPulseData[8];

// out: diffuse light in anime bands, brightness of the wave ring, how revealed the point is (0..1)
void HieloReveal(float3 wp, float3 n, out float light, out float ring, out float seen)
{
    light = 0; ring = 0; seen = 0;
    [unroll] for (int i = 0; i < 8; i++)
    {
        float4 p = _HieloPulsePos[i];
        float4 d = _HieloPulseData[i];
        if (d.x + d.y <= 0.001) continue;
        float3 to = p.xyz - wp;
        float dist = length(to);
        float R = max(p.w, 0.01);
        float inside = smoothstep(R, R * 0.62, dist);
        float ndl = dot(n, to / max(dist, 0.01)) * 0.5 + 0.5;
        // three flat tones: the anime look of the character
        float tone = 0.24 + 0.42 * smoothstep(0.46, 0.52, ndl) + 0.46 * smoothstep(0.74, 0.80, ndl);
        float fall = lerp(1.0, 0.38, saturate(dist / R));
        light += d.x * inside * fall * tone;
        seen = max(seen, d.x * inside);
        float e = abs(dist - R);
        ring += d.y * (smoothstep(1.7, 0.0, e) * 0.35 + smoothstep(0.35, 0.05, e));
    }
    light = light / (1.0 + light * 0.35);
    ring = saturate(ring);
}
#endif
