using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using LegendsAscend.Progression;
using LegendsAscend.UI;
using UnityEngine;
using UnityEngine.AI;

namespace LegendsAscend.Tower
{
    /// <summary>
    /// Giros de misión de la torre (28-11-2026, petición del usuario «misiones más creativas, que te tengan alerta»).
    /// Capa encima de la misión base, sin cambiar sus condiciones de victoria:
    ///  · Purga: cada AlphaEvery derrotas llega una manada (campeón alfa + escoltas) que ya sabe dónde estás; el alfa vale +2.
    ///  · Fragmentos: cada fragmento resuena y atrae a las criaturas en ResonanceRadius.
    ///  · Supervivencia: oleadas en pinza (dos grupos desde lados opuestos) y frenesí final.
    ///  · Altares: con criaturas dentro el altar avanza lento (CaptureAltar.ContestedRate); se avisa al jugador.
    ///  · Campeones: al bajar del 50 % aúllan, llaman refuerzos y alertan a la zona.
    ///  · Todos: marcas del minimapa para portal, objetivos y Fragmentos de Piedra.
    /// Solo crea enemigos con el spawner y les avisa (ForestSquad); no mueve al jugador ni toca daño. Valores PROVISIONALES.
    /// </summary>
    public sealed class MissionTwists : MonoBehaviour
    {
        public FloorDirector Director;
        [Header("Purga (provisional)")] public int AlphaEvery = 4; public int AlphaEscorts = 2; public int AlphaBonus = 2;
        [Header("Fragmentos (provisional)")] public float ResonanceRadius = 38f;
        [Header("Supervivencia (provisional)")] public float PincerEvery = 30f; public int PincerGroup = 2; public float FrenzyLast = 25f;
        [Header("Campeones (provisional)")] public int HowlReinforcements = 2; public float HowlRadius = 30f;

        public int BonusKills { get; private set; }
        public int Packs { get; private set; }
        public int Pincers { get; private set; }
        public int Howls { get; private set; }
        public bool Frenzy { get; private set; }
        public IReadOnlyList<Health> Alphas => alphas;

        FloorDefinition def; EnemySpawner spawner; Transform player; TowerHud hud;
        int lastKills, lastShards; float nextPincer, nextFrenzySpawn, nextContestMsg, start;
        readonly HashSet<Health> howled = new HashSet<Health>();
        readonly List<Health> alphas = new List<Health>();
        NavMeshPath path;

        public static MissionTwists Attach(FloorDirector d)
        {
            var t = d.gameObject.AddComponent<MissionTwists>();
            t.Director = d;
            return t;
        }

        void Start()
        {
            def = Director.Definition; spawner = Director.Spawner; player = Director.Player; hud = Director.Hud;
            start = Time.time; nextPincer = Time.time + PincerEvery;
            path = new NavMeshPath();
            spawner.EnemyDied += OnDied;
            Markers();
        }

        void OnDestroy() { if (spawner) spawner.EnemyDied -= OnDied; }

        void Markers()
        {
            // el portal NO se marca al empezar (revisión del usuario 30-11-2026: hay que buscarlo); ver PortalDiscovery()
            foreach (var a in Director.Altars) if (a) MinimapMarker.Attach(a.gameObject, MinimapIcon.Diamond, new Color(0.4f, 0.9f, 1f), "Altar");
            foreach (var e in Director.Elites) if (e) MinimapMarker.Attach(spawner.RootOf(e), MinimapIcon.Square, new Color(1f, 0.55f, 0.15f), "Campeón", 13f);
            foreach (var s in FindObjectsByType<PortalShard>(FindObjectsSortMode.None)) MinimapMarker.Attach(s.gameObject, MinimapIcon.Diamond, new Color(0.55f, 1f, 0.95f), "Fragmento del portal");
            foreach (var f in FindObjectsByType<StoneFragmentPickup>(FindObjectsSortMode.None))
                if (f && !LegendsAscend.Save.SaveService.Current.World.IsCollected(f.PickupId)) MinimapMarker.Attach(f.gameObject, MinimapIcon.Dot, new Color(0.45f, 0.95f, 1f), "Fragmento de Piedra", 9f);
        }

        bool Busy => Director.Finished || Director.PortalOpen || !Director.PlayerHealth || !Director.PlayerHealth.IsAlive;

        /// <summary>Distancia a la que el portal se da por descubierto y aparece en el minimapa.</summary>
        public float PortalDiscoverRadius = 22f;
        public bool PortalDiscovered { get; private set; }

        void PortalDiscovery()
        {
            if (PortalDiscovered || !Director.Portal || !player) return;
            if (Vector3.Distance(player.position, Director.Portal.transform.position) > PortalDiscoverRadius) return;
            PortalDiscovered = true;
            MinimapMarker.Attach(Director.Portal.gameObject, MinimapIcon.Ring, new Color(1f, 0.8f, 0.25f), "Portal", 16f);
            if (hud) hud.ShowMessage("¡Has encontrado el portal!");
        }

        void Update()
        {
            PortalDiscovery();
            if (Busy || def == null) return;
            switch (def.Mission)
            {
                case MissionKind.Purge:
                    if (spawner.Kills != lastKills)
                    {
                        lastKills = spawner.Kills;
                        int goal = def.PurgeGoal - spawner.Kills - BonusKills;
                        if (AlphaEvery > 0 && lastKills % AlphaEvery == 0 && goal > 2) Pack();
                    }
                    break;
                case MissionKind.ShardHunt:
                    if (Director.ShardsTaken != lastShards)
                    {
                        lastShards = Director.ShardsTaken;
                        int n = ForestSquad.AlertAll(player, player.position, ResonanceRadius);
                        ThreatBanner.Show("El fragmento resuena…", n > 0 ? $"{n} criaturas lo han oído" : "La torre escucha", new Color(0.55f, 1f, 0.95f), 2.5f);
                    }
                    break;
                case MissionKind.Survive:
                    float left = def.SurviveSeconds - (Time.time - start);
                    if (left <= FrenzyLast && !Frenzy)
                    {
                        Frenzy = true;
                        ForestSquad.AlertAll(player, player.position, 200f);
                        ThreatBanner.Show("¡FRENESÍ!", "Toda la torre viene a por ti. ¡Aguanta!", new Color(1f, 0.25f, 0.15f), 3f);
                    }
                    if (Frenzy && Time.time >= nextFrenzySpawn) { nextFrenzySpawn = Time.time + 3f; SpawnAlerted(SpotAround(player.position, Random.Range(0f, 360f), 12f, 22f)); }
                    else if (!Frenzy && Time.time >= nextPincer) { nextPincer = Time.time + PincerEvery; Pincer(); }
                    break;
                case MissionKind.Altars:
                    for (int i = 0; i < Director.Altars.Count; i++)   // índice: sin enumerador en el heap cada cuadro
                        if (Director.Altars[i] is var a && a && a.PlayerInside && a.Contested && Time.time >= nextContestMsg)
                        { nextContestMsg = Time.time + 4f; hud.ShowMessage("¡Altar disputado! Echa a las criaturas del círculo", 2f); }
                    break;
            }
            for (int i = 0; i < Director.Elites.Count; i++) Howl(Director.Elites[i]);
            foreach (var e in alphas) Howl(e);
        }

        void OnDied(Health h)
        {
            if (!alphas.Remove(h)) return;
            BonusKills += AlphaBonus;
            hud.ShowMessage($"¡Alfa abatido!  +{AlphaBonus} a la purga", 2.5f);
        }

        /// <summary>Manada: un campeón alfa y sus escoltas llegan juntos desde lejos, ya alertados (ForestSquad los coordina).</summary>
        void Pack()
        {
            if (spawner.Alive.Count >= def.MaxAlive + 3) return;
            Vector3 at = SpotAround(player.position, Random.Range(0f, 360f), 18f, 32f);
            if (None(at)) return;
            var alpha = spawner.SpawnElite(at, def.EnemyHealth * 2.2f, VolcanicArena.HazardGlow(def.Biome));
            if (!alpha) return;
            alphas.Add(alpha); Packs++;
            MinimapMarker.Attach(spawner.RootOf(alpha), MinimapIcon.Square, new Color(1f, 0.35f, 0.2f), "Alfa", 13f);
            Alert(alpha);
            for (int i = 0; i < AlphaEscorts; i++) SpawnAlerted(SpotAround(at, i * 137f, 2f, 4.5f));
            ThreatBanner.Show("¡UNA MANADA TE HA OLIDO!", "Abate al alfa: vale por tres", new Color(1f, 0.45f, 0.2f), 3f);
        }

        /// <summary>Pinza: dos grupos desde lados opuestos del jugador.</summary>
        void Pincer()
        {
            float ang = Random.Range(0f, 360f); int made = 0;
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < PincerGroup; i++)
                    if (SpawnAlerted(SpotAround(player.position, ang + side * 180f + i * 12f, 14f, 22f))) made++;
            if (made > 0) { Pincers++; ThreatBanner.Show("¡Te rodean!", "Llegan por dos lados", new Color(1f, 0.55f, 0.25f), 2.2f); }
        }

        /// <summary>Un campeón por debajo del 50 % aúlla una vez: refuerzos a su lado y toda la zona alertada.</summary>
        void Howl(Health e)
        {
            if (!e || !e.IsAlive || howled.Contains(e) || e.CurrentHealth > e.MaximumHealth * 0.5f) return;
            howled.Add(e); Howls++;
            var root = spawner.RootOf(e);
            if (root) ForestAlertMark.Show(root.transform, "!!!", new Color(1f, 0.4f, 0.1f), 1.4f);
            for (int i = 0; i < HowlReinforcements; i++) SpawnAlerted(SpotAround(e.transform.position, i * 160f + 30f, 3f, 7f));
            ForestSquad.AlertAll(player, player.position, HowlRadius);
            hud.ShowMessage("¡El campeón aúlla y llama a la manada!", 2.2f);
        }

        static bool None(Vector3 p) => float.IsInfinity(p.x);   // Vector3 == no sirve con infinitos (NaN)

        bool SpawnAlerted(Vector3 p)
        {
            if (None(p) || spawner.Alive.Count >= def.MaxAlive + 4) return false;
            var h = spawner.Spawn(p, def.EnemyHealth, EnemyRank.Common);
            if (!h) return false;
            Alert(h);
            return true;
        }

        void Alert(Health h)
        {
            var root = spawner.RootOf(h);
            if (root) foreach (var b in root.GetComponentsInChildren<ForestCreatureBrain>()) b.AlertAt(player.position);
        }

        /// <summary>Punto de la NavMesh en el anillo pedido alrededor de <paramref name="c"/>, alcanzable por el jugador; si no, +∞.</summary>
        Vector3 SpotAround(Vector3 c, float angle, float min, float max)
        {
            if (!NavMesh.SamplePosition(player.position, out var me, 3f, NavMesh.AllAreas)) return Vector3.positiveInfinity;
            for (int i = 0; i < 10; i++)
            {
                Vector3 dir = Quaternion.Euler(0, angle + i * 37f, 0) * Vector3.forward;
                if (!NavMesh.SamplePosition(c + dir * Random.Range(min, max), out var hit, 3f, NavMesh.AllAreas)) continue;
                if (Vector3.Distance(hit.position, player.position) < 6f) continue;
                bool crowded = false; foreach (var e in spawner.Alive) if (e && Vector3.Distance(e.transform.position, hit.position) < 1.8f) crowded = true;
                if (crowded) continue;
                if (NavMesh.CalculatePath(hit.position, me.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) return hit.position;
            }
            return Vector3.positiveInfinity;
        }
    }
}
