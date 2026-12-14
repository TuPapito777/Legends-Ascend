using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SwordCharge;
using UnityEngine;

namespace LegendsAscend.Vfx.ReferenceEfectos
{
    // Anime accents of the X charge ("efectos" reference language, recoloured to the charge's purple): ignition with
    // energy drawn into the blade + a ring at the feet, lightning crawling along the charged blade while it lasts,
    // a forward release when an attack consumes the charge and a short fizzle when it is cancelled.
    // Complements SwordChargeVisual (blade mesh/particles). Reads SwordChargeState events only: never touches the
    // charge, its cooldown, speed bonus or damage protection.
    [DefaultExecutionOrder(10040), DisallowMultipleComponent]
    public sealed class RefChargeFx : MonoBehaviour
    {
        public SwordChargeState State;
        public SwordChargeVisual Visual;
        public SwordInvocationController Invocation;
        [Range(0f, 3f)] public float Intensity = 1f;
        [Tooltip("HDR halo of the bolts/glows (provisional: SwordChargeVisual purple).")]
        [ColorUsage(false, true)] public Color Halo = new Color(1.3f, .25f, 4.2f);
        [ColorUsage(false, true)] public Color Deep = new Color(.45f, .05f, 1.6f);
        [Tooltip("Seconds between blade crawl bolts while charged (provisional).")]
        [Range(.04f, .4f)] public float CrawlInterval = .09f;

        float crawlTimer, arcTimer, glowTimer;
        bool charged;

        void Awake()
        {
            if (!State) State = GetComponent<SwordChargeState>();
            if (!Visual) Visual = GetComponent<SwordChargeVisual>();
            if (!Invocation) Invocation = GetComponent<SwordInvocationController>();
        }

        void OnEnable() { if (State) { State.Charged += OnCharged; State.Discharged += OnDischarged; charged = State.IsXCharged; } }
        void OnDisable() { if (State) { State.Charged -= OnCharged; State.Discharged -= OnDischarged; } charged = false; }

        float K => Intensity;

        bool BladeVisible => Invocation && Invocation.Weapon && Invocation.Weapon.IsVisible;

        // world hilt/tip of the energy blade; falls back to the sword transform
        bool Blade(out Vector3 hilt, out Vector3 tip)
        {
            if (Visual && Visual.EnergyRoot && Visual.EnergyTip) { hilt = Visual.EnergyRoot.position; tip = Visual.EnergyTip.position; return true; }
            var w = Invocation ? Invocation.Weapon : null;
            if (w) { hilt = w.transform.position; tip = hilt + w.transform.up * 1.1f; return true; }
            hilt = tip = transform.position + Vector3.up; return false;
        }

        void OnCharged()
        {
            charged = true; crawlTimer = arcTimer = glowTimer = 0f;
            if (!Blade(out var hilt, out var tip)) return;
            Vector3 mid = (hilt + tip) * .5f, feet = transform.position + Vector3.up * .04f;
            using (RefFx.Tint(Halo, Deep))
            {
                RefFx.Converge(mid, 1.5f, 36, .22f);
                RefFx.Bolt(hilt, tip, .2f, .14f * K, .1f, 2, .03f, 1.3f * K);
                RefFx.Flare(tip, 1.3f * K, .16f, 1f * K);
                RefFx.Glow(mid, .5f, 1.6f, .28f, .8f * K, null, true);
                RefFx.Ring(feet, Vector3.up, .3f, 2.2f, .38f, true, .8f * K, true);
                RefFx.Ring(mid, (tip - hilt), .15f, 1.1f, .3f, false, .9f * K, true, .04f);
                RefFx.Sparks(tip, 26, 3f, 9f, .32f, Vector3.up * .5f, 1f, .04f);
                RefFx.Flash(mid, 6f * K, 5f, .3f, true);
            }
            RefFx.Shake(.012f);
        }

        void OnDischarged(bool consumed)
        {
            charged = false;
            if (!Blade(out var hilt, out var tip)) return;
            Vector3 mid = (hilt + tip) * .5f;
            using (RefFx.Tint(Halo, Deep))
            {
                if (consumed)
                {
                    // the stored energy leaves forward with the empowered swing
                    Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                    if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                    Vector3 c = transform.position + Vector3.up * 1f + fwd * .6f;
                    RefFx.ForceWave(c, Quaternion.LookRotation(fwd), .8f, 3.2f, .32f, fwd * 2.5f, 1.2f * K, true);
                    RefFx.ForceWave(c, Quaternion.LookRotation(fwd) * Quaternion.Euler(0f, 0f, 25f), .6f, 2.4f, .26f, fwd * 2f, .8f * K, true, .04f);
                    RefFx.Flare(mid, 2f * K, .14f, 1.1f * K);
                    RefFx.Sparks(mid, 40, 4f, 14f, .4f, fwd * 1.2f, .8f, .05f);
                    RefFx.Flash(mid, 10f * K, 7f, .25f, true);
                    RefFx.Shake(.025f);
                }
                else
                {
                    // cancelled: the blade fizzles out
                    RefFx.Glow(mid, .9f, .2f, .18f, .7f * K, null, true);
                    RefFx.Sparks(mid, 14, .5f, 3f, .45f, Vector3.down * .3f, 1f, .035f);
                    RefFx.Smoke(mid, 4, .5f, .7f, Vector3.up * .3f, .3f);
                }
            }
        }

        void LateUpdate()
        {
            if (!charged || !State || !State.IsXCharged || !BladeVisible) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            if (!Blade(out var hilt, out var tip)) return;
            float k = K;
            using (RefFx.Tint(Halo, Deep))
            {
                // lightning crawling along the blade (short, re-drawn often: never a static line)
                if ((crawlTimer -= dt) <= 0f)
                {
                    crawlTimer = CrawlInterval * Random.Range(.7f, 1.3f);
                    float a = Random.Range(0f, .5f), b = Random.Range(.55f, 1.05f);
                    Vector3 off = Random.onUnitSphere * .06f;
                    RefFx.Bolt(Vector3.LerpUnclamped(hilt, tip, a) + off, Vector3.LerpUnclamped(hilt, tip, b) - off,
                        CrawlInterval * 1.4f, Random.Range(.035f, .07f) * k, .22f, Random.value < .4f ? 1 : 0, .03f, 1.1f * k, Random.value < .35f);
                }
                // occasional arc jumping off the blade
                if ((arcTimer -= dt) <= 0f)
                {
                    arcTimer = Random.Range(.25f, .5f);
                    Vector3 p = Vector3.Lerp(hilt, tip, Random.Range(.3f, 1f));
                    RefFx.Bolt(p, p + Random.onUnitSphere * Random.Range(.35f, .7f), .09f, .03f * k, .35f, 0, .025f, .9f * k);
                    if (Random.value < .5f) RefFx.Sparks(p, 3, 1f, 3f, .3f, Vector3.up * .4f, 1f, .03f);
                }
                // soft breathing glow at the tip
                if ((glowTimer -= dt) <= 0f)
                {
                    glowTimer = .22f;
                    RefFx.Glow(tip, .25f, .55f, .3f, .45f * k, Visual ? Visual.EnergyTip : null, true);
                }
            }
        }
    }
}
