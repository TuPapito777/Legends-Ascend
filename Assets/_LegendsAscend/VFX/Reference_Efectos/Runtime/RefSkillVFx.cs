using LegendsAscend.SkillV;
using UnityEngine;

namespace LegendsAscend.Vfx.ReferenceEfectos
{
    // Anime accents of skill V ("efectos" reference language, recoloured to V's purple slash palette), layered on top of
    // SkillVVfx (which keeps the darkening, slash sequence and impact frame):
    //  power gather  -> energy drawn into the raised blade, crackle around the body growing with ChargeProgress;
    //  vanish        -> ink/shadow burst, streak to the sky, broken ring;
    //  slashing      -> energy crescents and lightning flickering across the cut area;
    //  final slash   -> one wide horizontal crescent + beam;
    //  final impact  -> rings, pillar, sparks, residual crackle, screen ripple;
    //  reappear      -> ink puff and a small ring.
    // Reads SkillVAbility events/telemetry only: never touches damage, cooldown, targets or movement.
    [DefaultExecutionOrder(10040), DisallowMultipleComponent]
    public sealed class RefSkillVFx : MonoBehaviour
    {
        public SkillVAbility Ability;
        public RefShadowTrail Shadow;
        [Range(0f, 3f)] public float Intensity = 1f;
        [Tooltip("Use the slash colours of SkillVSettings when present; otherwise the colours below.")]
        public bool UseSettingsPalette = true;
        [ColorUsage(false, true)] public Color Halo = new Color(1.2f, .08f, 3f);
        [ColorUsage(false, true)] public Color Deep = new Color(.4f, .02f, 1.3f);
        [Tooltip("Radius of the slash area (metres). 0 = SkillVTargets.Radius.")]
        [Min(0f)] public float AreaRadius = 0f;
        public bool ScreenEffects = true;

        SkillVTargets targets;
        float crackleTimer, convergeTimer, slashTimer, lightTimer;

        void Awake()
        {
            if (!Ability) Ability = GetComponent<SkillVAbility>();
            if (!Shadow) Shadow = GetComponent<RefShadowTrail>();
            targets = GetComponent<SkillVTargets>();
        }

        void OnEnable()
        {
            if (!Ability) return;
            Ability.Started += OnStarted; Ability.Vanished += OnVanished; Ability.FinalSlash += OnFinalSlash;
            Ability.FinalImpact += OnFinalImpact; Ability.Reappeared += OnReappeared;
        }

        void OnDisable()
        {
            if (!Ability) return;
            Ability.Started -= OnStarted; Ability.Vanished -= OnVanished; Ability.FinalSlash -= OnFinalSlash;
            Ability.FinalImpact -= OnFinalImpact; Ability.Reappeared -= OnReappeared;
        }

        float K => Intensity;
        Vector3 Chest => transform.position + Vector3.up * .95f;
        Vector3 Ground => transform.position + Vector3.up * .05f;
        float Radius => AreaRadius > 0f ? AreaRadius : targets ? targets.Radius : 5f;
        Color HaloC => UseSettingsPalette && Ability && Ability.Settings ? Ability.Settings.SlashHalo : Halo;
        Color DeepC => HaloC * .35f;
        RefFx.TintScope Tint() => RefFx.Tint(HaloC, UseSettingsPalette && Ability && Ability.Settings ? DeepC : Deep);

        Vector3 Forward
        {
            get { var f = Vector3.ProjectOnPlane(transform.forward, Vector3.up); return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward; }
        }

        void OnStarted()
        {
            crackleTimer = convergeTimer = slashTimer = lightTimer = 0f;
            using (Tint())
            {
                RefFx.Ring(Ground, Vector3.up, 1.8f, .4f, .32f, false, .7f * K, true);
                RefFx.Glow(Chest, .4f, 1.2f, .3f, .6f * K, transform, true);
                RefFx.Flash(Chest, 4f * K, 5f, .3f, true);
            }
        }

        void OnVanished()
        {
            Vector3 chest = Chest;
            // 03-12 user ("que no sea tan oscuro"): the body becomes energy instead of black ink; no light column
            var e = RefEnergyBody.On(Ability ? (Component)Ability : this);
            if (e) e.Ghost(Vector3.zero, Forward, .45f, .9f, .3f, 0f, .25f);
            using (Tint())
            {
                RefFx.Glitter(chest, .8f, 24, .6f);
                RefFx.Flare(chest, 1.6f * K, .14f, 1f * K);
                RefFx.Sparks(chest, 30, 4f, 12f, .4f, Vector3.up * 1.2f, .8f, .05f);
                RefFx.Ring(Ground, Vector3.up, .3f, 2.6f, .36f, true, .9f * K, true);
                RefFx.Flash(chest, 8f * K, 8f, .25f, true);
            }
            RefFx.Shake(.015f);
        }

        void OnFinalSlash()
        {
            Vector3 fwd = Forward, c = Chest + fwd * 1.2f;
            using (Tint())
            {
                RefFx.ForceWave(c, Quaternion.LookRotation(fwd), 1.5f, Radius * 1.2f, .4f, fwd * 1.5f, 1.4f * K, true);
                RefFx.ForceWave(c, Quaternion.LookRotation(fwd) * Quaternion.Euler(0f, 0f, 180f), 1.2f, Radius, .34f, fwd, 1f * K, true, .03f);
                RefFx.Slash(c, Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, -12f), .8f, Radius * .9f, .35f, fwd * .6f, 1.3f * K);
            }
        }

        void OnFinalImpact()
        {
            float R = Radius, k = K;
            Vector3 c = transform.position + Forward * (R * .4f), g = c + Vector3.up * .05f;
            using (Tint())
            {
                RefFx.Flare(c + Vector3.up * 1.2f, 2.6f * k, .2f, 1f * k);
                RefFx.Glow(c + Vector3.up * 1f, 1.2f, 3f, .3f, .6f * k);
                // new (03-12): a flower of solid purple slash crescents opening around the blow
                for (int i = 0; i < 6; i++)
                {
                    Quaternion rot = Quaternion.Euler(0f, i * 60f + Random.Range(-10f, 10f), 0f) * Quaternion.Euler(0f, 0f, Random.Range(-25f, 25f));
                    RefFx.Slash(g + Vector3.up * Random.Range(.5f, 1.3f), rot, .6f, R * Random.Range(.55f, .8f), .38f, rot * Vector3.forward * 1.2f, 1.1f * k, i * .025f);
                }
                RefFx.Ring(g, Vector3.up, .5f, R * 1.8f, .55f, true, .9f * k, true);
                RefFx.Ring(g, Vector3.up, .3f, R * 1.2f, .4f, false, 1f * k, true, .05f);
                RefFx.Ring(g, Vector3.up, .3f, R * 2.4f, .7f, false, .7f * k, true, .12f);
                RefFx.Sparks(c + Vector3.up * .6f, 70, 4f, 16f, .5f, Vector3.up * .6f, 1f, .05f);
                RefFx.Glitter(c + Vector3.up * 1.4f, R * .8f, 60, 1.2f);
                RefFx.Smoke(g, 16, 2f, 1.4f, Vector3.up * .7f, R * .6f);
                RefFx.Flash(c + Vector3.up * 2f, 18f * k, 14f, .45f, true);
            }
            RefFx.Shake(.05f);
        }

        void OnReappeared()
        {
            var e = RefEnergyBody.On(Ability ? (Component)Ability : this);
            if (e) e.Overlay(.06f, .3f, Forward, .2f);   // energy first, then the body
            using (Tint())
            {
                RefFx.Glitter(Chest, .6f, 14, .4f);
                RefFx.Ring(Ground, Vector3.up, .2f, 1.6f, .3f, false, .7f * K, true);
                RefFx.Glow(Chest, 1f, .3f, .16f, .7f * K, null, true);
            }
        }

        void LateUpdate()
        {
            if (!Ability || !Ability.IsActive) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            switch (Ability.State)
            {
                case SkillVAbility.Phase.Forward:
                case SkillVAbility.Phase.Raise:
                case SkillVAbility.Phase.Strike: TickGather(dt); break;
                case SkillVAbility.Phase.Slashing: TickSlashing(dt); break;
            }
        }

        // power accumulation while the sword is raised: rate and reach grow with ChargeProgress
        void TickGather(float dt)
        {
            float p = Ability.ChargeProgress, k = K;
            Vector3 chest = Chest, top = transform.position + Vector3.up * 2.1f;   // raised blade height (approx.)
            using (Tint())
            {
                if ((convergeTimer -= dt) <= 0f)
                {
                    convergeTimer = .05f;
                    RefFx.Converge(Vector3.Lerp(chest, top, p), 1.2f + 1.2f * p, 2 + Mathf.RoundToInt(5 * p), .24f);
                }
                if ((crackleTimer -= dt) <= 0f)
                {   // soft rising energy specks instead of crackling lightning
                    crackleTimer = Mathf.Lerp(.2f, .08f, p);
                    RefFx.Glitter(chest + Vector3.up * .3f, .5f + .4f * p, 3, .5f);
                }
                if ((lightTimer -= dt) <= 0f) { lightTimer = .18f; RefFx.Flash(chest, (3f + 6f * p) * k, 5f, .22f, true); }
            }
        }

        // the player is invisible: flickering cut energy over the whole area
        void TickSlashing(float dt)
        {
            lightTimer -= dt;
            if ((slashTimer -= dt) > 0f) return;
            slashTimer = Random.Range(.1f, .16f);   // 03-12: fewer, cleaner cuts
            float R = Radius, k = K;
            float ang = Random.Range(0f, Mathf.PI * 2f), r = Mathf.Sqrt(Random.value) * R;
            Vector3 p = transform.position + new Vector3(Mathf.Cos(ang) * r, Random.Range(.6f, 1.8f), Mathf.Sin(ang) * r);
            Vector3 dir = Random.onUnitSphere; dir.y *= .5f; if (dir.sqrMagnitude < 1e-3f) dir = Vector3.forward;
            using (Tint())
            {
                RefFx.Slash(p, Quaternion.LookRotation(dir.normalized, Random.onUnitSphere), .4f, Random.Range(1.1f, 1.8f), .22f, dir.normalized * .5f, Random.Range(.8f, 1.1f) * k);
                RefFx.Sparks(p, 6, 2f, 7f, .25f, dir * .5f, 1f, .035f);
                if (lightTimer <= 0f) { lightTimer = .3f; RefFx.Flash(p, 8f * k, 7f, .15f, true); }
            }
        }
    }
}
