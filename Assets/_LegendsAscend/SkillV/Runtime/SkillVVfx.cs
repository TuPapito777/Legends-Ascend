using UnityEngine;
using LegendsAscend.Vfx.Ascension;

namespace LegendsAscend.SkillV
{
    // Visuals of skill V. Reuses the transformation's layers (lighting/darkening, ground circle + shockwaves, energy
    // streams, lightning + dark rays, tattoo glow, screen overlay, camera shake/pull-back, Easy Impact Frame) through
    // its OWN profile variant (bigger, stronger), without the aura, fog or golden appearance. Adds the purple slash
    // sequence. Reads the ability's state only; never moves the player or decides gameplay.
    [DefaultExecutionOrder(12650), DisallowMultipleComponent]
    public sealed class SkillVVfx : MonoBehaviour
    {
        public SkillVAbility Ability;
        public event System.Action RapidCut;
        public SkinnedMeshRenderer Body;
        public Camera TargetCamera;
        [Tooltip("Source of the shared Ascension materials / Easy Impact Frame prefab (not modified, not driven).")]
        public AscensionTransformation MaterialSource;
        public Material SlashMaterial;

        AscensionContext ctx; AscensionLayer[] layers; AscensionGroundLayer ground; SkillVSlashLayer slashes;
        AscensionVfxProfile profile;   // runtime clone of Settings.EffectsProfile (asset never modified)
        float vanishClock = -1f;
        LegendsAscend.Vfx.Extra.CameraFxController camFx;
        float clock, prevClock, kick, flashKick, recoverK, darkImpactUntil = -1, lastCharge;
        int chargeWaves, arcsPending; bool built, active, flared;
        float arcClock;
        MeshRenderer perimeter; Mesh perimeterMesh; MaterialPropertyBlock pblock;
        static readonly int RColor = Shader.PropertyToID("_Color"), RHot = Shader.PropertyToID("_Hot"), RInt = Shader.PropertyToID("_Intensity"),
            RArcs = Shader.PropertyToID("_Arcs"), RErode = Shader.PropertyToID("_Erode"), RTrail = Shader.PropertyToID("_Trail"), RSpin = Shader.PropertyToID("_Spin");

        void OnEnable()
        {
            if (!Ability) return;
            Ability.Started += OnStarted; Ability.Vanished += OnVanished; Ability.FinalSlash += OnFinal; Ability.FinalImpact += OnFinalImpact; Ability.Finished += OnFinished;
        }
        void OnDisable()
        {
            if (Ability) { Ability.Started -= OnStarted; Ability.Vanished -= OnVanished; Ability.FinalSlash -= OnFinal; Ability.FinalImpact -= OnFinalImpact; Ability.Finished -= OnFinished; }
            ClearAll(); active = false;
        }
        void OnDestroy()
        {
            if (layers != null) foreach (var l in layers) l.Dispose();
            slashes?.Dispose();
            if (ctx != null && ctx.Root) Destroy(ctx.Root.gameObject);
            if (profile) Destroy(profile);
            if (perimeterMesh) Destroy(perimeterMesh);
        }

        bool EnsureBuilt()
        {
            if (built) return true;
            var s = Ability ? Ability.Settings : null;
            if (!s || !s.EffectsProfile || !Body || !MaterialSource) { Debug.LogWarning("[Skill V] Missing settings/profile/body/material source.", this); return false; }
            profile = Instantiate(s.EffectsProfile); profile.name = s.EffectsProfile.name + " (runtime)";
            profile.ShockwaveTimes = new float[0]; profile.FlashAt = -10; profile.ExplosionAt = -10;   // all events driven here
            var root = new GameObject("Skill V VFX (runtime)").transform;
            ctx = new AscensionContext { Profile = profile, Player = Ability.transform, Root = root, Body = Body, Camera = TargetCamera ? TargetCamera : Camera.main };
            ctx.InitBody(); ctx.UpdateAnchors();
            camFx = ctx.Camera ? ctx.Camera.GetComponent<LegendsAscend.Vfx.Extra.CameraFxController>() : null;
            var m = MaterialSource;
            ground = new AscensionGroundLayer(m.GroundMaterial, m.RingMaterial, m.DomeMaterial, null);
            layers = new AscensionLayer[]
            {
                new AscensionCameraLayer(),
                new AscensionLightingLayer(),
                ground,
                new AscensionParticleLayer(m.StreakMaterial, m.MistMaterial, m.SparkMaterial),
                new AscensionLightningLayer(m.BoltMaterial, m.DarkBoltMaterial),
                new AscensionSkinLayer(m.SkinMaterial, m.TattooMask),
                new AscensionScreenLayer(m.ScreenMaterial, m.ImpactBackdropMaterial),
                new AscensionImpactFrameLayer(m.ImpactFramePrefab),
            };
            foreach (var l in layers) l.Init(ctx);
            slashes = new SkillVSlashLayer(s, SlashMaterial, m.BoltMaterial, root, ctx.Height);
            // Persistent energy perimeter (reference: thin bright circle on the ground around the whole scene).
            perimeterMesh = AscensionMeshes.Annulus(192, 0.985f);
            perimeter = AscensionContext.Surface("Skill V energy perimeter", root, perimeterMesh, m.RingMaterial);
            pblock = new MaterialPropertyBlock();
            slashes.CutSpawned += k =>
            {
                kick = Mathf.Max(kick, k); flashKick = Mathf.Max(flashKick, k * 0.35f); ctx.StrikeEnergy = 1f;
                if (Ability.State == SkillVAbility.Phase.Slashing) RapidCut?.Invoke();
            };
            built = true; return true;
        }

        void OnStarted()
        {
            if (!EnsureBuilt()) return;
            ClearAll(true); active = true; clock = prevClock = 0; vanishClock = -1f; chargeWaves = 0; recoverK = 0; lastCharge = 0; flared = false; arcsPending = 0;
            ctx.UpdateAnchors(); ground.Trigger(false); flashKick = 0.5f; kick = 0.6f;   // opening burst
        }
        void OnVanished()
        {
            if (!active) return;
            darkImpactUntil = clock + Ability.Settings.VanishImpactSeconds;    // Easy Impact Frame #1, the instant he vanishes
            vanishClock = clock;
            ground.DomesEnabled = Ability.Settings.ImpactDome; ground.Trigger(true); flashKick = 0.05f; kick = 1f; ctx.StrikeEnergy = 1f;   // no flash on top: the impact frame must read
            if (camFx) camFx.Punch(profile.ExplosionFovPunch * 0.7f);
            arcsPending = Ability.Settings.OpeningArcs; arcClock = 0f;        // wide blade arcs open the sequence
        }
        void OnFinal() { if (active) slashes.SpawnCut(ctx.Camera, 1f, true); }
        void OnFinalImpact()
        {
            if (!active) return;
            darkImpactUntil = clock + Ability.Settings.ImpactFrameSeconds;     // Easy Impact Frame #2 ends the attack
            ground.Trigger(true); flashKick = 0.3f; kick = 1f;
            if (camFx) camFx.Punch(profile.ExplosionFovPunch);
        }
        // natural end: everything clears except the camera, which keeps easing home (no jump with a large pull-back)
        void OnFinished() { ClearAll(true); active = false; }

        void ClearAll(bool keepCamera = false)
        {
            if (layers != null) foreach (var l in layers) if (!keepCamera || !(l is AscensionCameraLayer)) l.Clear();
            slashes?.Clear(); darkImpactUntil = -1; kick = flashKick = 0;
            if (perimeter) perimeter.enabled = false;
        }

        void LateUpdate()
        {
            if (!built) return;
            if (!active) { AscensionCameraLayer.ReturnAll(layers, Time.deltaTime); return; }
            float dt = Time.deltaTime; prevClock = clock; clock += dt;
            ctx.UpdateAnchors();
            var s = Ability.Settings; var p = profile; var ph = Ability.State;
            kick = Mathf.MoveTowards(kick, 0, dt * 5f); flashKick = Mathf.MoveTowards(flashKick, 0, dt * 7f);

            float c = Ability.ChargeProgress;
            bool charging = ph == SkillVAbility.Phase.Forward || ph == SkillVAbility.Phase.Raise || ph == SkillVAbility.Phase.Strike;
            bool slashing = ph == SkillVAbility.Phase.Slashing || ph == SkillVAbility.Phase.Finale;
            if (ph == SkillVAbility.Phase.Recover) recoverK = Mathf.Clamp01(Ability.PhaseTime / Mathf.Max(0.05f, s.RecoverSeconds));
            float keep = 1 - Mathf.SmoothStep(0, 1, recoverK);   // progressive restore of the scene after the attack

            // Charge shockwaves as the power builds (three pulses while the sword rises).
            if (charging) { int want = c > 0.8f ? 3 : c > 0.55f ? 2 : c > 0.3f ? 1 : 0; while (chargeWaves < want) { chargeWaves++; ground.Trigger(false); } }

            // Horizontal flare the instant the sword comes down (reference ~3.0 s).
            if (ph == SkillVAbility.Phase.Strike && !flared) { flared = true; slashes.SpawnCut(ctx.Camera, 1f, false, 2, ctx.Chest); flashKick = Mathf.Max(flashKick, 0.6f); }
            // Opening: a few wide blade arcs in quick succession, then the web of straight cuts builds up and holds.
            if (arcsPending > 0) { arcClock -= dt; if (arcClock <= 0) { arcClock = 0.05f; arcsPending--; slashes.SpawnCut(ctx.Camera, 1f, false, 1); } }
            float st = Ability.PhaseTime;
            float spawnRate = ph == SkillVAbility.Phase.Slashing && st > 0.12f && st < s.SlashDuration
                ? s.SlashCount / (s.SlashDuration * 0.75f) * (st < s.SlashDuration * 0.75f ? 1f : 0.35f) : 0f;
            float boltRate = slashing ? s.ScreenBoltsPerSecond : 0f;
            float endFade = ph == SkillVAbility.Phase.Recover ? 1 - Mathf.Clamp01(Ability.PhaseTime / Mathf.Max(0.05f, s.EndFadeSeconds)) : 1f;
            slashes.Tick(ctx.Camera, dt, spawnRate, boltRate, endFade);
            var f = new AscensionFrame { Time = clock, AuraRadius = 1, AuraShade = 0 };
            float cc = charging ? c : 1f;
            f.Gather = cc;
            f.Darkness = s.ChargeDarkness * (charging ? Mathf.Lerp(0.15f, 1f, c) : s.SlashDarkness) * keep;
            f.Lightning = (charging ? Mathf.Lerp(0.1f, 1f, c) : slashing ? 0.6f : 0.2f) * keep;
            f.Columns = (charging ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.35f, 0.85f, c)) : slashing ? 0.12f : 0f) * keep;
            f.Rings = (charging ? 0.5f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.15f, 0.6f, c)) : 0f);
            f.GroundGlow = (charging ? Mathf.Lerp(0.2f, 1.25f, c) : slashing ? 0.12f : 0.1f) * keep;
            f.Streams = (charging ? Mathf.Lerp(0.2f, 1f, c) : slashing ? 0.25f : 0f) * keep;
            f.Distortion = (charging ? c : 0.5f) * keep;
            f.Silhouette = charging ? s.SilhouetteWhileCharging * c : 0f;
            f.Tattoo = charging ? Mathf.Lerp(0.15f, 1.4f, c) : ph == SkillVAbility.Phase.Recover ? 0.6f * keep : 0f;
            f.Shake = Mathf.Clamp01((charging ? 0.1f + 0.7f * c * c : slashing ? 0.35f : 0.15f) * keep + kick * 0.8f);
            f.Flash = flashKick;
            f.SpeedLines = (charging ? 0.12f * c : slashing ? 0.04f : 0f) * keep;   // 03-12 user: too loaded
            f.Bloom = Mathf.Lerp(0.6f, p.ClimaxBloom, charging ? c : 1f) * keep + flashKick * 0.8f;
            f.Exposure = p.ClimaxExposure * f.Darkness;
            f.LightPower = ((charging ? Mathf.Lerp(0.2f, 1.2f, c) : slashing ? 0.15f : 0.1f) + kick * (charging ? 1.4f : 0.5f)) * keep;
            f.DarkRays = 0f;   // 03-12 user: "que no sea tan oscuro" (dark rays off)
            // Camera: slow pull-back while charging, then a sudden pull-back (eased, with shake) when the strike ends.
            float snapK = vanishClock < 0 ? 0 : Mathf.Clamp01((clock - vanishClock) / s.StrikeDollySnapSeconds);
            float snap = 1 - (1 - snapK) * (1 - snapK) * (1 - snapK);
            f.Dolly = (charging ? s.ChargeDolly * c : Mathf.Lerp(s.ChargeDolly, s.StrikeDolly, snap)) * keep;
            if (vanishClock >= 0 && clock - vanishClock < s.StrikeDollySnapSeconds * 2f) f.Shake = 1f;
            f.DarkImpact = clock < darkImpactUntil ? 1 : 0;
            f.Persistent = false;
            foreach (var l in layers) l.Apply(f, prevClock, dt);

            UpdatePerimeter(s, charging, slashing, keep);
            lastCharge = c;
        }

        void UpdatePerimeter(SkillVSettings s, bool charging, bool slashing, float keep)
        {
            if (!perimeter) return;
            float grow = Mathf.Clamp01(clock / Mathf.Max(0.05f, s.PerimeterGrowSeconds));
            float k = (charging || slashing ? 1f : keep) * keep;
            perimeter.enabled = k > 0.01f; if (!perimeter.enabled) return;
            float r = s.PerimeterRadius * ctx.Height * (1 - Mathf.Pow(1 - grow, 3));
            perimeter.transform.localPosition = new Vector3(0, 0.04f, 0); perimeter.transform.localScale = new Vector3(r, 1, r);
            var p = profile;
            pblock.Clear(); pblock.SetColor(RColor, p.ChargeMid); pblock.SetColor(RHot, new Color(2.6f, 2.0f, 4.2f));
            pblock.SetFloat(RInt, s.PerimeterIntensity * k * (1 + 1.5f * (1 - grow)) * (1 + 0.3f * kick)); pblock.SetFloat(RArcs, 0);
            pblock.SetFloat(RErode, 0.12f); pblock.SetFloat(RTrail, 0.25f); pblock.SetFloat(RSpin, 0.05f);
            perimeter.SetPropertyBlock(pblock);
        }
    }
}
