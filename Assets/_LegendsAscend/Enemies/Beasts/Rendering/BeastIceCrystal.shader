// Cristal de hielo anime para los efectos del yeti (11-12-2026): degradado azul profundo (base) → blanco (punta),
// borde luminoso por Fresnel, bandas planas de luz y algo de transparencia. Sin sombras ni profundidad compleja.
Shader "LegendsAscend/Bestias/Hielo Cristal"
{
    Properties
    {
        _Deep ("Base (profundo)", Color) = (0.16, 0.42, 0.95, 1)
        _Mid ("Medio", Color) = (0.55, 0.85, 1, 1)
        _Tip ("Punta", Color) = (0.96, 0.99, 1, 1)
        _Rim ("Borde", Color) = (0.8, 0.97, 1, 1)
        _RimPower ("Potencia del borde", Range(0.5, 8)) = 2.4
        _Alpha ("Opacidad", Range(0.2, 1)) = 0.86
        _NearFade ("Radio libre de cámara", Float) = 0
        [Toggle] _IceDepth ("Escribir profundidad", Float) = 1
        _Glow ("Brillo", Range(0, 3)) = 1.15
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_IceDepth]
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Mid, _Tip, _Rim; half _RimPower, _Alpha, _Glow, _NearFade, _IceDepth;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 normal : NORMAL; };
            struct V { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float h : TEXCOORD2; };
            V Vert(A a)
            {
                V o; o.world = TransformObjectToWorld(a.pos.xyz); o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(a.normal); o.h = a.pos.y;   // malla de altura 1: 0 base, 1 punta
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                half h = saturate(i.h);
                half3 col = lerp(_Deep.rgb, _Mid.rgb, smoothstep(0, .55, h));
                col = lerp(col, _Tip.rgb, smoothstep(.55, 1, h));
                Light sun = GetMainLight();
                half ndl = dot(n, sun.direction);
                half band = ndl > .35 ? 1 : (ndl > -.1 ? .78 : .6);   // bandas planas anime
                col *= band * lerp(1, sun.color, .25);
                half fres = pow(1 - saturate(dot(n, eye)), _RimPower);
                col += _Rim.rgb * fres * 1.1;
                col *= _Glow;
                half visibility = _NearFade > 0 ? smoothstep(_NearFade, _NearFade + 2.3, distance(i.world, _WorldSpaceCameraPos)) : 1;
                return half4(col, saturate(_Alpha + fres * .4) * visibility);
            }
            ENDHLSL
        }
    }
}
