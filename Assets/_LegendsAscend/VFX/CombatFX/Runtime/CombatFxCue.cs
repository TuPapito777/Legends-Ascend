using UnityEngine;

namespace LegendsAscend.VFX.CombatFX
{
    public enum CombatFxKind
    {
        Burst, Lightning, Shockwave, ChromaticHit, RadialBlurHit, DashWake,
        EnergyRings, LensFlare, StormOrb, Pillars, EjectedSparks, GroundScars,
        DynamicLight, SmokeDebris
    }

    // Independent visual cue. Call Play on a pre-created instance; never drives damage or movement.
    [DisallowMultipleComponent]
    public sealed class CombatFxCue : MonoBehaviour
    {
        public CombatFxKind Kind;
        [ColorUsage(true, true)] public Color Color = new Color(.07f, 1.8f, 5f, 1f);
        [Min(.01f)] public float Duration = .5f;
        [Min(.01f)] public float Scale = 1f;
        [Min(0f)] public float Intensity = 1f;
        public bool PlayOnEnable;
        public bool Loop;
        public Transform Target;
        public Material EnergyMaterial;
        public Material SoftMaterial;
        public AnimationCurve IntensityCurve = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(.08f, 1f), new Keyframe(.32f, .72f), new Keyframe(1f, 0f));

        CombatFxGeometry geometry;
        CombatFxParticles particles;
        CombatFxLight lighting;
        CombatFxScreenPulse screen;
        float start;
        bool playing;
        public bool IsPlaying { get { return playing; } }

        void Awake()
        {
            geometry = GetComponent<CombatFxGeometry>();
            particles = GetComponent<CombatFxParticles>();
            lighting = GetComponent<CombatFxLight>();
            screen = GetComponent<CombatFxScreenPulse>();
        }

        void OnEnable() { if (PlayOnEnable) Play(); }

        public void Play()
        {
            start = Time.time;
            playing = true;
            if (geometry) geometry.Begin(this);
            if (particles) particles.Begin(this);
            if (lighting) lighting.Begin(this);
            if (screen) screen.Begin(this);
        }

        public void Stop()
        {
            playing = false;
            if (geometry) geometry.End();
            if (particles) particles.End();
            if (lighting) lighting.End();
            if (screen) screen.End();
        }

        void Update()
        {
            if (!playing) return;
            float t = (Time.time - start) / Duration;
            if (t >= 1f)
            {
                if (Loop) { Play(); return; }
                Stop(); return;
            }
            float strength = Intensity * Mathf.Max(0f, IntensityCurve.Evaluate(t));
            if (geometry) geometry.Tick(this, t, strength);
            if (lighting) lighting.Tick(this, t, strength);
            if (screen) screen.Tick(this, t, strength);
        }
    }
}
