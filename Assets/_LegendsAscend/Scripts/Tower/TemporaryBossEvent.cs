using System;
using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using LegendsAscend.Progression;
using UnityEngine;
using UnityEngine.AI;

namespace LegendsAscend.Tower
{
    /// <summary>
    /// Evento aleatorio (petición del usuario 27-11-2026): aparece un Errante, un campeón temporal que persigue al
    /// jugador. Derrotarlo antes de que acabe el tiempo da una recompensa extra; si el jugador se aleja lo bastante o
    /// aguanta hasta el final, el Errante se marcha (sin premio ni castigo). No marca jefes de piso ni desbloqueos.
    /// Valores PROVISIONALES (pendientes de balance).
    /// </summary>
    public sealed class TemporaryBossEvent : MonoBehaviour
    {
        public EnemySpawner Spawner;
        public Transform Player;
        [Tooltip("Lo decide la escena: falso durante cinemáticas, jefes o fin de piso.")]
        public Func<bool> Allowed;
        public float BossHealth = 600f;
        public Color Glow = new Color(1f, 0.35f, 0.9f);
        public string BossName = "Errante de Ceniza";

        [Header("Frecuencia (provisional)")]
        public Vector2 FirstDelay = new Vector2(75f, 130f);
        public Vector2 Interval = new Vector2(150f, 240f);
        [Range(0, 1)] public float Chance = 0.6f;

        [Header("Duración y premio (provisional)")]
        public float Duration = 75f;
        public float EscapeDistance = 55f;
        public Vector2 SpawnDistance = new Vector2(24f, 34f);
        public int BonusCoins = 60;
        public int BonusFragments = 2;

        float nextRoll, endsAt, nextAlert, nextTick;
        Health boss;
        public Health Boss => boss;
        public int Appeared { get; private set; }
        public int Defeated { get; private set; }
        public int Escaped { get; private set; }

        void Start() { nextRoll = Time.time + UnityEngine.Random.Range(FirstDelay.x, FirstDelay.y); }

        bool Ok => Spawner && Player && (Allowed == null || Allowed());

        void Update()
        {
            if (boss) { Track(); return; }
            if (Time.time < nextRoll) return;
            nextRoll = Time.time + UnityEngine.Random.Range(Interval.x, Interval.y);
            if (Ok && UnityEngine.Random.value <= Chance) TryStart();
        }

        /// <summary>Fuerza el evento ahora (pruebas / depuración). Devuelve falso si no hay sitio.</summary>
        public bool TryStart()
        {
            if (boss || !Spawner || !Player) return false;
            if (!FindSpot(out var p)) return false;
            boss = Spawner.SpawnElite(p, BossHealth, Glow);
            if (!boss) return false;
            var root = Spawner.RootOf(boss);
            if (root) root.name = "Errante_" + (Appeared + 1);
            boss.Died += OnBossDied;
            endsAt = Time.time + Duration; nextAlert = 0f; nextTick = 0f; Appeared++;
            ThreatBanner.Show($"¡{BossName.ToUpperInvariant()}!", $"Derrótalo en {Mathf.CeilToInt(Duration)} s para una gran recompensa… o escapa.", Glow, 4.5f);
            return true;
        }

        void Track()
        {
            float left = endsAt - Time.time;
            bool far = Vector3.Distance(boss.transform.position, Player.position) > EscapeDistance;
            if (left <= 0f || far || (Allowed != null && !Allowed()))
            {
                Leave(far ? "Has escapado del Errante." : "El Errante se desvanece entre la ceniza.");
                return;
            }
            if (Time.time >= nextAlert)
            {
                nextAlert = Time.time + 1.5f;
                var root = Spawner.RootOf(boss);
                if (root) foreach (var b in root.GetComponentsInChildren<ForestCreatureBrain>()) b.AlertAt(Player.position);
            }
            if (Time.time >= nextTick) { nextTick = Time.time + 1f; ThreatBanner.SetLine($"{BossName}: {Mathf.CeilToInt(left)} s"); }
        }

        void Leave(string why)
        {
            var b = boss; boss = null;
            if (b) { b.Died -= OnBossDied; Spawner.Despawn(b); }
            Escaped++;
            ThreatBanner.Show(why, "", new Color(0.8f, 0.8f, 0.9f), 2.5f);
        }

        void OnBossDied(Health h)
        {
            h.Died -= OnBossDied;
            if (h != boss) return;
            boss = null; Defeated++;
            // KillReward ya da la XP/monedas normales de campeón; esto es el premio extra del evento
            var prog = Player.GetComponentInParent<PlayerProgression>();
            if (!prog) prog = Player.GetComponentInChildren<PlayerProgression>();
            if (prog)
            {
                prog.AddCoins(BonusCoins);
                if (prog.Fragments != null) prog.Fragments.AddFragments(BonusFragments);
            }
            ThreatBanner.Show($"¡{BossName} derrotado!", $"+{BonusCoins} monedas · +{BonusFragments} Fragmentos de Piedra", new Color(1f, 0.82f, 0.35f), 4f);
        }

        // creado al primer uso: Unity no permite NavMeshPath en inicializadores de campo (constructor del MonoBehaviour)
        static NavMeshPath pathCache;
        static NavMeshPath path => pathCache ??= new NavMeshPath();

        bool FindSpot(out Vector3 spot)
        {
            spot = default;
            if (!NavMesh.SamplePosition(Player.position, out var me, 3f, NavMesh.AllAreas)) return false;
            for (int i = 0; i < 20; i++)
            {
                Vector3 dir = Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0) * Vector3.forward;
                Vector3 p = Player.position + dir * UnityEngine.Random.Range(SpawnDistance.x, SpawnDistance.y);
                if (!NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(hit.position, me.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                spot = hit.position; return true;
            }
            return false;
        }

        void OnDisable() { if (boss) boss.Died -= OnBossDied; }
    }
}
