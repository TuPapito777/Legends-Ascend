using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Vfx.Ascension
{
    // Dark fog + purple wisps that always come OUT OF THE CHARACTER: particles are emitted manually at the skeleton's
    // bones (hips, spine, head, arms, legs) so they follow every animation (idle, run, jump, wall run). The body mesh
    // is not readable, so the SkinnedMeshRenderer shape is not used. Simulated in the body's local space, so the fog
    // stays wrapped around the character while running instead of trailing like smoke (user request 24-11).
    // The fog is premultiplied black smoke (high alpha) with purple only on its fringes.
    public sealed class AscensionFogLayer : AscensionLayer
    {
        readonly Material fogMat, wispMat;
        ParticleSystem fog, wisps; ParticleSystemRenderer fogR, wispR;
        float fogClock, wispClock;
        static readonly int Intensity = Shader.PropertyToID("_Intensity"), Occlude = Shader.PropertyToID("_Occlude"), EdgeGlow = Shader.PropertyToID("_EdgeGlow");

        public AscensionFogLayer(Material fog, Material wisp) { fogMat = fog; wispMat = wisp; }

        ParticleSystem Make(string name, Material mat, int max, out ParticleSystemRenderer r)
        {
            var go = new GameObject(name); go.transform.SetParent(C.BodyAnchor, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = true; main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false;
            r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        static Gradient Fade(float aIn, float hold)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, aIn), new GradientAlphaKey(0.85f, hold), new GradientAlphaKey(0, 1) });
            return g;
        }

        protected override void Build()
        {
            if (!fogMat) return;
            fog = Make("Body dark fog", fogMat, 160, out fogR);
            var col = fog.colorOverLifetime; col.enabled = true; col.color = Fade(0.25f, 0.55f);
            var size = fog.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.55f, 1, 1.35f));
            var rot = fog.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            fogR.renderMode = ParticleSystemRenderMode.Billboard; fogR.sortingFudge = 5; // behind the aura flames
            if (wispMat)
            {
                wisps = Make("Body purple wisps", wispMat, 220, out wispR);
                col = wisps.colorOverLifetime; col.enabled = true; col.color = Fade(0.1f, 0.6f);
                wispR.renderMode = ParticleSystemRenderMode.Stretch; wispR.velocityScale = 0.08f; wispR.lengthScale = 2.2f;
            }
        }

        Vector3 BonePoint(float spread)
        {
            var bones = C.EmitBones;
            Transform bone = bones.Length > 0 ? bones[Mathf.Min(bones.Length - 1, (int)(C.Random01() * bones.Length))] : null;
            Vector3 p = bone ? bone.position : C.Chest;
            return p + Random.insideUnitSphere * spread * C.Height;
        }

        public override void Apply(in AscensionFrame f, float previousTime, float dt)
        {
            if (!fog) return;
            var p = C.Profile; float h = C.Height;
            if (!fog.isPlaying) fog.Play();
            var anchor = C.BodyAnchor;
            var up = Vector3.up; // local body axis
            // Fog: slow, swelling dark puffs drifting along the body axis.
            float fogRate = (f.Persistent ? p.FogRate : p.TransformationFogRate) * Mathf.Clamp01(f.Fog);
            fogClock += dt * fogRate;
            var ep = new ParticleSystem.EmitParams();
            var dark = AscensionContext.Ldr(Color.Lerp(p.FogEdgeColor, p.GoldMid, f.Gold), out _);
            while (fogClock >= 1)
            {
                fogClock -= 1;
                // Behind and around the silhouette (relative to the camera) so the fog frames the body instead of hiding it.
                var wp = BonePoint(0.1f);
                if (C.Camera)
                {
                    var toCam = Vector3.ProjectOnPlane(C.Camera.transform.position - wp, C.BodyUp).normalized;
                    var side = Vector3.Cross(C.BodyUp, toCam);
                    wp += -toCam * h * C.Range(0.12f, 0.3f) + side * h * C.Range(-0.22f, 0.22f);
                }
                ep.position = anchor.InverseTransformPoint(wp);
                ep.velocity = up * h * C.Range(0.02f, 0.12f) + Random.insideUnitSphere * h * 0.08f;
                ep.startSize = h * C.Range(p.FogSizeMin, p.FogSizeMax);
                ep.startLifetime = C.Range(0.6f, 1.1f);
                ep.rotation = C.Range(0, 360);
                ep.startColor = new Color(dark.r, dark.g, dark.b, C.Range(0.6f, 1f));
                fog.Emit(ep, 1);
            }
            Block.Clear(); Block.SetFloat(Intensity, p.FogEdgeIntensity); Block.SetFloat(Occlude, p.FogDarkness); Block.SetFloat(EdgeGlow, 0.9f); fogR.SetPropertyBlock(Block);

            if (wisps)
            {
                if (!wisps.isPlaying) wisps.Play();
                wispClock += dt * p.WispRate * Mathf.Clamp01(f.Wisps);
                Color a = Color.Lerp(p.ChargeMid, p.GoldMid, f.Gold), b = Color.Lerp(p.ChargeEdge, p.GoldCore, f.Gold);
                var la = AscensionContext.Ldr(a, out _); var lb = AscensionContext.Ldr(b, out _);
                while (wispClock >= 1)
                {
                    wispClock -= 1;
                    ep.position = anchor.InverseTransformPoint(BonePoint(0.08f));
                    ep.velocity = up * h * C.Range(1.2f, 2.8f) + Random.insideUnitSphere * h * 0.25f;
                    ep.startSize = h * C.Range(0.025f, 0.06f);
                    ep.startLifetime = C.Range(0.25f, 0.55f);
                    ep.rotation = 0;
                    ep.startColor = Color.Lerp(la, lb, C.Random01());
                    wisps.Emit(ep, 1);
                }
                Block.Clear(); Block.SetFloat(Intensity, 2.6f); Block.SetFloat(Occlude, 0f); wispR.SetPropertyBlock(Block);
            }
            fogClock = Mathf.Min(fogClock, 4); wispClock = Mathf.Min(wispClock, 4);
        }

        public override void Clear()
        {
            fogClock = wispClock = 0;
            if (fog) fog.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (wisps) wisps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
