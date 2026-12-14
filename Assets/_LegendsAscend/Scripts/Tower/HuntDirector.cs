using System;
using System.Collections;
using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using LegendsAscend.Pickups;
using LegendsAscend.Progression;
using UnityEngine;
using UnityEngine.AI;

namespace LegendsAscend.Tower
{
    /// <summary>
    /// Presión de los enemigos sobre el jugador que explora (petición del usuario 27-11-2026):
    ///  · Emboscada: al recoger un objeto valioso, con cierta probabilidad aparece un grupo de 2–3 criaturas fuera de la
    ///    vista que ya conoce su posición (ForestPack las coordina como cualquier grupo).
    ///  · Cazador por calma: si pasa CalmSeconds sin combate, una criatura (cercana y ociosa, o nueva a distancia) empieza
    ///    a seguirle hasta alcanzarle.
    /// No mueve al jugador ni a los enemigos: solo crea enemigos con el spawner y les avisa con AlertAt.
    /// Todos los valores son PROVISIONALES (pendientes de balance).
    /// </summary>
    public sealed class HuntDirector : MonoBehaviour
    {
        public EnemySpawner Spawner;
        public Transform Player;
        public Health PlayerHealth;
        [Tooltip("Lo decide la escena: falso durante cinemáticas, jefes o fin de piso.")]
        public Func<bool> Allowed;
        public float EnemyHealth = 100f;
        [Tooltip("Tope de enemigos vivos: la emboscada y el cazador no lo superan.")] public int MaxAlive = 8;

        [Header("Emboscada (provisional)")]
        [Range(0, 1)] public float AmbushChance = 0.45f;
        [Range(0, 1)] public float RareAmbushChance = 0.75f;   // piedra completa, esquirla, corazón
        public float AmbushCooldown = 30f;
        public float AmbushDelay = 1.2f;
        public Vector2 AmbushDistance = new Vector2(10f, 17f);

        [Header("Cazador por calma (provisional)")]
        public float CalmSeconds = 25f;
        public float HuntCooldown = 35f;
        public float HuntMaxSeconds = 45f;
        public Vector2 HunterSpawnDistance = new Vector2(20f, 30f);
        public float BusyRadius = 18f;

        float lastCombat, nextAmbush, nextHunt, huntStart, nextAlert, nextPoll;
        Health hunter;
        public int Ambushes { get; private set; }
        public int Hunts { get; private set; }
        public Health Hunter => hunter;

        void OnEnable()
        {
            PickupEvents.Collected += OnPickup;
            Health.AnyDamaged += OnAnyDamage;
            lastCombat = Time.time; nextHunt = Time.time + CalmSeconds;
        }

        void OnDisable()
        {
            PickupEvents.Collected -= OnPickup;
            Health.AnyDamaged -= OnAnyDamage;
        }

        bool Ok => Spawner && Player && (Allowed == null || Allowed()) && (!PlayerHealth || PlayerHealth.IsAlive);

        void OnAnyDamage(DamageReport r)
        {
            if (!r.Applied || !Player) return;
            var target = r.Target as Component;
            bool toPlayer = target && target.transform.root == Player.root;
            bool byPlayer = r.Request.Source && r.Request.Source.transform.root == Player.root;
            if (toPlayer || byPlayer) Calm(false);
        }

        void Calm(bool hunterArrived)
        {
            lastCombat = Time.time;
            if (hunter) { hunter = null; nextHunt = Time.time + CalmSeconds + HuntCooldown * (hunterArrived ? 0.5f : 1f); }
        }

        void OnPickup(PickupKind kind, Vector3 at, Transform player)
        {
            if (kind == PickupKind.ManaFlask || kind == PickupKind.BloodPotion) return;
            bool rare = kind != PickupKind.StoneFragment;
            TriggerAmbush(at, rare ? RareAmbushChance : AmbushChance);
        }

        /// <summary>Tira la probabilidad y, si toca, lanza la emboscada (también lo llama la torre con sus esquirlas).</summary>
        public bool TriggerAmbush(Vector3 at, float chance)
        {
            if (!Ok || Time.time < nextAmbush || UnityEngine.Random.value > chance) return false;
            int room = MaxAlive - Spawner.Alive.Count;
            if (room < 2) return false;
            nextAmbush = Time.time + AmbushCooldown;
            StartCoroutine(Ambush(Mathf.Min(room, UnityEngine.Random.Range(2, 4))));
            return true;
        }

        IEnumerator Ambush(int count)
        {
            ThreatBanner.Show("¡EMBOSCADA!", "Algo te ha visto coger eso…", new Color(1f, 0.45f, 0.25f), 3f);
            yield return new WaitForSeconds(AmbushDelay);
            if (!Ok) yield break;
            int made = 0;
            for (int i = 0; i < count; i++)
            {
                if (!FindSpot(AmbushDistance, out var p)) continue;
                var h = Spawner.Spawn(p, EnemyHealth, EnemyRank.Common);
                if (!h) continue;
                Alert(h); made++;
            }
            if (made > 0) { Ambushes++; Calm(false); }
        }

        void Update()
        {
            if (!Spawner || !Player) return;
            if (hunter)
            {
                if (!hunter.IsAlive || !Ok || Time.time - huntStart > HuntMaxSeconds) { Calm(false); return; }
                if (Vector3.Distance(hunter.transform.position, Player.position) < 4f) { Calm(true); return; }
                if (Time.time >= nextAlert) { nextAlert = Time.time + 1f; Alert(hunter); }
                return;
            }
            if (Time.time < nextPoll) return;
            nextPoll = Time.time + 0.5f;
            if (Busy()) { lastCombat = Time.time; return; }
            if (Time.time - lastCombat < CalmSeconds || Time.time < nextHunt || !Ok) return;
            StartHunt();
        }

        /// <summary>Hay enemigos persiguiendo o atacando cerca: el jugador no está "tranquilo".</summary>
        bool Busy()
        {
            foreach (var h in Spawner.Alive)
            {
                if (!h || Vector3.Distance(h.transform.position, Player.position) > BusyRadius) continue;
                var b = Brain(h);
                if (b && b.State != ForestCreatureBrain.Mode.Idle && b.State != ForestCreatureBrain.Mode.Search) return true;
            }
            return false;
        }

        void StartHunt()
        {
            nextHunt = Time.time + HuntCooldown;
            Health pick = null; float best = 45f;
            foreach (var h in Spawner.Alive)
            {
                var b = Brain(h);
                if (!h || !h.IsAlive || !b || b.State != ForestCreatureBrain.Mode.Idle) continue;
                float d = Vector3.Distance(h.transform.position, Player.position);
                if (d < best && Reachable(h.transform.position)) { best = d; pick = h; }
            }
            if (!pick && Spawner.Alive.Count < MaxAlive && FindSpot(HunterSpawnDistance, out var p)) pick = Spawner.Spawn(p, EnemyHealth, EnemyRank.Common);
            if (!pick) return;
            hunter = pick; huntStart = Time.time; nextAlert = 0f; Hunts++;
            ThreatBanner.Show("Sientes que algo te sigue…", "", new Color(0.85f, 0.75f, 1f), 2.5f);
        }

        void Alert(Health h)
        {
            var root = Spawner.RootOf(h);
            if (!root) return;
            foreach (var b in root.GetComponentsInChildren<ForestCreatureBrain>()) b.AlertAt(Player.position);
        }

        ForestCreatureBrain Brain(Health h)
        {
            var root = h ? Spawner.RootOf(h) : null;
            return root ? root.GetComponentInChildren<ForestCreatureBrain>() : null;
        }

        // creado al primer uso: Unity no permite NavMeshPath en inicializadores de campo (constructor del MonoBehaviour)
        static NavMeshPath pathCache;
        static NavMeshPath path => pathCache ??= new NavMeshPath();

        bool Reachable(Vector3 from)
        {
            if (!NavMesh.SamplePosition(Player.position, out var a, 3f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(from, out var b, 3f, NavMesh.AllAreas)) return false;
            return NavMesh.CalculatePath(b.position, a.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>Punto del NavMesh a la distancia pedida, alcanzable, preferiblemente detrás de la cámara y lejos de otros enemigos.</summary>
        bool FindSpot(Vector2 range, out Vector3 spot)
        {
            spot = default;
            var cam = Camera.main;
            Vector3 look = cam ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Player.forward;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < 18; i++)
            {
                float ang = UnityEngine.Random.Range(0f, 360f);
                Vector3 dir = Quaternion.Euler(0, ang, 0) * Vector3.forward;
                Vector3 p = Player.position + dir * UnityEngine.Random.Range(range.x, range.y);
                if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) continue;
                if (Mathf.Abs(hit.position.y - Player.position.y) > 4f && i < 12) continue;
                if (!Reachable(hit.position)) continue;
                float crowd = 99f;
                foreach (var e in Spawner.Alive) if (e) crowd = Mathf.Min(crowd, Vector3.Distance(e.transform.position, hit.position));
                if (crowd < 2.5f) continue;
                float score = -Vector3.Dot(look, dir) + Mathf.Min(crowd, 10f) * 0.05f;
                if (score > bestScore) { bestScore = score; spot = hit.position; }
            }
            return bestScore > float.NegativeInfinity;
        }
    }
}
