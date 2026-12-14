#ifndef LEGENDS_CEL_OUTLINE_PIXELS_INCLUDED
#define LEGENDS_CEL_OUTLINE_PIXELS_INCLUDED
// Project the normal as a direction, including perspective away from screen center.
// Normalize in pixel coordinates before converting the requested radius back to clip space.
float4 CelOutlinePosition(float4 positionCS, float3 normalWS, float pixels)
{
    if (pixels <= 0.0)
        return float4(2.0, 2.0, 0.0, 1.0);

    float4 d = mul(UNITY_MATRIX_VP, float4(normalWS, 0.0));
    float2 size = GetScaledScreenParams().xy;
    float2 direction = (d.xy * positionCS.w - positionCS.xy * d.w) * size;
    float2 unit = direction * rsqrt(max(dot(direction, direction), 1e-12));
    positionCS.xy += unit * (2.0 * pixels / size) * positionCS.w;
    return positionCS;
}
#endif
