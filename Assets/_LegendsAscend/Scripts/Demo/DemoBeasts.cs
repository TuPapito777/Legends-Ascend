using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using LegendsAscend.Progression;
using LegendsAscend.Tower;
using UnityEngine;
using UnityEngine.AI;

namespace LegendsAscend.Demo
{
    /// <summary>
    /// Crea enemigos de la demo con el EnemySpawner existente (vida antes de Awake, objetivo, planificador de rutas).
    /// Criatura común: plantilla desactivada de Asteria_Mundo. Lobo y dragón: prefabs Resources/Demo/Demo_Lobo y
    /// Demo_Dragon, copiados de Test_Bestias (07-12-2026); su planificador de rutas se asigna al de la escena.
    /// </summary>
    public sealed class DemoBeasts : MonoBehaviour
    {
        public enum Kind { Common, Wolf, Dragon, Yeti, Minotaur, YetiV2 }   // YetiV2: candidato en prueba (11-12), no oficial

        // Vida provisional para la demo (balance no definitivo).
        public float CommonHealth = 90f, WolfHealth = 450f, DragonHealth = 650f, YetiHealth = 900f, MinotaurHealth = 800f;   // yeti/minotauro 11-12-2026, provisional

        EnemySpawner spawner;
        Transform player;
        NavMeshAgent planner;
        GameObject common, wolf, dragon, yeti, minotaur, yetiV2;

        public void FollowHero(Transform hero) { player=hero; spawner.Player=hero; }
        public static DemoBeasts Create(Transform player, GameObject commonTemplate, Transform parent)
        {
            var go = new GameObject("Demo_Enemigos");
            go.transform.SetParent(parent, false);
            var d = go.AddComponent<DemoBeasts>();
            d.player = player;
            d.spawner = go.AddComponent<EnemySpawner>();
            d.spawner.Player = player;
            d.common = commonTemplate;
            var cb = commonTemplate ? commonTemplate.GetComponent<ForestCreatureBrain>() : null;
            d.planner = cb && cb.Agent ? cb.Agent : null;
            if (!d.planner) { var p = GameObject.Find("Forest Path Planner"); if (p) d.planner = p.GetComponent<NavMeshAgent>(); }
            if (cb && !cb.Agent) cb.Agent = d.planner;
            d.wolf = d.LoadTemplate("Demo/Demo_Lobo");
            d.dragon = d.LoadTemplate("Demo/Demo_Dragon");
            d.yeti = d.LoadTemplate("Demo/Demo_Yeti_V2");   // 11-12: Yeti V2 aprobado por el usuario como oficial (Demo_Yeti queda de respaldo)
            d.minotaur = d.LoadTemplate("Bestias/GuardianDeHielo");
            d.yetiV2 = d.LoadTemplate("Demo/Demo_Yeti_V2");
            return d;
        }

        GameObject LoadTemplate(string path)
        {
            var prefab = Resources.Load<GameObject>(path);
            if (!prefab) { Debug.LogWarning("DemoBeasts: no se encontró " + path, this); return null; }
            var t = Instantiate(prefab, transform);   // el prefab está desactivado: Awake no corre todavía
            t.SetActive(false);
            t.name = prefab.name + " (plantilla)";
            foreach (var b in t.GetComponentsInChildren<ForestCreatureBrain>(true)) if (!b.Agent) b.Agent = planner;
            return t;
        }

        /// <summary>Crea un enemigo; <paramref name="rally"/> es el punto al que acude primero (null = el jugador).</summary>
        public Health Spawn(Kind kind, Vector3 position, Vector3? rally = null)
        {
            var template = kind == Kind.Wolf ? wolf : kind == Kind.Dragon ? dragon : kind == Kind.Yeti ? yeti : kind == Kind.Minotaur ? minotaur : kind == Kind.YetiV2 ? yetiV2 : common;
            if (!template) return null;
            float hp = kind == Kind.Wolf ? WolfHealth : kind == Kind.Dragon ? DragonHealth : kind == Kind.Yeti || kind == Kind.YetiV2 ? YetiHealth : kind == Kind.Minotaur ? MinotaurHealth : CommonHealth;
            spawner.Template = template;
            var h = spawner.Spawn(position, hp, EnemyRank.Common);
            if (!h) return null;
            if(kind==Kind.Yeti || kind==Kind.YetiV2)h.BasicGuardFraction=.35f;
            else if(kind==Kind.Minotaur)h.BasicGuardFraction=.45f;
            if(kind==Kind.Yeti && h.GetComponentInParent<LegendsAscend.Enemies.Beasts.YetiFrostSpecial>() is { } frost)
                frost.EnableStoryCounter();
            var root = spawner.RootOf(h);
            if (root)
            {
                root.name = kind == Kind.Wolf ? "Demo_Lobo" : kind == Kind.Dragon ? "Demo_Dragon" : kind == Kind.Yeti ? "Yeti" : kind == Kind.YetiV2 ? "Yeti_V2" : kind == Kind.Minotaur ? "Minotauro" : "Demo_Enemigo";
                if (kind == Kind.Minotaur) root.AddComponent<Enemies.Beasts.GlacialGuardian>();
                if (kind != Kind.Common) root.AddComponent<Enemies.Beasts.BeastAttackFx>().Bind(kind);
                foreach (var b in root.GetComponentsInChildren<ForestCreatureBrain>(true))
                    b.AlertAt(rally ?? (player ? player.position : position));
            }
            return h;
        }
    }
}
