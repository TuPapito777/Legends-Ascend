#include "Assets/_LegendsAscend/Art/Environment/Asteria/Rendering/AsteriaWind.hlsl"

// Uniformes de dibujo sin propiedad de material. Cero por defecto fuera de una sacudida.
float4 _LA_HitDir; // xyz: dirección en mundo, w: Time.time al contacto
float _LA_HitAmp;

// R del color de vértice: 0 fija el tronco, 1 deja libre la copa.
float3 FlexTree(float3 positionOS, half weight)
{
    AsteriaWindState w = AsteriaGetWind();
    float3 ws = TransformObjectToWorld(positionOS);
    float3 root = TransformObjectToWorld(float3(0, 0, 0));
    float phase = AsteriaWindHash(floor(root.xz)) * 6.283185;
    float gust = AsteriaWindGust(w, root.xz);
    float bend = saturate(weight) * saturate(weight);

    float wave = sin(w.time * 0.70 + phase);
    float crossWave = sin(w.time * 0.43 + phase * 1.6);
    float2 across = float2(-w.dir.y, w.dir.x);
    float2 offset = (w.dir * (0.24 + 0.16 * gust + wave * (0.42 + 0.14 * gust))
                   + across * (0.10 * crossWave)) * (w.sway.x * w.strength * bend);
    float leafPhase = dot(ws, float3(0.62, 0.43, 0.51));
    ws.y += sin(w.time * 1.05 + leafPhase) * (0.28 * w.sway.y * w.strength * bend);

    // Guardas: amplitud acotada y golpe reciente; valores sin inicializar o NaN no pasan las comparaciones.
    float since = _Time.y - _LA_HitDir.w;
    if (_LA_HitAmp > 0.0 && _LA_HitAmp <= 1.0 && since >= 0.0 && since < 1.2)
    {
        float t = since / 1.2;
        float decay = (1.0 - t) * (1.0 - t);
        offset += _LA_HitDir.xz * (_LA_HitAmp * bend * decay * sin(t * 15.707963));
    }
    ws.y -= dot(offset, offset) / (2.0 * max(1.0, ws.y - root.y));
    ws.xz += offset;
    return TransformWorldToObject(ws);
}
