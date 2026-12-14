using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Vfx.Ascension
{
    // Rising energy streams (stretched streaks), embers/sparks and low ground mist. Built in code, pooled by Unity.
    public sealed class AscensionParticleLayer : AscensionLayer
    {
        readonly Material streakMat, mistMat, sparkMat;
        static readonly int Intensity = Shader.PropertyToID("_Intensity");
        ParticleSystem streams, sparks, mist;
        ParticleSystemRenderer streamsR, sparksR, mistR;

        public AscensionParticleLayer(Material streak, Material mist, Material spark) { streakMat = streak; mistMat = mist; sparkMat = spark; }

        ParticleSystem Make(string name, Material mat, int max, out ParticleSystemRenderer renderer)
        {
            var go = new GameObject(name); go.transform.SetParent(C.Root, false);
            go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = true; main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.scalingMode = ParticleSystemScalingMode.Shape;
            var em = ps.emission; em.rateOverTime = 0;
            renderer = go.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            return ps;
        }

        protected override void Build()
        {
            float h = C.Height; var p = C.Profile;
            streams = Make("Rising energy streams", streakMat, p.MaxStreamParticles, out streamsR);
            var m = streams.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(3.5f * h, 7.5f * h); m.startSize = new ParticleSystem.MinMaxCurve(0.03f * h, 0.08f * h);
            var sh = streams.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 4; sh.radius = 1.0f * h; sh.radiusThickness = 0.85f;
            var vel = streams.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f); vel.orbitalY = new ParticleSystem.MinMaxCurve(0f, 0f); vel.orbitalZ = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f); vel.radial = new ParticleSystem.MinMaxCurve(-0.4f * h, 0.15f * h);
            vel.x = vel.y = vel.z = new ParticleSystem.MinMaxCurve(0);
            var col = streams.colorOverLifetime; col.enabled = true; col.color = FadeGradient(0.05f, 0.7f);
            streamsR.renderMode = ParticleSystemRenderMode.Stretch; streamsR.velocityScale = 0.09f; streamsR.lengthScale = 2.5f;
            streamsR.sortingFudge = -2;

            sparks = Make("Energy sparks", sparkMat, 160, out sparksR);
            m = sparks.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * h, 5f * h); m.startSize = new ParticleSystem.MinMaxCurve(0.02f * h, 0.05f * h);
            m.gravityModifier = -0.15f;
            sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35; sh.radius = 0.6f * h;
            var noise = sparks.noise; noise.enabled = true; noise.strength = 1.4f * h; noise.frequency = 1.6f; noise.scrollSpeed = 1.2f;
            col = sparks.colorOverLifetime; col.enabled = true; col.color = FadeGradient(0.02f, 0.5f);
            sparksR.renderMode = ParticleSystemRenderMode.Stretch; sparksR.velocityScale = 0.04f; sparksR.lengthScale = 1.2f;

            mist = Make("Ground energy mist", mistMat, 60, out mistR);
            m = mist.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f * h, 0.4f * h); m.startSize = new ParticleSystem.MinMaxCurve(1.0f * h, 2.2f * h);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            sh = mist.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.6f * h; sh.radiusThickness = 1;
            col = mist.colorOverLifetime; col.enabled = true; col.color = FadeGradient(0.3f, 0.5f);
            var sz = mist.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.7f, 1, 1.3f));
            mistR.renderMode = ParticleSystemRenderMode.Billboard;
        }

        static Gradient FadeGradient(float fadeIn, float hold)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, fadeIn), new GradientAlphaKey(0.8f, hold), new GradientAlphaKey(0, 1) });
            return g;
        }

        void Drive(ParticleSystem ps, ParticleSystemRenderer r, float rate, Color a, Color b, float intensity)
        {
            var em = ps.emission; em.rateOverTime = rate;
            var main = ps.main; main.startColor = new ParticleSystem.MinMaxGradient(AscensionContext.Ldr(a, out _), AscensionContext.Ldr(b, out _));
            if (rate > 0.01f && !ps.isPlaying) ps.Play(); else if (rate <= 0.01f && ps.isEmitting) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Block.Clear(); Block.SetFloat(Intensity, intensity); r.SetPropertyBlock(Block);
        }

        public override void Apply(in AscensionFrame f, float previousTime, float dt)
        {
            var p = C.Profile;
            streams.transform.position = C.Feet + Vector3.up * 0.02f;
            sparks.transform.position = C.BodyBase; sparks.transform.rotation = Quaternion.FromToRotation(Vector3.forward, C.BodyUp); mist.transform.position = C.Feet + Vector3.up * 0.1f * C.Height;
            Color a = Color.Lerp(p.ChargeMid, p.GoldMid, f.Gold), b = Color.Lerp(p.ChargeEdge, p.GoldCore, f.Gold);
            Drive(streams, streamsR, 260 * f.Streams, a, b, 3.2f);
            Drive(sparks, sparksR, f.Persistent ? 0 : 70 * Mathf.Max(f.Lightning, f.Streams * 0.5f), Color.Lerp(p.ChargeCore, p.GoldCore, f.Gold), Color.white, 4f);
            Drive(mist, mistR, f.Persistent ? 0 : 14 * Mathf.Clamp01(f.Gather * 1.2f) * (1 - f.Gold), p.ChargeMid, p.ChargeGround, 0.15f);
        }

        public override void Clear()
        {
            foreach (var ps in new[] { streams, sparks, mist }) if (ps) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
