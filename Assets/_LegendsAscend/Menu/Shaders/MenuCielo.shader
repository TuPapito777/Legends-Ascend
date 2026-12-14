Shader "Legends Ascend/Menu/Cielo"
{
    Properties
    {
        _Cenit ("Cenit", Color) = (0.07, 0.10, 0.30, 1)
        _Medio ("Medio", Color) = (0.36, 0.36, 0.68, 1)
        _Horizonte ("Horizonte", Color) = (1.0, 0.62, 0.38, 1)
        _Abismo ("Bajo el horizonte", Color) = (0.55, 0.44, 0.58, 1)
        [HDR] _Sol ("Sol", Color) = (1.6, 1.15, 0.7, 1)
        _DirSol ("Direccion del sol", Vector) = (0.35, 0.16, 1, 0)
        _NubeLuz ("Nube iluminada", Color) = (1.0, 0.80, 0.66, 1)
        _NubeSombra ("Nube en sombra", Color) = (0.42, 0.32, 0.56, 1)
        _Velocidad ("Velocidad de nubes", Float) = 0.012
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MenuComun.hlsl"

            float4 _Cenit, _Medio, _Horizonte, _Abismo, _Sol, _DirSol, _NubeLuz, _NubeSombra;
            float _Velocidad;

            struct A { float4 pos : POSITION; };
            struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            V vert(A a)
            {
                V o;
                o.pos = TransformObjectToHClip(a.pos.xyz);
                o.dir = a.pos.xyz;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sol = normalize(_DirSol.xyz);
                float h = d.y;
                float3 c = lerp(_Horizonte.rgb, _Medio.rgb, smoothstep(0.0, 0.22, h));
                c = lerp(c, _Cenit.rgb, smoothstep(0.18, 0.75, h));
                c = lerp(c, _Abismo.rgb, smoothstep(0.0, 0.25, -h));

                float s = saturate(dot(d, sol));
                c += _Sol.rgb * (pow(s, 1600) * 5.0 + pow(s, 60) * 0.45 + pow(s, 7) * 0.22);

                // rayos que salen del sol
                float3 lado = normalize(cross(float3(0, 1, 0), sol));
                float3 alto = cross(sol, lado);
                float ang = atan2(dot(d, alto), dot(d, lado));
                float rayos = MenuRuido(float2(ang * 7.0 + _Time.y * 0.05, 0.5)) * MenuRuido(float2(ang * 17.0 - _Time.y * 0.08, 3.1));
                c += _Sol.rgb * rayos * pow(s, 9) * 0.55;

                if (h > -0.02)
                {
                    float2 uv = d.xz / (max(h, 0.0) + 0.16);
                    float2 mov = float2(_Time.y * _Velocidad * 4.0, _Time.y * _Velocidad);
                    float n = MenuFbm(uv * 1.15 + mov);
                    float n2 = MenuFbm(uv * 1.15 + mov + sol.xz * 0.12);
                    float masa = smoothstep(0.50, 0.60, n) * smoothstep(-0.02, 0.07, h) * (1 - smoothstep(0.45, 0.85, h));
                    float luz = saturate((n - n2) * 7.0 + 0.45);
                    float3 nube = lerp(_NubeSombra.rgb, _NubeLuz.rgb, smoothstep(0.35, 0.65, luz));
                    nube += _Sol.rgb * pow(s, 12) * 0.5 * (1 - smoothstep(0.55, 0.75, n));
                    float disco = smoothstep(0.990, 0.998, s);   // las nubes no parten el sol en dos
                    c = lerp(c, nube, masa * 0.92 * (1 - disco));

                    float hilos = MenuFbm(float2(uv.x * 0.8, uv.y * 5.5) + mov * 2.2);
                    c = lerp(c, _NubeLuz.rgb, smoothstep(0.58, 0.82, hilos) * 0.35 * smoothstep(0.06, 0.3, h) * (1 - disco));

                    float2 e = d.xz / (h + 1.0) * 190.0;
                    float estrella = step(0.9965, MenuHash(floor(e))) * smoothstep(0.35, 0.7, h);
                    c += estrella * (0.5 + 0.5 * sin(_Time.y * 2.0 + e.x)) * 0.8 * (1 - masa);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
