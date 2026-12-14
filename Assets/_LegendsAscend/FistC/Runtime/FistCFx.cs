using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;

namespace LegendsAscend.FistC
{
    // Rayos arcoíris de la esquiva C (11-12-2026): destello y anillo al salir, estela de rayos entre las posiciones del
    // cuerpo mientras se desliza, chispas en los pies y un chasquido al terminar. Solo presentación: lee la telemetría.
    [DefaultExecutionOrder(10127), DisallowMultipleComponent]
    public sealed class FistCFx : MonoBehaviour
    {
        public FistCAbility Ability;
        [Range(0f, 3f)] public float Intensity = 1f;
        public Color[] Rainbow =
        {
            new Color(1f, 0f, .62f, 1f), new Color(1f, .28f, 0f, 1f), new Color(1f, .78f, 0f, 1f),
            new Color(.05f, 1f, .15f, 1f), new Color(0f, .72f, 1f, 1f), new Color(.5f, .05f, 1f, 1f),
        };
        [Range(1f, 10f)] public float HaloBoost = 2.6f;
        [Range(0f, 1f)] public float CoreTint = .7f;
        [Range(1f, 10f)] public float CoreBoost = 1.8f;
        [Range(.01f, .1f)] public float TrailEvery = .025f;

        public int TrailBolts { get; private set; }
        bool bound; int hue; float nextTrail; Vector3 last, origin;

        void Awake() { if (Ability) Bind(); }
        void OnEnable() { if (Ability && !bound) Bind(); }
        void OnDisable() => Unbind();

        public void Bind()
        {
            if (bound || !Ability) return;
            Ability.Started += OnStarted; Ability.Finished += OnFinished; bound = true;
        }

        void Unbind()
        {
            if (!bound || !Ability) { bound = false; return; }
            Ability.Started -= OnStarted; Ability.Finished -= OnFinished; bound = false;
        }

        Color NextHue() { if (Rainbow == null || Rainbow.Length == 0) return Color.white; hue = (hue + 1) % Rainbow.Length; return Rainbow[hue]; }
        RefFx.TintScope Paint(Color c) => RefFx.Tint(c * HaloBoost, c, Color.Lerp(Color.white, c, CoreTint) * CoreBoost);

        void OnStarted(FistCAbility.Dir d, Vector3 dir)
        {
            origin = last = Ability.BodyCenter;
            Vector3 feet = Ability.transform.position;
            using (Paint(NextHue())) RefFx.Flash(origin, 6f * Intensity, 7f, .16f);
            using (Paint(NextHue())) RefFx.Ring(feet + Vector3.up * .05f, Vector3.up, .3f, 2.4f, .3f, false, .9f * Intensity, true);
            for (int i = 0; i < 3; i++) using (Paint(NextHue())) RefFx.Sparks(origin, 5, 2f, 7f, .3f, -dir, .9f, .035f);
            // rayos que saltan desde el centro hacia atrás (el impulso)
            for (int i = 0; i < 4; i++)
                using (Paint(NextHue()))
                    RefFx.Bolt(origin, origin - dir * Random.Range(1f, 2.2f) + Random.insideUnitSphere * .7f, .16f, .08f * Intensity, .16f, 1, .03f, 1f);
            nextTrail = 0f;
        }

        void Update()
        {
            if (!Ability || !Ability.Active) return;
            Vector3 c = Ability.BodyCenter;
            if (Time.time < nextTrail) return;
            nextTrail = Time.time + TrailEvery;
            if ((c - last).sqrMagnitude > .04f)
            {
                using (Paint(NextHue())) RefFx.Bolt(last + Random.insideUnitSphere * .25f, c + Random.insideUnitSphere * .25f, .26f, .18f * Intensity, .2f, 2, .03f, 1.2f);
                using (Paint(NextHue())) RefFx.Bolt(last + Vector3.down * .7f, c + Vector3.down * .8f + Random.insideUnitSphere * .2f, .2f, .1f * Intensity, .22f, 1, .03f, 1f);
                TrailBolts++;
                last = c;
            }
            if (Random.value < .5f) using (Paint(NextHue())) RefFx.Sparks(Ability.transform.position + Vector3.up * .1f, 2, 1f, 4f, .25f, Vector3.up, 1f, .03f);
        }

        void OnFinished()
        {
            Vector3 c = Ability.BodyCenter;
            using (Paint(NextHue())) RefFx.Crackle(Ability.transform.position, 1.3f, .3f, .8f * Intensity);
            using (Paint(NextHue())) RefFx.Glow(c, .5f, 1f, .14f, .35f * Intensity, Ability.transform);
            using (Paint(NextHue())) RefFx.Bolt(origin, c, .2f, .07f * Intensity, .25f, 2, .03f, .8f);
        }
    }
}
