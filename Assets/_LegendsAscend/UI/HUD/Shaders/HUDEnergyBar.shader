// LEGENDS ASCEND — HP / MP energy bar (uGUI, Screen Space Overlay, URP). Procedural flowing energy inside the bar
// interior mask (_MainTex alpha; UV x = along the bar). _Electric 0 = red plasma, 1 = blue electric mana.
// Never draws outside the mask. Animated with _Time (works in Game View / Play Mode).
Shader "LegendsAscend/UI/HUDEnergyBar"
{
    Properties
    {
        [PerRendererData] _MainTex ("Interior mask", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Fill ("Fill", Range(0,1)) = 1
        _Trail ("Damage trail", Range(0,1)) = 1
        _Heal ("Heal sweep", Range(0,1)) = 0
        _Flash ("Hit flash", Range(0,1)) = 0
        [HDR] _ColorDeep ("Deep", Color) = (0.12,0.003,0.012,1)
        [HDR] _ColorMid ("Mid", Color) = (0.8,0.025,0.065,1)
        [HDR] _ColorBright ("Bright", Color) = (1.8,0.45,0.55,1)
        _Speed ("Speed", Float) = 1
        _Intensity ("Intensity", Float) = 1
        _Waves ("Waves", Float) = 3
        _Electric ("Electric (0 plasma, 1 mana)", Range(0,1)) = 0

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

            sampler2D _MainTex; fixed4 _TextureSampleAdd; float4 _ClipRect; fixed4 _Color;
            half _Fill, _Trail, _Heal, _Flash, _Speed, _Intensity, _Waves, _Electric;
            half4 _ColorDeep, _ColorMid, _ColorBright;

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
            float fbm(float2 p) { return vnoise(p) * 0.55 + vnoise(p * 2.03 + 7.1) * 0.3 + vnoise(p * 4.1 + 3.7) * 0.15; }

            // thin luminous filament around y = c (width w): sharp core + short halo (exponential: no wide tails that wash
            // the whole bar out)
            float filament(float y, float c, float w) { float d = abs(y - c); return exp(-d / w) + 0.3 * exp(-d / (w * 4.0)); }

            fixed4 frag(v2f i) : SV_Target
            {
                half mask = (tex2D(_MainTex, i.uv) + _TextureSampleAdd).a * i.color.a;
                float x = i.uv.x, y = i.uv.y;
                float t = _Time.y * _Speed;
                const float aspect = 13.0;                                // bar length / height (keeps the noise round)
                float2 p = float2(x * aspect, y);

                // domain-warped plasma body
                float warp = fbm(float2(p.x * 0.9 - t * 0.6, y * 2.0 + t * 0.15));
                float body = fbm(float2(p.x * 1.6 - t * 1.1, y * 3.0 + warp * 1.5));
                // vertical profile: brighter core, darker edges
                float core = 1.0 - abs(y - 0.5) * 2.0; core = saturate(core);

                // interlaced sinusoidal filaments travelling along the bar
                float k = _Waves * 6.2831;
                float wob = (fbm(float2(p.x * 0.7 + t * 0.3, 3.3)) - 0.5) * 0.25;
                float c1 = 0.5 + 0.28 * sin(x * k - t * 2.2) + wob;
                float c2 = 0.5 + 0.24 * sin(x * k * 0.73 + t * 1.7 + 1.9) - wob;
                float c3 = 0.5 + 0.18 * sin(x * k * 1.37 - t * 2.9 + 4.0);
                float wPlasma = 0.022, wElec = 0.012;
                float wF = lerp(wPlasma, wElec, _Electric);
                // electric mana: jagged filaments (high-frequency jitter), flickering
                float jag = (vnoise(float2(p.x * 9.0 - t * 14.0, 1.7)) - 0.5) * 0.12 * _Electric;
                float fil = filament(y, c1 + jag, wF) + filament(y, c2 - jag, wF) * 0.75 + filament(y, c3 + jag * 0.5, wF * 0.8) * 0.45;
                fil = saturate(fil * 0.7);
                float flicker = lerp(1.0, 0.7 + 0.3 * vnoise(float2(t * 9.0, x * 3.0)), _Electric);

                // sparks / motes drifting with the flow
                float2 sp = float2(p.x * 2.2 - t * 1.6, y * 4.0);
                float2 cell = floor(sp); float2 fr = frac(sp) - 0.5;
                float h = hash(cell);
                float2 off = float2(hash(cell + 3.1), hash(cell + 7.7)) - 0.5;
                float spark = (1.0 - smoothstep(0.0, 0.09, length(fr - off * 0.6))) * step(0.72 - 0.25 * _Electric, h);
                spark *= 0.6 + 0.4 * sin(t * 8.0 + h * 40.0);

                // colour: deep at the edges, saturated mid colour in the centre band, bright only on filaments / sparks
                float band = smoothstep(0.0, 0.85, core);
                float energy = saturate(band * (0.55 + 0.6 * body));
                half3 col = lerp(_ColorDeep.rgb, _ColorMid.rgb, energy);
                col += _ColorMid.rgb * fil * 0.6;                                          // coloured halo of the filaments
                col += _ColorBright.rgb * (fil * fil * flicker * 0.85 + spark * 0.9);       // white-hot cores only
                col *= 0.55 + 0.45 * smoothstep(0.0, 0.45, core);                          // dark rim inside the frame
                col *= _Intensity;

                // fill front: soft bright edge, never a hard cut
                float front = 1.0 - smoothstep(_Fill - 0.004, _Fill + 0.004, x);     // 1 inside the fill (standard edge order)
                float edge = exp(-abs(x - _Fill) * 90.0) * step(0.001, _Fill) * step(_Fill, 0.999);
                // (no white damage band and no hit flash: removed at the user's request; the fill just eases down)
                // _Trail and _Flash stay as unused properties so the C# contract does not change
                // heal sweep: a band running left -> right over the filled part
                float sweepX = 1.0 - _Heal;                                        // 0 -> 1 as _Heal goes 1 -> 0
                float sweep = exp(-abs(x - sweepX * _Fill) * 30.0) * step(0.001, _Heal) * front;

                half3 empty = _ColorDeep.rgb * 0.18;
                half emptyA = 0.85;
                half3 rgb = lerp(empty, col, front);
                rgb += lerp(_ColorMid.rgb, _ColorBright.rgb, 0.5) * edge * 0.7 * _Intensity;
                rgb += _ColorBright.rgb * sweep * 0.8;
                half a = lerp(emptyA, 1.0, front) * mask;

                #ifdef UNITY_UI_CLIP_RECT
                a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(a - 0.001);
                #endif
                return fixed4(rgb * a, a);   // premultiplied
            }
            ENDCG
        }
    }
}
