using UnityEngine;

namespace LegendsAscend.Vfx.Ascension
{
    // Easy Impact Frames (Vefects) played right before the aura erupts, in a BLACK variant: the pack's own
    // "Invert" custom-data channel (Custom1.y, prefab default 1 = white) is set to 0 for the black look. One instance is created once and reused;
    // the third-party prefab and material are never modified.
    public sealed class AscensionImpactFrameLayer : AscensionLayer
    {
        readonly GameObject prefab;
        GameObject instance; ParticleSystem[] systems;
        bool playing;
        static readonly int Boost = Shader.PropertyToID("_Boost");

        public AscensionImpactFrameLayer(GameObject prefab) { this.prefab = prefab; }

        protected override void Build()
        {
            if (!prefab) return;
            var holder = new GameObject("Impact frame holder"); holder.SetActive(false); // blocks playOnAwake while instantiating
            instance = Object.Instantiate(prefab, holder.transform);
            instance.name = "Dark Easy Impact Frame";
            instance.transform.SetParent(C.Root, false);
            Object.Destroy(holder);
            systems = instance.GetComponentsInChildren<ParticleSystem>(true);
            foreach (var ps in systems)
            {
                var main = ps.main; main.playOnAwake = false; main.loop = true; main.stopAction = ParticleSystemStopAction.None;
                var cd = ps.customData;
                if (cd.enabled && cd.GetMode(ParticleSystemCustomData.Custom1) == ParticleSystemCustomDataMode.Vector && cd.GetVectorComponentCount(ParticleSystemCustomData.Custom1) >= 2)
                    cd.SetVector(ParticleSystemCustomData.Custom1, 1, new ParticleSystem.MinMaxCurve(C.Profile.DarkImpactInvert ? 0f : 1f));
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            instance.SetActive(false);
        }

        public override void Apply(in AscensionFrame f, float previousTime, float dt)
        {
            if (!instance) return;
            bool on = f.DarkImpact > 0;
            var cam = C.Camera ? C.Camera.transform : null;
            if (on && !playing)
            {
                instance.SetActive(true);
                foreach (var ps in systems) { ps.Clear(true); ps.Play(false); }
                playing = true;
            }
            else if (!on && playing) { Clear(); return; }
            // glued in front of the camera EVERY frame it is visible: it used to be placed once, so the camera
            // pull-back that starts on the same frame (C/V) left it behind and the frame barely showed
            if (playing)
            {
                if (cam) instance.transform.SetPositionAndRotation(cam.position + cam.forward * 1.2f, cam.rotation);
                else instance.transform.SetPositionAndRotation(C.Chest, Quaternion.identity);
            }
        }

        public override void Clear()
        {
            playing = false;
            if (!instance) return;
            if (systems != null) foreach (var ps in systems) if (ps) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            instance.SetActive(false);
        }

        public override void Dispose() { if (instance) Object.Destroy(instance); }
    }
}
