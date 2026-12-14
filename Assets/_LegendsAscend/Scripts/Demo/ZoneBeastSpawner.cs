using System.Collections.Generic;
using LegendsAscend.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace LegendsAscend.Demo
{
    /// <summary>
    /// Guardián de zona (11-12-2026): vive dentro de la raíz de un bioma (BiomaHielo → yeti, BiomaFuego → minotauro).
    /// Mientras el bioma está encendido y el jugador se acerca a <see cref="ActivationRadius"/>, genera la bestia con
    /// DemoBeasts en el NavMesh más cercano; al morir reaparece tras <see cref="RespawnDelay"/> s. Al apagarse el bioma
    /// (viaje por portal) la bestia se retira. Valores provisionales.
    /// </summary>
    public sealed class ZoneBeastSpawner : MonoBehaviour
    {
        public DemoBeasts.Kind Kind = DemoBeasts.Kind.Yeti;
        [Min(5f)] public float ActivationRadius = 45f;
        [Min(1f)] public float RespawnDelay = 25f;
        [Tooltip("Lado del NavMesh local que se construye al encender el bioma (los biomas no tienen NavMesh horneado; el de Asteria se retira al viajar).")]
        [Min(20f)] public float NavMeshSize = 140f;
        [Tooltip("Enemigos vivos a la vez (11-12-2026: 3 yetis en Hielo, 3 dragones en Fuego, 3 criaturas fuera de Asteria). Provisional.")]
        [Range(1, 6)] public int Count = 1;
        [Tooltip("Radio en metros en el que se reparten alrededor del punto.")]
        [Min(0f)] public float SpreadRadius = 9f;
        [Tooltip("Construir un NavMesh local al encender (biomas). Desactivado en Asteria, que ya tiene NavMesh horneado.")]
        public bool BuildNavMesh = true;
        [Tooltip("No aparecer mientras el inicio del modo historia está en curso (Asteria).")]
        public bool WaitForStory;

        static DemoBeasts shared;
        Transform player;
        readonly List<Health> current = new List<Health>();
        readonly List<NavMeshAgent> planners = new List<NavMeshAgent>();
        float nextSpawn;

        NavMeshDataInstance navInstance;

        void OnEnable() { nextSpawn = Time.time + 1.5f; BuildLocalNavMesh(); }

        void OnDisable()
        {
            foreach (var h in current) if (h) Destroy(EnemyRoot(h).gameObject);
            current.Clear();
            if (navInstance.valid) navInstance.Remove();
        }

        void BuildLocalNavMesh()
        {
            if (!Application.isPlaying || !BuildNavMesh) return;
            var bounds = new Bounds(transform.position, new Vector3(NavMeshSize, 120f, NavMeshSize));
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>();
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            sources.RemoveAll(src => src.component && src.component.GetComponentInParent<CharacterController>());
            var settings = NavMesh.GetSettingsByIndex(0);
            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (data) navInstance = NavMesh.AddNavMeshData(data);
        }

        void Update()
        {
            var activo = LegendsAscend.Personajes.PersonajeJugable.TransformActivo;   // 11-12: con Ren y Sora, el que se controla
            if (activo) player = activo;
            if (!player)
            {
                var p = FindAnyObjectByType<LegendsAscend.Testing.ProtagonistaTestLocomotion>();   // el jugador no lleva etiqueta Player
                if (!p) return;
                player = p.transform;
            }
            while (current.Count < Count) current.Add(null);   // una ranura por bestia (posición y planificador propios)
            int free = -1, alive = 0;
            for (int i = 0; i < Count; i++)
            {
                var slot = current[i];
                if (slot && !slot.IsAlive) { current[i] = null; nextSpawn = Mathf.Max(nextSpawn, Time.time + RespawnDelay); }
                if (current[i]) alive++; else if (free < 0) free = i;
            }
            if (free < 0 || Time.time < nextSpawn) return;
            if (WaitForStory && StoryRunning()) return;
            if ((player.position - transform.position).sqrMagnitude > ActivationRadius * ActivationRadius) return;
            if (!shared)
            {
                GameObject template = null;
                foreach (var g in gameObject.scene.GetRootGameObjects()) if (g.name.StartsWith("Plantilla_Criatura")) template = g;
                shared = DemoBeasts.Create(player, template, null);
            }
            // la primera tanda sale entera; las reapariciones, de una en una
            int index = free;
            float angle = index * Mathf.PI * 2f / Mathf.Max(1, Count) + 0.6f;
            Vector3 at = transform.position + (Count > 1 ? new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * SpreadRadius : Vector3.zero);
            if (NavMesh.SamplePosition(at, out var hit, 20f, NavMesh.AllAreas)) at = hit.position;
            var h = shared.Spawn(Kind, at);   // como antes: al aparecer van hacia el jugador
            nextSpawn = Time.time + (alive + 1 < Count ? 0.4f : 2f);
            if (h)
            {
                current[index] = h; UseOwnPlanner(h, at, index);
                var brain = h.GetComponentInChildren<LegendsAscend.Enemies.ForestCreatureBrain>(true);
                if (brain && activo && brain.Target != activo) brain.SetTarget(activo);
            }
        }

        static bool StoryRunning()
        {
            var d = FindAnyObjectByType<LegendsAscend.Story.AsteriaOpeningDirector>();
            return d && !d.Finished;
        }

        // El planificador de rutas de la escena («Forest Path Planner») es raíz de la zona Asteria y se apaga al viajar:
        // el guardián usa uno propio dentro del bioma, con los mismos ajustes que el cerebro pone en Awake.
        void UseOwnPlanner(Health h, Vector3 at, int index)
        {
            var brain = h.GetComponentInChildren<LegendsAscend.Enemies.ForestCreatureBrain>(true);
            if (!brain) return;   // cada bestia con su planificador: comparten el NavMesh, no la ruta
            while (planners.Count <= index) planners.Add(null);
            var planner = planners[index];
            if (!planner)
            {
                var go = new GameObject("Planificador del guardián");
                go.transform.SetParent(transform, false);
                go.transform.position = at;
                planner = go.AddComponent<NavMeshAgent>();
                var src = brain.Agent;
                if (src) { planner.agentTypeID = src.agentTypeID; planner.radius = src.radius; planner.height = src.height; planner.speed = src.speed; planner.acceleration = src.acceleration; planner.angularSpeed = src.angularSpeed; }
                planner.updatePosition = false; planner.updateRotation = false; planner.autoTraverseOffMeshLink = false;
                planner.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
                planners[index] = planner;
            }
            planner.Warp(at);
            brain.Agent = planner;
        }

        static Transform EnemyRoot(Health h)
        {
            var t = h.transform;
            while (t.parent && !t.parent.GetComponent<DemoBeasts>()) t = t.parent;
            return t;
        }
    }
}
