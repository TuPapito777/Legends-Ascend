using System.Collections;
using System.Collections.Generic;
using LegendsAscend.Save;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Story
{
    /// <summary>
    /// Inicio del modo historia en Asteria_Mundo (11-12-2026, petición del usuario):
    /// 1. El protagonista despierta recostado en un árbol al pie de la montaña (hueco para el clip de recostado).
    /// 2. Misión «Ir a la ciudad» con tutorial por el camino: Control corre / camina, Espacio salta, doble salto.
    /// 3. Una flecha del HUD señala la puerta de la ciudad y después el centro del pueblo.
    /// 4. En el centro esperan el capitán y los soldados y empiezan los diálogos del Capítulo 1 (escena 2).
    /// Arranca solo al cargar Asteria_Mundo si existe <see cref="AsteriaOpeningConfig"/> activo; no modifica la escena.
    /// Solo secuencia: no cambia movimiento, salto, dash, daño ni habilidades (StoryControls congela o libera la entrada).
    /// </summary>
    public sealed class AsteriaOpeningDirector : MonoBehaviour
    {
        public const string SceneName = "Asteria_Mundo";
        public const string FlagDone = "asteria.inicio.done";
        public const string CheckpointScene = "asteria.inicio";

        public enum Stage { Awakening = 0, Tutorial = 1, Gate = 2, Center = 3, Done = 4 }

        /// <summary>Herramientas de QA que usan Asteria_Mundo pueden impedir que arranque el inicio.</summary>
        public static bool SuppressForTests;

        public AsteriaOpeningConfig Config;
        public Transform Player;

        public Stage Current { get; private set; }
        public bool Finished { get; private set; }
        public int TutorialStep { get; private set; }

        StoryUi ui; StoryControls controls; StoryCamera cam; ObjectiveArrow arrow;
        ProtagonistaOrbitCamera orbit;
        ProtagonistaTestLocomotion loco;
        Animator animator;
        GameObject beacon;
        Transform props;
        Vector3 restPoint, restSide;
        readonly Dictionary<string, StoryActor> cast = new Dictionary<string, StoryActor>();
        readonly Dictionary<Behaviour, bool> initialEnabled = new Dictionary<Behaviour, bool>();
        StoryKeys free;
        bool initialJump, controlsRestored, persist = true;

        // ------------------------------------------------------------------ arranque automático
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { SuppressForTests = false; SceneManager.sceneLoaded -= OnSceneLoaded; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryStart(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { if (mode == LoadSceneMode.Single) TryStart(scene); }

        static void TryStart(Scene scene)
        {
            if (scene.name != SceneName || SuppressForTests) return;
            if (FindAnyObjectByType<AsteriaOpeningDirector>()) return;
            var config = AsteriaOpeningConfig.Load();
            if (!config || !config.Enabled || config.UseHistoriaV2) return;
            if (Application.isEditor && !config.PlayInEditor) return;
            bool ignoreSave = Application.isEditor && config.RepeatInEditor;
            Stage from = ignoreSave ? Stage.Awakening : StageFromSave(SaveService.Current);
            if (from == Stage.Done) return;
            var player = LegendsAscend.Personajes.PersonajeJugable.Principal();   // con Ren y Zoe, la historia es de Ren
            if (!player) { Debug.LogWarning("AsteriaOpeningDirector: no hay protagonista en la escena; el inicio no arranca."); return; }
            var go = new GameObject("Historia_InicioAsteria");
            SceneManager.MoveGameObjectToScene(go, scene);
            var d = go.AddComponent<AsteriaOpeningDirector>();
            d.Config = config; d.Player = player.transform; d.Current = from;
            d.persist = !ignoreSave; // en el modo «repetir en el Editor» no toca la partida guardada
        }

        /// <summary>Etapa desde la que reanudar según la partida guardada.</summary>
        public static Stage StageFromSave(SaveData save)
        {
            if (save == null) return Stage.Awakening;
            if (save.Story.GetFlag(FlagDone)) return Stage.Done;
            var cp = save.Story.GetCheckpoint();
            return cp.HasValue && cp.Value.SceneId == CheckpointScene ? ParseCheckpoint(cp.Value.CheckpointId) : Stage.Awakening;
        }

        public static string CheckpointId(Stage s) => "inicio.etapa" + (int)s;

        public static Stage ParseCheckpoint(string id)
        {
            const string prefix = "inicio.etapa";
            if (string.IsNullOrEmpty(id) || !id.StartsWith(prefix) || !int.TryParse(id.Substring(prefix.Length), out int n)) return Stage.Awakening;
            return (Stage)Mathf.Clamp(n, (int)Stage.Awakening, (int)Stage.Center);
        }

        // ------------------------------------------------------------------ montaje
        void Start()
        {
            Time.timeScale = 1f;
            loco = Player.GetComponent<ProtagonistaTestLocomotion>();
            animator = Player.GetComponentInChildren<Animator>();
            orbit = Camera.main ? Camera.main.GetComponent<ProtagonistaOrbitCamera>() : null;
            cam = new StoryCamera(Camera.main, orbit);
            ui = StoryUi.Create();
            arrow = ObjectiveArrow.Create(Player);
            props = new GameObject("InicioAsteria_Reservas").transform;
            controls = StoryControls.Create(Player.gameObject, orbit);
            Snapshot();
            controls.Apply(StoryKeys.None);
            ComputeRestPoint();
            BuildCast();
            Menu.UiKit.ShowCursor(false);
            StartCoroutine(Run(Current));
        }

        void OnDestroy() => RestoreControls();

        // Lo que el jugador tenía activo al cargar la escena: se respeta durante el tutorial y se devuelve al terminar.
        void Snapshot()
        {
            foreach (var b in new[] { controls.Invocation, controls.Combo, controls.Flash, controls.Throw, controls.Charge, controls.PowerSlash, controls.Ascension })
                if (b) initialEnabled[b] = b.enabled;
            initialJump = loco && loco.enableJump;
            free = StoryKeys.Move;
            if (On(controls.Invocation)) free |= StoryKeys.Sword;
            if (On(controls.Combo)) free |= StoryKeys.Combo;
            if (On(controls.Flash)) free |= StoryKeys.Flash;
            if (On(controls.Throw)) free |= StoryKeys.Throw;
            if (On(controls.Charge)) free |= StoryKeys.Charge;
            if (On(controls.PowerSlash)) free |= StoryKeys.PowerSlash;
            if (On(controls.Ascension)) free |= StoryKeys.Ascension;
        }

        bool On(Behaviour b) => b && initialEnabled.TryGetValue(b, out bool e) && e;

        void RestoreControls()
        {
            if (controlsRestored || !controls) return;
            controlsRestored = true;
            foreach (var kv in initialEnabled) if (kv.Key) kv.Key.enabled = kv.Value;
            if (loco) { loco.ExternalMoveInput = null; loco.enableJump = initialJump; }
            if (orbit) orbit.inputEnabled = true;
            Destroy(controls); // PlayerControlWatchdog vuelve a lo que estaba activo al aparecer
        }

        void ComputeRestPoint()
        {
            var treeGo = string.IsNullOrEmpty(Config.TreeName) ? null : GameObject.Find(Config.TreeName);
            Vector3 tree = treeGo ? treeGo.transform.position : Config.TreeFallback;
            restSide = Vector3.ProjectOnPlane(Config.RestSide, Vector3.up);
            restSide = restSide.sqrMagnitude > 1e-4f ? restSide.normalized : Vector3.right;
            // Busca la corteza desde fuera hacia el tronco; sin collider, radio aproximado del tronco.
            Vector3 from = tree + restSide * 5f + Vector3.up * 1f;
            float trunk = 1.1f;
            foreach (var hit in Physics.RaycastAll(from, -restSide, 5f, ~0, QueryTriggerInteraction.Ignore))
                if (treeGo && hit.transform.IsChildOf(treeGo.transform)) { trunk = Mathf.Min(trunk, 5f - hit.distance); }
            var cc = Player.GetComponent<CharacterController>();
            float body = cc ? cc.radius * Mathf.Max(Player.lossyScale.x, Player.lossyScale.z) : 0.35f;
            restPoint = Ground(tree + restSide * (trunk + body + Config.TrunkGap)); // espalda contra la corteza
        }

        // Capitán y soldados reunidos al sur de la fuente, mirándose entre ellos.
        void BuildCast()
        {
            Vector3 c = Config.TownCenter;
            Add("Capitán", c + new Vector3(0f, 0f, 1.5f), 1.85f);
            Add("Daren", c + new Vector3(-2.4f, 0f, -0.2f));
            Add("Milo", c + new Vector3(2.2f, 0f, -0.4f), 1.6f);
            Add("Tavi", c + new Vector3(-1.2f, 0f, -1.9f), 1.6f);
            Add("Haro", c + new Vector3(1.4f, 0f, -2.1f)); // el anciano no está adaptado: lo representa un soldado (Reparto)
            Vector3 middle = c + new Vector3(0f, 0f, -0.2f);
            foreach (var kv in cast) kv.Value.Face(kv.Key == "Capitán" ? middle + Vector3.back * 3f : A("Capitán").transform.position);
        }

        void Add(string name, Vector3 p, float h = 1.75f) =>
            cast[name] = StoryActor.Create(name, new Color(0.4f, 0.4f, 0.45f), p, h, props, Config.Cast);

        StoryActor A(string name) => cast[name];

        // ------------------------------------------------------------------ flujo
        IEnumerator Run(Stage from)
        {
            if (from == Stage.Awakening) yield return Awakening();
            else yield return Resume(from);
            if (from <= Stage.Tutorial) { Checkpoint(Stage.Tutorial); yield return Tutorial(); }
            if (from <= Stage.Gate) { Checkpoint(Stage.Gate); yield return ToGate(); }
            Checkpoint(Stage.Center);
            yield return ToCenter();
            Finish();
        }

        void Checkpoint(Stage s)
        {
            Current = s;
            if (!persist) return;
            var save = SaveService.Current;
            save.Story.SetCheckpoint(CheckpointScene, CheckpointId(s));
            SaveService.Save();
        }

        void Finish()
        {
            Current = Stage.Done; Finished = true;
            if (persist)
            {
                var save = SaveService.Current;
                save.Story.SetFlag(FlagDone, true);   // una sola vez; las cargas siguientes ya no arrancan el inicio
                save.Story.MarkSceneCompleted(FlagDone);
                if (save.Story.GetCheckpoint() is StoryCheckpoint cp && cp.SceneId == CheckpointScene) save.Story.ClearCheckpoint();
                SaveService.Save();
            }
            arrow.Target = null;
            ui.SetObjective("");
            RestoreControls();
        }

        IEnumerator Awakening()
        {
            ui.SetFade(Color.black, 1f);
            ui.SetLetterbox(1f);
            PlaceAtRest();
            PlayState(Config.RestingState);
            Vector3 view = Vector3.ProjectOnPlane(Config.ShotDirection, Vector3.up);
            view = view.sqrMagnitude > 1e-4f ? view.normalized : -restSide;
            // La cámara del juego es estrecha (FOV ~28): planos bajos y casi horizontales para que se vea la montaña.
            Vector3 body = restPoint + Vector3.up * 1.4f;
            cam.Cut(restPoint - view * 16f + Vector3.up * 2.2f, restPoint + Vector3.up * 1.8f);
            StartCoroutine(ui.Fade(Color.black, 0f, 2.2f));
            yield return ui.Title("LEGENDS ASCEND", "Las afueras de Asteria", 2.4f);
            yield return cam.Move(restPoint - view * 7f + Vector3.up * 1.3f, body, 2.4f);
            yield return ui.Lines(
                "", "(Ren despierta recostado en un árbol, al pie de la montaña)",
                "Ren", "…Otra vez ese sueño.");
            if (PlayState(Config.StandUpState)) yield return new WaitForSeconds(Mathf.Max(0f, Config.StandUpSeconds));
            else if (!string.IsNullOrEmpty(Config.RestingState)) PlayState("Idle");
            // Corte breve: se aparta del tronco mirando a la ciudad, para que la cámara de juego no choque con el árbol.
            yield return ui.Fade(Color.black, 1f, 0.35f);
            PlacePlayer(StandPoint(), Config.CityGate);
            cam.Release(Player);
            ui.SetLetterbox(0f);
            controls.Apply(free);
            StartCoroutine(ui.Fade(Color.black, 0f, 0.6f));
            yield return ui.Title("Misión", "Ir a la ciudad", 2f);
        }

        IEnumerator Resume(Stage from)
        {
            ui.SetFade(Color.black, 1f);
            if (from <= Stage.Gate) PlacePlayer(StandPoint(), Config.CityGate);
            else { PlacePlayer(Config.CityGate + Vector3.forward * 14f, Config.TownCenter); }
            controls.Apply(free);
            yield return ui.Fade(Color.black, 0f, 1f);
        }

        IEnumerator Tutorial()
        {
            ui.SetObjective("Misión: Ir a la ciudad");
            if (!loco) yield break;
            TutorialStep = 1;
            yield return Step("Pulsa  Control  para correr", () => loco.RunMode);
            TutorialStep = 2;
            yield return Step("Vuelve a pulsar  Control  para caminar", () => !loco.RunMode);
            TutorialStep = 3;
            int jumps = loco.JumpCount;
            yield return Step("Pulsa  Espacio  para saltar", () => loco.JumpCount > jumps);
            TutorialStep = 4;
            int airJumps = loco.AirJumpCount;
            yield return Step("Pulsa  Espacio  dos veces para el doble salto", () => loco.AirJumpCount > airJumps);
            TutorialStep = 5;
            ui.SetPrompt("Control: correr / caminar   ·   Espacio: saltar");
            yield return new WaitForSeconds(2.5f);
            ui.SetPrompt("");
        }

        IEnumerator Step(string prompt, System.Func<bool> done)
        {
            ui.SetPrompt(prompt);
            float giveUp = Time.time + Mathf.Max(5f, Config.StepTimeout);
            while (!done() && Time.time < giveUp) yield return null; // nunca bloquea la historia
            ui.SetPrompt(done() ? "¡Bien!" : "");
            yield return new WaitForSeconds(0.9f);
            ui.SetPrompt("");
        }

        IEnumerator ToGate()
        {
            Vector3 gate = Ground(Config.CityGate);
            SetBeacon(gate);
            arrow.Target = gate; arrow.Label = "Puerta de Asteria";
            // También cuenta si ya está dentro de la muralla (por ejemplo, saltándola).
            while (ObjectiveArrow.FlatDistance(Player.position, gate) > Config.GateRadius &&
                   ObjectiveArrow.FlatDistance(Player.position, Config.CityCenter) > Config.CityRadius)
            {
                ui.SetObjective("Misión: Ir a la ciudad · Llega a la puerta de Asteria");
                yield return null;
            }
            ClearBeacon();
        }

        IEnumerator ToCenter()
        {
            Vector3 captain = A("Capitán").transform.position;
            arrow.Target = captain; arrow.Label = "Centro del pueblo";
            ui.SetObjective("Misión: Ir a la ciudad · Ve al centro del pueblo");
            while (ObjectiveArrow.FlatDistance(Player.position, captain) > Config.CenterRadius) yield return null;
            arrow.Target = null;
            ui.SetObjective("");

            // Diálogos del Capítulo 1, escena 2 (HISTORIA_CAPITULO_1.md v3, ChapterDirector.S02_ToTheGate).
            controls.Apply(StoryKeys.None);
            ui.SetLetterbox(1f); ui.SetPrompt("");
            FacePlayer(captain);
            foreach (var a in cast.Values) a.Face(Player.position);
            yield return ui.Title("Misión cumplida", "Ir a la ciudad", 1.6f);
            // Plano por encima del hombro de Ren: el grupo delante y la fuente detrás (cámara de FOV estrecho).
            yield return cam.Move(OverShoulder(captain, 3.5f, 1.2f), captain + Vector3.up * 1.2f, 1f);
            yield return ui.Lines(
                "Daren", "¿El cargador llega antes que nosotros? Qué vergüenza.",
                "Capitán", "Estamos todos. Las reglas son sencillas: llegamos a la entrada de la torre, miramos y volvemos. Nadie entra.",
                "Milo", "¿Y si aparece algo?",
                "Capitán", "Corran. Para eso estoy yo. Y tú no pierdas las mochilas.");
            Vector3 haro = A("Haro").transform.position;
            yield return cam.Move(OverShoulder(haro, 3.2f, 0.9f), haro + Vector3.up * 1.45f, 0.8f);
            yield return ui.Lines("Haro", "(en voz baja) Vuelve antes de que se enfríe la cena.");
            cam.Release(Player);
            ui.SetLetterbox(0f);
        }

        // ------------------------------------------------------------------ utilidades
        /// <summary>Posición de cámara detrás y a la derecha del jugador mirando a <paramref name="subject"/>.</summary>
        Vector3 OverShoulder(Vector3 subject, float back, float side)
        {
            var dir = Vector3.ProjectOnPlane(subject - Player.position, Vector3.up);
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Player.forward;
            return Player.position - dir * back + Vector3.Cross(Vector3.up, dir) * side + Vector3.up * 1.9f;
        }

        /// <summary>Punto de pie a unos pasos del árbol, hacia la ciudad (también punto seguro al reanudar).</summary>
        Vector3 StandPoint()
        {
            var toGate = Vector3.ProjectOnPlane(Config.CityGate - restPoint, Vector3.up);
            return restPoint + (toGate.sqrMagnitude > 1e-4f ? toGate.normalized : restSide) * 2.5f;
        }

        void PlaceAtRest()
        {
            PlacePlayer(restPoint, restPoint + restSide);
        }

        void PlacePlayer(Vector3 p, Vector3 face)
        {
            p = Ground(p);
            var d = Vector3.ProjectOnPlane(face - p, Vector3.up);
            var rot = d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d) : Player.rotation;
            var cc = Player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            Player.SetPositionAndRotation(p + Vector3.up * 0.1f, rot);
            if (cc) cc.enabled = true;
            Physics.SyncTransforms();
            if (orbit && !cam.Active) orbit.Set(Player.position + orbit.followOffset, orbit.distance, rot.eulerAngles.y + 180f, 12f);
        }

        void FacePlayer(Vector3 point)
        {
            var d = Vector3.ProjectOnPlane(point - Player.position, Vector3.up);
            if (d.sqrMagnitude > 1e-4f) Player.rotation = Quaternion.LookRotation(d);
        }

        /// <summary>Reproduce un estado del Animator del protagonista si existe (hueco para clips futuros).</summary>
        bool PlayState(string state)
        {
            if (!animator || string.IsNullOrEmpty(state)) return false;
            int hash = Animator.StringToHash(state);
            if (!animator.HasState(0, hash)) return false;
            animator.CrossFadeInFixedTime(hash, 0.25f, 0);
            return true;
        }

        void SetBeacon(Vector3 point)
        {
            ClearBeacon();
            beacon = StoryWorld.Beacon(point, new Color(1f, 0.78f, 0.32f), props);
            foreach (var col in beacon.GetComponentsInChildren<Collider>()) Destroy(col);
        }

        void ClearBeacon() { if (beacon) Destroy(beacon); beacon = null; }

        static Vector3 Ground(Vector3 p)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                Vector3 o = t.transform.position, s = t.terrainData.size;
                if (p.x < o.x || p.z < o.z || p.x > o.x + s.x || p.z > o.z + s.z) continue;
                p.y = t.SampleHeight(p) + o.y;
                break;
            }
            // La NavMesh de Asteria está horneada antes de algunos retoques del terreno: si queda por debajo, manda el terreno.
            if (NavMesh.SamplePosition(p, out var hit, 6f, NavMesh.AllAreas) && hit.position.y >= p.y - 0.25f) return hit.position;
            return p;
        }
    }
}
