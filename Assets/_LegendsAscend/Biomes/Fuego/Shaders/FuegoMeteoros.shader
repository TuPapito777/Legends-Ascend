// LEGENDS ASCEND — GPU meteor shower. Every meteor is a fixed set of quads; the vertex shader replays its whole life
// (streak, head, then the explosion: flash, fireball, shock ring, smoke column and flying sparks) from the clock, so
// there is no CPU work. Impacts land close to the play area and read the ground height from a baked texture.
// Additive. Presentation only.
Shader "LegendsAscend/Fuego/Meteoros"
{
    Properties
    {
        [NoScaleOffset] _Heights ("Ground heights (metres)", 2D) = "black" {}
        _MapSize ("Map size", Float) = 1400
        _Center ("Impact box (centre x, centre z, half x, half z)", Vector) = (0, -20, 320, 230)
        _Scale ("Size scale", Float) = 1
        _TimeOffset ("Time offset (testing)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+60" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Heights); SAMPLER(sampler_Heights);
            CBUFFER_START(UnityPerMaterial)
            float4 _Center;
            float _MapSize, _Scale, _TimeOffset;
            CBUFFER_END
            // POSITION = meteor seed (3 randoms), uv0 = quad corner, uv1 = (kind, phase 0..1)
            // kinds: 0 streak, 1 head, 2 flash, 3 ring, 4 smoke, 5 fireball, 6.. sparks
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float2 k : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 d : TEXCOORD1; };

            float Hash(float x) { return frac(sin(x * 127.1 + 311.7) * 43758.5453); }

            V vert(A a)
            {
                V o; o.uv = a.uv; o.d = 0; o.pos = float4(2, 2, 2, 1);
                int kind = (int)(a.k.x + 0.5);
                float seed = a.p.x * 91.7 + a.p.y * 17.3 + a.p.z * 53.1;
                float cycle = lerp(9.0, 19.0, a.p.z);
                float tt = _Time.y + _TimeOffset + a.k.y * cycle;
                float n = floor(tt / cycle), ph = tt - n * cycle;
                float s = seed + n * 7.77;
                float tx = _Center.x + (Hash(s + 1.0) - 0.5) * 2 * _Center.z;
                float tz = _Center.y + (Hash(s + 2.0) - 0.5) * 2 * _Center.w;
                float2 huv = float2(tx, tz) / _MapSize + 0.5;
                float ground = max(SAMPLE_TEXTURE2D_LOD(_Heights, sampler_Heights, huv, 0).r, 0.0);
                float3 target = float3(tx, ground, tz);
                float dur = lerp(1.7, 2.8, Hash(s + 3.0));
                // Meteors come from the north (over the volcanoes) and fall toward the south.
                float az = lerp(0.12, 0.88, Hash(s + 4.0)) * 3.14159265;
                float Lh = lerp(380.0, 720.0, Hash(s + 5.0));
                float H = Lh * tan(radians(lerp(28.0, 52.0, Hash(s + 6.0))));
                float3 start = target + float3(cos(az) * Lh, H, sin(az) * Lh);
                float3 view = _WorldSpaceCameraPos;
                float sz = _Scale;
                float u = ph / dur;
                float te = ph - dur;                       // seconds since impact
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 w = target;

                if (kind <= 1)               // streak (0) and head glow (1)
                {
                    if (u > 1.0) return o;
                    float3 head = lerp(start, target, u);
                    float3 tail = lerp(start, target, max(u - 0.29, 0.0));
                    float3 axis = normalize(head - tail + 1e-4);
                    float3 side = normalize(cross(axis, normalize(head - view)));
                    if (kind == 0)
                    {
                        w = lerp(tail, head, a.uv.x) + side * (a.uv.y - 0.5) * lerp(2.0, 18.0, a.uv.x) * sz;
                        o.d = float4(a.uv.x, 1, s.x * 17.0, 0);
                    }
                    else
                    {
                        w = head + (right * (a.uv.x - 0.5) + up * (a.uv.y - 0.5)) * 30.0 * sz;
                        o.d = float4(1, 1, 0, 1);
                    }
                    o.d.y = saturate(u * 12) * saturate((1 - u) * 14 + 0.25);
                }
                else if (kind == 2)          // flash: brief white-yellow burst
                {
                    float k = te / 0.5;
                    if (k < 0.0 || k > 1.0) return o;
                    float size = lerp(14.0, 70.0, sqrt(k)) * sz;
                    w = target + float3(0, size * 0.2, 0) + (right * (a.uv.x - 0.5) + up * (a.uv.y - 0.5)) * size;
                    o.d = float4(k, pow(1 - k, 1.8), 0, 2);
                }
                else if (kind == 3)          // shock ring plus a glowing pool lying on the ground
                {
                    float k = te / 1.5;
                    if (k < 0.0 || k > 1.0) return o;
                    float size = lerp(20.0, 260.0, pow(k, 0.5)) * sz;
                    w = target + float3((a.uv.x - 0.5) * size, 1.2, (a.uv.y - 0.5) * size);
                    o.d = float4(k, pow(1 - k, 1.2), 0, 3);
                }
                else if (kind == 4)          // smoke column that rises and fades
                {
                    float k = te / 4.5;
                    if (k < 0.0 || k > 1.0) return o;
                    float height = lerp(18.0, 190.0, pow(k, 0.5)) * sz;
                    float3 flat = normalize(float3(view.x - target.x, 0, view.z - target.z) + 1e-4);
                    float3 sideC = float3(-flat.z, 0, flat.x);
                    w = target + sideC * (a.uv.x - 0.5) * lerp(26.0, 44.0, a.uv.y) * sz + float3(0, a.uv.y * height, 0);
                    o.d = float4(a.uv.y, pow(1 - k, 1.1) * smoothstep(0.0, 0.08, k) * 0.7, 0, 4);
                }
                else if (kind == 5)          // fireball: expands fast, cools and fades
                {
                    float k = te / 1.8;
                    if (k < 0.0 || k > 1.0) return o;
                    float size = lerp(16.0, 80.0, pow(k, 0.4)) * sz;
                    float lift = lerp(0.25, 0.65, k) * size;
                    w = target + float3(0, lift, 0) + (right * (a.uv.x - 0.5) + up * (a.uv.y - 0.5)) * size;
                    o.d = float4(k, saturate(1 - pow(k, 2.2)) * smoothstep(0.0, 0.04, k), Hash(s + 9.0) * 6.2831853, 5);
                }
                else                         // sparks: ballistic streaks flung from the impact
                {
                    int i = kind - 6;
                    float life = lerp(1.2, 2.0, Hash(s + 30.0 + i));
                    if (te < 0.0 || te > life) return o;
                    float ang = Hash(s + 40.0 + i) * 6.2831853;
                    float vh = lerp(18.0, 80.0, Hash(s + 50.0 + i)) * sz;
                    float vy = lerp(35.0, 95.0, Hash(s + 60.0 + i)) * sz;
                    float3 vel = float3(cos(ang) * vh, vy, sin(ang) * vh);
                    const float g = 55.0;
                    float3 head = target + float3(0, 2, 0) + vel * te + float3(0, -0.5 * g * te * te, 0);
                    float te2 = max(te - 0.07, 0.0);
                    float3 tail = target + float3(0, 2, 0) + vel * te2 + float3(0, -0.5 * g * te2 * te2, 0);
                    if (head.y < ground) return o;
                    float3 axis = normalize(head - tail + 1e-4);
                    float3 side = normalize(cross(axis, normalize(head - view)));
                    w = lerp(tail, head, a.uv.x) + side * (a.uv.y - 0.5) * lerp(0.2, 1.4, a.uv.x) * sz;
                    float fade = saturate(1 - te / life);
                    o.d = float4(a.uv.x, fade * smoothstep(0.0, 0.05, te), Hash(s + 70.0 + i), 6);
                }
                o.pos = TransformWorldToHClip(w);
                return o;
            }

            float Cel(float x, float steps) { return floor(saturate(x) * steps + 0.5) / steps; }

            float4 frag(V i) : SV_Target
            {
                int kind = (int)(i.d.w + 0.5);
                float2 c = i.uv * 2 - 1;
                float a = 0; float3 col = float3(1, 0.5, 0.1);
                if (kind == 0)               // streak: long tail, white-hot head
                {
                    float along = i.d.x;
                    float phase = i.d.z + _Time.y * 11.0 - along * 23.0;
                    float wave = sin(phase) * 0.17 + sin(phase * 2.33 + c.y * 7.0) * 0.09;
                    float across = abs(c.y + wave * (1 - along));
                    float heat = saturate(along * 0.82 + (1.0 - across) * 0.7 + wave - 0.41);
                    a = pow(along, 0.86) * smoothstep(0.97, 0.24, across - wave*0.36);
                    col = lerp(float3(1.16, 0.07, 0.01), float3(2.0, 0.57, 0.05), Cel(heat, 5));
                    col = lerp(col, float3(2.5, 2.0, 1.16), smoothstep(0.67, 1.0, heat));
                }
                else if (kind == 1)          // head glow
                {
                    float r = length(c);
                    a = smoothstep(1.0, 0.0, r);
                    a = a * a;
                    col = lerp(float3(1.0, 0.45, 0.08), float3(1.0, 0.95, 0.7), smoothstep(0.5, 0.0, r)) * 1.6;
                }
                else if (kind == 2)          // impact flash
                {
                    float r = length(c);
                    a = smoothstep(1.0, 0.05, r);
                    col = lerp(float3(1.0, 0.7, 0.25), float3(1.0, 1.0, 0.85), smoothstep(0.6, 0.0, r)) * 2.0;
                }
                else if (kind == 3)          // shock ring + ground glow
                {
                    float r = length(c);
                    float ring = smoothstep(0.72, 0.9, r) * smoothstep(1.0, 0.93, r);
                    float pool = smoothstep(1.0, 0.0, r) * 0.28 * (1 - i.d.x);
                    a = ring * 0.85 + pool;
                    col = lerp(float3(1.0, 0.35, 0.08), float3(1.0, 0.7, 0.25), ring);
                }
                else if (kind == 4)          // smoke column, lit from below by the fire
                {
                    float side = abs(c.x);
                    float h = i.uv.y;
                    a = pow(smoothstep(1.0, 0.0, side), 2.0) * smoothstep(0.0, 0.08, h) * (1 - h) * 0.5;
                    col = lerp(float3(1.0, 0.4, 0.07), float3(0.45, 0.10, 0.05), h);
                }
                else if (kind == 5)          // fireball: wobbly edge, banded heat from white core to red rim
                {
                    float r = length(c);
                    float ang = atan2(c.y, c.x);
                    float edge = 1.0 + 0.10 * sin(ang * 5.0 + i.d.z) + 0.06 * sin(ang * 9.0 - i.d.z * 2.0);
                    edge += 0.08*sin(ang*13.0 + _Time.y*9.0 + i.d.z);
                    float rr = r / edge;
                    a = smoothstep(1.0, 0.80, rr);
                    float heat = saturate((1.0 - rr) * 1.25 - i.d.x * 0.55);
                    float hb = Cel(heat, 4.0);
                    col = hb > 0.74 ? float3(1.0, 0.98, 0.75) * 2.0
                        : hb > 0.49 ? float3(1.0, 0.62, 0.14) * 1.5
                        : hb > 0.24 ? float3(0.95, 0.25, 0.04) * 1.1
                        :             float3(0.55, 0.09, 0.03);
                    a *= lerp(0.95, 0.6, saturate(rr));
                }
                else                         // sparks
                {
                    float along = i.d.x;
                    a = pow(along, 1.4) * smoothstep(1.0, 0.2, abs(c.y));
                    col = lerp(float3(1.0, 0.35, 0.05), float3(1.0, 0.9, 0.5), pow(along, 2.0)) * 1.8;
                }
                a *= i.d.y;
                return float4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
