using LegendsAscend.SwordFlash;
using UnityEngine;

namespace LegendsAscend.Vfx.ReferenceEfectos
{
    // Presentation of C "Juicio del Trueno" (03-12-2026) after the 'efectos' reference, 24.2-29.3 s, purple palette
    // (RefFxLibrary): arrival burst -> streaks between the points where the player reappears around the launched enemy,
    // an impact sphere + ring + sparks on every blow -> launch column -> pass-through streak and dive -> ground dome and
    // pillar on the slam, the storm orb forms -> lightning legs and arcs into every electrocuted enemy -> white flash and
    // explosion with residual crackle. Reads SwordFlashAbility events/telemetry only (never changes rules).
    // 03-12-2026 (user: "esos rayos de la c quítalos, no me gustan"): no lightning, crackle or light columns any more;
    // the storm is an energy orb pulsing soft waves, the blows and the explosion are pure energy.
    [DefaultExecutionOrder(10040), DisallowMultipleComponent]
    public sealed class RefThunderFx : MonoBehaviour
    {
        public SwordFlashAbility Ability;
        public RefShadowTrail Shadow;
        [Range(0f, 3f)] public float Intensity = 1f;
        [Tooltip("Lightning legs per wave from the storm orb to the ground (provisional).")]
        [Range(2, 10)] public int Legs = 6;
        [Tooltip("Seconds between leg waves.")]
        [Range(.03f, .2f)] public float LegInterval = .065f;
        public bool ScreenEffects = true;

        float legTimer, victimTimer, ringTimer, lightTimer, crackTimer, juggleTimer;
        Vector3 diveTo;
        // 03-12-2026 (user: the ink afterimage read as a dark stain): the body becomes energy instead
        RefEnergyBody energy; bool hiddenWas; Vector3 lastBlinkDir;
        public RefEnergyBody Energy => energy;

        void Awake()
        {
            if (!Ability) Ability = GetComponent<SwordFlashAbility>();
            if (!Shadow) Shadow = GetComponent<RefShadowTrail>();
            energy = RefEnergyBody.On(Ability ? (Component)Ability : this);
        }

        void OnEnable()
        {
            if (!Ability) return;
            Ability.ThunderStarted += Started; Ability.ThunderBlink += Blink; Ability.ThunderStrike += Strike;
            Ability.ThunderLaunched += Launched; Ability.ThunderDive += Dive; Ability.ThunderSlam += Slam;
            Ability.ThunderTick += Tick; Ability.ThunderImpact += Impact;
        }

        void OnDisable()
        {
            if (!Ability) return;
            Ability.ThunderStarted -= Started; Ability.ThunderBlink -= Blink; Ability.ThunderStrike -= Strike;
            Ability.ThunderLaunched -= Launched; Ability.ThunderDive -= Dive; Ability.ThunderSlam -= Slam;
            Ability.ThunderTick -= Tick; Ability.ThunderImpact -= Impact;
        }

        float K => Intensity;

        // 24.20: the charge bursts where the player stands
        void Started(Vector3 centre)
        {
            Vector3 chest = transform.position + Vector3.up * .95f;
            RefFx.Glow(chest, .4f, 1.6f, .22f, .9f * K, null, true);
            RefFx.Ring(transform.position + Vector3.up * .04f, Vector3.up, .3f, 1.8f, .28f, true, .8f * K, true);
            RefFx.Sparks(chest, 18, 3f, 9f, .3f, Vector3.up * .4f, 1f, .04f);
            RefFx.Flash(chest, 6f * K, 6f, .25f, true);
            crackTimer = juggleTimer = 0f;
        }

        // the body leaves as a streak of light: afterimage where it was, bright thread to the new point, flare on arrival
        void Blink(Vector3 from, Vector3 to, bool pass)
        {
            // QA C03 Run02: an afterimage left right in front of the camera covered half the screen -> only away from it
            Transform view = Camera.main ? Camera.main.transform : null;
            Vector3 d = to - from; float len = d.magnitude;
            Vector3 dir = len > 1e-3f ? d / len : transform.forward;
            lastBlinkDir = dir;
            // 03-12: an energy copy of the pose evaporates where the body was (was a black ink silhouette = "stain");
            // the long pass also leaves a fainter copy halfway, so the eye reads the path
            if (energy && (!view || (from - view.position).sqrMagnitude > 4.84f))
            {
                energy.Ghost(Vector3.zero, dir, pass ? .34f : .24f, .8f, pass ? .75f : .5f, 0f, .08f);
                if (pass && len > 1.5f) energy.Ghost(d * .5f, dir, .2f, .55f, .8f, .03f, .05f);
            }
            RefFx.Glitter(from, .45f, pass ? 14 : 8, .4f);
            float k = K * (pass ? 1.3f : 1f);
            // QA C03 Run01: a .2 m beam starting next to the camera covered a quarter of the screen -> thin bright bar
            RefFx.Beam(from, to, pass ? .16f : .12f, (pass ? .14f : .09f) * k, 1.5f * k);
            RefFx.Glow(from, .45f, .1f, .1f, .6f * k);
            RefFx.Flare(to, (pass ? 1.8f : 1.2f) * k, .1f, 1f * k);
            RefFx.Glow(to, .55f, .2f, .12f, .9f * k);
            RefFx.Glow(to, .9f, .7f, .22f, .35f * k, Ability.transform, true);   // the body arrives charged
            RefFx.Sparks(to, pass ? 22 : 10, 2f, 7f, .22f, dir * .8f, .9f, .03f);
            RefFx.Flash(to, 6f * k, 5f, .16f);
        }

        // 24.67-26.00: every blow = impact sphere, a ring across the blade path, sparks thrown along the blow
        void Strike(int blow, Vector3 point, Vector3 dir, int hits)
        {
            float k = K * (hits > 0 ? 1f : .6f) * (blow == 0 ? 1.25f : 1f);
            Transform cam = Camera.main ? Camera.main.transform : null;
            Vector3 facing = cam ? (cam.position - point).normalized : -dir;
            // QA C03 Run01: 1.4 m rings across the blade path filled the frame -> small ball + dotted ring
            RefFx.Glow(point, .2f, .6f, .2f, 1.2f * k);
            RefFx.Glow(point, .5f, .9f, .26f, .4f * k, null, true);
            RefFx.Ring(point, facing, .2f, .5f, .24f, false, .5f * k, true);
            RefFx.Flare(point, 1.3f * k, .08f, 1f * k);
            RefFx.Sparks(point, 18, 3f, 11f, .3f, dir * 1.2f, .7f, .035f);
            RefFx.Slash(point, Quaternion.LookRotation(dir.sqrMagnitude > 1e-4f ? dir : Vector3.forward, Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(-40f, 40f)), .25f, .9f, .16f, dir * .2f, .9f * k);
            RefFx.Flash(point, 8f * k, 6f, .18f);
            RefFx.Shake(blow == 0 ? .022f : .012f);
        }

        // 24.67-24.87: the launcher throws the enemy up: a column of light and a ground ring
        void Launched(Vector3 chest)
        {
            Vector3 ground = new Vector3(chest.x, Ability.ThunderCenter.y + .05f, chest.z);
            RefFx.ForceWave(ground + Vector3.up * .2f, Quaternion.LookRotation(Vector3.up), .3f, 1.6f, .3f, Vector3.up * 2.5f, .9f * K, true);
            RefFx.Ring(ground, Vector3.up, .3f, 2.4f, .32f, true, .9f * K, true);
            RefFx.Sparks(chest, 30, 4f, 12f, .4f, Vector3.up * 1.4f, .6f, .045f);
            RefFx.Smoke(ground, 8, 1f, .8f, Vector3.up * .5f, .8f);
        }

        // 26.07-26.13: the dive from above
        void Dive(Vector3 from, Vector3 landing)
        {
            diveTo = landing;
            Vector3 a = from + Vector3.up * .95f, b = landing + Vector3.up * .3f;
            RefFx.Beam(a, b, .18f, .08f * K, 1f * K);   // energy streak of the dive (no lightning)
            RefFx.Glow(a, .5f, 1.4f, .2f, .9f * K, Ability.transform);
            RefFx.Converge(a, 1.2f, 6, .2f);
        }

        // 26.13-26.40: ground dome and vertical pillar where the slam lands; the storm orb forms above
        void Slam(Vector3 centre, int hits)
        {
            Vector3 g = centre + Vector3.up * .05f, orb = Ability.ThunderOrb;
            float R = Ability.ThunderRadius, k = K;
            RefFx.Glow(g + Vector3.up * .4f, 1f, R * 1.1f, .3f, .7f * k, null, true);   // dome (03-12: less white)
            RefFx.Glow(g + Vector3.up * .6f, .6f, R * .8f, .22f, 1.2f * k);
            RefFx.Ring(g, Vector3.up, .5f, R * 1.6f, .45f, true, 1f * k, true);
            RefFx.Ring(g, Vector3.up, .3f, R * 1.1f, .32f, false, 1.2f * k, false, .04f);
            RefFx.ForceWave(g + Vector3.up * .15f, Quaternion.LookRotation(Vector3.up), .5f, R * 1.4f, .35f, Vector3.zero, 1f * k, true);
            RefFx.Sparks(g + Vector3.up * .4f, 70, 5f, 18f, .5f, Vector3.up * .8f, 1f, .05f);
            RefFx.Smoke(g, 14, 1.6f, 1.2f, Vector3.up * .6f, R * .6f);
            RefFx.Flash(g + Vector3.up, 22f * k, 12f, .4f);
            // 26.40: the orb flares into being and stays for the whole storm
            float cage = Ability.ThunderCageDuration;
            RefFx.Flare(orb, 3.4f * k, .24f, 1.1f * k);
            RefFx.GlowSustain(orb, .9f, 1.4f, cage + .08f, .95f * k);
            RefFx.GlowSustain(orb, 2.4f, 3.2f, cage + .08f, .45f * k, true);
            RefFx.Ring(orb, Vector3.up, .2f, 2.2f, .4f, false, 1f * k, true);
            if (ScreenEffects) RefFx.ScreenFlash(.22f * k, .1f);
            RefFx.Shake(.04f);
            legTimer = victimTimer = ringTimer = lightTimer = 0f;
        }

        void Tick(int tick, int hits)
        {
            Vector3 orb = Ability.ThunderOrb, c = Ability.ThunderCenter;
            RefFx.ForceWave(c + Vector3.up * .2f, Quaternion.LookRotation(Vector3.up), .4f, Ability.ThunderRadius * 1.2f, .4f, Vector3.zero, .8f * K, true);
            RefFx.Glow(orb, 1.2f, 2f, .2f, .6f * K, null, true);
            foreach (var v in Ability.ThunderVictims)
            {
                if (!v) continue;
                Vector3 p = v.position + Vector3.up * .9f;
                RefFx.Flare(p, 1.2f * K, .12f, 1f * K);
                RefFx.Sparks(p, 18, 3f, 10f, .3f, Vector3.up * .4f, 1f, .04f);
            }
            RefFx.Ring(c + Vector3.up * .05f, Vector3.up, .5f, Ability.ThunderRadius * 1.1f, .35f, false, .55f * K, true);
            RefFx.Flash(c + Vector3.up, 16f * K, 12f, .25f);
            RefFx.Shake(.015f + .005f * tick);
        }

        // 27.50-29.00: white flash, explosion, residual crackle
        void Impact(Vector3 c, int hits)
        {
            float R = Ability.ThunderRadius, k = K;
            Vector3 g = c + Vector3.up * .05f;
            RefFx.Glow(Ability.ThunderOrb, 1.8f, .3f, .14f, 1f * k);   // the orb collapses into the blast
            RefFx.ForceWave(g + Vector3.up * .3f, Quaternion.LookRotation(Vector3.up), .6f, R * 2.2f, .5f, Vector3.zero, 1.3f * k, true);
            RefFx.ForceWave(g + Vector3.up * .9f, Quaternion.LookRotation(Vector3.up) * Quaternion.Euler(0f, 0f, 90f), .5f, R * 1.6f, .42f, Vector3.zero, .9f * k, true, .04f);
            RefFx.Flare(c + Vector3.up * 1.2f, 3f * k, .22f, 1.1f * k);
            RefFx.Glow(c + Vector3.up * 1f, 1.2f, 3.5f, .3f, .7f * k);
            RefFx.Glow(c + Vector3.up * 1f, 1.6f, 4.5f, .4f, .4f * k, null, true);
            RefFx.Ring(g, Vector3.up, .5f, R * 2f, .6f, true, .9f * k, true);
            RefFx.Ring(g, Vector3.up, .3f, R * 1.3f, .42f, false, 1f * k, true, .05f);
            RefFx.Ring(g, Vector3.up, .3f, R * 2.6f, .7f, false, .8f * k, true, .12f);
            RefFx.Sparks(c + Vector3.up * .6f, 90, 5f, 18f, .55f, Vector3.up * .7f, 1f, .05f);
            RefFx.Glitter(c + Vector3.up * 1.5f, R, 90, 1.4f);
            RefFx.Smoke(g, 22, 2.2f, 1.6f, Vector3.up * .8f, R * .8f);
            RefFx.Flash(c + Vector3.up * 2f, 26f * k, 16f, .5f);
            if (ScreenEffects) RefFx.ScreenFlash(.25f * k, .14f);   // no warp: its refraction ring read blue
            RefFx.Shake(.06f);
        }

        void LateUpdate()
        {
            if (!Ability) return;
            // the body reappears after a blink: it is pure energy for a moment and burns away into the real body
            bool hid = Ability.ThunderBodyHidden;
            if (hiddenWas && !hid && energy && Ability.State == SwordFlashAbility.Phase.Thunder)
            {
                energy.Overlay(.035f, .17f, lastBlinkDir, .3f);
                RefFx.Glitter(Ability.ThunderChest, .4f, 8, .3f);
            }
            hiddenWas = hid;
            if (Ability.State != SwordFlashAbility.Phase.Thunder) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            switch (Ability.ThunderStage)
            {
                case 0: TickJuggle(dt); break;
                case 1: TickDive(); break;
                case 2: TickStorm(dt); break;
            }
        }

        // electricity crawling on the launched enemy and around the player while the blows go on
        void TickJuggle(float dt)
        {
            if ((juggleTimer -= dt) > 0f) return;
            juggleTimer = .05f;
            Vector3 chest = Ability.ThunderTargetChest;
            if (Random.value < .5f) RefFx.Glitter(chest, .7f, 2, .3f);   // only soft energy specks (no crawling lightning)
        }

        void TickDive()
        {
            if (Ability.ThunderBodyHidden) return;
            Vector3 me = Ability.ThunderChest;
            RefFx.Sparks(me, 3, 1f, 4f, .2f, (diveTo - me).normalized * -.5f, .6f, .035f);
        }

        void TickStorm(float dt)
        {
            Vector3 orb = Ability.ThunderOrb, c = Ability.ThunderCenter; float R = Ability.ThunderRadius, k = K;
            RefFx.Glitter(orb, 1.5f, 3, .35f);   // corona
            if ((legTimer -= dt) <= 0f)
            {   // the orb breathes energy: soft rising specks around it and a gentle wave on the ground (no lightning)
                legTimer = .22f;
                RefFx.Glitter(c + Vector3.up * .6f, R * .7f, 6, .6f);
                RefFx.Glow(orb, .8f, 1.3f, .2f, .35f * k, null, true);
            }
            if ((ringTimer -= dt) <= 0f)
            {
                ringTimer = .34f;
                RefFx.Ring(c + Vector3.up * .05f, Vector3.up, R * Random.Range(.6f, .95f), R * 1.05f, .35f, false, .3f * k, true);
            }
            if ((lightTimer -= dt) <= 0f) { lightTimer = .2f; RefFx.Flash(orb + Vector3.down, 12f * k, 12f, .24f); }
        }
    }
}
