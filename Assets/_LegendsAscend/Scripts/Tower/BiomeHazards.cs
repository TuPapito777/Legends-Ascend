using System.Collections;
using LegendsAscend.Combat;
using UnityEngine;

namespace LegendsAscend.Tower
{
    /// <summary>
    /// Lava que salta (petición del usuario 27-11-2026): una celda de LavaViva burbujea (aviso), escupe una gota que
    /// vuela en arco hacia donde está el jugador y, al caer, daña en un radio pequeño una sola vez. La lava del suelo
    /// sigue sin dañar al pisarla. Solo actúa con el jugador cerca. Valores PROVISIONALES.
    /// </summary>
    public sealed class LavaBurstVent : MonoBehaviour
    {
        public Transform Player;
        public Material Lava, Warning;
        public float Range = 16f, Damage = 14f, Radius = 1.4f, Flight = 1.15f, Telegraph = 0.7f;
        public Vector2 Every = new Vector2(4.5f, 9f);
        [Tooltip("Dispersión del punto de caída alrededor del jugador (m).")] public float Scatter = 1.8f;
        static int inFlight;
        const int MaxInFlight = 3;
        float next; uint swing; int mine;
        void OnDestroy() { inFlight = Mathf.Max(0, inFlight - mine); mine = 0; }   // gotas cortadas al cambiar de escena

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { inFlight = 0; }

        void Start() { next = Time.time + Random.Range(1f, Every.y); }

        void Update()
        {
            if (!Player || Time.time < next) return;
            next = Time.time + Random.Range(Every.x, Every.y);
            if (inFlight >= MaxInFlight || Vector3.Distance(Player.position, transform.position) > Range) return;
            StartCoroutine(Burst());
        }

        IEnumerator Burst()
        {
            inFlight++; mine++;
            {
                Vector3 from = transform.position + Vector3.up * 0.1f;
                LavaImpacts.Push(from);
                // aviso: la gota asoma y crece en la celda antes de salir
                var blob = new GameObject("GotaLava");
                blob.AddComponent<MeshFilter>().sharedMesh = LowPolyMesh.Rock(new System.Random(Random.Range(0, 9999)), 0.2f);
                blob.AddComponent<MeshRenderer>().sharedMaterial = Lava;
                blob.transform.position = from;
                float t = 0f;
                while (t < Telegraph) { t += Time.deltaTime; blob.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, 0.55f, t / Telegraph); yield return null; }
                if (!Player) { Destroy(blob); inFlight--; mine--; yield break; }

                Vector2 off = Random.insideUnitCircle * Scatter;
                Vector3 aim = Player.position + new Vector3(off.x, 0f, off.y);
                if (Physics.Raycast(aim + Vector3.up * 4f, Vector3.down, out var hit, 12f, ~(1 << 2), QueryTriggerInteraction.Ignore)) aim = hit.point;
                var mark = new GameObject("AvisoGota");
                mark.transform.position = aim + Vector3.up * 0.05f;
                mark.AddComponent<MeshFilter>().sharedMesh = LowPolyMesh.Frustum(14, Radius, Radius, 0.02f, 0f, new System.Random(2));
                mark.AddComponent<MeshRenderer>().sharedMaterial = Warning ? Warning : Lava;
                float apex = Mathf.Max(from.y, aim.y) + 4f + Vector3.Distance(from, aim) * 0.15f;
                t = 0f;
                while (t < Flight)
                {
                    t += Time.deltaTime; float k = Mathf.Clamp01(t / Flight);
                    Vector3 p = Vector3.Lerp(from, aim, k);
                    p.y = Mathf.Lerp(Mathf.Lerp(from.y, apex, k), Mathf.Lerp(apex, aim.y, k), k);   // Bézier cuadrática
                    blob.transform.position = p;
                    blob.transform.Rotate(300f * Time.deltaTime, 200f * Time.deltaTime, 0f);
                    mark.transform.localScale = new Vector3(Mathf.Lerp(0.4f, 1f, k), 1f, Mathf.Lerp(0.4f, 1f, k));
                    yield return null;
                }
                swing++;
                foreach (var c in Physics.OverlapSphere(aim, Radius, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (!c.GetComponentInParent<Testing.ProtagonistaTestLocomotion>()) continue;   // solo al jugador
                    var h = c.GetComponentInParent<Health>();
                    if (h && h.IsAlive) { h.TakeDamage(new DamageRequest(gameObject, swing, "Env.LavaBurst", Damage, aim)); break; }
                }
                LavaImpacts.Push(aim);
                Destroy(mark); Destroy(blob);
            }
            inFlight--; mine--;
        }
    }

    /// <summary>
    /// Ventisquero (bioma de hielo): montículo de nieve que se pisa y frena al jugador mientras está dentro
    /// (PlayerSlow, el mismo que usaban las charcas heladas). No daña. Valores PROVISIONALES.
    /// </summary>
    public sealed class SnowDrift : MonoBehaviour
    {
        public float Radius = 2.6f;
        [Range(0.2f, 1f)] public float SlowFactor = 0.6f;
        static readonly Collider[] buffer = new Collider[16];
        float next;

        void Update()
        {
            if (Time.time < next) return;
            next = Time.time + 0.2f;
            int n = Physics.OverlapSphereNonAlloc(transform.position, Radius, buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (buffer[i].GetComponentInParent<Testing.ProtagonistaTestLocomotion>()) { PlayerSlow.Apply(buffer[i].gameObject, SlowFactor, 0.35f); break; }
        }
    }
}
