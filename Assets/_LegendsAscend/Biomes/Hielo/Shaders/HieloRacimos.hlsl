// LEGENDS ASCEND — light of the crystal clusters woken by blows (globals written by HieloRacimo). No real lights: a short
// loop over the lit clusters of the cave the player is in.
#ifndef HIELO_RACIMOS_INCLUDED
#define HIELO_RACIMOS_INCLUDED
float4 _HieloClusterPos[16];    // xyz source, w reach
float4 _HieloClusterData[16];   // x strength
int _HieloClusterCount;
float _HieloClusterWake;        // 0..1 how much of the cave is awake

float HieloClusterLight(float3 wp, float3 n)
{
    float light = 0;
    [loop] for (int i = 0; i < _HieloClusterCount; i++)
    {
        float4 p = _HieloClusterPos[i];
        float3 to = p.xyz - wp;
        float d2 = dot(to, to), r2 = p.w * p.w;
        if (d2 >= r2) continue;
        float fall = 1 - d2 / r2;
        float ndl = dot(n, to * rsqrt(max(d2, 0.01))) * 0.5 + 0.5;
        light += _HieloClusterData[i].x * fall * fall * (0.35 + 0.65 * smoothstep(0.35, 0.68, ndl));
    }
    return light / (1 + light * 0.35);
}
#endif
