using System.Collections.Generic;
using LegendsAscend.VFX.CombatFX;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Vfx.ReferenceEfectos
{
    // Presentation-only effects of the "efectos .mp4" reference (blue lightning, force waves, ink shadows).
    // One lazily created director owns bounded pools (lines, meshes, quads, lights, particle systems); every call is
    // fire-and-forget and silently degrades when a pool is full. Never touches damage, movement or input.
    public static class RefFx
    {
        static RefFxDirector director;
        static bool failed;

        public static RefFxDirector Director
        {
            get
            {
                if (director || failed) return director;
                var lib = Resources.Load<RefFxLibrary>(RefFxLibrary.ResourcePath);
                if (!lib || !lib.Energy || !lib.Glow) { failed = true; Debug.LogWarning("RefFx: library/shaders missing at Resources/" + RefFxLibrary.ResourcePath); return null; }
                var go = new GameObject("RefFx Director") { hideFlags = HideFlags.DontSave };
                director = go.AddComponent<RefFxDirector>();
                director.Init(lib);
                return director;
            }
        }

        public static RefFxLibrary Library => Director ? Director.Lib : null;
        public static bool Ready => Director;

        // ---- convenience facade (all no-ops without a director) ----
        public static void Bolt(Vector3 a, Vector3 b, float life, float width, float jitter = .16f, int branches = 2, float refresh = .045f, float intensity = 1f, bool deep = false)
        { var d = Director; if (d) d.Bolt(a, b, life, width, jitter, branches, refresh, intensity, deep); }
        public static void Beam(Vector3 a, Vector3 b, float life, float width, float intensity = 1f, float delay = 0f)
        { var d = Director; if (d) d.Beam(a, b, life, width, intensity, delay); }
        public static void Ring(Vector3 center, Vector3 normal, float r0, float r1, float life, bool thick = false, float intensity = 1f, bool broken = true, float delay = 0f)
        { var d = Director; if (d) d.Ring(center, normal, r0, r1, life, thick, intensity, broken, delay); }
        public static void ForceWave(Vector3 center, Quaternion rotation, float r0, float r1, float life, Vector3 travel, float intensity = 1f, bool energy = false, float delay = 0f)
        { var d = Director; if (d) d.Crescent(center, rotation, r0, r1, life, travel, intensity, energy, delay); }
        /// <summary>Solid saturated slash crescent (anime sword arc): no wind striations, dimmed white core.</summary>
        public static void Slash(Vector3 center, Quaternion rotation, float r0, float r1, float life, Vector3 travel, float intensity = 1f, float delay = 0f)
        { var d = Director; if (d) d.Crescent(center, rotation, r0, r1, life, travel, intensity, true, delay, true); }
        public static void Glow(Vector3 p, float size0, float size1, float life, float intensity = 1f, Transform follow = null, bool deep = false)
        { var d = Director; if (d) d.Quad(p, size0, size1, life, 0, intensity, follow, deep ? 1 : 0); }
        /// <summary>Glow held at full strength for its life (storm orb core / halo), short fade in and out, flickering.</summary>
        public static void GlowSustain(Vector3 p, float size0, float size1, float life, float intensity = 1f, bool deep = false)
        { var d = Director; if (d) d.Quad(p, size0, size1, life, 0, intensity, null, deep ? 1 : 0, true); }
        /// <summary>Particles drawn into a point from a sphere around it (charge-up).</summary>
        public static void Converge(Vector3 p, float radius, int count, float life)
        { var d = Director; if (d) d.Converge(p, radius, count, life); }
        public static void Flare(Vector3 p, float size, float life, float intensity = 1f)
        { var d = Director; if (d) d.Quad(p, size, size * 1.15f, life, 1, intensity, null, 0); }
        public static void Sparks(Vector3 p, int count, float speedMin, float speedMax, float life, Vector3 bias = default, float spread = 1f, float size = .05f)
        { var d = Director; if (d) d.Sparks(p, count, speedMin, speedMax, life, bias, spread, size); }
        public static void Glitter(Vector3 p, float radius, int count, float life)
        { var d = Director; if (d) d.Glitter(p, radius, count, life); }
        public static void Smoke(Vector3 p, int count, float size, float life, Vector3 drift = default, float spread = .5f)
        { var d = Director; if (d) d.Smoke(p, count, size, life, drift, spread); }
        public static void Ink(Vector3 p, int count, float speedMin, float speedMax, float life, Vector3 bias = default)
        { var d = Director; if (d) d.Ink(p, count, speedMin, speedMax, life, bias); }
        public static void Flash(Vector3 p, float intensity, float range, float life, bool deep = false)
        { var d = Director; if (d) d.LightFlash(p, intensity, range, life, deep); }
        public static void Crackle(Vector3 center, float radius, float life, float density = 1f)
        { var d = Director; if (d) d.Crackle(center, radius, life, density); }
        public static void ScreenFlash(float intensity, float life)
        { var d = Director; if (d) d.ScreenFlash(intensity, life); }
        public static void Warp(Vector3 p, bool heavy)
        {
            var lib = Library; if (!lib || !lib.ScreenWarp) return;
            CombatFxScreenWarp.Play(p, heavy ? CombatFxWarpSettings.HeavyImpact : CombatFxWarpSettings.Shockwave, lib.ScreenWarp);
        }
        /// <summary>
        /// Recolours (halo/deep) every bolt, beam, ring, wave, glow and light spawned inside the scope; the white core is kept.
        /// <c>using (RefFx.Tint(purple, darkPurple)) { ... }</c>. Without a scope the library palette is used.
        /// </summary>
        public static bool NeutralPalette => Director && Director.NeutralPalette;
        public static TintScope Tint(Color halo, Color deep)
        { var d = Director; if (d) d.PushTint(halo, deep); return new TintScope(d); }
        /// <summary>Like <see cref="Tint(Color, Color)"/> but also replaces the white-hot core of bolts, beams, rings,
        /// waves and glows (10-12-2026, Rayo rainbow: the library core is so bright that it hid the halo colour).</summary>
        public static TintScope Tint(Color halo, Color deep, Color core)
        { var d = Director; if (d) d.PushTint(halo, deep, core); return new TintScope(d); }
        public readonly struct TintScope : System.IDisposable
        {
            readonly RefFxDirector d;
            public TintScope(RefFxDirector d) { this.d = d; }
            public void Dispose() { if (d) d.PopTint(); }
        }
        public static void Shake(float metres)
        {
            var cam = Camera.main; if (!cam) return;
            var k = cam.GetComponent<LegendsAscend.SwordThrow.Vfx.ZCameraImpulse>(); if (k) k.Kick(metres);
        }
    }

    [DefaultExecutionOrder(10050)]
    public sealed class RefFxDirector : MonoBehaviour
    {
        public RefFxLibrary Lib { get; private set; }

        static readonly int TintId = Shader.PropertyToID("_Tint"), CoreId = Shader.PropertyToID("_Core"), FadeId = Shader.PropertyToID("_Fade"),
            SeedId = Shader.PropertyToID("_Seed"), BreaksId = Shader.PropertyToID("_Breaks"), ScrollId = Shader.PropertyToID("_Scroll"),
            LinesId = Shader.PropertyToID("_Lines"), TaperId = Shader.PropertyToID("_EndTaper"), CoreWidthId = Shader.PropertyToID("_CoreWidth"),
            BreakScaleId = Shader.PropertyToID("_BreakScale"), ShapeId = Shader.PropertyToID("_Shape"), LineCountId = Shader.PropertyToID("_LineCount");

        Material energyMat, glowMat, glowXrayMat, flashMat, sparkMat, smokeMat, glitterMat, inkMat;
        MaterialPropertyBlock mpb;
        // optional palette override captured by every effect at spawn time (RefFx.Tint scope)
        int tintDepth; Color tintHalo, tintDeep;
        public void PushTint(Color halo, Color deep) { tintDepth++; tintHalo = halo; tintDeep = deep; tintCore = Color.clear; }
        public void PushTint(Color halo, Color deep, Color core) { tintDepth++; tintHalo = halo; tintDeep = deep; tintCore = core; tintCore.a = 1f; }
        Color tintCore;
        // core override captured at spawn (alpha 0 = library core)
        Color SpawnCore => tintDepth > 0 ? tintCore : Color.clear;
        Color CoreOf(Color stored, Color halo) => stored.a > 0f ? stored : LegendsAscend.Combat.Basics.BasicSwordPresentation.Core(halo, Lib.Core);
        public void PopTint() { if (tintDepth > 0) tintDepth--; }
        public bool NeutralPalette => tintDepth > 0 && LegendsAscend.Combat.Basics.BasicSwordPresentation.IsNeutral(tintHalo);
        Color SpawnHalo => tintDepth > 0 ? tintHalo : Lib.Halo;
        Color SpawnDeep => tintDepth > 0 ? tintDeep : Lib.Deep;
        uint rng = 0x9E3779B9u;
        float R() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777215f; }
        float R(float a, float b) => Mathf.Lerp(a, b, R());
        Vector3 RUnit() { float z = R(-1f, 1f), t = R(0f, 6.2831853f), s = Mathf.Sqrt(1f - z * z); return new Vector3(s * Mathf.Cos(t), z, s * Mathf.Sin(t)); }

        void OnEnable()
        {
            // Domain reload keeps child renderers/materials but loses the non-serializable pool slots. Retire that
            // incomplete runtime director as a unit; the facade lazily creates one complete pool on the next effect.
            // On the initial AddComponent this runs before Init, when energyMat is null.
            if (energyMat && meshes == null)
            {
                enabled = false;
                Destroy(gameObject);
            }
        }

        // ------------------------------------------------------------------ init
        public void Init(RefFxLibrary lib)
        {
            Lib = lib;
            mpb = new MaterialPropertyBlock();
            energyMat = new Material(lib.Energy) { name = "RefFx Energy", hideFlags = HideFlags.DontSave };
            glowMat = new Material(lib.Glow) { name = "RefFx Glow", hideFlags = HideFlags.DontSave };
            // large blooms (>1.4 m) skip the depth test: they are light, and cutting them with the floor drew hard seams (QA Run01)
            glowXrayMat = new Material(lib.Glow) { name = "RefFx Glow (no depth)", hideFlags = HideFlags.DontSave };
            glowXrayMat.SetFloat("_ZTest", (float)CompareFunction.Always);
            flashMat = new Material(lib.Glow) { name = "RefFx ScreenFlash", hideFlags = HideFlags.DontSave };
            flashMat.SetFloat("_ZTest", (float)CompareFunction.Always); flashMat.SetFloat(ShapeId, 2f); flashMat.renderQueue = 4000;
            sparkMat = new Material(lib.Glow) { name = "RefFx Sparks", hideFlags = HideFlags.DontSave };
            sparkMat.SetFloat(ShapeId, 4f); sparkMat.SetColor(TintId, lib.Halo * 1.3f); sparkMat.SetColor(CoreId, lib.Core);
            glitterMat = new Material(lib.Glow) { name = "RefFx Glitter", hideFlags = HideFlags.DontSave };
            glitterMat.SetFloat(ShapeId, 0f); glitterMat.SetColor(TintId, lib.Halo); glitterMat.SetColor(CoreId, lib.Core * .6f);
            smokeMat = new Material(lib.Glow) { name = "RefFx Smoke", hideFlags = HideFlags.DontSave };
            smokeMat.SetFloat(ShapeId, 3f); smokeMat.SetColor(TintId, lib.Smoke);
            smokeMat.SetFloat("_Src", (float)BlendMode.SrcAlpha); smokeMat.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
            inkMat = new Material(smokeMat) { name = "RefFx Ink", hideFlags = HideFlags.DontSave };
            inkMat.SetColor(TintId, lib.Ink); inkMat.renderQueue = smokeMat.renderQueue + 1;

            lines = new LineSlot[lib.MaxLines];
            for (int i = 0; i < lines.Length; i++) lines[i] = NewLine(i);
            ringThin = BuildRing(.9f, 1f, 96); ringThick = BuildRing(.6f, 1f, 96); crescent = BuildCrescent(.5f, 1f, 160f, 48);
            meshes = new MeshSlot[lib.MaxMeshes];
            for (int i = 0; i < meshes.Length; i++) meshes[i] = NewMesh(i);
            quadMesh = BuildQuad();
            quads = new QuadSlot[lib.MaxQuads];
            for (int i = 0; i < quads.Length; i++) quads[i] = NewQuad(i);
            lights = new LightSlot[lib.MaxLights];
            for (int i = 0; i < lights.Length; i++) lights[i] = NewLight(i);
            neutralSparkMat = new Material(sparkMat); LegendsAscend.Combat.Basics.BasicSwordPresentation.GrayMaterial(neutralSparkMat);
            neutralSmokeMat = new Material(smokeMat); LegendsAscend.Combat.Basics.BasicSwordPresentation.GrayMaterial(neutralSmokeMat);
            neutralGlitterMat = new Material(glitterMat); LegendsAscend.Combat.Basics.BasicSwordPresentation.GrayMaterial(neutralGlitterMat);
            neutralGlitter=NewParticles("Basic sword gray glitter",neutralGlitterMat,ParticleSystemRenderMode.Billboard,400,-.05f,1.2f);
            neutralSparks=NewParticles("Basic sword gray sparks",neutralSparkMat,ParticleSystemRenderMode.Stretch,600,.5f,2.6f);
            neutralSmoke=NewParticles("Basic sword gray smoke",neutralSmokeMat,ParticleSystemRenderMode.Billboard,160,-.04f,1.6f);
            sparks = NewParticles("Sparks", sparkMat, ParticleSystemRenderMode.Stretch, 600, .5f, 2.6f);
            glitter = NewParticles("Glitter", glitterMat, ParticleSystemRenderMode.Billboard, 400, -.05f, 1.2f);
            smoke = NewParticles("Smoke", smokeMat, ParticleSystemRenderMode.Billboard, 160, -.04f, 1.6f);
            ink = NewParticles("Ink", inkMat, ParticleSystemRenderMode.Billboard, 200, .6f, 3.5f);
        }

        void OnDestroy()
        {
            foreach (var m in new Object[] { energyMat, glowMat, glowXrayMat, flashMat, sparkMat, smokeMat, glitterMat, inkMat, neutralSparkMat, neutralSmokeMat, neutralGlitterMat, ringThin, ringThick, crescent, quadMesh }) if (m) Destroy(m);
        }

        // ------------------------------------------------------------------ lines (bolts / beams)
        sealed class LineSlot { public LineRenderer L; public bool Busy; }
        sealed class BoltFx
        {
            public Vector3 A, B; public float Life, Age, Width, Jitter, Refresh, NextRefresh, Intensity, Delay, Flicker = 1f, Seed; public Color Halo, DeepColor, CoreC;
            public bool Beam, Deep; public int Branches; public readonly List<LineSlot> Lines = new List<LineSlot>(4);
        }
        LineSlot[] lines;
        readonly List<BoltFx> bolts = new List<BoltFx>(64);
        readonly Stack<BoltFx> boltPool = new Stack<BoltFx>();
        const int BoltPoints = 17;
        readonly Vector3[] pts = new Vector3[BoltPoints], mainPts = new Vector3[BoltPoints];
        static readonly AnimationCurve BoltTaper = new AnimationCurve(new Keyframe(0f, .35f), new Keyframe(.12f, 1f), new Keyframe(.8f, .85f), new Keyframe(1f, .15f));
        static readonly AnimationCurve BeamTaper = new AnimationCurve(new Keyframe(0f, .7f), new Keyframe(.1f, 1f), new Keyframe(.9f, 1f), new Keyframe(1f, .6f));

        LineSlot NewLine(int i)
        {
            var go = new GameObject("Line " + i); go.transform.SetParent(transform, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = energyMat; l.useWorldSpace = true; l.alignment = LineAlignment.View; l.textureMode = LineTextureMode.Stretch;
            l.numCapVertices = 2; l.numCornerVertices = 1; l.shadowCastingMode = ShadowCastingMode.Off; l.receiveShadows = false;
            l.lightProbeUsage = LightProbeUsage.Off; l.reflectionProbeUsage = ReflectionProbeUsage.Off; l.enabled = false;
            return new LineSlot { L = l };
        }

        LineSlot TakeLine()
        {
            for (int i = 0; i < lines.Length; i++) if (!lines[i].Busy) { lines[i].Busy = true; return lines[i]; }
            return null;
        }

        BoltFx NewBolt()
        {
            var b = boltPool.Count > 0 ? boltPool.Pop() : new BoltFx();
            b.Age = 0f; b.Delay = 0f; b.Lines.Clear(); b.Flicker = 1f; b.Seed = R(0f, 100f); b.Halo = SpawnHalo; b.DeepColor = SpawnDeep; b.CoreC = SpawnCore; return b;
        }

        public void Bolt(Vector3 a, Vector3 b, float life, float width, float jitter, int branches, float refresh, float intensity, bool deep)
        {
            var main = TakeLine(); if (main == null) return;
            var fx = NewBolt();
            fx.A = a; fx.B = b; fx.Life = Mathf.Max(.02f, life); fx.Width = width; fx.Jitter = jitter; fx.Branches = Mathf.Clamp(branches, 0, 4);
            fx.Refresh = Mathf.Max(.016f, refresh); fx.NextRefresh = 0f; fx.Intensity = intensity; fx.Beam = false; fx.Deep = deep;
            fx.Lines.Add(main);
            for (int i = 0; i < fx.Branches; i++) { var s = TakeLine(); if (s == null) break; fx.Lines.Add(s); }
            foreach (var s in fx.Lines) { s.L.positionCount = BoltPoints; s.L.widthCurve = BoltTaper; }
            bolts.Add(fx);
        }

        public void Beam(Vector3 a, Vector3 b, float life, float width, float intensity, float delay)
        {
            var main = TakeLine(); if (main == null) return;
            var fx = NewBolt();
            fx.A = a; fx.B = b; fx.Life = Mathf.Max(.02f, life); fx.Width = width; fx.Jitter = 0f; fx.Branches = 0; fx.Refresh = 1f;
            fx.Intensity = intensity; fx.Beam = true; fx.Delay = delay; fx.Deep = false;
            main.L.positionCount = 6; main.L.widthCurve = BeamTaper;
            for (int i = 0; i < 6; i++) main.L.SetPosition(i, Vector3.Lerp(a, b, i / 5f));
            fx.Lines.Add(main); bolts.Add(fx);
        }

        // Midpoint displacement in the plane perpendicular to a->b; amplitude halves per level (fractal lightning).
        void BuildBoltPoints(Vector3 a, Vector3 b, float jitter)
        {
            pts[0] = a; pts[BoltPoints - 1] = b;
            Vector3 d = b - a; float len = d.magnitude; if (len < 1e-4f) { for (int i = 0; i < BoltPoints; i++) pts[i] = a; return; }
            Vector3 dir = d / len;
            Vector3 p1 = Vector3.Cross(dir, Mathf.Abs(dir.y) < .95f ? Vector3.up : Vector3.right).normalized, p2 = Vector3.Cross(dir, p1);
            float amp = jitter * len;
            for (int step = (BoltPoints - 1) / 2; step >= 1; step /= 2)
            {
                for (int i = step; i < BoltPoints - 1; i += step * 2)
                {
                    Vector3 mid = (pts[i - step] + pts[i + step]) * .5f;
                    float ang = R(0f, 6.2831853f), m = R(-1f, 1f) * amp;
                    pts[i] = mid + (p1 * Mathf.Cos(ang) + p2 * Mathf.Sin(ang)) * m;
                }
                amp *= .52f;
            }
        }

        void RegenerateBolt(BoltFx fx)
        {
            BuildBoltPoints(fx.A, fx.B, fx.Jitter);
            var main = fx.Lines[0].L; main.SetPositions(pts);
            fx.Flicker = R(.55f, 1f);
            if (fx.Lines.Count < 2) return;
            Vector3 d = fx.B - fx.A; float len = d.magnitude;
            // branches fork from random joints of the new main path
            System.Array.Copy(pts, mainPts, BoltPoints);
            for (int k = 1; k < fx.Lines.Count; k++)
            {
                int idx = Mathf.Clamp(Mathf.RoundToInt(R(2f, BoltPoints - 4)), 1, BoltPoints - 2);
                Vector3 from = mainPts[idx];
                Vector3 bend = Vector3.Slerp(d.normalized, RUnit(), R(.35f, .6f)).normalized;
                Vector3 to = from + bend * len * R(.18f, .42f);
                BuildBoltPoints(from, to, fx.Jitter * 1.3f);
                fx.Lines[k].L.SetPositions(pts);
            }
        }

        void TickBolts(float dt)
        {
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var fx = bolts[i];
                if (fx.Delay > 0f) { fx.Delay -= dt; foreach (var s in fx.Lines) s.L.enabled = false; continue; }
                fx.Age += dt;
                float t = fx.Age / fx.Life;
                if (t >= 1f) { ReleaseBolt(i); continue; }
                if (!fx.Beam && fx.Age >= fx.NextRefresh) { fx.NextRefresh = fx.Age + fx.Refresh * R(.7f, 1.3f); RegenerateBolt(fx); }
                float pop = fx.Beam ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .12f)) : 1f;
                float fade = (1f - Mathf.SmoothStep(.55f, 1f, t)) * pop;
                Color halo = fx.Deep ? fx.DeepColor : fx.Halo;
                for (int k = 0; k < fx.Lines.Count; k++)
                {
                    var l = fx.Lines[k].L; l.enabled = true;
                    float w = fx.Width * (k == 0 ? 1f : .45f) * (fx.Beam ? Mathf.Lerp(1.35f, .55f, t) * (1f + .08f * Mathf.Sin(fx.Age * 70f)) : fx.Flicker);
                    l.widthMultiplier = w;
                    mpb.Clear();
                    mpb.SetColor(TintId, halo * fx.Intensity);
                    mpb.SetColor(CoreId, CoreOf(fx.CoreC, fx.Halo) * fx.Intensity * (k == 0 ? 1f : .6f));
                    mpb.SetFloat(FadeId, fade * (fx.Beam ? 1f : fx.Flicker));
                    mpb.SetFloat(CoreWidthId, fx.Beam ? .5f : .38f);
                    mpb.SetFloat(BreaksId, fx.Beam ? .35f : 0f); mpb.SetFloat(BreakScaleId, 6f);
                    mpb.SetFloat(ScrollId, fx.Beam ? -9f : 0f);
                    mpb.SetFloat(LinesId, fx.Beam ? .35f : 0f); mpb.SetFloat(LineCountId, 9f);
                    mpb.SetFloat(TaperId, 0f); mpb.SetFloat(SeedId, fx.Seed + k);
                    l.SetPropertyBlock(mpb);
                }
            }
        }

        void ReleaseBolt(int i)
        {
            var fx = bolts[i];
            foreach (var s in fx.Lines) { s.L.enabled = false; s.Busy = false; }
            fx.Lines.Clear(); bolts.RemoveAt(i); boltPool.Push(fx);
        }

        // ------------------------------------------------------------------ meshes (rings / crescents)
        sealed class MeshSlot { public Transform T; public MeshFilter F; public MeshRenderer R; public bool Busy; public float Age, Life, Delay, R0, R1, Intensity, Seed; public bool Crescent, Energy, Broken, Tinted, Solid; public Vector3 Center, Travel; public Quaternion Rot; public Color Halo, CoreC; }
        MeshSlot[] meshes; Mesh ringThin, ringThick, crescent;

        MeshSlot NewMesh(int i)
        {
            var go = new GameObject("Mesh " + i); go.transform.SetParent(transform, false);
            var s = new MeshSlot { T = go.transform, F = go.AddComponent<MeshFilter>(), R = go.AddComponent<MeshRenderer>() };
            s.R.sharedMaterial = energyMat; s.R.shadowCastingMode = ShadowCastingMode.Off; s.R.receiveShadows = false;
            s.R.lightProbeUsage = LightProbeUsage.Off; s.R.reflectionProbeUsage = ReflectionProbeUsage.Off; s.R.enabled = false;
            return s;
        }

        MeshSlot TakeMesh() { for (int i = 0; i < meshes.Length; i++) if (!meshes[i].Busy) { meshes[i].Busy = true; return meshes[i]; } return null; }

        public void Ring(Vector3 c, Vector3 normal, float r0, float r1, float life, bool thick, float intensity, bool broken, float delay)
        {
            var s = TakeMesh(); if (s == null) return;
            s.F.sharedMesh = thick ? ringThick : ringThin; s.Crescent = false; s.Energy = true; s.Broken = broken;
            s.Center = c; s.Rot = Quaternion.FromToRotation(Vector3.up, normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.up) * Quaternion.Euler(0f, R(0f, 360f), 0f);
            s.R0 = r0; s.R1 = r1; s.Life = Mathf.Max(.02f, life); s.Age = 0f; s.Delay = delay; s.Intensity = intensity; s.Seed = R(0f, 50f); s.Travel = Vector3.zero;
            s.Halo = SpawnHalo; s.CoreC = SpawnCore; s.Tinted = tintDepth > 0; s.Solid = false;
        }

        public void Crescent(Vector3 c, Quaternion rot, float r0, float r1, float life, Vector3 travel, float intensity, bool energy, float delay, bool solid = false)
        {
            var s = TakeMesh(); if (s == null) return;
            s.F.sharedMesh = crescent; s.Crescent = true; s.Energy = energy; s.Broken = false;
            s.Center = c; s.Rot = rot; s.R0 = r0; s.R1 = r1; s.Life = Mathf.Max(.02f, life); s.Age = 0f; s.Delay = delay; s.Intensity = intensity; s.Seed = R(0f, 50f); s.Travel = travel;
            s.Halo = SpawnHalo; s.CoreC = SpawnCore; s.Tinted = tintDepth > 0; s.Solid = solid;
        }

        void TickMeshes(float dt)
        {
            for (int i = 0; i < meshes.Length; i++)
            {
                var s = meshes[i]; if (!s.Busy) continue;
                if (s.Delay > 0f) { s.Delay -= dt; s.R.enabled = false; continue; }
                s.Age += dt; float t = s.Age / s.Life;
                if (t >= 1f) { s.Busy = false; s.R.enabled = false; continue; }
                float e = 1f - (1f - t) * (1f - t) * (1f - t);   // fast out (shock front)
                float r = Mathf.Lerp(s.R0, s.R1, e);
                s.T.SetPositionAndRotation(s.Center + s.Travel * e, s.Rot);
                s.T.localScale = new Vector3(r, 1f, r);
                s.R.enabled = true;
                float fade = s.Crescent ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .08f)) * (1f - Mathf.SmoothStep(.35f, 1f, t)) : (1f - Mathf.SmoothStep(.25f, 1f, t));
                mpb.Clear();
                bool wind = s.Crescent && !s.Energy && !s.Tinted;
                Color tint = wind ? Lib.Wind : s.Halo;
                mpb.SetColor(TintId, tint * s.Intensity);
                mpb.SetColor(CoreId, (wind ? Lib.Wind * 1.6f : CoreOf(s.CoreC, s.Halo)) * s.Intensity * (s.Solid ? .3f : s.Crescent ? .7f : 1f));
                mpb.SetFloat(FadeId, fade);
                mpb.SetFloat(CoreWidthId, s.Solid ? .5f : s.Crescent ? .25f : .3f);
                mpb.SetFloat(BreaksId, s.Broken ? .7f : 0f); mpb.SetFloat(BreakScaleId, 14f);
                mpb.SetFloat(ScrollId, s.Broken ? 3f : (s.Crescent ? 6f : 0f));
                mpb.SetFloat(LinesId, s.Solid ? .12f : s.Crescent ? .95f : .25f); mpb.SetFloat(LineCountId, s.Crescent ? 11f : 6f);
                mpb.SetFloat(TaperId, s.Crescent ? 5f : 0f); mpb.SetFloat(SeedId, s.Seed);
                s.R.SetPropertyBlock(mpb);
            }
        }

        static Color32[] White(int n) { var c = new Color32[n]; for (int i = 0; i < n; i++) c[i] = new Color32(255, 255, 255, 255); return c; }

        static Mesh BuildRing(float inner, float outer, int seg)
        {
            var m = new Mesh { name = "RefFx ring", hideFlags = HideFlags.DontSave };
            var v = new Vector3[(seg + 1) * 2]; var uv = new Vector2[v.Length]; var tri = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f; var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = dir * inner; v[i * 2 + 1] = dir * outer;
                uv[i * 2] = new Vector2(i / (float)seg, 0f); uv[i * 2 + 1] = new Vector2(i / (float)seg, 1f);
                if (i < seg) { int k = i * 6, b = i * 2; tri[k] = b; tri[k + 1] = b + 1; tri[k + 2] = b + 2; tri[k + 3] = b + 1; tri[k + 4] = b + 3; tri[k + 5] = b + 2; }
            }
            m.vertices = v; m.uv = uv; m.colors32 = White(v.Length); m.triangles = tri; m.RecalculateBounds(); m.bounds = new Bounds(Vector3.zero, Vector3.one * 2.2f);
            return m;
        }

        // flat arc around +Z in the XZ plane; thickest in the middle (crescent), uv.x along, uv.y across
        static Mesh BuildCrescent(float inner, float outer, float degrees, int seg)
        {
            var m = new Mesh { name = "RefFx crescent", hideFlags = HideFlags.DontSave };
            var v = new Vector3[(seg + 1) * 2]; var uv = new Vector2[v.Length]; var tri = new int[seg * 6];
            float half = degrees * .5f * Mathf.Deg2Rad;
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg, a = Mathf.Lerp(-half, half, u);
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float thick = Mathf.Lerp(.15f, 1f, Mathf.Sin(u * Mathf.PI));
                float rin = Mathf.Lerp(outer, inner, thick);
                v[i * 2] = dir * rin; v[i * 2 + 1] = dir * outer;
                uv[i * 2] = new Vector2(u, 0f); uv[i * 2 + 1] = new Vector2(u, 1f);
                if (i < seg) { int k = i * 6, b = i * 2; tri[k] = b; tri[k + 1] = b + 1; tri[k + 2] = b + 2; tri[k + 3] = b + 1; tri[k + 4] = b + 3; tri[k + 5] = b + 2; }
            }
            m.vertices = v; m.uv = uv; m.colors32 = White(v.Length); m.triangles = tri; m.RecalculateBounds(); m.bounds = new Bounds(Vector3.zero, Vector3.one * 2.2f);
            return m;
        }

        // ------------------------------------------------------------------ billboard quads (glows, flares)
        sealed class QuadSlot { public Transform T; public MeshRenderer R; public bool Busy; public float Age, Life, S0, S1, Intensity, Seed; public int Shape, Palette; public Vector3 P; public Transform Follow; public bool Sustain; public Color Halo, Deep, CoreC; }
        QuadSlot[] quads; Mesh quadMesh; Transform flashQuad; MeshRenderer flashR; float flashAge = -1f, flashLife, flashIntensity;

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "RefFx quad", hideFlags = HideFlags.DontSave };
            m.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.colors32 = White(4); m.triangles = new[] { 0, 2, 1, 2, 3, 1 }; m.RecalculateBounds(); return m;
        }

        QuadSlot NewQuad(int i)
        {
            var go = new GameObject("Quad " + i); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = glowMat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.enabled = false;
            return new QuadSlot { T = go.transform, R = r };
        }

        public void Quad(Vector3 p, float s0, float s1, float life, int shape, float intensity, Transform follow, int palette, bool sustain = false)
        {
            QuadSlot s = null; for (int i = 0; i < quads.Length; i++) if (!quads[i].Busy) { s = quads[i]; break; }
            if (s == null) return;
            s.Busy = true; s.P = follow ? p - follow.position : p; s.Follow = follow; s.S0 = s0; s.S1 = s1; s.Life = Mathf.Max(.02f, life); s.Age = 0f;
            s.Shape = shape; s.Intensity = intensity; s.Palette = palette; s.Seed = R(0f, 50f); s.Sustain = sustain; s.Halo = SpawnHalo; s.Deep = SpawnDeep; s.CoreC = SpawnCore;
        }

        void TickQuads(float dt, Camera cam)
        {
            Quaternion face = cam ? cam.transform.rotation : Quaternion.identity;
            for (int i = 0; i < quads.Length; i++)
            {
                var s = quads[i]; if (!s.Busy) continue;
                s.Age += dt; float t = s.Age / s.Life;
                if (t >= 1f || (s.Follow == null && s.Life < 0f)) { s.Busy = false; s.R.enabled = false; continue; }
                Vector3 p = s.Follow ? s.Follow.position + s.P : s.P;
                float size = Mathf.Lerp(s.S0, s.S1, 1f - (1f - t) * (1f - t));
                float roll = s.Shape == 1 ? 0f : s.Seed * 40f;
                s.T.SetPositionAndRotation(p, face * Quaternion.Euler(0f, 0f, roll));
                s.T.localScale = new Vector3(size * (s.Shape == 1 ? 2.2f : 1f), size, size);
                var want = size > 1.4f ? glowXrayMat : glowMat; if (s.R.sharedMaterial != want) s.R.sharedMaterial = want;
                s.R.enabled = true;
                float fade = s.Sustain ? Mathf.Clamp01(Mathf.Min(s.Age / .08f, (s.Life - s.Age) / .12f)) * (.86f + .14f * Mathf.Sin(s.Age * 47f + s.Seed))
                           : s.Shape == 1 ? Mathf.Exp(-t * 4.5f) * (1f - t) : (1f - Mathf.SmoothStep(.3f, 1f, t)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .06f));
                mpb.Clear();
                mpb.SetColor(TintId, (s.Palette == 1 ? s.Deep : s.Halo) * s.Intensity);
                mpb.SetColor(CoreId, CoreOf(s.CoreC, s.Halo) * s.Intensity);
                mpb.SetFloat(ShapeId, s.Shape); mpb.SetFloat(FadeId, fade); mpb.SetFloat(SeedId, s.Seed);
                s.R.SetPropertyBlock(mpb);
            }
        }

        public void ScreenFlash(float intensity, float life)
        {
            if (!flashQuad)
            {
                var go = new GameObject("Screen flash"); go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                flashR = go.AddComponent<MeshRenderer>(); flashR.sharedMaterial = flashMat; flashR.shadowCastingMode = ShadowCastingMode.Off; flashR.enabled = false;
                flashQuad = go.transform;
            }
            flashAge = 0f; flashLife = Mathf.Max(.02f, life); flashIntensity = Mathf.Max(flashIntensity * (flashAge >= 0f ? 1f : 0f), intensity);
        }

        void TickFlash(float dt, Camera cam)
        {
            if (flashAge < 0f || !flashQuad) return;
            flashAge += dt; float t = flashAge / flashLife;
            if (t >= 1f || !cam) { flashAge = -1f; flashIntensity = 0f; flashR.enabled = false; return; }
            float d = cam.nearClipPlane + .05f, h = 2f * d * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * 1.2f;
            flashQuad.SetPositionAndRotation(cam.transform.position + cam.transform.forward * d, cam.transform.rotation);
            flashQuad.localScale = new Vector3(h * cam.aspect, h, 1f);
            flashR.enabled = true;
            mpb.Clear(); mpb.SetColor(TintId, new Color(.95f, .78f, 1f, 1f) * flashIntensity * Mathf.Pow(1f - t, 2.2f)); mpb.SetFloat(FadeId, 1f); mpb.SetFloat(ShapeId, 2f);
            flashR.SetPropertyBlock(mpb);
        }

        // ------------------------------------------------------------------ lights
        sealed class LightSlot { public Light L; public float Age, Life, Peak; }
        LightSlot[] lights;
        LightSlot NewLight(int i)
        {
            var go = new GameObject("Light " + i); go.transform.SetParent(transform, false);
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.shadows = LightShadows.None; l.enabled = false;
            return new LightSlot { L = l, Age = 1f, Life = 0f };
        }
        public void LightFlash(Vector3 p, float intensity, float range, float life, bool deep)
        {
            LightSlot best = null; float oldest = -1f;
            foreach (var s in lights) { float rem = s.L.enabled ? s.Age / Mathf.Max(.01f, s.Life) : 2f; if (rem > oldest) { oldest = rem; best = s; } }
            if (best == null) return;
            best.L.transform.position = p; best.L.range = range; best.Peak = intensity; best.Life = Mathf.Max(.02f, life); best.Age = 0f;
            Color c = deep ? SpawnDeep : SpawnHalo; float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            best.L.color = new Color(c.r / m, c.g / m, c.b / m) * .85f + Color.white * .15f; best.L.enabled = true;
        }
        void TickLights(float dt)
        {
            foreach (var s in lights)
            {
                if (!s.L.enabled) continue;
                s.Age += dt; float t = s.Age / s.Life;
                if (t >= 1f) { s.L.enabled = false; continue; }
                s.L.intensity = s.Peak * Mathf.Exp(-t * 3.2f) * (1f - t) * (.85f + .15f * R());
            }
        }

        // ------------------------------------------------------------------ particles
        ParticleSystem sparks, glitter, smoke, ink, neutralSparks, neutralSmoke, neutralGlitter; Material neutralSparkMat, neutralSmokeMat, neutralGlitterMat;
        ParticleSystem NewParticles(string n, Material mat, ParticleSystemRenderMode mode, int max, float gravity, float drag)
        {
            var go = new GameObject(n); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = true; main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity; main.startSpeed = 0f; main.startLifetime = 1f; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.drag = drag; lv.multiplyDragByParticleSize = false; lv.multiplyDragByParticleVelocity = true;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                mode == ParticleSystemRenderMode.Stretch ? new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0f, 1f) }
                                                         : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .12f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, mode == ParticleSystemRenderMode.Billboard && (mat == smokeMat || mat == inkMat) ? AnimationCurve.EaseInOut(0f, .5f, 1f, 1.6f) : AnimationCurve.Linear(0f, 1f, 1f, .2f));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.renderMode = mode; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            if (mode == ParticleSystemRenderMode.Stretch) { r.velocityScale = .045f; r.lengthScale = 1.2f; }
            r.sortingFudge = mat == smokeMat ? 20f : 0f;
            ps.Play();
            return ps;
        }

        public void Sparks(Vector3 p, int count, float vMin, float vMax, float life, Vector3 bias, float spread, float size)
        {
            if (!sparks) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 d = (RUnit() * spread + bias).normalized;
                e.position = p + RUnit() * .08f; e.velocity = d * R(vMin, vMax);
                e.startLifetime = life * R(.45f, 1.1f); e.startSize = size * R(.5f, 1.4f);
                e.startColor = tintDepth > 0 ? Color.Lerp(SpawnDeep, SpawnHalo, R()) : Color.Lerp(new Color(.9f, .72f, 1f, 1f), Color.white, R()); (NeutralPalette ? neutralSparks : sparks).Emit(e, 1);
            }
        }

        public void Converge(Vector3 p, float radius, int count, float life)
        {
            if (!sparks) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 d = RUnit(); float r = radius * R(.6f, 1f), l = life * R(.7f, 1f);
                e.position = p + d * r; e.velocity = -d * (r / l) * 1.1f;
                e.startLifetime = l; e.startSize = R(.025f, .05f); e.startColor = Color.white; (NeutralPalette ? neutralSparks : sparks).Emit(e, 1);
            }
        }

        public void Glitter(Vector3 p, float radius, int count, float life)
        {
            if (!glitter) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 d = RUnit();
                e.position = p + d * radius * R(.3f, 1f); e.velocity = d * R(.2f, 1.2f) + Vector3.up * R(0f, .6f);
                e.startLifetime = life * R(.5f, 1f); e.startSize = R(.04f, .11f); e.startColor = Color.white; (NeutralPalette ? neutralGlitter : glitter).Emit(e, 1);
            }
        }

        public void Smoke(Vector3 p, int count, float size, float life, Vector3 drift, float spread)
        {
            if (!smoke) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 d = RUnit(); d.y = Mathf.Abs(d.y) * .4f;
                e.position = p + d * spread * R(.2f, 1f); e.velocity = d * R(.4f, 1.6f) + drift;
                e.startLifetime = life * R(.6f, 1.1f); e.startSize = size * R(.6f, 1.3f); e.rotation = R(0f, 360f);
                e.startColor = tintDepth > 0 ? new Color(SpawnDeep.r, SpawnDeep.g, SpawnDeep.b, R(.3f, .6f)) : new Color(1f, 1f, 1f, R(.5f, 1f)); (NeutralPalette ? neutralSmoke : smoke).Emit(e, 1);
            }
        }

        public void Ink(Vector3 p, int count, float vMin, float vMax, float life, Vector3 bias)
        {
            if (!ink) return;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector3 d = (RUnit() + bias * .8f).normalized;
                e.position = p + RUnit() * .25f; e.velocity = d * R(vMin, vMax);
                e.startLifetime = life * R(.5f, 1.2f); e.startSize = R(.12f, .42f); e.rotation = R(0f, 360f);
                e.startColor = Color.white; ink.Emit(e, 1);
            }
        }

        // ------------------------------------------------------------------ crackle fields (residual electricity)
        sealed class Field { public Vector3 C; public float Radius, Life, Age, Density, Next; public bool Tinted; public Color Halo, Deep, Core; }
        readonly List<Field> fields = new List<Field>(4);
        public void Crackle(Vector3 c, float radius, float life, float density)
        {
            if (fields.Count >= 4) fields.RemoveAt(0);
            fields.Add(new Field { C = c, Radius = radius, Life = Mathf.Max(.05f, life), Density = density, Tinted = tintDepth > 0, Halo = tintHalo, Deep = tintDeep, Core = tintCore });
        }
        void TickFields(float dt)
        {
            for (int i = fields.Count - 1; i >= 0; i--)
            {
                var f = fields[i]; f.Age += dt;
                if (f.Age >= f.Life) { fields.RemoveAt(i); continue; }
                if (f.Age < f.Next) continue;
                f.Next = f.Age + .045f;
                float k = 1f - f.Age / f.Life;
                if (f.Tinted) { if (f.Core.a > 0f) PushTint(f.Halo, f.Deep, f.Core); else PushTint(f.Halo, f.Deep); }   // the field's later bolts keep the colour it was spawned with
                int n = Mathf.Max(1, Mathf.RoundToInt(f.Density * 4f * k + R()));
                for (int j = 0; j < n; j++)
                {
                    float ang = R(0f, 6.2831853f), rad = Mathf.Sqrt(R()) * f.Radius;
                    Vector3 a = f.C + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rad + Vector3.up * .04f;
                    float dir = R(0f, 6.2831853f), len = R(.35f, 1.1f) * Mathf.Lerp(.6f, 1f, k);
                    Vector3 b = a + new Vector3(Mathf.Cos(dir), R(0f, .25f), Mathf.Sin(dir)) * len;
                    Bolt(a, b, R(.06f, .13f), R(.02f, .055f) * (.6f + .4f * k), .32f, R() < .5f ? 1 : 0, .03f, R(.7f, 1.3f), R() < .55f);
                    if (R() < .25f) Sparks(a, 2, .5f, 2.5f, .35f, Vector3.up * .8f, 1f, .03f);
                }
                if (f.Tinted) PopTint();
            }
        }

        // ------------------------------------------------------------------ loop
        void LateUpdate()
        {
            if (meshes == null || mpb == null || !Lib) return; // not initialized, or waiting for retirement after reload
            float dt = Time.deltaTime; if (dt <= 0f) return;
            var cam = Camera.main;
            TickFields(dt);
            TickBolts(dt);
            TickMeshes(dt);
            TickQuads(dt, cam);
            TickLights(dt);
            TickFlash(dt, cam);
        }

        public void ClearAll()
        {
            for (int i = bolts.Count - 1; i >= 0; i--) ReleaseBolt(i);
            foreach (var s in meshes) { s.Busy = false; s.R.enabled = false; }
            foreach (var s in quads) { s.Busy = false; s.R.enabled = false; }
            foreach (var s in lights) s.L.enabled = false;
            fields.Clear(); flashAge = -1f; if (flashR) flashR.enabled = false;
            if (sparks) sparks.Clear(); if (glitter) glitter.Clear(); if (smoke) smoke.Clear(); if (ink) ink.Clear();
        }
    }
}
