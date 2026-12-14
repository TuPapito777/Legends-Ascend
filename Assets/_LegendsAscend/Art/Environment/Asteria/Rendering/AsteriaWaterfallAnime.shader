Shader "LegendsAscend/Asteria Waterfall Anime"
{
    // Cascada anime (06-12-2026): cinta transparente con bordes deshilachados, vetas de espuma que bajan,
    // labio blanco arriba y espuma con niebla al pie. UV de la malla en metros: x = ancho, y = recorrido
    // desde el borde superior. _Width y _Length se rellenan por cascada (AsteriaWaterSetup).
    // Transparente antes que los lagos (Transparent-20): el lago se dibuja encima del pie.
    Properties
    {
        _Flow("Velocidad (m/s)", Float) = 6
        _Width("Ancho de la cinta (m)", Float) = 4
        _Length("Largo de la cinta (m)", Float) = 60
        _Light("Agua clara", Color) = (.55,.9,1,1)
        _Blue("Agua", Color) = (.16,.62,.92,1)
        _Deep("Agua profunda", Color) = (.05,.33,.66,1)
        _White("Espuma", Color) = (.93,.99,1,1)
        _Opacity("Opacidad del cuerpo", Range(0,1)) = .9
        _EdgeSoft("Borde deshilachado (m)", Float) = .9
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-20" }
        Pass
        {
            Name "Unlit"
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Light, _Blue, _Deep, _White;
                float _Flow, _Width, _Length, _Opacity, _EdgeSoft;
            CBUFFER_END
            struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; half fog : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o = (V)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(i.pos);
                o.pos = TransformWorldToHClip(o.world);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 p)
            {
                float2 c = floor(p), f = frac(p); f = f*f*(3-2*f);
                return lerp(lerp(H(c), H(c+float2(1,0)), f.x), lerp(H(c+float2(0,1)), H(c+1), f.x), f.y);
            }
            half4 Frag(V i) : SV_Target
            {
                float u = i.uv.x, v = i.uv.y;
                float t = _Time.y;
                // Vetas: ruido muy estirado en vertical que baja a distintas velocidades (capas = profundidad).
                float y1 = v - t * _Flow, y2 = v - t * _Flow * 1.35, y3 = v - t * _Flow * .8;
                float s1 = N(float2(u * 1.7, y1 * .085));
                float s2 = N(float2(u * 4.3 + 7, y2 * .16));
                float s3 = N(float2(u * 9.0 + 3, y3 * .3));
                float streak = s1 * .5 + s2 * .33 + s3 * .17;
                // Bordes: deshilachados por ruido que también cae, sin el corte recto de una tarjeta.
                float edge = min(u, _Width - u);
                float fray = (N(float2(v * .45 - t * _Flow * .12, u > _Width * .5 ? 11 : 3)) - .5) * _EdgeSoft * 1.4;
                float alphaEdge = smoothstep(0, _EdgeSoft, edge + fray);
                // Labio superior blanco (el agua se curva al caer) y espuma + niebla al pie.
                float lip = 1 - smoothstep(.3, 2.6 + s2 * 1.5, v);
                float foot = smoothstep(_Length - 7 - s1 * 3, _Length - 1, v);
                // Color anime en bandas: profunda → agua → clara, con vetas blancas escalonadas.
                float body = streak + (1 - saturate(edge / max(.5, _Width * .5))) * .12;
                half3 col = lerp(_Deep.rgb, _Blue.rgb, smoothstep(.28, .36, body));
                col = lerp(col, _Light.rgb, smoothstep(.5, .56, body));
                float foam = smoothstep(.63, .67, streak + lip * .5 + foot * .55);
                col = lerp(col, _White.rgb, saturate(foam + lip * .8 + foot * .7));
                // Luz: sol + cielo (de noche se oscurece con el resto de la escena).
                Light sun = GetMainLight();
                half3 lit = sun.color * .62 + max(0, SampleSH(half3(0, 1, 0))) * .75;
                col *= lit;
                float alpha = saturate(lerp(_Opacity, 1, saturate(foam + lip + foot * .6))) * alphaEdge;
                alpha *= 1 - smoothstep(_Length - 1.5, _Length + .5, v) * .6;   // el pie se funde con la espuma del lago
                return half4(MixFog(col, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
