// LEGENDS ASCEND — dragon charge scales. Drawn over the dark scales of the template.
// _MainTex (linear): R cell mask, G global progress p (left -> right over the 10 scales), B local u inside the scale.
// A scale lights where p < _Charge (soft front: partial lighting of a scale). Premultiplied output.
Shader "LegendsAscend/UI/HUDDragonScales"
{
    Properties
    {
        [PerRendererData] _MainTex ("Scales map", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Charge ("Charge", Range(0,1)) = 0
        _Activation ("Activation burst", Range(0,1)) = 0
        _Full ("Full state", Range(0,1)) = 0
        [HDR] _ColorDim ("Dim", Color) = (0.12,0.015,0.24,1)
        [HDR] _ColorLit ("Lit", Color) = (0.55,0.08,1,1)
        [HDR] _ColorHot ("Hot", Color) = (1.5,0.65,2,1)
        _Speed ("Speed", Float) = 1
        _Intensity ("Intensity", Float) = 1
        [NoScaleOffset] _DetailTex ("Template (frame art)", 2D) = "black" {}
        _DetailRect ("Scales rect in the template UV (x, y, w, h)", Vector) = (0,0,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            sampler2D _MainTex, _DetailTex; float4 _ClipRect, _DetailRect; fixed4 _Color;
            half _Charge, _Activation, _Full, _Speed, _Intensity;
            half4 _ColorDim, _ColorLit, _ColorHot;

            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = v.vertex; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color * _Color;
                return o;
            }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }
            float fbm(float2 p) { return vnoise(p) * 0.55 + vnoise(p * 2.07 + 5.2) * 0.3 + vnoise(p * 4.3 + 1.3) * 0.15; }

            fixed4 frag(v2f i) : SV_Target
            {
                half4 m = tex2D(_MainTex, i.uv);
                half cell = m.r, p = m.g, u = m.b;
                float t = _Time.y * _Speed;
                float2 q = float2(i.uv.x * 10.0, i.uv.y * 1.0);          // ~1 unit per scale

                // lit region with a soft front (partial lighting of the scale being filled)
                // standard edge order only (smoothstep with min > max is undefined in HLSL and broke the 40 % state)
                float lit = (1.0 - smoothstep(_Charge - 0.004, _Charge + 0.012, p)) * step(0.001, _Charge);
                // the front itself glows hotter while charging
                float frontGlow = exp(-abs(p - _Charge) * 220.0) * step(0.001, _Charge) * step(_Charge, 0.999);

                // inner lightning veins (domain warped noise -> thin ridges)
                float w = fbm(q * float2(1.3, 2.5) + float2(-t * 0.35, t * 0.2));
                float n = fbm(q * float2(2.4, 4.5) + w * 1.8 + float2(-t * 0.6, 0));
                float veins = pow(saturate(1.0 - abs(n - 0.5) * 7.0), 6.0);   // thin lightning ridges
                // energy current flowing along the tail through the active scales
                float flow = 0.5 + 0.5 * sin((p * 10.0 - t * 1.6) * 6.2831 * 0.5);
                flow = pow(flow, 3.0);
                // rim: cell edge (mask gradient) and local u shaping -> lighter centre, bright border
                float rim = saturate((1.0 - cell) * 3.0) * cell * 4.0;
                float centre = saturate(1.0 - abs(u - 0.5) * 1.6);

                // saturated violet body (darker toward the edges), white-hot only on the lightning veins
                half3 col = lerp(_ColorDim.rgb, _ColorLit.rgb, 0.35 + 0.65 * centre) * (0.75 + 0.5 * n);
                col += _ColorLit.rgb * flow * 0.3 + _ColorLit.rgb * rim * 0.2;
                col += _ColorHot.rgb * veins * 1.25;
                // full state: slow pulse; activation: a bright wave running left -> right, saturating the tail
                float pulse = 0.5 + 0.5 * sin(t * 2.6 - p * 4.0);
                col *= 1.0 + _Full * (0.25 + 0.35 * pulse);
                float wave = exp(-abs(p - frac(t * 0.9)) * 14.0);
                col += _ColorHot.rgb * _Activation * (0.6 + 0.9 * wave);
                col *= _Intensity;

                // keep the template visible: the energy sits INSIDE each scale (inset mask, rims and spines untouched) and is
                // modulated by the scale's own shading from the template art
                half3 art = tex2D(_DetailTex, _DetailRect.xy + i.uv * _DetailRect.zw).rgb;
                half artL = sqrt(dot(art, half3(0.3, 0.5, 0.2)));               // perceptual (the art is sampled linear)
                half insideM = smoothstep(0.55, 0.95, cell);               // inset: the cell border stays the original art
                half border = smoothstep(0.25, 0.55, cell) * (1.0 - smoothstep(0.6, 0.9, cell));   // thin luminous edge
                col *= 0.3 + 3.0 * artL;                                   // the scale texture shows through the energy
                half a = i.color.a;
                half litA = lit * insideM * a;
                half3 rgb = col * litA * 0.85
                          + _ColorLit.rgb * border * lit * a * (1.3 + 0.7 * _Full) * _Intensity   // glowing outline of lit scales
                          + _ColorLit.rgb * frontGlow * insideM * a * 0.7 * _Intensity;
                half outA = litA * 0.55;                                  // partial cover: the dark scale art is still read
                #ifdef UNITY_UI_CLIP_RECT
                half clipA = UnityGet2DClipping(i.world.xy, _ClipRect); rgb *= clipA; outA *= clipA;
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(max(outA, dot(rgb, 1)) - 0.001);
                #endif
                return fixed4(rgb, outA);   // premultiplied (rgb already weighted)
            }
            ENDCG
        }
    }
}
