// Energy body (03-12-2026): the character turned into living energy, as in the "efectos" reference (C blinks, Z
// teleport). Saturated violet fill with flowing brighter streaks, pale-violet rim, sparkling cells, and a noisy
// dissolve front that burns bright while the energy gives way to the real body (materialize) or evaporates (ghost).
// Premultiplied alpha: _Solid makes the fill opaque enough to replace the body; the glow is added on top.
// Works on baked skinned meshes (RefEnergyBody). Loaded from Resources: no scene/asset reference needed.
Shader "LegendsAscend/ReferenceEfectos/EnergyBody"
{
    Properties
    {
        [HDR]_Tint("Fill (HDR)", Color) = (1.6,0.22,3.6,1)
        [HDR]_Core("Rim / streaks (HDR)", Color) = (5.5,3.6,8,1)
        [HDR]_Edge("Dissolve edge (HDR)", Color) = (7,4.5,10,1)
        _Fade("Fade (overall)", Range(0,1)) = 1
        _Solid("Solid fill", Range(0,1)) = 0.85
        _Dissolve("Dissolve (0 = whole)", Range(0,1)) = 0
        _NoiseScale("Noise scale", Float) = 4.5
        _Flow("Flow speed (up)", Float) = 2.2
        _Inflate("Inflate (m)", Float) = 0.008
        _Stretch("Smear direction (xyz) amount (w)", Vector) = (0,0,0,0)
        _Seed("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _Core, _Edge;
                float _Fade, _Solid, _Dissolve, _NoiseScale, _Flow, _Inflate, _Seed;
                float4 _Stretch;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float back : TEXCOORD2; };
            V Vert(A v)
            {
                V o;
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                float3 w = TransformObjectToWorld(v.positionOS.xyz) + n * _Inflate;   // sits just over the real body (no z-fight)
                // smear: the side facing away from the motion is dragged behind (speed streak of the reference)
                float back = saturate(-dot(n, normalize(_Stretch.xyz + 1e-5)));
                w -= _Stretch.xyz * back * _Stretch.w;
                o.w = w; o.n = n; o.back = back * saturate(_Stretch.w * 2); o.positionCS = TransformWorldToHClip(w); return o;
            }
            float H3(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            float N3(float3 p) { float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(H3(i), H3(i + float3(1,0,0)), f.x), lerp(H3(i + float3(0,1,0)), H3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(H3(i + float3(0,0,1)), H3(i + float3(1,0,1)), f.x), lerp(H3(i + float3(0,1,1)), H3(i + 1), f.x), f.y), f.z); }
            half4 Frag(V i) : SV_Target
            {
                float3 nrm = normalize(i.n);
                float view = saturate(abs(dot(nrm, GetWorldSpaceNormalizeViewDir(i.w))));
                float rim = pow(1 - view, 2.2);
                // flowing energy: two noise octaves sliding upward at different speeds -> streaks
                float3 q = i.w * _NoiseScale + _Seed * 3.17;
                float t = _Time.y * _Flow;
                float flow = N3(q * float3(1, .45, 1) - float3(0, t, 0)) * .65 + N3(q * 2.6 - float3(0, t * 1.7, 0)) * .35;
                float streak = smoothstep(.55, .9, flow);
                // sparkling cells (the bright specks of the reference body)
                float cell = H3(floor(i.w * 22 + _Seed * 7 + float3(0, floor(_Time.y * 14), 0)));
                float spark = step(.965, cell);
                // dissolve: noise front eating the energy (ghost evaporating / energy leaving the real body)
                float dn = N3(i.w * 3.1 + _Seed * 1.9 + float3(0, -_Time.y * .8, 0)) * .7 + N3(i.w * 7.3) * .3;
                float th = _Dissolve * 1.08;
                float m = smoothstep(th, th + .05, dn);
                float edge = (1 - smoothstep(th + .05, th + .16, dn)) * m * step(.001, _Dissolve);
                half3 fill = _Tint.rgb * (.55 + .75 * flow) + _Core.rgb * (streak * .35 + spark * .9);
                half3 glow = _Core.rgb * (rim * 1.1 + i.back * .6) + _Edge.rgb * edge * 1.6;
                float solid = _Solid * m * lerp(.8, 1, view);
                half3 c = (fill * solid + glow * m) * _Fade;
                return half4(c, saturate(solid * _Fade));
            }
            ENDHLSL
        }
    }
}
