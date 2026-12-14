// LEGENDS ASCEND — anime skybox for Asteria (25-11-2026, user request). Presentation only.
// Clean three-stop gradient (ground / horizon / zenith), a crisp sun disc with soft halo that follows the scene's
// main directional light (URP global _MainLightPosition; _SunDirection is the fallback), and cel-shaded procedural
// clouds: hard-edged shapes, a lit side and a cool shadow side, and a warm rim toward the sun. Clouds drift slowly.
// All values are provisional art values, tuned from the material.
Shader "LegendsAscend/Sky Anime"
{
    Properties
    {
        [Header(Gradient)]
        _ZenithColor ("Zenith", Color) = (0.17, 0.42, 0.86, 1)
        _HorizonColor ("Horizon", Color) = (0.72, 0.87, 1.0, 1)
        _GroundColor ("Below horizon", Color) = (0.52, 0.60, 0.72, 1)
        _HorizonSharpness ("Horizon sharpness", Range(0.5, 8)) = 2.6
        _HorizonGlow ("Horizon glow", Range(0, 1)) = 0.35

        [Header(Sun)]
        _SunColor ("Sun color", Color) = (1.0, 0.95, 0.82, 1)
        _SunSize ("Sun disc size", Range(0.005, 0.12)) = 0.045
        _SunEdge ("Sun disc edge softness", Range(0.0005, 0.02)) = 0.003
        _SunHalo ("Sun halo strength", Range(0, 2)) = 0.6
        _SunHaloSize ("Sun halo size", Range(1, 64)) = 10
        _SunDirection ("Fallback sun direction (towards sun)", Vector) = (0.4, 0.5, -0.6, 0)

        [Header(Clouds)]
        _CloudColor ("Cloud lit", Color) = (1, 1, 1, 1)
        _CloudShadow ("Cloud shadow", Color) = (0.60, 0.69, 0.88, 1)
        _CloudRim ("Cloud rim (toward sun)", Color) = (1.0, 0.86, 0.62, 1)
        _CloudCoverage ("Coverage", Range(0, 1)) = 0.52
        _CloudEdge ("Edge softness (cel)", Range(0.002, 0.2)) = 0.012
        _CloudScale ("Scale", Range(0.1, 4)) = 1.4
        _CloudSpeed ("Drift speed", Range(0, 0.2)) = 0.012
        _CloudShadeOffset ("Shade offset", Range(0, 0.3)) = 0.08
        _CloudHeight ("Dome curvature", Range(0.05, 1)) = 0.25
        _CloudHorizonFade ("Horizon fade", Range(0.01, 0.5)) = 0.12

        [Header(Night and dusk (driven by AsteriaDayNight globals))]
        _NightZenith ("Night zenith", Color) = (0.025, 0.055, 0.17, 1)
        _NightHorizon ("Night horizon", Color) = (0.11, 0.19, 0.38, 1)
        _DuskHorizon ("Dusk horizon", Color) = (1.0, 0.56, 0.32, 1)
        _DuskZenith ("Dusk zenith", Color) = (0.30, 0.34, 0.66, 1)
        _MoonColor ("Moon", Color) = (0.93, 0.96, 1.0, 1)
        _MoonSize ("Moon disc size", Range(0.01, 0.15)) = 0.055
        _MoonHalo ("Moon halo", Range(0, 2)) = 0.55
        _StarDensity ("Star density", Range(0, 1)) = 0.6
        _StarBrightness ("Star brightness", Range(0, 4)) = 1.6

        _Exposure ("Exposure", Range(0.2, 2)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _ZenithColor, _HorizonColor, _GroundColor, _SunColor, _CloudColor, _CloudShadow, _CloudRim, _SunDirection;
            float _HorizonSharpness, _HorizonGlow, _SunSize, _SunEdge, _SunHalo, _SunHaloSize;
            float _CloudCoverage, _CloudEdge, _CloudScale, _CloudSpeed, _CloudShadeOffset, _CloudHeight, _CloudHorizonFade, _Exposure;
            float4 _NightZenith, _NightHorizon, _DuskHorizon, _DuskZenith, _MoonColor;
            float _MoonSize, _MoonHalo, _StarDensity, _StarBrightness;
            float4 _LA_SkyState;   // AsteriaDayNight: x noche 0..1, y atardecer 0..1, z segundos (tiempo de estrellas), w activo
            float4 _LA_MoonDir;    // xyz hacia la luna (luna llena: opuesta al sol)
            float4 _MainLightPosition;   // URP global: xyz = direction towards the main directional light

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }
            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 5; k++) { v += a * noise(p); p = p * 2.03 + float2(17.1, 9.2); a *= 0.5; }
                return v;
            }
            float cloudField(float2 uv)
            {   // big rounded masses + finer puffs on their edges
                float base = fbm(uv);
                float puff = fbm(uv * 2.7 + 31.0);
                return base * 0.78 + puff * 0.22;
            }

            float3 SunDir()
            {
                float3 d = _MainLightPosition.xyz;
                if (dot(d, d) < 1e-4) d = _SunDirection.xyz;
                return normalize(d);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float y = dir.y;

                // gradient: horizon band blends up to the zenith and down to the ground colour
                float up = pow(saturate(y), 1.0 / _HorizonSharpness);
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, up);
                float3 below = lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-y * 6.0));
                float3 col = y >= 0 ? sky : below;
                col += _HorizonColor.rgb * _HorizonGlow * exp(-abs(y) * 18.0);

                // sun: crisp disc + halo
                float night = _LA_SkyState.w > 0.5 ? _LA_SkyState.x : 0.0;
                float dusk = _LA_SkyState.w > 0.5 ? _LA_SkyState.y : 0.0;
                // Atardecer: horizonte cálido (más fuerte hacia el sol) y cénit malva; noche: azul profundo.
                float3 sunFlat = normalize(float3(_LA_MoonDir.x, 0, _LA_MoonDir.z) * -1 + 1e-4);
                float towardSun = saturate(dot(normalize(float3(dir.x, 0, dir.z) + 1e-4), sunFlat) * 0.5 + 0.5);
                float3 duskSky = lerp(lerp(_DuskHorizon.rgb, _HorizonColor.rgb * 0.8, 1 - towardSun), _DuskZenith.rgb, up);
                float3 nightSky = lerp(_NightHorizon.rgb, _NightZenith.rgb, up);
                float3 dayCol = col;
                col = lerp(col, duskSky + _DuskHorizon.rgb * 0.35 * exp(-abs(y) * 10.0) * towardSun, dusk);
                col = lerp(col, nightSky + _NightHorizon.rgb * 0.25 * exp(-abs(y) * 14.0), night);

                // Estrellas: rejilla en la esfera, parpadeo suave, solo de noche y sobre el horizonte.
                {
                    float3 sdir = dir * 180.0;
                    float3 cell = floor(sdir);
                    float h = frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                    float3 fp = frac(sdir) - 0.5;
                    float star = smoothstep(0.08, 0.0, length(fp)) * step(1.0 - _StarDensity * 0.06, h);
                    float tw = 0.65 + 0.35 * sin(_LA_SkyState.z * (1.5 + h * 3.0) + h * 40.0);
                    col += star * tw * _StarBrightness * night * smoothstep(0.02, 0.2, y) * lerp(float3(0.75,0.85,1), float3(1,0.95,0.8), h);
                }

                // Luna llena: disco nítido con mares suaves y halo frío.
                {
                    float3 md = normalize(_LA_MoonDir.xyz + float3(0, 1e-4, 0));
                    float cm = dot(dir, md);
                    float am = acos(clamp(cm, -1.0, 1.0));
                    float moonDisc = 1.0 - smoothstep(_MoonSize - 0.0025, _MoonSize + 0.0025, am);
                    float3 tangent = normalize(cross(md, float3(0, 1, 0.001)));
                    float3 bit = cross(tangent, md);
                    float2 mp = float2(dot(dir - md, tangent), dot(dir - md, bit)) / _MoonSize;
                    float maria = noise(mp * 3.1 + 7.0) * 0.6 + noise(mp * 7.3) * 0.4;
                    float3 moonCol = _MoonColor.rgb * lerp(1.0, 0.62, smoothstep(0.42, 0.72, maria)) * 1.25;
                    float moonHalo = pow(saturate(cm), 60.0) * _MoonHalo + pow(saturate(cm), 8.0) * _MoonHalo * 0.25;
                    col += _MoonColor.rgb * moonHalo * night * float3(0.55, 0.7, 1.0);
                    col = lerp(col, moonCol, moonDisc * night * step(0.0, y + 0.02));
                }

                float3 sd = SunDir();
                float cosA = dot(dir, sd);
                float ang = acos(clamp(cosA, -1.0, 1.0));
                float disc = 1.0 - smoothstep(_SunSize - _SunEdge, _SunSize + _SunEdge, ang);
                float halo = pow(saturate(cosA), _SunHaloSize) * _SunHalo;
                float sunVis = 1.0 - night;
                col += _SunColor.rgb * halo * sunVis * lerp(1.0, 1.6, dusk) * lerp(float3(1,1,1), float3(1,0.7,0.45), dusk);

                // clouds on a shallow dome above the horizon (computed without branching: fwidth needs uniform flow)
                {
                    float yc = max(y, 0.001);
                    float2 uv = dir.xz / (yc + _CloudHeight) * _CloudScale;
                    float2 drift = _Time.y * _CloudSpeed * float2(1.0, 0.35);
                    float n = cloudField(uv + drift);
                    // fewer clouds straight overhead, more toward the horizon (anime skies)
                    float cover = 1.0 - _CloudCoverage * lerp(1.0, 0.55, saturate(yc));
                    // crisp cel edge at any distance: softness measured in screen pixels
                    float w = max(fwidth(n) * 2.0, _CloudEdge * 2.5);
                    float mask = smoothstep(cover - w, cover + w, n);
                    // cel shading: thicker toward the sun = lit; the lower part of each cloud is in shadow
                    float2 toSun = normalize(sd.xz + 1e-4) * _CloudShadeOffset;
                    float ns = cloudField(uv + drift + toSun);
                    float nb = cloudField(uv * 0.9 + drift);   // sample higher in the sky: dense above = this part is in shadow
                    float shade = (n - ns) * 0.8 + (n - nb) * 1.3 - 0.005;
                    float ws = max(fwidth(shade) * 3.0, 0.035);
                    float lit = smoothstep(-ws, ws, shade);
                    float3 cloud = lerp(_CloudShadow.rgb, _CloudColor.rgb, lit);
                    // De noche las nubes son plateadas por la luna; al atardecer, doradas/rosadas.
                    float3 cloudDusk = lerp(_CloudShadow.rgb * float3(0.85, 0.7, 0.85), float3(1.0, 0.72, 0.55), lit);
                    float3 cloudNight = lerp(float3(0.05, 0.07, 0.15), float3(0.20, 0.26, 0.40), lit);
                    cloud = lerp(lerp(cloud, cloudDusk, dusk), cloudNight, night);
                    // thin warm rim only on the outer edge of clouds facing the sun
                    float edge = smoothstep(cover-w*1.8,cover+w*0.5,n) * (1.0-smoothstep(cover+w*0.5,cover+w*2.2,n));
                    float facing = pow(saturate(cosA), 4.0);
                    cloud = lerp(cloud, lerp(_CloudRim.rgb, float3(0.62, 0.72, 0.95), night), saturate(edge * facing) * lerp(0.7, 0.45, night));
                    mask *= smoothstep(0.0, _CloudHorizonFade, y);   // also 0 below the horizon
                    col = lerp(col, cloud, mask);
                    disc *= 1.0 - mask * 0.92;   // clouds pass in front of the sun
                }

                col = lerp(col, _SunColor.rgb * 1.6 * lerp(float3(1,1,1), float3(1,0.62,0.35), dusk), disc * sunVis);
                return fixed4(col * _Exposure, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
