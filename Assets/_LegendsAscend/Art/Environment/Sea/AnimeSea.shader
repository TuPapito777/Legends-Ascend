Shader "LegendsAscend/Environment/Anime Sea"
{
    Properties
    {
        _Shallow ("Turquesa de orilla", Color) = (0.22,0.84,0.86,1)
        _Deep ("Azul de alta mar", Color) = (0.035,0.32,0.55,1)
        _Foam ("Espuma", Color) = (0.94,1,1,1)
        _DepthRange ("Transición a mar profundo (m)", Float) = 5
        _FoamDepth ("Calado de rompiente (m)", Float) = 0.65
        _WaveScale ("Escala de ola", Float) = 0.85
        _Speed ("Velocidad de ola", Float) = 0.65
        _FadeStart ("Inicio del horizonte (m)", Float) = 240
        _FadeEnd ("Fin del horizonte (m)", Float) = 380
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-15" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep, _Foam;
                float _DepthRange, _FoamDepth, _WaveScale, _Speed, _FadeStart, _FadeEnd;
            CBUFFER_END
            // Recortar sólo el agua bajo las montañas, incluso mirando desde fuera.
            float4 _AsteriaTunnels[3];
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float eye : TEXCOORD1;
            };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(positionOS);
                o.positionCS = p.positionCS;
                o.world = p.positionWS;
                o.eye = -p.positionVS.z;
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                [unroll] for(int gateIndex=0;gateIndex<3;gateIndex++)
                {
                    float2 caveDelta=i.world.xz-_AsteriaTunnels[gateIndex].xy;
                    clip(dot(caveDelta,caveDelta)-_AsteriaTunnels[gateIndex].z);
                }
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                half fog = ComputeFogFactorZ0ToFar(max(0, i.eye - _ProjectionParams.y));
                float t = _Time.y * _Speed;
                float2 p = i.world.xz * _WaveScale;
                float swell = sin(dot(p,float2(0.51,0.23)) - t);
                float ripple = sin(dot(p,float2(-0.48,1.1)) + 1.37*t + 0.55*swell);
                float3 n = normalize(float3(0.085*swell - 0.034*ripple, 1, 0.04*swell + 0.074*ripple));
                Light sun = GetMainLight();
                half3 illumination = SampleSH(half3(0,1,0)) + 0.48h * sun.color * saturate(sun.direction.y);
                if (!IS_FRONT_VFACE(face,true,false))
                {
                    half window = smoothstep(0.52,0.76,dot(-n,view));
                    return half4(MixFog(lerp(_Deep.rgb,_Shallow.rgb,window)*illumination,fog), 0.92-0.48*window);
                }
                float raw = SampleSceneDepth(uv);
                float depth = max(_DepthRange,_FoamDepth) + 1;
                if (raw > 0 && raw < 1)
                {
                    float bed = LinearEyeDepth(raw,_ZBufferParams);
                    float slope = abs(_WorldSpaceCameraPos.y-i.world.y)/max(0.001,i.eye);
                    if (unity_OrthoParams.w > 0.5)
                    {
                        bed = LinearDepthToEyeDepth(raw);
                        slope = abs(UNITY_MATRIX_V[2].y);
                    }
                    depth = max(0,bed-i.eye)*slope;
                }
                half deep = smoothstep(0,max(_DepthRange,0.01),depth);
                half3 col = lerp(_Shallow.rgb,_Deep.rgb,deep)*illumination;
                half3 behind = SampleSceneColor(uv);
                col = lerp(behind*_Shallow.rgb,col,lerp(0.32h,1.0h,deep));
                float3 refl = reflect(-view,n);
                half3 sky = max(GlossyEnvironmentReflection(refl,i.world,0.14h,1.0h), SampleSH(refl));
                col = lerp(col,sky,0.67*Pow4(1-saturate(dot(n,view))));
                float glint = saturate(dot(n,SafeNormalize(view+sun.direction)));
                col += sun.color*(0.18*smoothstep(0.985,0.989,glint)+0.68*smoothstep(0.996,0.998,glint))*saturate(sun.direction.y*8);
                float d = depth/max(_FoamDepth,0.01);
                float phase = d*10 - t*1.6 + swell;
                float foamBand = smoothstep(0.62,0.92,cos(phase));
                col = lerp(col,_Foam.rgb*illumination,(1-smoothstep(0.05,1,d))*(0.25+0.70*foamBand));
                // Al recortar el plano aparece exactamente el cielo ya dibujado, también al anochecer.
                float end = max(0.1,min(_ProjectionParams.z*0.96,_FadeEnd));
                float horizon = smoothstep(clamp(_FadeStart,0,end*0.85),end,distance(i.world,_WorldSpaceCameraPos));
                return half4(MixFog(col,fog), (1-horizon)*smoothstep(0,0.08,depth));
            }
            ENDHLSL
        }
    }
}
