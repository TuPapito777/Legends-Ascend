// Shared by the polar skybox and its aurora bake. Presentation only.
#ifndef HIELO_AURORA_INCLUDED
#define HIELO_AURORA_INCLUDED
            #include "UnityCG.cginc"
            float4 _Zenith, _Mid, _Horizon, _AuroraLow, _AuroraMid, _AuroraHigh, _MoonDir;
            float _AuroraPower, _AuroraSpeed;
            sampler2D _Noise;
            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p) { return tex2Dlod(_Noise, float4(p * (1.0 / 32.0), 0, 0)).r; }
            float fbm(float2 p) { return tex2Dlod(_Noise, float4(p * (1.0 / 32.0), 0, 0)).g; }
            // Seamless around the horizon: the noise tile is 32 units, so one full turn is exactly one tile.
            float cloudField(float3 dir, float t)
            {
                float u = atan2(dir.z, dir.x) * (32.0 / 6.2831853) + t;
                return tex2Dlod(_Noise, float4(float2(u * 1.0, dir.y * 38.0 + 7.0) * (1.0 / 32.0), 0, 0)).g;
            }

            // One curtain: a meandering ribbon on a horizontal plane, extruded upwards.
            float curtain(float2 p, float offset, float freq, float t)
            {
                float meander = (fbm(float2(p.x * freq + t * 0.35, offset)) - 0.47) * 3.4 + sin(p.x * freq * 2.3 + t + offset) * 0.22;
                float d = abs(p.y - offset - meander);
                float body = exp(-d * d * 22.0) + 0.16 * exp(-d * 3.2);
                float along = smoothstep(0.22, 0.65, noise(float2(p.x * 0.55 - t * 0.22 + offset * 3.1, offset)));
                return body * along;
            }

            float3 aurora(float3 dir)
            {
                if (dir.y < 0.015) return 0;
                float t = _Time.y * 0.07 * _AuroraSpeed;
                float3 sum = 0;
                const int STEPS = 26;
                float jitter = hash(dir.xz * 913.7);
                for (int k = 0; k < STEPS; k++)
                {
                    float h = (k + jitter) / (float)STEPS;
                    float2 p = dir.xz / (dir.y + 0.12) * (1.0 + h * 0.85);
                    float2 r = float2(p.x * 0.94 + p.y * 0.34, -p.x * 0.34 + p.y * 0.94);
                    float c = curtain(r, -1.5, 0.55, t) + curtain(r, 0.9, 0.42, -t * 0.8) * 0.85 + curtain(r, 3.2, 0.33, t * 0.6) * 0.7;
                    float rays = 0.45 + 0.85 * pow(noise(float2(r.x * 11.0 + noise(float2(r.x * 2.0, t * 2.0)) * 3.0, t * 3.0)), 2.0);
                    float prof = smoothstep(0.0, 0.05, h) * exp(-h * 2.6);
                    float3 col = lerp(_AuroraLow.rgb, _AuroraMid.rgb, smoothstep(0.08, 0.38, h));
                    col = lerp(col, _AuroraHigh.rgb, smoothstep(0.30, 0.75, h));
                    sum += col * c * rays * prof;
                }
                sum *= 6.0 / STEPS * _AuroraPower;
                return sum * smoothstep(0.015, 0.16, dir.y);
            }

            float stars(float3 dir, float scale, float density)
            {
                float3 s = dir * scale, cell = floor(s), f = frac(s) - 0.5;
                float h = frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                float tw = 0.65 + 0.35 * sin(_Time.y * (1 + h * 3) + h * 90);
                return smoothstep(0.16, 0.02, length(f)) * step(1 - density, h) * tw;
            }

            sampler2D _LA_AuroraBake;
            float _LA_AuroraBakeOn;
            // Aurora is smooth, so it is baked into a small (azimuth, sqrt(elevation)) texture at ~24 Hz by HieloAuroraBake.
            float2 BakeUV(float3 dir) { return float2(atan2(dir.z, dir.x) * (0.5 / 3.14159265) + 0.5, sqrt(saturate(dir.y))); }
            float3 BakeDir(float2 uv)
            {
                float ang = (uv.x - 0.5) * 6.2831853, y = uv.y * uv.y, r = sqrt(max(0.0, 1.0 - y * y));
                return float3(cos(ang) * r, y, sin(ang) * r);
            }

#endif
