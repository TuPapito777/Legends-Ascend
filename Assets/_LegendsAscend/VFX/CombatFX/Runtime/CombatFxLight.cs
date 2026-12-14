using UnityEngine;

namespace LegendsAscend.VFX.CombatFX
{
    [DisallowMultipleComponent]
    public sealed class CombatFxLight : MonoBehaviour
    {
        Light lamp;
        void Ensure()
        {
            if (lamp) return;
            var go = new GameObject("Impact illumination"); go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 1.2f;
            lamp = go.AddComponent<Light>(); lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None; lamp.enabled = false;
        }
        public void Begin(CombatFxCue cue) { Ensure(); lamp.color = new Color(Mathf.Clamp01(cue.Color.r), Mathf.Clamp01(cue.Color.g), Mathf.Clamp01(cue.Color.b)); }
        public void Tick(CombatFxCue cue, float t, float strength)
        {
            if (!lamp) return;
            lamp.enabled = strength > .025f;
            lamp.intensity = (cue.Kind == CombatFxKind.Pillars ? 20f : 12f) * strength;
            lamp.range = (cue.Kind == CombatFxKind.Pillars ? 18f : 8f) * cue.Scale * Mathf.Lerp(.65f, 1f, strength);
            lamp.transform.localPosition = cue.Kind == CombatFxKind.StormOrb ? Vector3.up * 2.7f * cue.Scale : Vector3.up * 1.2f * cue.Scale;
        }
        public void End() { if (lamp) lamp.enabled = false; }
    }
}
