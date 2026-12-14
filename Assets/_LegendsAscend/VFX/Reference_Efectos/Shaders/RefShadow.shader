// Ink shadow silhouette (dash ghosts / teleport). Black body, ragged dissolving edge that eats inward with _Fade,
// faint cold rim on the burning edge. Alpha blended; works on baked skinned meshes.
Shader "LegendsAscend/ReferenceEfectos/Shadow"
{
    Properties
    {
        _Ink("Ink", Color) = (0.008,0.004,0.012,0.92)
        [HDR]_Edge("Burning edge (HDR)", Color) = (0.7,0.04,1.7,1)
        _Fade("Fade (1 = solid)", Range(0,1)) = 1
        _NoiseScale("Noise scale", Float) = 3.2
        _Stretch("Smear direction (xyz) amount (w)", Vector) = (0,0,0,0)
        _Seed("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Ink, _Edge; float _Fade, _NoiseScale, _Seed; float4 _Stretch;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; };
            V Vert(A v)
            {
                V o; float3 w = TransformObjectToWorld(v.positionOS.xyz); float3 n = TransformObjectToWorldNormal(v.normalOS);
                // smear: vertices facing away from the motion trail behind (ink drag)
                float back = saturate(-dot(n, normalize(_Stretch.xyz + 1e-5)));
                w -= _Stretch.xyz * back * _Stretch.w;
                o.w = w; o.n = n; o.positionCS = TransformWorldToHClip(w); return o;
            }
            float H3(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            float N3(float3 p) { float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(H3(i), H3(i + float3(1,0,0)), f.x), lerp(H3(i + float3(0,1,0)), H3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(H3(i + float3(0,0,1)), H3(i + float3(1,0,1)), f.x), lerp(H3(i + float3(0,1,1)), H3(i + 1), f.x), f.y), f.z); }
            half4 Frag(V i) : SV_Target
            {
                float3 q = i.w * _NoiseScale + _Seed * 3.17 + float3(0, _Time.y * 1.3, 0);
                float n = N3(q) * 0.6 + N3(q * 2.3) * 0.3 + N3(q * 5.1) * 0.1;
                float view = saturate(abs(dot(normalize(i.n), GetWorldSpaceNormalizeViewDir(i.w))));
                float th = 1 - _Fade;                       // dissolve threshold
                float m = smoothstep(th, th + 0.06, n);
                float edge = smoothstep(th + 0.14, th, n) * m; // thin band at the dissolve front
                float rim = pow(1 - view, 3);
                half3 c = _Ink.rgb + _Edge.rgb * (edge * 1.5 + rim * 0.35 * _Fade);
                float a = _Ink.a * m * lerp(0.75, 1, view) + edge * 0.5;
                return half4(c, saturate(a));
            }
            ENDHLSL
        }
    }
}
