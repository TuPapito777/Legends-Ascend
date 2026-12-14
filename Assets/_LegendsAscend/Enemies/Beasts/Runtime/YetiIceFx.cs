using System.Collections;
using LegendsAscend.Vfx.ReferenceEfectos;
using LegendsAscend.Combat;
using UnityEngine;

namespace LegendsAscend.Enemies.Beasts
{
    /// <summary>
    /// Presentación de hielo del yeti (11-12-2026, referencia del usuario «ataques basicos yeti»): niebla helada a su alrededor,
    /// zarpazos en arco blanco-azul y, en el tercer golpe, corona de cristales que brotan del suelo con destello blanco.
    /// Solo lee los eventos del combo; no decide daño ni movimiento. Valores provisionales.
    /// </summary>
    public sealed class YetiIceFx : MonoBehaviour
    {
        public ForestCreatureCombo Combo;
        public Health Health;
        [Tooltip("Material de los cristales (Hielo_CuevaCristal). Vacío = color plano.")]
        public Material CrystalMaterial;
        public Color Frost = new Color(.62f, .88f, 1f, 1f);
        public Color Deep = new Color(.2f, .55f, 1f, 1f);
        [Header("Niebla")]
        [Min(.05f)] public float MistInterval = .22f;
        public float MistRadius = .9f;
        [Header("Remate")]
        [Range(4, 32)] public int BurstCrystals = 16;
        public float BurstRadius = 2.6f, BurstMinHeight = 1.2f, BurstMaxHeight = 3.2f;

        float nextMist;
        bool bound;

        void OnEnable() { if (Combo && !bound) { Combo.Swing += OnSwing; Combo.Struck += OnStruck; bound = true; } }
        void OnDisable() { if (Combo && bound) { Combo.Swing -= OnSwing; Combo.Struck -= OnStruck; } bound = false; }

        RefFx.TintScope Ice(float k = 1f) => RefFx.Tint(Frost * k, Deep, Color.white);

        void Update()
        {
            if (Health && !Health.IsAlive) return;
            if (Time.time < nextMist) return;
            nextMist = Time.time + MistInterval;
            float s = transform.lossyScale.y;
            var feet = transform.position;
            using (Ice(.6f))
            {
                RefFx.Smoke(feet + Vector3.up * .15f * s + Random.insideUnitSphere * MistRadius * .3f * s, 2, .9f * s, 1.3f, Vector3.up * .25f, MistRadius * s);
                if (Random.value < .5f) RefFx.Glitter(feet + Vector3.up * Random.Range(.4f, 1.6f) * s, MistRadius * s, 3, .8f);
            }
        }

        void OnSwing(int i)
        {
            if (!Combo || !Combo.Settings) return;
            float delay = Mathf.Max(0f, Combo.Settings.ContactStart[i] / Mathf.Max(.1f, Combo.Settings.PlaybackSpeed) - .04f);
            StartCoroutine(SlashAt(i, delay));
        }

        IEnumerator SlashAt(int i, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (Health && !Health.IsAlive) yield break;
            float s = transform.lossyScale.y;
            Transform claw = Combo.Claws != null && Combo.Claws.Length > 0 ? Combo.Claws[Mathf.Min(i % 2, Combo.Claws.Length - 1)] : null;
            Vector3 c = claw ? claw.position : transform.position + transform.forward * .8f * s + Vector3.up * s;
            Vector3 mid = Vector3.Lerp(c, transform.position + Vector3.up * 1.1f * s + transform.forward * .9f * s, .5f);
            // tres zarpazos curvos (las garras) inclinados según el golpe: 1 y 2 cruzados, 3 de arriba abajo
            float roll = i == 0 ? 35f : i == 1 ? -35f : 80f;
            var rot = Quaternion.LookRotation(transform.forward, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            using (Ice())
                for (int k = 0; k < 3; k++)
                    RefFx.Slash(mid + rot * Vector3.right * (k - 1) * .18f * s, rot * Quaternion.Euler(0f, 0f, (k - 1) * 6f), .5f * s, 1.5f * s, .22f, transform.forward * 2f, 1.1f, k * .025f);
            using (Ice(.8f)) RefFx.Sparks(mid, 8, 2f, 6f, .35f, transform.forward, .8f, .04f);
        }

        void OnStruck(int i, Vector3 p)
        {
            float s = transform.lossyScale.y;
            Vector3 ground = new Vector3(p.x, transform.position.y, p.z);
            using (Ice())
            {
                RefFx.Flash(p, 3f, 5f, .15f);
                RefFx.Sparks(p, 14, 3f, 9f, .4f, transform.forward + Vector3.up * .5f, .9f, .05f);
                RefFx.Glow(p, .4f, 1.4f, .2f, .9f);
            }
            if (i < 2)
            {
                IceCrystals.Burst(ground, 4, .6f, .35f, .8f, CrystalMaterial, 40f, .35f);
                using (Ice(.7f)) RefFx.Smoke(ground + Vector3.up * .2f, 4, .8f, .9f, Vector3.up * .4f, .5f);
                return;
            }
            // remate: corona de cristales grandes, destello blanco y niebla que se expande
            IceCrystals.Burst(ground, BurstCrystals, BurstRadius * s, BurstMinHeight * s, BurstMaxHeight * s, CrystalMaterial, 38f, 1.1f);
            IceCrystals.Burst(ground, 6, .5f * s, BurstMaxHeight * .7f * s, BurstMaxHeight * 1.1f * s, CrystalMaterial, 12f, 1.1f);
            using (Ice())
            {
                RefFx.Ring(ground + Vector3.up * .05f, Vector3.up, .4f, BurstRadius * 1.6f * s, .45f, true, 1.2f, false);
                RefFx.Smoke(ground + Vector3.up * .3f, 16, 1.6f * s, 1.6f, Vector3.up * .6f, BurstRadius * .5f * s);
                RefFx.Flare(p, 3f, .2f, 1.2f);
            }
            RefFx.ScreenFlash(.55f, .25f);
            RefFx.Shake(.06f);
        }
    }
}
