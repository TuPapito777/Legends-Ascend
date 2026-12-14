Shader "Legends Ascend/Menu/Roca"
{
    Properties
    {
        _SombraColor ("Sombra", Color) = (0.30, 0.25, 0.45, 1)
        _Contorno ("Contraluz", Color) = (1.0, 0.66, 0.42, 1)
        _Detalle ("Escala del detalle", Float) = 0.9
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "MenuComun.hlsl"

            float4 _SombraColor, _Contorno;
            float _Detalle;

            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 mundo : TEXCOORD0; float3 n : TEXCOORD1; float4 color : COLOR; float niebla : TEXCOORD2; };

            V vert(A a)
            {
                V o;
                o.mundo = TransformObjectToWorld(a.pos.xyz);
                o.pos = TransformWorldToHClip(o.mundo);
                o.n = TransformObjectToWorldNormal(a.n);
                o.color = a.color;
                o.niebla = ComputeFogFactor(o.pos.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                float junto = saturate(1 - distance(_WorldSpaceCameraPos, i.mundo) / 250);   // lejos el grano parpadearia
                float grano = lerp(0.5, MenuFbm(i.mundo.xz * _Detalle + i.mundo.y * 0.7), junto);
                float vetas = lerp(0.5, MenuFbm(float2((i.mundo.x + i.mundo.z) * 0.15, i.mundo.y * 1.4)), junto);
                float3 base = i.color.rgb * (0.78 + 0.45 * grano) * (0.85 + 0.3 * vetas);
                float cerca = saturate(1 - distance(_WorldSpaceCameraPos, i.mundo) / 30);
                float veta = MenuFbm(i.mundo.xz * 2.1 + i.mundo.y * 1.3);
                base *= 1 - smoothstep(0.05, 0.0, abs(veta - 0.5)) * 0.5 * cerca;                      // grietas
                base *= lerp(1.0, 0.8 + 0.4 * MenuRuido(i.mundo.xz * 23 + i.mundo.y * 17), cerca);     // grano fino
                // nieve en lo plano
                float nieve = smoothstep(0.82, 0.93, n.y) * smoothstep(0.45, 0.62, MenuFbm(i.mundo.xz * 0.5)) * i.color.a;
                base = lerp(base, float3(0.93, 0.92, 1.0), nieve);

                Light sol = GetMainLight(TransformWorldToShadowCoord(i.mundo));
                float luz = smoothstep(-0.05, 0.12, dot(n, sol.direction)) * lerp(0.35, 1.0, sol.shadowAttenuation);
                float3 c = base * lerp(_SombraColor.rgb * 1.25, sol.color, luz);
                c += base * SampleSH(n) * 0.35;
                float3 v = normalize(_WorldSpaceCameraPos - i.mundo);
                float borde = pow(1 - saturate(dot(n, v)), 4) * saturate(dot(-v, sol.direction) * 0.5 + 0.5);
                c += _Contorno.rgb * borde * 0.45;
                c = MixFog(c, i.niebla);
                return half4(c, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
