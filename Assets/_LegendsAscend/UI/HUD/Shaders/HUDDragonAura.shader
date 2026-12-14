// LEGENDS ASCEND — aura of the dragon charge, drawn BEHIND the HUD frame (additive backlight: the opaque frame hides it
// where the art is, so it only shows as a glow around the silhouette, never as a haze over the HUD).
// _MainTex = HUD_Dragon_Glow (linear): B dragon body, A wide halo around the whole silhouette.
Shader "LegendsAscend/UI/HUDDragonAura"
{
    Properties
    {
        [PerRendererData] _MainTex ("Glow map", 2D) = "black" {}
        _Glow ("Glow (charge)", Range(0,1)) = 0
        _Pulse ("Pulse (100 %)", Range(0,1)) = 0
        [HDR] _Color ("Aura color", Color) = (0.55,0.12,1.5,1)
        _Speed ("Speed", Float) = 1
        _Intensity ("Intensity", Float) = 1

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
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
            half _Glow, _Pulse, _Speed, _Intensity; half4 _Color;

            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = v.vertex; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half4 m = tex2D(_MainTex, i.uv);
                float t = _Time.y * _Speed;
                float breathe = 0.75 + 0.25 * sin(t * 2.0);
                // a slow light wave travelling along the HUD (left -> right) at full charge
                float wave = pow(0.5 + 0.5 * sin(i.uv.x * 6.2831 * 1.5 - t * 2.2), 4.0);
                half halo = m.a;
                half dragonHalo = m.a * saturate(m.b * 1.5 + 0.25);          // stronger around the dragon itself
                half k = 0.18 * _Glow * _Glow + _Pulse * (0.45 * breathe + 0.25 * wave);
                half3 rgb = _Color.rgb * (halo * 0.55 + dragonHalo * 0.6) * k;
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
