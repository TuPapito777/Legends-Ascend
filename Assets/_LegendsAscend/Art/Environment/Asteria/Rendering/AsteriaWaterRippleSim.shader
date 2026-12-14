// Simulación de anillos del agua de Asteria (AsteriaWaterRipples). RG = (altura, altura anterior).
// Pase 0: un paso de la ecuación de onda con desplazamiento del área (sigue al jugador). Pase 1: añadir gota.
Shader "Hidden/LegendsAscend/WaterRippleSim"
{
    Properties { _MainTex ("Estado", 2D) = "black" {} }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex; float4 _MainTex_TexelSize;
        float2 _Shift;      // desplazamiento del área en UV (texels enteros)
        float _Damping;
        float4 _Drop;       // uv.xy, radio en uv, fuerza
        float Edge(float2 uv) { return all(uv > 0) && all(uv < 1) ? 1 : 0; }
        float2 S(float2 uv) { return tex2D(_MainTex, uv).rg * Edge(uv); }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv + _Shift;
                float2 d = _MainTex_TexelSize.xy;
                float2 c = S(uv);
                float sum = S(uv + float2(d.x, 0)).r + S(uv - float2(d.x, 0)).r + S(uv + float2(0, d.y)).r + S(uv - float2(0, d.y)).r;
                float h = (sum * 0.5 - c.g) * _Damping;
                return float4(clamp(h, -4, 4), c.r, 0, 0);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 frag(v2f_img i) : SV_Target
            {
                float2 c = tex2D(_MainTex, i.uv).rg;
                float r = length(i.uv - _Drop.xy) / max(_Drop.z, 1e-4);
                c.r += _Drop.w * exp(-r * r * 2.5);
                return float4(c, 0, 0);
            }
            ENDCG
        }
    }
}
