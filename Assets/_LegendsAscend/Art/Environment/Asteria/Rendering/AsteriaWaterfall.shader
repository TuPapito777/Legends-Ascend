Shader "LegendsAscend/Asteria Waterfall"
{
    Properties
    {
        _Flow("Velocidad (m/s)", Float) = 3.4
        _Blue("Agua", Color) = (.12,.63,.89,1)
        _White("Espuma", Color) = (.88,.98,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Blue, _White;
                float _Flow;
            CBUFFER_END
            struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };
            V Vert(A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.pos);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float t = i.uv.y - _Time.y * _Flow;
                float x = i.uv.x + .08*sin(.85*t+i.uv.x);
                float streak = sin(x*5.8+.7*sin(.8*t+x))*.56 + sin(x*13.4-.6*t)*.26 + sin(t*1.3+x)*.18;
                float stripe = smoothstep(.53,.64+fwidth(streak),streak);
                half3 water = lerp(_Blue.rgb*.74,_Blue.rgb,smoothstep(-.72,-.5,streak));
                return half4(MixFog(lerp(water,_White.rgb,stripe),i.fog),1);
            }
            ENDHLSL
        }
    }
}
