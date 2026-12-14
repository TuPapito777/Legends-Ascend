// Small-river water for Asteria's exterior (URP, forward). Procedural ripples flowing along the strip UV.u
// (metres along the river), sky reflection, sun specular and soft banks via UV.v. No textures, no depth texture.
Shader "LegendsAscend/Asteria Water"
{
    Properties
    {
        _ShallowColor ("Color orilla", Color) = (0.24, 0.42, 0.38, 0.45)
        _DeepColor ("Color centro", Color) = (0.07, 0.22, 0.25, 0.82)
        _FlowSpeed ("Velocidad de corriente", Float) = 0.45
        _RippleScale ("Escala de ondas", Float) = 0.8
        _RippleStrength ("Intensidad de ondas", Range(0, 1)) = 0.45
        _Gloss ("Brillo especular", Range(8, 512)) = 180
        _FresnelPower ("Fresnel", Range(1, 8)) = 4
        _EdgeFade ("Desvanecido de orilla (UV.v)", Range(0.01, 0.5)) = 0.18
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _FlowSpeed;
                float _RippleScale;
                float _RippleStrength;
                float _Gloss;
                float _FresnelPower;
                float _EdgeFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            // Ripple height in river space: x along the flow (moves with time), y across.
            float Ripples(float2 q, float t)
            {
                return Noise(float2(q.x - t * 2.0, q.y)) * 0.55
                     + Noise(float2(q.x * 2.1 - t * 3.3 + 4.7, q.y * 2.3 + 1.9)) * 0.3
                     + Noise(float2(q.x * 4.3 - t * 4.9 - 2.1, q.y * 4.1 - 3.3)) * 0.15;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _FlowSpeed;
                float2 q = float2(i.uv.x * _RippleScale, i.uv.y * 6.0);
                const float e = 0.06;
                float h = Ripples(q, t);
                float hx = Ripples(q + float2(e, 0), t);
                float hy = Ripples(q + float2(0, e), t);
                // Tangent-space slope mapped to world space using screen-space derivatives of the strip.
                float3 dpdx = ddx(i.positionWS), dpdy = ddy(i.positionWS);
                float2 duvdx = ddx(i.uv), duvdy = ddy(i.uv);
                float det = duvdx.x * duvdy.y - duvdx.y * duvdy.x;
                float3 tangentU = normalize((dpdx * duvdy.y - dpdy * duvdx.y) * sign(det) + 1e-5);
                tangentU.y = 0.0;
                tangentU = normalize(tangentU + float3(1e-4, 0, 0));
                float3 tangentV = normalize(cross(float3(0, 1, 0), tangentU));
                float s = _RippleStrength * 0.6;
                float3 n = normalize(float3(0, 1, 0) - tangentU * ((hx - h) / e) * s - tangentV * ((hy - h) / e) * s * 0.5);

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light mainLight = GetMainLight();
                float3 halfDir = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(n, halfDir)), _Gloss) * 2.0;
                float fresnel = pow(1.0 - saturate(dot(n, viewDir)), _FresnelPower);

                float across = saturate(min(i.uv.y, 1.0 - i.uv.y) / _EdgeFade);
                half4 water = lerp(_ShallowColor, _DeepColor, across);
                float3 ambient = SampleSH(n);
                float3 reflection = GlossyEnvironmentReflection(reflect(-viewDir, n), 0.06h, 1.0h);
                float3 color = water.rgb * (mainLight.color * (0.35 + 0.4 * saturate(dot(n, mainLight.direction))) + ambient * 0.6)
                             + reflection * fresnel * 0.75 + spec * mainLight.color;
                float alpha = saturate(water.a * across + fresnel * 0.35 + spec) * smoothstep(0.0, 0.08, min(i.uv.y, 1.0 - i.uv.y));
                color = MixFog(color, i.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
