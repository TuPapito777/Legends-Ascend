using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using UnityEngine;
using UnityEngine.AI;

namespace LegendsAscend.World
{
    /// <summary>
    /// Guarida de cueva (Nivel 1, 04-12-2026, valores provisionales). Un grupo de 2–3 ForestCreature espera dentro,
    /// quieto y sin cazar, hasta que el jugador entra en el radio o en el trigger de esta guarida, o hasta que golpea
    /// a uno de ellos. Entonces salen escalonados: cada miembro recibe el objetivo y una alerta forzada con la posición
    /// del jugador (AlertAt), aunque no lo vea, porque «sale a por él». Desde ahí sigue su IA normal
    /// (ForestCreatureBrain/ForestPack), sin la reacción ni la emboscada del primer avistamiento.
    /// En reposo no tienen objetivo, y el cerebro, sin objetivo, solo está en Idle; la gravedad y las reacciones a
    /// golpes siguen activas. El reposo solo se aplica al cargar o al crear una oleada nueva, nunca a mitad de un
    /// ataque. La reaparición es opcional: clona una plantilla desactivada y prepara la navegación como EnemySpawner.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CaveLair : MonoBehaviour
    {
        [Header("Referencias")]
        [Tooltip("Jugador (raíz con CharacterController y Health).")]
        [SerializeField] private Transform player;
        [Tooltip("Criaturas de la guarida (2–3 recomendadas), ya colocadas dentro de la cueva.")]
        [SerializeField] private List<ForestCreatureBrain> members = new List<ForestCreatureBrain>();

        [Header("Despertar (provisional)")]
        [Tooltip("Distancia horizontal (m) al centro de la guarida que la despierta. 0 = solo trigger o golpe.")]
        [Min(0f)] [SerializeField] private float wakeRadius = 9f;
        [Tooltip("Diferencia de altura máxima (m) para despertar por radio (evita despertar desde otro nivel del mapa).")]
        [Min(0f)] [SerializeField] private float wakeHeight = 4f;
        [Tooltip("Desfase (s) entre la salida de un miembro y la del siguiente.")]
        [Min(0f)] [SerializeField] private float stagger = 0.35f;
        [Tooltip("Mostrar la marca de alerta de ForestAlertMark al salir.")]
        [SerializeField] private bool showAlertMark = true;
        [Tooltip("Segundos hasta retirar el cadáver de un miembro (0 = no se retira).")]
        [Min(0f)] [SerializeField] private float corpseSeconds = 6f;

        [Header("Reaparición (opcional, provisional)")]
        [Tooltip("ForestCreature configurado y DESACTIVADO en la escena, bajo un padre activo. Vacío = sin reaparición.")]
        [SerializeField] private GameObject respawnTemplate;
        [Min(0f)] [SerializeField] private float respawnDelay = 45f;
        [Tooltip("Oleadas de reaparición permitidas. -1 = sin límite.")]
        [SerializeField] private int maxRespawnWaves = 2;
        [Tooltip("No reaparece mientras el jugador esté a menos de esta distancia (m).")]
        [Min(0f)] [SerializeField] private float respawnSafeRadius = 18f;

        public bool IsAwake { get; private set; }
        public int WavesUsed { get; private set; }
        public int WakeCount { get; private set; }
        public int FailedRespawns { get; private set; }
        public IReadOnlyList<ForestCreatureBrain> Members => members;
        public Transform Player { get => player; set => player = value; }

        readonly List<Pose> homes = new List<Pose>();
        readonly List<float> releaseAt = new List<float>();
        readonly List<Health> subscribed = new List<Health>();
        float wipedAt = -1f;
        bool started;

        void Start()
        {
            members.RemoveAll(m => !m);
            homes.Clear();
            foreach (var m in members) homes.Add(new Pose(m.transform.position, m.transform.rotation));
            started = true;
            Rest();
            Subscribe();
        }

        void OnEnable() { if (started) Subscribe(); }
        void OnDisable() => Unsubscribe();

        /// <summary>Despierta la guarida: los miembros salen escalonados hacia el jugador.</summary>
        public void Wake()
        {
            if (IsAwake || !player || !isActiveAndEnabled) return;
            IsAwake = true; WakeCount++;
            float now = Time.time;
            for (int i = 0; i < releaseAt.Count; i++) releaseAt[i] = now + CaveLairRules.WakeDelay(i, stagger);
        }

        // Reposo inicial (carga u oleada nueva): sin objetivo y sin despertares pendientes.
        void Rest()
        {
            IsAwake = false;
            releaseAt.Clear();
            foreach (var m in members)
            {
                releaseAt.Add(-1f);
                if (m && m.Target) m.SetTarget(null);
            }
        }

        bool IsPlayer(Transform t) => player && t && (t == player || t.IsChildOf(player));

        void OnMemberDamaged(DamageReport report)
        {
            if (report.Applied && report.Request.Source && IsPlayer(report.Request.Source.transform)) Wake();
        }

        void OnMemberDied(Health h)
        {
            if (!h) return;
            h.Damaged -= OnMemberDamaged; h.Died -= OnMemberDied; subscribed.Remove(h);
            if (corpseSeconds > 0f)
            {
                var brain = h.GetComponentInParent<ForestCreatureBrain>();
                Destroy(brain ? brain.gameObject : h.gameObject, corpseSeconds);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (isActiveAndEnabled && IsPlayer(other.transform)) Wake();
        }

        void Update()
        {
            if (!player) return;
            float now = Time.time;

            if (!IsAwake)
            {
                if (wakeRadius > 0f && InWakeRange(player.position)) Wake();
            }
            else
            {
                for (int i = 0; i < members.Count && i < releaseAt.Count; i++)
                {
                    float at = releaseAt[i];
                    if (at < 0f || now < at) continue;
                    releaseAt[i] = -1f;
                    Release(members[i]);
                }
            }

            // La reaparición no depende del despertar: si el grupo muere mientras duerme, el retraso ya cuenta.
            if (!respawnTemplate || homes.Count == 0) return;
            if (!AllDead()) { wipedAt = -1f; return; }
            if (wipedAt < 0f) wipedAt = now;
            float dist = Vector3.Distance(player.position, transform.position);
            if (CaveLairRules.CanRespawn(true, now - wipedAt, respawnDelay, WavesUsed, maxRespawnWaves, dist, respawnSafeRadius))
                Respawn();
        }

        bool InWakeRange(Vector3 p)
        {
            Vector3 d = p - transform.position;
            if (Mathf.Abs(d.y) > wakeHeight) return false;
            d.y = 0f;
            return d.sqrMagnitude <= wakeRadius * wakeRadius;
        }

        void Release(ForestCreatureBrain m)
        {
            if (!m || !m.isActiveAndEnabled || !m.Health || !m.Health.IsAlive) return;
            if (m.Target != player) m.SetTarget(player);
            m.AlertAt(player.position);
            if (showAlertMark) ForestAlertMark.Show(m.transform, "!", new Color(1f, 0.55f, 0.15f));
        }

        // Un miembro desactivado o destruido cuenta como caído: así una oleada inválida no bloquea la guarida.
        bool AllDead()
        {
            foreach (var m in members)
                if (m && m.isActiveAndEnabled && m.Health && m.Health.IsAlive) return false;
            return true;
        }

        void Respawn()
        {
            var parent = respawnTemplate.transform.parent;
            if (parent && !parent.gameObject.activeInHierarchy)
            {
                // Plantilla bajo un padre inactivo: los clones nacerían inactivos. No se gasta la oleada.
                if (FailedRespawns++ == 0) Debug.LogWarning($"{name}: la plantilla de reaparición está bajo un padre inactivo.", this);
                wipedAt = Time.time;
                return;
            }

            var fresh = new List<ForestCreatureBrain>(homes.Count);
            for (int i = 0; i < homes.Count; i++)
            {
                var go = Instantiate(respawnTemplate, homes[i].position, homes[i].rotation, parent);
                go.name = $"{respawnTemplate.name} ({name} oleada {WavesUsed + 1}.{i + 1})";
                go.SetActive(true);
                var brain = go.GetComponent<ForestCreatureBrain>();
                if (!brain || !go.activeInHierarchy) { Destroy(go); continue; }
                Vector3 at = homes[i].position;
                if (NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas)) at = hit.position;
                foreach (var a in go.GetComponentsInChildren<NavMeshAgent>(true)) { a.enabled = true; a.Warp(at); }
                brain.enabled = true;
                if (brain.Agent && brain.Agent.enabled) brain.Agent.Warp(at);
                foreach (var c in go.GetComponentsInChildren<ForestCreatureCombo>(true)) c.enabled = true;
                fresh.Add(brain);
            }

            if (fresh.Count == 0)
            {
                if (FailedRespawns++ == 0) Debug.LogWarning($"{name}: la plantilla de reaparición no produjo ninguna criatura válida.", this);
                wipedAt = Time.time;
                return;
            }

            WavesUsed++; wipedAt = -1f;
            Unsubscribe();
            members.Clear(); members.AddRange(fresh);
            Rest();
            Subscribe();
        }

        void Subscribe()
        {
            Unsubscribe();
            foreach (var m in members)
            {
                if (!m || !m.Health || !m.Health.IsAlive) continue;
                m.Health.Damaged += OnMemberDamaged;
                m.Health.Died += OnMemberDied;
                subscribed.Add(m.Health);
            }
        }

        void Unsubscribe()
        {
            foreach (var h in subscribed) if (h) { h.Damaged -= OnMemberDamaged; h.Died -= OnMemberDied; }
            subscribed.Clear();
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, wakeRadius);
            if (!respawnTemplate) return;
            Gizmos.color = new Color(0.4f, 0.7f, 1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, respawnSafeRadius);
        }
    }
}
