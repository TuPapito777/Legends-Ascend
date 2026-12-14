// LEGENDS ASCEND — additive glow over the dragon (fake bloom: the Overlay canvas gets no post-processing).
// _MainTex (linear, same framing as the template): R violet veins/edges, G eyes, B body (pulse region).
Shader "LegendsAscend/UI/HUDDragonGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Glow map", 2D) = "black" {}
        _Glow ("Glow", Range(0,1)) = 0
        _EyeGlow ("Eye glow", Range(0,1)) = 0
        _Pulse ("Pulse", Range(0,1)) = 0
        [HDR] _Color ("Color", Color) = (0.55,0.12,1.5,1)
        [HDR] _EyeColor ("Eye color", Color) = (1.25,0.55,2,1)
        _Speed ("Speed", Float) = 1
        _Intensity ("Intensity", Float) = 1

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
        Blend One One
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

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            sampler2D _MainTex; float4 _ClipRect;
            half _Glow, _EyeGlow, _Pulse, _Speed, _Intensity;
            half4 _Color, _EyeColor;

            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = v.vertex; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color;
                return o;
            }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // FRONT layer: only fine details ON the art (veins). The aura / backlight
                // lives in HUDDragonAura, behind the frame.
                half4 m4 = tex2D(_MainTex, i.uv);
                half3 m = m4.rgb;
                float t = _Time.y * _Speed;
                float2 q = i.uv * float2(30.0, 10.0);
                // veins flicker softly (never strobing)
                float flick = 0.75 + 0.25 * vnoise(q * 0.6 + float2(t * 0.8, -t * 0.5));
                float veins = m.r * flick * (0.12 + 0.6 * _Glow);

                half3 rgb = _Color.rgb * veins * (0.9 + 0.4 * _Pulse);   // eye glow removed at the user's request (misplaced); _EyeGlow stays unused
                rgb *= _Intensity * i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                rgb *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return fixed4(rgb, 0);
            }
            ENDCG
        }
    }
}
