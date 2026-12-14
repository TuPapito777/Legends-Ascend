using System.Collections;
using LegendsAscend.Combat;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;

namespace LegendsAscend.FistZ
{
    // Presentación de la Z de puño del estilo Rayo. Solo escucha los eventos de FistZAbility; nunca cambia reglas.
    // 10-12-2026 (usuario): efecto según «efectos habilidad z combate rayo.mp4» con los colores ARCOÍRIS de
    // «habilidad x ,combate del rayo.mp4» (rayos de neón gruesos con núcleo blanco: rosa, naranja, amarillo, verde, cian, violeta).
    //  Teletransportes: hilo y chispas de colores, rayitos en el punto de salida, destello al llegar.
    //  Impacto: marco de impacto (pantalla en negativo con grietas), destello, abanico de rayos arcoíris desde el puño,
    //   dos medias lunas blancas, onda de fuerza, brillo naranja en el suelo, electricidad residual de colores, humo oscuro
    //   de quemadura, chispas de todos los colores, distorsión y sacudida de cámara.
    //  Vuelo del enemigo: estela de rayos arcoíris que lo sigue hasta que llega al jugador, y un estallido al aterrizar.
    // Todo con RefFx (pools acotados): sin pool libre el efecto se omite, nunca afecta al combate.
    [DefaultExecutionOrder(10125), DisallowMultipleComponent]
    public sealed class FistZFx : MonoBehaviour
    {
        public FistZAbility Ability;
        [Range(0f, 3f)] public float TeleportIntensity = 1f;
        [Range(0f, 3f)] public float ImpactIntensity = 1f;
        [Range(0f, 3f)] public float TrailIntensity = 1f;
        [Tooltip("Colores del arcoíris (referencia de la X de Rayo). El núcleo blanco lo pone la biblioteca.")]
        public Color[] Rainbow =
        {
            new Color(1f, 0f, .62f, 1f),     // rosa / magenta
            new Color(1f, .28f, 0f, 1f),     // naranja
            new Color(1f, .78f, 0f, 1f),     // amarillo
            new Color(.05f, 1f, .15f, 1f),   // verde
            new Color(0f, .72f, 1f, 1f),     // cian
            new Color(.5f, .05f, 1f, 1f),    // violeta
        };
        [Tooltip("Brillo cálido del suelo en el impacto (en la referencia el suelo se enciende en naranja).")]
        public Color GroundGlow = new Color(1f, .42f, .12f, 1f);
        [Tooltip("Multiplicador HDR del color del halo (más alto = color más vivo frente al núcleo blanco).")]
        [Range(1f, 10f)] public float HaloBoost = 2.6f;
        [Tooltip("Multiplicador HDR del color profundo (bordes, chispas oscuras).")]
        [Range(.3f, 4f)] public float DeepBoost = 1f;
        [Tooltip("Cuánto color toma el núcleo (0 = blanco puro, 1 = el color del rayo).")]
        [Range(0f, 1f)] public float CoreTint = .7f;
        [Tooltip("Intensidad HDR del núcleo (la de la biblioteca ronda 8).")]
        [Range(1f, 10f)] public float CoreBoost = 1.8f;
        [Tooltip("Marco de impacto (pantalla en negativo). Vacío = se busca uno en la escena al primer uso.")]
        public LegendsAscend.Vfx.ImpactFrameService ImpactFrames;

        bool bound, framesSearched; int hue;
        Coroutine trail;
        public int Teleports { get; private set; }
        public int Impacts { get; private set; }
        public int TrailBolts { get; private set; }
        public int Landings { get; private set; }

        void Awake() { if (Ability) Bind(); }
        void OnEnable() { if (Ability && !bound) Bind(); }
        void OnDisable() { Unbind(); trail = null; }

        public void Bind()
        {
            if (bound || !Ability) return;
            Ability.Departed += Departed; Ability.Arrived += Arrived; Ability.Impact += Impact;
            bound = true;
        }

        void Unbind()
        {
            if (!bound || !Ability) { bound = false; return; }
            Ability.Departed -= Departed; Ability.Arrived -= Arrived; Ability.Impact -= Impact;
            bound = false;
        }

        static Vector3 Chest(Vector3 feet) => feet + Vector3.up * .95f;

        // QA C03 (RefThunderFx): un haz junto a la cámara tapaba media pantalla
        static bool FarFromCamera(Vector3 p)
        {
            var cam = Camera.main;
            return !cam || (p - cam.transform.position).sqrMagnitude > 4.84f;
        }

        Color NextHue() { if (Rainbow == null || Rainbow.Length == 0) return Color.white; hue = (hue + 1) % Rainbow.Length; return Rainbow[hue]; }
        // La biblioteca trabaja en HDR (su halo morado ronda 2,6/0,3/5,4 y el núcleo 8,5): con colores normales el núcleo
        // blanco los tapaba. HaloBoost los lleva a ese rango para que el color se vea alrededor del núcleo.
        // núcleo: blanco teñido del mismo color (neón: centro casi blanco, halo saturado)
        RefFx.TintScope Paint(Color c) => RefFx.Tint(c * HaloBoost, c * DeepBoost, Color.Lerp(Color.white, c, CoreTint) * CoreBoost);

        static Vector3 Perp(Vector3 f)
        {
            Vector3 s = Vector3.Cross(Vector3.up, f);
            return s.sqrMagnitude > 1e-4f ? s.normalized : Vector3.right;
        }

        // chispas en varios colores (un lote por color)
        void RainbowSparks(Vector3 p, int perColor, float vMin, float vMax, float life, Vector3 bias, float spread, float size, int colors = 6)
        {
            for (int i = 0; i < colors; i++)
                using (Paint(NextHue())) RefFx.Sparks(p, perColor, vMin, vMax, life, bias, spread, size);
        }

        void Departed(Vector3 from, Vector3 to, bool outbound)
        {
            Teleports++;
            float k = TeleportIntensity;
            Vector3 a = Chest(from), b = Chest(to), d = b - a;
            Vector3 dir = d.sqrMagnitude > 1e-4f ? d.normalized : transform.forward;
            RefFx.Glitter(a, .45f, 10, .4f);
            using (Paint(NextHue()))
                RefFx.ForceWave(a,Quaternion.LookRotation(dir),.24f,1.9f,.2f,-dir*.8f,.9f*k);
            using (Paint(NextHue())) RefFx.Glow(a, .5f, .12f, .12f, .7f * k);
            if (FarFromCamera(a) && d.magnitude > .6f)
            {
                using (Paint(NextHue())) RefFx.Beam(a, b, .14f, .1f * k, 1.6f * k);
                using (Paint(NextHue())) RefFx.Bolt(a, b, .12f, .05f * k, .14f, 1, .03f, 1.2f * k);
            }
            // rayitos que saltan del punto de salida
            Vector3 side = Perp(dir);
            for (int i = 0; i < 3; i++)
            {
                Vector3 e = a + (side * Random.Range(-.7f, .7f) + Vector3.up * Random.Range(-.5f, .6f) - dir * Random.Range(.1f, .5f));
                using (Paint(NextHue())) RefFx.Bolt(a, e, .1f, .04f * k, .25f, 0, .03f, 1.2f * k);
            }
            RainbowSparks(a, 2, 1.5f, 5f, .25f, -dir * .6f, .9f, .035f);
        }

        void Arrived(Vector3 feet, bool outbound)
        {
            float k = TeleportIntensity;
            Vector3 c = Chest(feet), fwd = transform.forward;
            using (Paint(NextHue())) RefFx.Ring(feet+Vector3.up*.08f,Vector3.up,.2f,1.9f,.26f,false,.96f*k);
            using (Paint(NextHue())) RefFx.Bolt(c+Vector3.up*2.6f,c,.15f,.13f,.18f,1,.03f,1.1f*k);
            Color h = NextHue();
            using (Paint(h))
            {
                RefFx.Flare(c, 1.1f * k, .1f, .7f * k);
                RefFx.Glow(c, .6f, .2f, .12f, 1f * k);
                RefFx.Flash(c, 5f * k, 5f, .14f);
            }
            using (Paint(NextHue())) RefFx.Ring(new Vector3(feet.x, feet.y + .04f, feet.z), Vector3.up, .2f, 1.1f, .22f, false, .7f * k, true);
            RainbowSparks(c, 2, 2f, 6f, .25f, fwd * .6f, .9f, .035f);
        }

        void Impact(Vector3 point, Vector3 dir, int hits)
        {
            Impacts++;
            float k = ImpactIntensity * (hits > 0 ? 1f : .55f);
            Vector3 f = dir.sqrMagnitude > 1e-4f ? dir.normalized : transform.forward;
            Vector3 side = Perp(f);
            Quaternion along = Quaternion.LookRotation(f, Vector3.up);
            Vector3 ground = new Vector3(point.x, transform.position.y + .05f, point.z);

            if (hits > 0)
            {
                // pantalla en negativo con grietas (como el fotograma de impacto de la referencia) y destello
                if (!ImpactFrames && !framesSearched) { framesSearched = true; ImpactFrames = FindAnyObjectByType<LegendsAscend.Vfx.ImpactFrameService>(); }
                if (ImpactFrames) ImpactFrames.Play(point, .07f, .75f * Mathf.Min(1f, k));
                RefFx.ScreenFlash(.3f * k, .12f);
                RefFx.Warp(point, true);
            }

            // abanico de rayos arcoíris que salen del puño (sobre todo hacia donde vuela el enemigo)
            int n = hits > 0 ? 8 : 4;
            for (int i = 0; i < n; i++)
            {
                float spread = i < 3 ? .35f : 1.1f;
                Vector3 d = (f + side * Random.Range(-spread, spread) + Vector3.up * Random.Range(-.35f, .8f)).normalized;
                float len = i < 3 ? Random.Range(2.6f, 3.8f) : Random.Range(1.2f, 2.4f);
                using (Paint(NextHue()))
                    RefFx.Bolt(point, point + d * len, Random.Range(.32f, .5f), Random.Range(.12f, .18f) * k, .22f, 2, .04f, 1f * k);
            }
            // medias lunas blancas que barren el impacto
            using (RefFx.Tint(Color.white * 1.6f, new Color(.75f, .8f, .9f, 1f), Color.white * 1.8f))
            {
                RefFx.Slash(point, along * Quaternion.Euler(0f, 0f, Random.Range(20f, 60f)), .3f, 1.5f, .2f, f * .6f, 1.1f * k);
                RefFx.Slash(point + f * .2f, along * Quaternion.Euler(0f, 0f, Random.Range(-60f, -20f)), .25f, 1.2f, .18f, f * .9f, .9f * k, .03f);
                RefFx.ForceWave(point, along, .18f, 1.6f, .26f, f * 3.5f, 1f * k, false);
                RefFx.Flash(point, 5f * k, 7f, .18f);
            }
            using (Paint(NextHue())) RefFx.Ring(point, f, .15f, 1.1f, .2f, true, .9f * k, true);
            // suelo: brillo naranja, anillo de choque, electricidad residual de colores y humo oscuro de quemadura
            using (Paint(GroundGlow))
            {
                RefFx.Glow(ground + Vector3.up * .15f, 1.4f, 2.6f, .55f, .9f * k, null, true);
                RefFx.Flash(ground + Vector3.up * .3f, 4f * k, 5f, .35f, true);
            }
            using (Paint(NextHue())) RefFx.Ring(ground, Vector3.up, .3f, 2f, .35f, false, .7f * k, true, .02f);
            using (Paint(NextHue())) RefFx.Crackle(ground, 1.8f, .9f, 1.1f * k);
            using (Paint(NextHue())) RefFx.Crackle(ground + f * .8f, 1.3f, .7f, .9f * k);
            using (RefFx.Tint(new Color(.35f, .3f, .3f, 1f), new Color(.08f, .07f, .07f, 1f)))
                RefFx.Smoke(ground, 10, 1f, 1.3f, f * 1.6f + Vector3.up * .4f, .6f);
            RainbowSparks(point, 4, 3f, 11f, .35f, f * 1.4f, .7f, .04f);
            RefFx.Shake(hits > 0 ? .05f : .02f);

            // estela del vuelo del enemigo hasta el jugador
            var reaction = Ability ? Ability.LaunchedReaction : null;
            if (hits > 0 && reaction && TrailIntensity > 0f)
            {
                if (trail != null) StopCoroutine(trail);
                trail = StartCoroutine(FollowFlight(reaction));
            }
        }

        IEnumerator FollowFlight(CombatReaction reaction)
        {
            yield return null;   // la secuencia empieza en el mismo cuadro del golpe
            float k = TrailIntensity, t0 = Time.time, next = 0f;
            Vector3 last = Chest(reaction.transform.position);
            bool flew = false;
            while (reaction && Time.time - t0 < 2.5f && reaction.IsLaunchSequence && reaction.LaunchStage == 0)
            {
                flew = true;
                Vector3 now = Chest(reaction.transform.position);
                if (Time.time >= next && (now - last).sqrMagnitude > .04f)
                {
                    next = Time.time + .045f;
                    Color h = NextHue();
                    using (Paint(h))
                    {
                        RefFx.Bolt(last, now, .26f, .11f * k, .18f, 1, .035f, 1f * k);
                        RefFx.Glow(now, .45f, .1f, .12f, .6f * k);
                    }
                    using (Paint(NextHue())) RefFx.Sparks(now, 3, 1f, 4f, .3f, (last - now).normalized * .8f, .8f, .035f);
                    TrailBolts++;
                    last = now;
                }
                yield return null;
            }
            if (flew && reaction)
            {
                // llega delante del jugador: estallido de colores a ras de suelo
                Landings++;
                Vector3 feet = reaction.transform.position;
                using (Paint(NextHue())) RefFx.Ring(feet + Vector3.up * .05f, Vector3.up, .25f, 1.4f, .3f, false, .8f * k, true);
                using (Paint(NextHue())) RefFx.Crackle(feet, 1f, .5f, .8f * k);
                RainbowSparks(Chest(feet) - Vector3.up * .5f, 2, 1.5f, 5f, .3f, Vector3.up * .8f, 1f, .035f);
                RefFx.Smoke(feet + Vector3.up * .05f, 5, .7f, .7f, Vector3.up * .3f, .5f);
            }
            trail = null;
        }
    }
}
