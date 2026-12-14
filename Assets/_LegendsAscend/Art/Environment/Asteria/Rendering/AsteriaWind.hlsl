#ifndef LEGENDS_ASTERIA_WIND_INCLUDED
#define LEGENDS_ASTERIA_WIND_INCLUDED
// Viento global compartido (árboles, pasto). Lo publica LegendsAscend.World.AsteriaWind.
// _LA_WindParams: x fuerza, y velocidad, z brillo de ráfaga, w activo (0 = valores por defecto)
// _LA_WindDir:    xy dirección, z 1/tamaño de ráfaga, w avance de ráfaga (m/s)
// _LA_WindSway:   x copa árbol (m), y aleteo hoja (m), z punta pasto (m)
float4 _LA_WindParams;
float4 _LA_WindDir;
float4 _LA_WindSway;

struct AsteriaWindState
{
    float2 dir;
    float strength;
    float time;
    float gustScale;
    float gustTravel;
    float highlight;
    float3 sway;
};

AsteriaWindState AsteriaGetWind()
{
    AsteriaWindState w;
    bool on = _LA_WindParams.w > 0.5;
    w.dir = on ? _LA_WindDir.xy : float2(0.866, 0.5);
    w.strength = on ? _LA_WindParams.x : 1.0;
    w.time = _Time.y * (on ? _LA_WindParams.y : 1.0);
    w.gustScale = on ? _LA_WindDir.z : 1.0 / 38.0;
    w.gustTravel = on ? _LA_WindDir.w : 6.0;
    w.highlight = on ? _LA_WindParams.z : 0.35;
    w.sway = on ? _LA_WindSway.xyz : float3(0.55, 0.06, 0.45);
    return w;
}

float AsteriaWindHash(float2 c) { return frac(sin(dot(c, float2(127.1, 311.7))) * 43758.5453); }

float AsteriaWindNoise(float2 p)
{
    float2 c = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(AsteriaWindHash(c), AsteriaWindHash(c + float2(1, 0)), f.x),
                lerp(AsteriaWindHash(c + float2(0, 1)), AsteriaWindHash(c + 1), f.x), f.y);
}

// Ráfaga 0..1 que avanza por el campo en la dirección del viento (frentes visibles).
float AsteriaWindGust(AsteriaWindState w, float2 xz)
{
    float2 p = (xz - w.dir * (w.time * w.gustTravel)) * w.gustScale;
    float n = AsteriaWindNoise(p) * 0.65 + AsteriaWindNoise(p * 2.3 + 17.0) * 0.35;
    return smoothstep(0.35, 0.85, n);
}
#endif
