using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LegendsAscend.VFX.CombatFX
{
    [DefaultExecutionOrder(-1000)]
    internal sealed class CombatFxChromaticManager : MonoBehaviour
    {
        public Volume Target;
        void Update() { if (Target) Target.weight = 0f; }
    }

    // One chromatic Volume shared by every combat cue; scene vignette remains untouched.
    [DisallowMultipleComponent]
    public sealed class CombatFxScreenPulse : MonoBehaviour
    {
        static Volume shared;
        static VolumeProfile profile;

        static void Ensure()
        {
            if (shared) return;
            var go = new GameObject("Combat FX chromatic pulse (shared)");
            shared = go.AddComponent<Volume>();
            go.AddComponent<CombatFxChromaticManager>().Target = shared;
            shared.isGlobal = true;
            shared.priority = 1f;
            shared.weight = 0f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Combat FX chromatic only";
            profile.Add<ChromaticAberration>(true).intensity.Override(.65f);
            shared.sharedProfile = profile;
        }

        public void Begin(CombatFxCue cue)
        {
            Ensure();
            if (cue.Kind == CombatFxKind.Burst || cue.Kind == CombatFxKind.Shockwave || cue.Kind == CombatFxKind.RadialBlurHit)
            {
                var settings = cue.Kind == CombatFxKind.Shockwave ? CombatFxWarpSettings.Shockwave : CombatFxWarpSettings.HeavyImpact;
                settings.Duration = cue.Duration;
                if (cue.Kind == CombatFxKind.RadialBlurHit) { settings.Refraction *= .25f; settings.RingEndRadius *= .6f; }
                CombatFxScreenWarp.Play(transform.position, settings);
            }
        }

        public void Tick(CombatFxCue cue, float t, float strength)
        {
            if (!shared) return;
            float weight = Mathf.Clamp01(strength * (1f - Mathf.SmoothStep(0f, 1f, t)));
            shared.weight = Mathf.Max(shared.weight, weight);
        }

        public void End() { }
    }
}
