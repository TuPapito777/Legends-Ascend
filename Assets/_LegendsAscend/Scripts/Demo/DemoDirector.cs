using System.Collections;
using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Story;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Demo
{
    /// <summary>
    /// Demo rápida en Asteria_Mundo (07-12-2026, petición del usuario): el jugador aparece lejos del pueblo,
    /// tutorial corto (invocar la espada con R, doble salto), misión «destruye a los enemigos», viaje al pueblo y
    /// defensa contra 2 enemigos y 2 bestias. Solo secuencia: no cambia movimiento, daño ni habilidades.
    /// Al caer se recarga la escena y se retoma la etapa en curso; «Reiniciar» del menú de pausa vuelve al inicio.
    /// </summary>
    public sealed class DemoDirector : MonoBehaviour
    {
        enum Stage { Tutorial = 0, Mission = 1, Travel = 2, Defend = 3, Victory = 4 }

        [Header("Referencias")]
        public Transform Player;
        public Health PlayerHealth;
        public GameObject CreatureTemplate;

        [Header("Puntos (Asteria_Mundo)")]
        public Vector3 StartPoint = new Vector3(-150f, 0f, -200f);
        public Vector3 MissionPoint = new Vector3(-120f, 0f, -160f);
        public Vector3 VillageGate = new Vector3(-1.7f, 0f, -80f);
        public Vector3 DefendPoint = new Vector3(-1.7f, 0f, -96f);

        [Header("Balance provisional de la demo")]
        public int MissionEnemies = 3;

        static int resumeStage;
        static bool resumeValid;

        StoryUi ui;
        ProtagonistaOrbitCamera orbit;
        SwordInvocationController sword;
        ProtagonistaTestLocomotion loco;
        GameObject beacon;
        Transform props;
        bool reloading;
        DemoBeasts factory;

        public static void ResetProgress() { resumeStage = 0; resumeValid = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ResetProgress();

        void Start()
        {
            Time.timeScale = 1f;
            if (!Player) { var p = GameObject.Find("Protagonista_TestSalto_Copy"); if (p) Player = p.transform; }
            if (!Player) { Debug.LogError("DemoDirector: no hay jugador.", this); enabled = false; return; }
            if (!PlayerHealth) PlayerHealth = Player.GetComponent<Health>();
            sword = Player.GetComponentInChildren<SwordInvocationController>(true);
            loco = Player.GetComponent<ProtagonistaTestLocomotion>();
            orbit = Camera.main ? Camera.main.GetComponent<ProtagonistaOrbitCamera>() : null;
            if (!CreatureTemplate) CreatureTemplate = FindInactiveRoot("Plantilla_Criatura (desactivada)");
            props = new GameObject("Demo_Reservas").transform;
            factory = DemoBeasts.Create(Player, CreatureTemplate, props);

            ui = StoryUi.Create();
            DemoPauseMenu.Ensure();
            DemoPauseMenu.BeforeRestart = ResetProgress;
            Menu.UiKit.ShowCursor(false);

            if (PlayerHealth) PlayerHealth.Died += OnPlayerDied;

            var stage = resumeValid ? (Stage)resumeStage : Stage.Tutorial;
            // Al reaparecer en una etapa posterior se coloca en el último punto seguro de esa etapa.
            Vector3 spawn = stage <= Stage.Mission ? StartPoint : stage == Stage.Travel ? MissionPoint : DefendPoint;
            Teleport(spawn, VillageGate);
            StartCoroutine(Run(stage));
        }

        void OnDestroy()
        {
            if (PlayerHealth) PlayerHealth.Died -= OnPlayerDied;
        }

        IEnumerator Run(Stage from)
        {
            if (from == Stage.Tutorial)
            {
                ui.SetFade(Color.black, 1f);
                StartCoroutine(ui.Fade(Color.black, 0f, 1.5f));
                yield return ui.Title("LEGENDS ASCEND", "Demo · Las afueras de Asteria", 3f);
                yield return Tutorial();
            }
            else
            {
                ui.SetFade(Color.black, 1f);
                yield return ui.Fade(Color.black, 0f, 1f);
            }
            if (from <= Stage.Mission) { Save(Stage.Mission); yield return Mission(); }
            if (from <= Stage.Travel) { Save(Stage.Travel); yield return Travel(); }
            if (from <= Stage.Defend) { Save(Stage.Defend); yield return Defend(); }
            yield return Victory();
        }

        // ------------------------------------------------------------------ etapas
        IEnumerator Tutorial()
        {
            ui.SetObjective("Tutorial");
            // 1) Invocar la espada.
            if (!(sword && sword.IsEquipped))
            {
                ui.SetPrompt("Pulsa  R  para invocar la espada");
                float t0 = Time.time;
                while (sword && !sword.IsEquipped && Time.time - t0 < 60f) yield return null;
                ui.SetPrompt("¡Bien! La espada responde a tu llamada");
                yield return new WaitForSeconds(1.6f);
            }
            // 2) Doble salto.
            if (loco)
            {
                int before = loco.AirJumpCount;
                ui.SetPrompt("Pulsa  Espacio  y de nuevo en el aire\npara hacer el doble salto");
                float t0 = Time.time;
                while (loco.AirJumpCount <= before && Time.time - t0 < 60f) yield return null;
                ui.SetPrompt("¡Doble salto!");
                yield return new WaitForSeconds(1.4f);
            }
            // 3) Recordatorio de ataque (sin esperar).
            ui.SetPrompt("Clic izquierdo: combo de espada   ·   Q: dash   ·   Control: correr / caminar");
            yield return new WaitForSeconds(3f);
            ui.SetPrompt("");
        }

        IEnumerator Mission()
        {
            var targets = new List<Health>();
            for (int i = 0; i < MissionEnemies; i++)
            {
                float a = i * Mathf.PI * 2f / MissionEnemies;
                var h = SpawnCreature(MissionPoint + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 4f);
                if (h) targets.Add(h);
            }
            SetBeacon(MissionPoint);
            yield return ui.Title("Misión", "Destruye a los enemigos", 2.2f);
            while (true)
            {
                int dead = CountDead(targets);
                ui.SetObjective($"Destruye a los enemigos  {dead}/{targets.Count}");
                if (beacon && Vector3.Distance(Player.position, MissionPoint) < 18f) ClearBeacon();
                if (dead >= targets.Count) break;
                yield return null;
            }
            ClearBeacon();
            ui.SetObjective("¡Enemigos derrotados!");
            yield return new WaitForSeconds(2f);
        }

        IEnumerator Travel()
        {
            SetBeacon(DefendPoint);
            ui.SetObjective("Ve a la puerta de Asteria");
            yield return ui.Title("¡Asteria está en peligro!", "Corre a la puerta del pueblo y defiéndela", 2.4f);
            while (Flat(Player.position - DefendPoint) > 12f)
            {
                ui.SetObjective($"Ve a la puerta de Asteria  ·  {Flat(Player.position - DefendPoint):0} m");
                yield return null;
            }
            ClearBeacon();
        }

        // Defensa fuera de las murallas (07-12-2026, usuario): nadie debe entrar en la ciudad. Los atacantes llegan
        // desde el exterior; si alguno cruza la muralla la defensa falla y se reintenta desde la puerta.
        IEnumerator Defend()
        {
            ui.SetObjective("¡Defiende la puerta de Asteria!");
            SetBeacon(DefendPoint);
            yield return ui.Title("¡Defiende Asteria!", "Que nadie cruce las murallas", 2.4f);
            ClearBeacon();
            var enemies = new List<Health>();
            var beasts = new List<Health>();
            var all = new List<Health>();
            Vector3 c = DefendPoint;
            // Acuden primero a la puerta (dentro de la muralla); si ven al jugador, van a por él.
            Vector3 gate = OnNav(VillageGate + Vector3.forward * 14f);
            AddIf(enemies, SpawnCreature(c + new Vector3(-14f, 0f, -30f), gate));
            AddIf(enemies, SpawnCreature(c + new Vector3(14f, 0f, -30f), gate));
            AddIf(beasts, SpawnBeast(0, c + new Vector3(-24f, 0f, -42f), gate));
            AddIf(beasts, SpawnBeast(1, c + new Vector3(24f, 0f, -42f), gate));
            all.AddRange(enemies); all.AddRange(beasts);
            while (true)
            {
                int e = CountDead(enemies), b = CountDead(beasts);
                ui.SetObjective($"¡Que nadie entre en Asteria!   Enemigos {e}/{enemies.Count}   ·   Bestias {b}/{beasts.Count}");
                if (e >= enemies.Count && b >= beasts.Count) break;
                foreach (var h in all)
                    if (h && h.IsAlive && InsideCity(h.transform.position)) { yield return DefenseFailed(); yield break; }
                yield return null;
            }
        }

        static bool InsideCity(Vector3 p) => Mathf.Abs(p.x) < 76f && p.z > -71f && p.z < 76f;

        IEnumerator DefenseFailed()
        {
            reloading = true;
            ui.SetObjective("");
            yield return ui.Title("¡Han entrado en Asteria!", "La defensa ha fallado · inténtalo de nuevo", 3f);
            yield return ui.Fade(Color.black, 1f, 0.8f);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        IEnumerator Victory()
        {
            Save(Stage.Victory);
            ui.SetObjective("");
            yield return ui.Title("¡Asteria está a salvo!", "Fin de la demo · Gracias por jugar", 5f);
            ui.SetPrompt("Esc: menú (reiniciar o volver al menú principal)");
        }

        // ------------------------------------------------------------------ enemigos
        Health SpawnCreature(Vector3 around, Vector3? rally = null) =>
            factory ? factory.Spawn(DemoBeasts.Kind.Common, OnNav(around), rally) : null;

        /// <summary>kind 0 = lobo, 1 = dragón.</summary>
        Health SpawnBeast(int kind, Vector3 around, Vector3? rally = null) =>
            factory ? factory.Spawn(kind == 0 ? DemoBeasts.Kind.Wolf : DemoBeasts.Kind.Dragon, OnNav(around), rally) : null;

        // ------------------------------------------------------------------ utilidades
        void OnPlayerDied(Health _)
        {
            if (reloading) return;
            reloading = true;
            StartCoroutine(ReloadAfterDeath());
        }

        IEnumerator ReloadAfterDeath()
        {
            ui.SetPrompt("Has caído… reapareces en un lugar seguro");
            yield return new WaitForSeconds(2f);
            yield return ui.Fade(Color.black, 1f, 0.8f);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void Save(Stage s) { resumeStage = (int)s; resumeValid = true; }

        void Teleport(Vector3 point, Vector3 lookAt)
        {
            Vector3 p = OnNav(point) + Vector3.up * 0.1f;
            var cc = Player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            Player.position = p;
            Vector3 dir = Flat3(lookAt - p);
            Player.rotation = Quaternion.LookRotation(dir);
            if (cc) cc.enabled = true;
            Physics.SyncTransforms();
            if (orbit)
            {
                orbit.focus = p + orbit.followOffset;
                orbit.yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            }
        }

        void SetBeacon(Vector3 point)
        {
            ClearBeacon();
            beacon = StoryWorld.Beacon(OnNav(point), new Color(1f, 0.78f, 0.32f), props);
            foreach (var col in beacon.GetComponentsInChildren<Collider>()) Destroy(col);
        }

        void ClearBeacon() { if (beacon) Destroy(beacon); beacon = null; }

        static Vector3 OnNav(Vector3 p)
        {
            var t = Terrain.activeTerrain;
            if (t) p.y = t.SampleHeight(p) + t.transform.position.y;
            if (NavMesh.SamplePosition(p, out var hit, 20f, NavMesh.AllAreas)) return hit.position;
            return p;
        }

        static void AddIf(List<Health> list, Health h) { if (h) list.Add(h); }
        static int CountDead(List<Health> list) { int n = 0; foreach (var h in list) if (!h || !h.IsAlive) n++; return n; }
        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
        static Vector3 Flat3(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized; }

        GameObject FindInactiveRoot(string name)
        {
            foreach (var r in gameObject.scene.GetRootGameObjects()) if (r.name == name) return r;
            return null;
        }
    }
}
