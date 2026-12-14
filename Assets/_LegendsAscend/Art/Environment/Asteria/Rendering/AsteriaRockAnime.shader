Shader "LegendsAscend/Asteria Rock Anime"
{
    Properties
    {
        [MainTexture] _BaseMap("Roca", 2D) = "white" {}
        _Slate("Estratos interiores", 2D) = "gray" {}
        _CaveMap("Visibilidad R / interior G", 2D) = "red" {}
        _Ramp("Umbrales / suavidad / peso banda media", Vector) = (.25,.68,.10,.52)
        _ShadowTint("Sombra", Color) = (.42,.52,.72,1)
        _Moss("Musgo", Color) = (.40,.67,.21,1)
        _Rim("Intensidad del borde", Range(0,1)) = .12
        _Interior("Adaptacion interior", Range(0,1)) = 0
        _CaveDepth("Profundidad de cueva (oscuridad interior)", Range(0,1)) = 0.8
        [Header(Acabado anime)]
        _Stylize("Paleta anime de piedra", Range(0,1)) = .8
        _Exposure("Exposicion del atlas", Range(.5,2.5)) = 1
        _StoneDark("Piedra oscura", Color) = (.36,.37,.47,1)
        _StoneLight("Piedra clara", Color) = (.86,.80,.70,1)
        _Facet("Facetas talladas", Range(0,1)) = .3
        _Patch("Manchas de tono", Range(0,1)) = .5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _Ramp, _ShadowTint, _Moss;
            float _Rim, _Interior, _CaveDepth;
            float4 _StoneDark, _StoneLight;
            float _Stylize, _Exposure, _Facet, _Patch;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Slate); SAMPLER(sampler_Slate);
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_CaveMap); SAMPLER(sampler_CaveMap);
            struct Attributes {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half3 vertexLight : TEXCOORD3;
                half fog : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                Varyings o = (Varyings)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(a.pos);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(a.normal);
                o.uv = TRANSFORM_TEX(a.uv,_BaseMap);
                o.vertexLight = VertexLighting(o.world,o.normal);
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }
            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise2(float2 p)
            {
                float2 c = floor(p), f = frac(p); f = f*f*(3-2*f);
                return lerp(lerp(Hash2(c), Hash2(c+float2(1,0)), f.x), lerp(Hash2(c+float2(0,1)), Hash2(c+1), f.x), f.y);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normal);
                // Facetas talladas: mezcla de la normal suave con la de la cara (roca "cincelada" anime).
                float3 faceN = normalize(cross(ddy(i.world), ddx(i.world)));
                faceN *= sign(dot(faceN, n) + 1e-4);
                n = normalize(lerp(n, faceN, _Facet));
                half3 eye = GetWorldSpaceNormalizeViewDir(i.world);
                half2 baked = SAMPLE_TEXTURE2D(_CaveMap,sampler_CaveMap,i.uv).rg;
                half3 base = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                // Paleta anime: la luminancia del atlas (fotogrametría oscura y sucia de Tripo) se lleva a una
                // rampa de piedra limpia y común a todas las montañas; se conserva un poco del matiz original.
                half luma = dot(base, half3(.299,.587,.114));
                half texGreen = saturate((base.g - max(base.r, base.b)) * 9) * smoothstep(.25, .6, n.y);
                half3 chroma = base / max(luma, .03);
                half lx = saturate(luma * _Exposure);
                half3 stone = lerp(_StoneDark.rgb, _StoneLight.rgb, smoothstep(.06, .62, lx));
                stone *= lerp(half3(1,1,1), clamp(chroma, .6, 1.6), .22);
                float patch = Noise2(i.world.xz * .045) * .65 + Noise2(i.world.xz * .13 + 17) * .35;
                stone *= lerp(half3(.93,.97,1.06), half3(1.07,1.0,.90), patch) * (1 + (patch - .5) * .25 * _Patch);
                stone *= .92 + .16 * smoothstep(-20, 30, i.world.y - TransformObjectToWorld(float3(0,0,0)).y);   // cimas algo más claras
                half3 styled = lerp(base * _Exposure, stone, _Stylize);
                half moss = max(smoothstep(.58,.91,n.y + (base.g-.3)*.35), texGreen) * (1-baked.g);
                half3 mossCol = lerp(_Moss.rgb*(.55+base.g), _Moss.rgb * lerp(.72, 1.12, saturate(lx * 1.6)) * lerp(.9, 1.1, patch), _Stylize);
                base = lerp(styled, mossCol, moss * lerp(.78, .95, _Stylize));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half ndl = saturate(dot(n,sun.direction)) * sun.shadowAttenuation;
                float width = max(.001,_Ramp.z);
                half band = smoothstep(_Ramp.x-width,_Ramp.x+width,ndl)*_Ramp.w +
                            smoothstep(_Ramp.y-width,_Ramp.y+width,ndl)*(1-_Ramp.w);
                half ao = lerp(lerp(.35,.62,_Stylize),1,baked.r);   // con acabado anime la oclusión horneada pesa menos
                half3 sky = max(0,SampleSH(n)) * _ShadowTint.rgb;
                half3 reflection = .075 * GlossyEnvironmentReflection(reflect(-eye,n),i.world,.82,ao,GetNormalizedScreenSpaceUV(i.pos));
                // Sombra anime: tono azulado levantado (no negro); con _Stylize la cara en sombra conserva ~50 % de la luz.
                half3 shade = lerp(_ShadowTint.rgb*.25, lerp(_ShadowTint.rgb, 1, .35)*.9, _Stylize);
                half3 day = sky * lerp(1, 1.25, _Stylize) + sun.color * lerp(shade,1,band) * sun.distanceAttenuation;
                day += _Rim*pow(1-saturate(dot(n,eye)),3)*(.25+.75*ndl);
                half cover = smoothstep(.12,.88,baked.g);
                half3 fill = lerp(half3(.045,.065,.10),half3(.012,.023,.045),_Interior);
                fill += day * lerp(.035,.002,_Interior);
                fill *= lerp(1,.3,_CaveDepth);   // 07-12-2026: bocas y túneles más profundos
                base = lerp(base,max(base,half3(.10,.11,.13)),cover);
                // The tunnel uses the same atlas response at the entrance as the exterior.
                // Inside, continuous triplanar mineral strata bridge UV chart borders.
                half inside = saturate(_Interior) * smoothstep(.015,.65,baked.g);
                float relief = 0;
                if (inside > .001)
                {
                    // 11-12-2026: posición en ejes del MUNDO (relativa al origen del objeto). Antes era en ejes del objeto,
                    // pero los pesos usan la normal del mundo: con la roca rotada desde Blender (Z arriba) el suelo
                    // muestreaba un plano vertical y la textura salía estirada en vetas («texturas rotas» de las cuevas).
                    float3 p = i.world - TransformObjectToWorld(float3(0,0,0));
                    p *= .13;
                    // 11-12-2026: sin facetado dentro del túnel: el suelo son triángulos largos y finos y la normal de
                    // cara los pintaba como vetas radiales («texturas rotas»). Se usa la normal suave de la malla.
                    n = normalize(lerp(n, normalize(i.normal), inside));
                    half3 w = pow(abs(n),4);
                    w /= max(.001,dot(w,half3(1,1,1)));
                    half3 slate = SAMPLE_TEXTURE2D(_Slate,sampler_Slate,p.zy).rgb*w.x
                                + SAMPLE_TEXTURE2D(_Slate,sampler_Slate,p.xz).rgb*w.y
                                + SAMPLE_TEXTURE2D(_Slate,sampler_Slate,p.xy).rgb*w.z;
                    relief = dot(slate,half3(.25,.5,.25));
                    // 11-12-2026: el atlas también en triplanar dentro del túnel; con las UV de la malla el suelo
                    // salía estirado en vetas largas (las cartas UV del interior están deformadas).
                    float3 q = p * .55;
                    half3 atlas = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,q.zy).rgb*w.x
                                + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,q.xz).rgb*w.y
                                + SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,q.xy).rgb*w.z;
                    half3 mineral = slate*(.62 + .9*sqrt(saturate(atlas)));
                    float3 dx = ddx(i.world), dy = ddy(i.world);
                    float3 tx = cross(dy,n), ty = cross(n,dx);
                    float det = dot(tx,dx);
                    float3 slope = (ddx(relief)*tx + ddy(relief)*ty)*sign(det)/max(abs(det),1e-7);
                    n = normalize(n - inside*clamp(slope*.08,-.23,.23));
                    base = lerp(base,mineral,inside);
                    half facing = dot(n,normalize(half3(-.52,.73,-.45)))*.5+.5;
                    half steps = .18+.32*smoothstep(.28,.45,facing)+.51*smoothstep(.59,.76,facing);
                    // 07-12-2026: interior profundo; lo iluminan los cristales y las habilidades (luces adicionales).
                    fill = lerp(fill,half3(.113,.17,.265)*steps*lerp(1,.14,_CaveDepth),inside);
                    cover = lerp(cover,1,inside);
                }
                half3 light = lerp(day,fill,cover) + i.vertexLight;
                light += reflection * lerp(1,lerp(.08,.012,_Interior),cover);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.world;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                    #if USE_CLUSTER_LIGHT_LOOP
                    UNITY_LOOP for(uint lightIndex=0;lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);++lightIndex)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light l=GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
                        light+=l.color*saturate(dot(n,l.direction))*l.shadowAttenuation*(1-cover);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(GetAdditionalLightsCount())
                        Light l = GetAdditionalLight(lightIndex,i.world,half4(1,1,1,1));
                        half facingLight = saturate(dot(n,l.direction));
                        half localBand = .11 + .36*smoothstep(.12,.26,facingLight) + .59*smoothstep(.52,.72,facingLight);
                        half edge = smoothstep(.46,.88,1-abs(dot(n,eye))) * smoothstep(.12,.6,facingLight);
                        light += l.color * lerp(facingLight,localBand+.26*edge,inside) * (l.distanceAttenuation / (1 + inside*.54*l.distanceAttenuation)) * l.shadowAttenuation;
                    LIGHT_LOOP_END
                #endif
                // The colour atlas carries baked shadows. Preserve a small view-independent
                // blue floor on sheltered facets, including nearly black texels.
                half facing = saturate(dot(n,normalize(half3(-.42,.78,.45))) * .5 + .5);
                half3 bounce = half3(.008,.016,.033) * (.45 + facing) * (.7 + .3*ao);
                half3 rock = base*light*ao + cover*bounce*(1-.90*inside)*lerp(1,.4,_CaveDepth);
                // El interior de la cueva no lleva niebla de cerca (se ve oscuro), pero de lejos sí:
                // sin esto las bocas se ven como agujeros negros en el horizonte.
                half keepDark = cover * (1 - smoothstep(45, 120, distance(i.world, _WorldSpaceCameraPos)));
                return half4(lerp(MixFog(rock,i.fog),rock,keepDark),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
