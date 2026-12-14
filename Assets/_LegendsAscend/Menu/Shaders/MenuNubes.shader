Shader "Legends Ascend/Menu/Nubes"
{
    Properties
    {
        _Luz ("Luz", Color) = (1.0, 0.84, 0.72, 1)
        _Sombra ("Sombra", Color) = (0.50, 0.42, 0.66, 1)
        _Escala ("Escala", Float) = 0.004
        _Cobertura ("Cobertura", Range(0, 1)) = 0.35
        _Velocidad ("Velocidad", Float) = 0.04
        _Opacidad ("Opacidad", Range(0, 1)) = 0.9
        _Redondo ("Jiron suelto (usa UV)", Float) = 0
        _Alcance ("Alcance", Float) = 5000
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MenuComun.hlsl"

            float4 _Luz, _Sombra;
            float4 _MenuViento;
            float _Escala, _Cobertura, _Velocidad, _Opacidad, _Redondo, _Alcance;

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 mundo : TEXCOORD0; float2 uv : TEXCOORD1; float niebla : TEXCOORD2; };

            V vert(A a)
            {
                V o;
                o.mundo = TransformObjectToWorld(a.pos.xyz);
                o.pos = TransformWorldToHClip(o.mundo);
                o.uv = a.uv;
                o.niebla = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float2 viento = _MenuViento.xz;
                if (dot(viento, viento) < 0.01) viento = float2(1, -0.3);
                float2 plano = lerp(i.mundo.xz, i.mundo.xy * float2(1, 2.4), _Redondo);
                float2 p = plano * _Escala - viento * _Time.y * _Velocidad;
                float n = MenuFbm(p + MenuFbm(p * 0.7 + _Time.y * _Velocidad * 0.3) * 0.8);
                float corte = 1 - _Cobertura;
                float a = smoothstep(corte - 0.08, corte + 0.16, n);

                float dist = distance(i.mundo, _WorldSpaceCameraPos);
                if (_Redondo > 0.5)
                {
                    float2 q = (i.uv - 0.5) * float2(1, 1);
                    a *= 1 - smoothstep(0.16, 0.5, length(q));
                    a *= smoothstep(3.0, 14.0, dist);
                }
                else
                {
                    a *= 1 - smoothstep(_Alcance * 0.55, _Alcance, length(i.mundo.xz));
                    a *= smoothstep(20.0, 140.0, dist);
                }

                float luz = saturate((n - MenuFbm(p + float2(0.05, 0.12))) * 5.0 + 0.55);
                float3 c = lerp(_Sombra.rgb, _Luz.rgb, smoothstep(0.35, 0.7, luz));
                c = MixFog(c, i.niebla);
                return half4(c, a * _Opacidad);
            }
            ENDHLSL
        }
    }
}
