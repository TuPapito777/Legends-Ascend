using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.SkillV
{
    // Purple sword cuts filling the screen while the player is invisible (reference: dense web of long straight cuts
    // + a few curved blade arcs at the start). Each cut is a pooled LineRenderer placed in a plane in front of the
    // camera at a random depth, "drawn" in a few hundredths of a second, then lingers and fades. Also spawns jagged
    // lightning across the screen (existing Ascension lightning material). Nothing is instantiated after Build.
    public sealed class SkillVSlashLayer
    {
        const int MaxCuts = 72, ArcPoints = 20, MaxBolts = 14, BoltPoints = 14;
        sealed class Cut { public LineRenderer Line; public float Age, Draw, Linger, Fade, Width, Seed, Intensity; public bool Active; public Vector3[] Pts; }
        sealed class Bolt { public LineRenderer Line; public float Life, MaxLife; public Vector3[] Pts; }

        readonly SkillVSettings s; readonly Material slashMat, boltMat; readonly Transform root; readonly float height;
        Cut[] cuts; Bolt[] bolts; int nextCut;
        float spawnClock, boltClock, fadeAll = 1f;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        uint seed = 0x2545F491u;
        public event Action<float> CutSpawned;   // strength 0-1 (flash / shake / light sync)
        readonly int[] cellBag = new int[9], angleBag = new int[6]; int cellIdx = 9, angleIdx = 6;
        static readonly float[] AngleFamily = { 0f, 90f, 30f, -30f, 60f, -60f };

        int Next(int[] bag, ref int idx)
        {
            if (idx >= bag.Length)
            {
                for (int i = 0; i < bag.Length; i++) bag[i] = i;
                for (int i = bag.Length - 1; i > 0; i--) { int j = (int)(R() * (i + 1)); if (j > i) j = i; (bag[i], bag[j]) = (bag[j], bag[i]); }
                idx = 0;
            }
            return bag[idx++];
        }

        static readonly int Head = Shader.PropertyToID("_Head"), Fade = Shader.PropertyToID("_Fade"), Intensity = Shader.PropertyToID("_Intensity"),
            Halo = Shader.PropertyToID("_Halo"), Core = Shader.PropertyToID("_Core"), Distort = Shader.PropertyToID("_Distort"), Seed = Shader.PropertyToID("_Seed"),
            Tint = Shader.PropertyToID("_Tint"), CoreWidth = Shader.PropertyToID("_CoreWidth"), CoreColor = Shader.PropertyToID("_CoreColor");

        public SkillVSlashLayer(SkillVSettings settings, Material slash, Material bolt, Transform parent, float bodyHeight)
        { s = settings; slashMat = slash; boltMat = bolt; root = parent; height = bodyHeight; Build(); }

        float R() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed & 0xffffff) / 16777216f; }
        float R(float a, float b) => a + (b - a) * R();

        LineRenderer Line(string name, Material mat, int points)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false);
            var l = go.AddComponent<LineRenderer>(); l.sharedMaterial = mat; l.useWorldSpace = true; l.positionCount = points;
            l.textureMode = LineTextureMode.Stretch; l.alignment = LineAlignment.View; l.numCapVertices = 0; l.numCornerVertices = 2;
            l.shadowCastingMode = ShadowCastingMode.Off; l.receiveShadows = false; l.enabled = false; return l;
        }

        void Build()
        {
            cuts = new Cut[MaxCuts];
            for (int i = 0; i < cuts.Length; i++) cuts[i] = new Cut { Line = Line("Skill V cut " + i, slashMat, ArcPoints), Pts = new Vector3[ArcPoints] };
            bolts = new Bolt[boltMat ? MaxBolts : 0];
            for (int i = 0; i < bolts.Length; i++) bolts[i] = new Bolt { Line = Line("Skill V screen bolt " + i, boltMat, BoltPoints), Pts = new Vector3[BoltPoints] };
        }

        public void Clear()
        {
            foreach (var c in cuts) { c.Active = false; if (c.Line) c.Line.enabled = false; }   // lines may already be destroyed (scene teardown)
            foreach (var b in bolts) { b.Life = 0; if (b.Line) b.Line.enabled = false; }
            spawnClock = boltClock = 0; fadeAll = 1;
        }

        // Plane in front of the camera at distance d: returns centre, right, up and half extents.
        static void Frustum(Camera cam, float d, out Vector3 c, out Vector3 r, out Vector3 u, out float hw, out float hh)
        {
            var t = cam.transform; c = t.position + t.forward * d; r = t.right; u = t.up;
            hh = d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad); hw = hh * cam.aspect;
        }

        public void SpawnCut(Camera cam, float strength, bool final, int kind = 0, Vector3? at = null)
        {
            var c = cuts[nextCut]; nextCut = (nextCut + 1) % cuts.Length;
            float d = final ? Mathf.Lerp(s.SlashDistance.x, s.SlashDistance.y, 0.35f) : R(s.SlashDistance.x, s.SlashDistance.y);
            Frustum(cam, d, out var center, out var right, out var up, out var hw, out var hh);
            bool arc = kind == 1; bool flare = kind == 2;
            Vector3 depthTilt = cam.transform.forward * R(-0.25f, 0.25f) * d;
            if (arc)
            {
                // Curved blade arc (crescent) around a point near the centre of the screen.
                var o = center + right * R(-0.5f, 0.5f) * hw + up * R(-0.4f, 0.4f) * hh;
                float rad = R(1.1f, 1.9f) * hh, a0 = R(0, Mathf.PI * 2), span = R(1.1f, 1.7f) * (R() < 0.5f ? 1 : -1);
                for (int k = 0; k < ArcPoints; k++)
                {
                    float a = a0 + span * k / (ArcPoints - 1);
                    c.Pts[k] = o + (right * Mathf.Cos(a) + up * Mathf.Sin(a) * 0.75f) * rad + depthTilt * (k / (float)(ArcPoints - 1) - 0.5f);
                }
            }
            else
            {
                // Long straight cut across the frame: horizontal, vertical or diagonal.
                float pick = R(); float ang;
                if (flare) ang = R(-2f, 2f);
                else if (final) ang = R(-35f, -20f);
                else ang = AngleFamily[Next(angleBag, ref angleIdx)] + R(-9f, 9f);
                var dir = (right * Mathf.Cos(ang * Mathf.Deg2Rad) + up * Mathf.Sin(ang * Mathf.Deg2Rad)).normalized;
                Vector3 p;
                if (final || flare) p = center + right * R(-0.1f, 0.1f) * hw + up * R(-0.1f, 0.1f) * hh;
                else
                {   // one cut per screen cell before reusing a cell
                    int cell = Next(cellBag, ref cellIdx); float cx = (cell % 3 - 1) * 0.62f, cy = (cell / 3 - 1) * 0.62f;
                    p = center + right * (cx + R(-0.2f, 0.2f)) * hw + up * (cy + R(-0.2f, 0.2f)) * hh;
                }
                if (flare && at.HasValue) { var v = cam.WorldToViewportPoint(at.Value); p = center + right * (v.x * 2 - 1) * hw + up * (v.y * 2 - 1) * hh; depthTilt = Vector3.zero; }
                float len = (hw + hh) * R(1.4f, 2.2f) * (final ? 1.3f : 1f);
                if (flare) len = hw * 1.0f;
                else if (!final && R() < s.ShortSegmentFraction) { len = hw * R(0.2f, 0.45f); }   // short secondary cut
                var a = p - dir * len * 0.5f - depthTilt; var b = p + dir * len * 0.5f + depthTilt;
                for (int k = 0; k < ArcPoints; k++) c.Pts[k] = Vector3.Lerp(a, b, k / (float)(ArcPoints - 1));
            }
            c.Line.SetPositions(c.Pts);
            float scale = final ? s.FinalSlashScale : flare ? 2.2f : arc ? 1.5f : 1f;
            c.Width = height * R(s.SlashWidth.x, s.SlashWidth.y) * scale * (d / 4f);
            c.Draw = flare ? 0.02f : final ? s.SlashDrawSeconds * s.FinalSlashScale : s.SlashDrawSeconds * (arc ? 1.5f : 1f) * R(0.7f, 1.3f);
            c.Linger = flare ? 0.22f : arc ? R(0.18f, 0.3f) : final ? s.SlashLinger.y * 1.2f : R(s.SlashLinger.x, s.SlashLinger.y);
            c.Intensity = s.SlashIntensity * R(0.6f, 1.15f) * (final ? 1.8f : 1f) * Mathf.Lerp(0.7f, 1f, strength);
            c.Seed = R(0, 100); c.Age = 0; c.Fade = 1; c.Active = true;
            CutSpawned?.Invoke(final ? 1f : R(0.35f, 0.8f));
        }

        void SpawnBolt(Camera cam)
        {
            Bolt b = null; foreach (var x in bolts) if (x.Life <= 0) { b = x; break; }
            if (b == null) return;
            float d = R(s.SlashDistance.x, s.SlashDistance.y);
            Frustum(cam, d, out var center, out var right, out var up, out var hw, out var hh);
            var a = center + right * R(-1f, 1f) * hw + up * R(-1f, 1f) * hh;
            var dir = (right * R(-1f, 1f) + up * R(-1f, 1f)).normalized;
            var e = a + dir * R(0.4f, 1.0f) * hh;
            var side = Vector3.Cross(dir, cam.transform.forward).normalized; float wander = 0;
            for (int k = 0; k < BoltPoints; k++)
            {
                float t = k / (float)(BoltPoints - 1); wander += R(-1f, 1f) * hh * 0.06f;
                b.Pts[k] = Vector3.Lerp(a, e, t) + side * wander * Mathf.Sin(t * Mathf.PI);
            }
            b.Line.SetPositions(b.Pts); b.Line.widthMultiplier = height * R(0.03f, 0.07f) * (d / 4f);
            b.MaxLife = b.Life = R(0.06f, 0.14f);
        }

        // spawnRate: cuts per second for the running sequence (0 = none). boltRate: screen bolts per second.
        public void Tick(Camera cam, float dt, float spawnRate, float boltRate, float globalFade)
        {
            if (!cam) return;
            fadeAll = globalFade;
            spawnClock += dt * spawnRate; boltClock += dt * boltRate;
            while (spawnClock >= 1) { spawnClock -= 1; SpawnCut(cam, R(0.5f, 1f), false); }
            while (boltClock >= 1) { boltClock -= 1; SpawnBolt(cam); }
            foreach (var c in cuts)
            {
                if (!c.Active) continue;
                c.Age += dt;
                float head = Mathf.Clamp01(c.Age / Mathf.Max(0.01f, c.Draw));
                // Hold the cut at full glow for most of its life, then fade (the web must build up and read dense).
                float life = c.Age <= c.Draw ? 0 : (c.Age - c.Draw) / c.Linger;
                float fade = (1 - Mathf.SmoothStep(0.55f, 1f, life)) * fadeAll;
                if (life >= 1f) fade = 0;
                if (fade <= 0.001f && c.Age > c.Draw) { c.Active = false; c.Line.enabled = false; continue; }
                c.Line.enabled = true;
                // A freshly drawn cut flashes thicker, then settles to a thin glowing line.
                float flash = 1 + 1.5f * Mathf.Exp(-Mathf.Max(0, c.Age - c.Draw) * 14f);
                c.Line.widthMultiplier = c.Width * flash;
                block.Clear(); block.SetFloat(Head, head); block.SetFloat(Fade, fade); block.SetFloat(Intensity, c.Intensity * Mathf.Lerp(1f, 1.6f, flash - 1f));
                block.SetColor(Halo, s.SlashHalo); block.SetColor(Core, s.SlashCore); block.SetFloat(Distort, s.SlashDistortion); block.SetFloat(Seed, c.Seed);
                block.SetFloat(CoreWidth, 0.16f);
                c.Line.SetPropertyBlock(block);
            }
            foreach (var b in bolts)
            {
                b.Life -= dt; bool on = b.Life > 0; b.Line.enabled = on; if (!on) continue;
                block.Clear(); block.SetColor(Tint, s.SlashHalo); block.SetColor(CoreColor, s.SlashCore);
                block.SetFloat(Intensity, 2.2f * R(0.6f, 1.2f) * fadeAll); b.Line.SetPropertyBlock(block);
            }
        }

        public void Dispose() { foreach (var c in cuts) if (c.Line) UnityEngine.Object.Destroy(c.Line.gameObject); foreach (var b in bolts) if (b.Line) UnityEngine.Object.Destroy(b.Line.gameObject); }
    }
}
