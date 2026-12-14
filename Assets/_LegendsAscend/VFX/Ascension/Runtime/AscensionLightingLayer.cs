using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LegendsAscend.Vfx.Ascension
{
    // Energy point lights, temporary environment darkening (sun + ambient, restored exactly) and a runtime-only
    // global Volume (Bloom / exposure / contrast / vignette / chromatic aberration). No project asset is modified.
    public sealed class AscensionLightingLayer : AscensionLayer
    {
        Light core, ground;
        Light[] suns; float[] sunBase;
        float ambientBase, reflectionBase; bool captured;
        GameObject volumeGo; Volume volume; VolumeProfile profile;
        Bloom bloom; ColorAdjustments color; Vignette vignette; ChromaticAberration chroma;

        Light MakeLight(string name, float range)
        {
            var go = new GameObject(name); go.transform.SetParent(C.Root, false);
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = range; l.shadows = LightShadows.None; l.intensity = 0; l.enabled = false;
            return l;
        }

        protected override void Build()
        {
            float h = C.Height;
            core = MakeLight("Ascension core light", 6f * h); ground = MakeLight("Ascension ground light", 9f * h);
            volumeGo = new GameObject("Ascension runtime volume"); volumeGo.transform.SetParent(C.Root, false);
            volume = volumeGo.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 60; volume.weight = 0;
            profile = ScriptableObject.CreateInstance<VolumeProfile>(); profile.name = "Ascension runtime profile (not an asset)";
            bloom = profile.Add<Bloom>(true); color = profile.Add<ColorAdjustments>(true); vignette = profile.Add<Vignette>(true); chroma = profile.Add<ChromaticAberration>(true);
            bloom.threshold.Override(0.95f); bloom.scatter.Override(0.72f);
            vignette.color.Override(Color.black); vignette.smoothness.Override(0.55f);
            volume.sharedProfile = profile;
        }

        void Capture()
        {
            if (captured) return;
            var all = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            int n = 0; foreach (var l in all) if (l.type == LightType.Directional && l.enabled) n++;
            suns = new Light[n]; sunBase = new float[n]; n = 0;
            foreach (var l in all) if (l.type == LightType.Directional && l.enabled) { suns[n] = l; sunBase[n] = l.intensity; n++; }
            ambientBase = RenderSettings.ambientIntensity; reflectionBase = RenderSettings.reflectionIntensity; captured = true;
        }

        void Restore()
        {
            if (!captured) return;
            for (int i = 0; i < suns.Length; i++) if (suns[i]) suns[i].intensity = sunBase[i];
            RenderSettings.ambientIntensity = ambientBase; RenderSettings.reflectionIntensity = reflectionBase; captured = false;
        }

        public override void Apply(in AscensionFrame f, float previousTime, float dt)
        {
            var p = C.Profile; float h = C.Height;
            float dark = Mathf.Clamp01(f.Darkness) * p.EnvironmentDarkening;
            if (dark <= 0.0001f) Restore(); // stop owning the scene lighting once it is back to normal
            else
            {
                Capture();
                for (int i = 0; i < suns.Length; i++) if (suns[i]) suns[i].intensity = sunBase[i] * (1 - dark);
                RenderSettings.ambientIntensity = ambientBase * (1 - dark * 0.85f);
                RenderSettings.reflectionIntensity = reflectionBase * (1 - dark * 0.85f);
            }

            C.StrikeEnergy = Mathf.MoveTowards(C.StrikeEnergy, 0, dt * 6);
            float flicker = 1 + C.StrikeEnergy * C.Range(0.3f, 0.9f);
            var lc = Color.Lerp(p.ChargeLight, p.GoldLight, f.Gold);
            float power = f.LightPower * p.PointLightIntensity * flicker;
            core.enabled = ground.enabled = power > 0.01f;
            core.transform.position = C.Chest + Vector3.up * 0.15f * h; ground.transform.position = C.Feet + Vector3.up * 0.25f * h;
            core.color = lc; ground.color = Color.Lerp(lc, Color.Lerp(p.ChargeGround, p.GoldMid, f.Gold) / Mathf.Max(1, p.ChargeGround.maxColorComponent), 0.5f);
            core.intensity = power * 0.6f; ground.intensity = power * (f.Persistent ? 0.25f : 1f);
            ground.transform.position = f.Persistent ? C.BodyBase + C.BodyUp * 0.25f * h : ground.transform.position;

            volume.weight = 1;
            bloom.intensity.Override(f.Bloom);
            bloom.tint.Override(Color.Lerp(new Color(1f, 0.75f, 0.95f), new Color(1f, 0.85f, 0.6f), f.Gold));
            color.postExposure.Override(f.Exposure);
            color.contrast.Override(Mathf.Lerp(0, 28, Mathf.Clamp01(f.Darkness)));
            color.saturation.Override(Mathf.Lerp(0, 12, Mathf.Clamp01(f.Darkness)));
            vignette.intensity.Override(0.42f * Mathf.Clamp01(f.Darkness));
            chroma.intensity.Override(Mathf.Min(0.3f, 0.12f * f.Darkness + 0.4f * f.Shake * f.Shake));
        }

        public override void Clear()
        {
            Restore();
            if (core) { core.enabled = false; ground.enabled = false; }
            if (volume) volume.weight = 0;
            C.StrikeEnergy = 0;
        }

        public override void Dispose() { Restore(); if (profile) Object.Destroy(profile); }
    }
}
