using System.Collections;
using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using LegendsAscend.Progression;
using LegendsAscend.Save;
using LegendsAscend.SkillV;
using LegendsAscend.Testing;
using LegendsAscend.Tower;
using LegendsAscend.Vfx.Ascension;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Story
{
    /// <summary>
    /// Plays Chapter 1 «La caída de Asteria» (Docs/HISTORIA_CAPITULO_1.md v3, approved 26-11-2026) scenes 1–12 in
    /// order with placeholder actors, provisional UI and the existing player/abilities. Checkpoints are saved through
    /// SaveService.Current.Story ("ch1" / "ch1.sceneNN"); on death the scene reloads from the last checkpoint.
    /// The director only sequences: it never changes movement, damage or ability internals.
    /// </summary>
    public sealed class ChapterDirector : MonoBehaviour
    {
        [Header("Referencias (las asigna StorySceneBuilder)")]
        public Transform Player;
        public Health PlayerHealth;
        public EnemySpawner Spawner;
        public ChapterPoints Points = new ChapterPoints();
        [Tooltip("Escena desde la que empezar al pulsar Play en el Editor (0 = punto de control guardado).")]
        public int EditorStartScene;

        [Header("Balance provisional")]
        public float CreatureHealth = 90f;
        public float VaelHealth = 1600f;
        public float VaelDamageScale = 1.2f;
        public float Phase3DamageScale = 3.5f;
        public float Phase3Seconds = 14f;
        [Tooltip("Seconds before an objective places the player at it (anti soft-lock).")]
        public float ReachTimeout = 150f;
        [Tooltip("Seconds before a wave ends even if creatures are stuck out of reach.")]
        public float WaveTimeout = 180f;

        StoryUi ui; StoryControls controls; StoryCamera cam;
        ProtagonistaOrbitCamera orbit;
        StoryWorld.Atmosphere dayAtmosphere;
        readonly Dictionary<string, StoryActor> cast = new Dictionary<string, StoryActor>();
        readonly List<GameObject> spawned = new List<GameObject>();
        GameObject beacon;
        Transform props;
        bool restarting;
        int firstScene;
        Coroutine runRoutine;

        public int CurrentScene { get; private set; }
        public bool Finished { get; private set; }

        static readonly int[] ResumeScenes = { 1, 2, 4, 6, 7, 8, 12 };

        // ------------------------------------------------------------------ setup
        void Start()
        {
            Time.timeScale = 1f;
            orbit = Camera.main ? Camera.main.GetComponent<ProtagonistaOrbitCamera>() : null;
            cam = new StoryCamera(Camera.main, orbit);
            ui = StoryUi.Create();
            controls = StoryControls.Create(Player.gameObject, orbit);
            controls.Apply(StoryKeys.None); // nothing allowed until a scene says so (R must not work in scenes 1–5)
            props = new GameObject("Historia_Reservas").transform;
            dayAtmosphere = StoryWorld.Capture();
            PlayerProgressionSetup.AttachTo(Player.gameObject, null, false);
            if (PlayerHealth) PlayerHealth.Died += OnPlayerDied;
            if (Spawner) { Spawner.Player = Player; Spawner.Configure(ChapterFloor()); Pressure(); }
            BuildCast();
            BuildRoadToTower();
            Menu.UiKit.ShowCursor(false);

            var save = SaveService.Current;
            save.Story.SetFlag(StoryFlow.FlagPrologueSeen, true);
            int start = ResumeFrom(save);
            if (Application.isEditor && EditorStartScene > 0) start = EditorStartScene;
            firstScene = start;
            runRoutine = StartCoroutine(Run(start));
        }

        void OnDestroy() { if (PlayerHealth) PlayerHealth.Died -= OnPlayerDied; }

        /// <summary>
        /// Emboscadas al recoger objetos, cazador por calma y Errante temporal en el exterior de Asteria (27-11-2026).
        /// Solo cuando la escena deja moverse y combatir (nunca en cinemáticas) y fuera del combate con Vael.
        /// </summary>
        void Pressure()
        {
            System.Func<bool> allowed = () => controls != null && controls.Allows(StoryKeys.Move | StoryKeys.Combo) && !(vael && vael.IsAlive)
                                              && (!PlayerHealth || PlayerHealth.IsAlive);
            var hunt = gameObject.AddComponent<HuntDirector>();
            hunt.Spawner = Spawner; hunt.Player = Player; hunt.PlayerHealth = PlayerHealth; hunt.Allowed = allowed;
            hunt.EnemyHealth = ChapterFloor().EnemyHealth; hunt.MaxAlive = 6; hunt.CalmSeconds = 35f;
            var wanderer = gameObject.AddComponent<TemporaryBossEvent>();
            wanderer.Spawner = Spawner; wanderer.Player = Player; wanderer.Allowed = allowed;
            wanderer.BossHealth = ChapterFloor().EnemyHealth * 5f; wanderer.BossName = "Errante del Valle"; wanderer.Glow = new Color(0.55f, 0.75f, 1f);
        }

        static FloorDefinition ChapterFloor() => new FloorDefinition
        {
            Number = 0, Title = "Asteria", SpeedMultiplier = 1f, DamageMultiplier = 0.85f, BetweenCombos = 4f, EnemyHealth = 90f   // 28-11-2026: algo más exigente con la IA de escuadra (provisional)
        };

        static int ResumeFrom(SaveData save)
        {
            var cp = save.Story.GetCheckpoint();
            if (!cp.HasValue || cp.Value.SceneId != StoryFlow.CheckpointScene) return 1;
            string id = cp.Value.CheckpointId; // "ch1.sceneNN"
            return int.TryParse(id.Substring(id.Length - 2), out int n) ? Mathf.Clamp(n, 1, 12) : 1;
        }

        void BuildCast()
        {
            Add("Haro", new Color(0.55f, 0.5f, 0.45f), Points.HaroDoor + Vector3.right);
            Add("Sora", new Color(0.25f, 0.4f, 0.75f), Points.HaroDoor + new Vector3(2f, 0, -2f));
            Add("Capitán", new Color(0.7f, 0.15f, 0.15f), Points.Gate + new Vector3(2f, 0, 2f), 1.85f);
            Add("Daren", new Color(0.3f, 0.45f, 0.3f), Points.Gate + new Vector3(4f, 0, 3f));
            Add("Milo", new Color(0.3f, 0.45f, 0.32f), Points.Gate + new Vector3(-3f, 0, 3f), 1.6f);
            Add("Tavi", new Color(0.28f, 0.42f, 0.35f), Points.Gate + new Vector3(-4.5f, 0, 2f), 1.6f);
            Add("Vael", new Color(0.05f, 0.04f, 0.06f), Points.WallTop, 1.8f);
            foreach (var a in cast.Values) a.SetVisible(false);
        }

        void Add(string name, Color c, Vector3 p, float h = 1.75f) => cast[name] = StoryActor.Create(name, c, p, h, props);
        StoryActor A(string name) => cast[name];

        void Show(params string[] names) { foreach (var n in names) A(n).SetVisible(true); }
        void Hide(params string[] names) { foreach (var n in names) A(n).SetVisible(false); }

        // Place the tower and its story anchors on the terrain.
        void BuildRoadToTower()
        {
            var terrain = Terrain.activeTerrain;
            float Ground(Vector3 p) => terrain ? terrain.SampleHeight(p) + terrain.transform.position.y : p.y;
            Vector3 gate = Points.Gate + Vector3.back * 8f;
            Vector3 towerBase = Points.TowerBase; towerBase.y = Ground(towerBase);
            Vector3 facing = Vector3.ProjectOnPlane(gate - towerBase, Vector3.up).normalized;
            if (facing.sqrMagnitude < 0.01f) facing = Vector3.forward;
            Vector3 door = towerBase + facing * 14f; door.y = Ground(door);
            Points.TowerBase = towerBase; Points.TowerDoor = door;
            towerFacing = facing;
            StoryWorld.TowerSilhouette(towerBase, props, facing);
        }
        Vector3 towerFacing = Vector3.forward;

        // ------------------------------------------------------------------ flow
        IEnumerator Run(int from)
        {
            for (int s = from; s <= 12; s++)
            {
                CurrentScene = s;
                if (System.Array.IndexOf(ResumeScenes, s) >= 0) Checkpoint(s);
                yield return Scene(s);
                SaveService.Current.Story.MarkSceneCompleted($"ch1.scene{s:00}");
            }
            Finished = true;
            StoryFlow.FinishChapter1();
        }

        IEnumerator Scene(int s)
        {
            switch (s)
            {
                case 1: return S01_Awakening();
                case 2: return S02_ToTheGate();
                case 3: return S03_Attack();
                case 4: return S04_Escape();
                case 5: return S05_Haro();
                case 6: return S06_Dragon();
                case 7: return S07_Waves();
                case 8: return S08_VaelPhase1();
                case 9: return S09_Transformation();
                case 10: return S10_FullPower();
                case 11: return S11_Sora();
                default: return S12_Night();
            }
        }

        void Checkpoint(int s)
        {
            if (restarting) return;
            SaveService.Current.Story.SetCheckpoint(StoryFlow.CheckpointScene, $"ch1.scene{s:00}");
            SaveService.Save();
        }

        void OnPlayerDied(Health _) { if (!restarting && !Finished) StartCoroutine(RestartFromCheckpoint()); }

        IEnumerator RestartFromCheckpoint()
        {
            restarting = true;
            if (runRoutine != null) StopCoroutine(runRoutine); // the story must not advance or save while reloading
            ui.SetObjective(""); ui.SetPrompt("");
            yield return ui.Fade(Color.black, 1f, 1.2f);
            yield return ui.Title("Has caído", "Reintentando desde el último punto de control", 1.2f);
            SceneManager.LoadScene(gameObject.scene.name);
        }

        // ------------------------------------------------------------------ helpers
        StoryKeys Keys(int scene)
        {
            switch (scene)
            {
                case 6: return StoryKeys.Move | StoryKeys.Sword;
                case 7: return StoryKeys.Move | StoryKeys.Sword | StoryKeys.Combo;
                case 8: return StoryKeys.Move | StoryKeys.Combat;
                case 9: case 10: return StoryKeys.All;
                default: return StoryKeys.Move;
            }
        }

        void Play(StoryKeys keys) { cam.Release(Player); controls.Apply(keys); ui.SetLetterbox(0f); }
        // R stays enabled if it was: disabling SwordInvocationController unequips the sword, and V/C/Z/X need it equipped
        void Cutscene() { controls.Apply(controls.Current & StoryKeys.Sword); ui.SetLetterbox(1f); ui.SetPrompt(""); }

        void PlacePlayer(Vector3 p, Vector3 face)
        {
            p = StoryActor.Snap(p);
            var d = Vector3.ProjectOnPlane(face - p, Vector3.up);
            PlayerRespawn.Place(Player, p + Vector3.up * 0.1f, d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d).eulerAngles.y : 0f);
            if (!cam.Active) cam.Release(Player);
        }

        IEnumerator Reach(Vector3 point, string objective, float radius = 3f)
        {
            point = StoryActor.Snap(point);
            ui.SetObjective(objective);
            if (beacon) Destroy(beacon);
            beacon = StoryWorld.Beacon(point, new Color(1f, 0.78f, 0.32f), props);
            float giveUp = Time.time + ReachTimeout;
            while (Flat(Player.position - point) > radius)
            {
                if (Time.time > giveUp) { PlacePlayer(point, point + Player.forward); break; } // never soft-lock: unreachable or lost objective
                yield return null;
            }
            Destroy(beacon); beacon = null;
            ui.SetObjective("");
        }

        static float Flat(Vector3 v) { v.y *= 0.35f; return v.magnitude; }

        Vector3 Behind(Vector3 p, float back = 5f, float up = 2.2f) => p - Player.forward * back + Vector3.up * up;

        IEnumerator Shot(Vector3 subject, Vector3 offset, float seconds = 0.8f)
        {
            yield return cam.Move(subject + offset, subject + Vector3.up * 1.4f, seconds);
        }

        Health Creature(Vector3 p, float hp, EnemyRank rank = EnemyRank.Common, float scale = 1f, float dmg = 1f, float speed = 1f)
        {
            if (!Spawner) return null;
            var h = Spawner.Spawn(p, hp, rank, scale, dmg, speed);
            if (h) spawned.Add(h.gameObject);
            return h;
        }

        IEnumerator Wave(Vector3 center, int count, string prompt, float hp)
        {
            var alive = new List<Health>();
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                var h = Creature(center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 5f, hp);
                if (h) alive.Add(h);
            }
            ui.SetPrompt(prompt);
            float clearPrompt = Time.time + 5f;
            float waveEnd = Time.time + WaveTimeout;
            while (alive.Exists(h => h && h.IsAlive && h.gameObject.activeInHierarchy) && Time.time < waveEnd)
            {
                if (Time.time > clearPrompt) ui.SetPrompt("");
                ui.SetObjective($"Derrota a las criaturas ({alive.FindAll(h => h && h.IsAlive).Count})");
                yield return null;
            }
            ui.SetPrompt(""); ui.SetObjective("");
        }

        IEnumerator WaitKey(string prompt, System.Func<bool> done, float timeout = 0f)
        {
            ui.SetPrompt(prompt);
            float giveUp = timeout > 0f ? Time.time + timeout : float.MaxValue;
            while (!done() && Time.time < giveUp) yield return null; // timeout: never soft-lock the story if an ability refuses to start
            ui.SetPrompt("");
        }

        // ------------------------------------------------------------------ scenes
        IEnumerator S01_Awakening()
        {
            Cutscene();
            ui.SetFade(Color.white, 1f);
            PlacePlayer(Points.HaroDoor, Points.TrainingYard);
            Show("Haro", "Sora");
            A("Haro").Place(Points.HaroDoor + new Vector3(1.6f, 0, -1.2f)); A("Haro").Face(Player.position);
            A("Sora").Place(Points.HaroDoor + new Vector3(4f, 0, 3f)); A("Sora").Face(Player.position);
            cam.Cut(Player.position + Player.forward * 3f + Vector3.up * 1.7f, Player.position + Vector3.up * 1.4f);
            yield return ui.Fade(Color.white, 0f, 1.5f);
            yield return ui.Lines(
                "", "(Golpes en la ventana)",
                "Sora", "¡Ren! ¿Sigues durmiendo? ¡Hoy es nuestra primera excursión!",
                "Ren", "…Otra vez ese sueño.",
                "Sora", "¿Qué dices? Date prisa, el capitán no espera a nadie. ¡Y menos al que carga la comida!");
            StartCoroutine(A("Sora").MoveTo(Points.Market, 6f));
            yield return Shot(A("Haro").transform.position, new Vector3(2.5f, 1.6f, 2.5f));
            yield return ui.Lines(
                "Haro", "Te has despertado gritando otra vez.",
                "Ren", "No me acuerdo de nada. Solo de la luz.",
                "Haro", "Mejor así. (le acerca la mochila) Hoy cargas, miras y aprendes. Nada de héroes.",
                "Ren", "Lo sé.",
                "Haro", "Y la guardia…",
                "Ren", "…alta. Ya lo sé, abuelo.");
            Hide("Sora");
        }

        IEnumerator S02_ToTheGate()
        {
            PlacePlayerIfResumed(2, Points.HaroDoor, Points.Guild);
            Play(Keys(2));
            Show("Sora");
            A("Sora").Place(Points.Guild + Vector3.right * 3f);
            StartCoroutine(ui.Bark("Sora", "¡Ren! ¡El último en llegar al lago invita a la cena! (Espacio: salto · 2 veces en el aire · Control: correr / caminar)", 5f));
            yield return Reach(Points.Guild, "Pasa por el gremio");
            StartCoroutine(A("Sora").MoveTo(Points.Market + Vector3.right * 4f, 7f));
            yield return Reach(Points.Market, "Cruza el mercado");
            Show("Capitán", "Daren", "Milo", "Tavi");
            A("Sora").Place(Points.Gate + new Vector3(1f, 0, 4f));
            A("Haro").Place(Points.GateInside + Vector3.right * 2f);
            yield return Reach(Points.GateInside, "Llega a la Puerta del Ascenso");
            Cutscene();
            foreach (var n in new[] { "Capitán", "Daren", "Milo", "Tavi", "Sora" }) A(n).Face(Player.position);
            yield return Shot(A("Capitán").transform.position, new Vector3(-3f, 1.5f, -3f));
            yield return ui.Lines(
                "Daren", "¿El cargador llega antes que nosotros? Qué vergüenza.",
                "Capitán", "Estamos todos. Las reglas son sencillas: llegamos a la entrada de la torre, miramos y volvemos. Nadie entra.",
                "Milo", "¿Y si aparece algo?",
                "Capitán", "Corran. Para eso estoy yo. Y tú no pierdas las mochilas.");
            A("Haro").Face(Player.position);
            yield return Shot(A("Haro").transform.position, new Vector3(2f, 1.4f, -2f));
            yield return ui.Lines("Haro", "(en voz baja) Vuelve antes de que se enfríe la cena.");
            Hide("Haro");
        }

        void PlacePlayerIfResumed(int scene, Vector3 at, Vector3 face)
        {
            if (scene == firstScene) PlacePlayer(at, face); // only when the chapter resumes at this scene
        }

        IEnumerator S03_Attack()
        {
            Cutscene();
            Show("Capitán", "Daren", "Milo", "Tavi", "Sora", "Vael");
            A("Vael").transform.position = Points.WallTop;
            A("Vael").Face(Points.GateInside);
            yield return ui.Title("", "(Suena un cuerno de alarma. La torre ruge.)", 1.4f);
            yield return cam.Move(Points.GateInside + new Vector3(4f, 3f, 6f), Points.WallTop + Vector3.up, 1.2f);
            yield return ui.Lines(
                "Vael", "Diez años… y sigue oliendo a humano este sitio.",
                "Capitán", "¡Formación! ¡Novatos, detrás de mí!");
            yield return A("Vael").Arc(A("Capitán").transform.position + Vector3.forward * 1.5f, 3f, 0.6f);
            StartCoroutine(A("Capitán").Arc(A("Capitán").transform.position + Vector3.right * 7f, 1.5f, 0.5f));
            yield return new WaitForSeconds(0.5f);
            yield return A("Capitán").Fall(true);
            StartCoroutine(A("Daren").MoveTo(Points.Market, 7f));
            // Sora holds his ground
            yield return Shot(A("Sora").transform.position, new Vector3(3f, 1.6f, 2f));
            for (int i = 0; i < 3; i++)
            {
                yield return A("Sora").Strike(A("Vael").transform.position);
                yield return A("Vael").Strike(A("Sora").transform.position, 0.6f);
            }
            yield return ui.Lines(
                "Vael", "¿Oh? No está mal… para uno de ellos.",
                "Capitán", "¡Ren! ¡Corre a la aldea! ¡Mete a todos en la casa grande!");
            yield return A("Vael").Strike(A("Sora").transform.position, 1.6f, 0.12f);
            yield return A("Sora").Arc(Points.Market + new Vector3(8f, 0, 2f), 3f, 0.7f);
            yield return A("Sora").Fall(true);
            A("Vael").Face(Player.position);
            yield return Shot(A("Vael").transform.position, (Player.position - A("Vael").transform.position).normalized * 3f + Vector3.up * 1.6f);
            yield return ui.Lines(
                "Vael", "(se ríe) ¿Cargador? ¿Esto es lo que hicieron contigo? ¿No me reconoces… hermanito?",
                "Ren", "…¿Hermano? Yo no tengo…",
                "Vael", "(alza la mano) Eso. Corre. Hazlo divertido.");
            Hide("Capitán", "Daren", "Milo", "Tavi", "Sora");
        }

        IEnumerator S04_Escape()
        {
            PlacePlayerIfResumed(4, Points.GateInside, Points.Chase[0]);
            var backpack = StoryWorld.Backpack(Player.position + Player.forward * -0.8f, props);
            backpack.name = "Mochila_Tirada";
            Play(Keys(4));
            Show("Vael");
            string[] lines = {
                "¿Esto es lo que te enseñaron? ¿A huir y a cargar mochilas?",
                "Mientras tú jugabas a ser humano, yo me quedé allí arriba.",
                "Él nunca dejó de buscarte. ¿Sabes lo que eso significa para mí?" };
            var chasers = new List<Health>();
            for (int i = 0; i < Points.Chase.Length; i++)
            {
                // creatures pour in behind Ren; Vael appears ahead on the rooftops
                var behind = i == 0 ? Points.Gate : Points.Chase[i - 1];
                for (int k = 0; k < 2; k++)
                {
                    var h = Creature(behind + new Vector3(k * 2f - 1f, 0, 0), CreatureHealth, EnemyRank.Common, 1f, 0.7f, 0.85f);
                    if (h) chasers.Add(h);
                }
                A("Vael").transform.position = Points.Chase[i] + new Vector3(6f, 7f, 0f);
                A("Vael").Face(Player.position);
                if (i < lines.Length) StartCoroutine(ui.Bark("Vael", lines[i], 3.5f));
                yield return Reach(Points.Chase[i], i == 0 ? "¡Huye hacia casa de Haro!" : "¡Sigue corriendo!");
            }
            yield return Reach(Points.TrainingYard, "Llega al patio de entrenamiento");
            foreach (var h in chasers) if (h) h.gameObject.SetActive(false);
        }

        IEnumerator S05_Haro()
        {
            Cutscene();
            PlacePlayerIfResumed(5, Points.TrainingYard, Points.HaroDoor);
            Show("Haro", "Vael");
            A("Haro").Place(Player.position + Player.forward * 2.5f);
            A("Vael").Place(Player.position + Player.forward * 7f);
            A("Haro").Face(A("Vael").transform.position); A("Vael").Face(A("Haro").transform.position);
            yield return Shot(A("Haro").transform.position, new Vector3(3f, 1.6f, -2f));
            yield return ui.Lines(
                "Haro", "Aléjate de él.",
                "Vael", "(lo mira con atención y se ríe) Esa cicatriz… Tú estabas allí aquella noche. Tú fuiste quien se lo llevó.",
                "Haro", "Era un niño encerrado en una jaula.",
                "Vael", "Era nuestro.");
            for (int i = 0; i < 3; i++)
            {
                yield return A("Haro").Strike(A("Vael").transform.position, 1.4f);
                yield return A("Vael").Strike(A("Haro").transform.position, 0.8f);
            }
            yield return ui.Bark("", "(Haro le roza la mejilla. Vael deja de sonreír.)", 2.2f);
            yield return A("Vael").Strike(A("Haro").transform.position, 2.2f, 0.1f);
            yield return A("Haro").Arc(Player.position + Player.forward * 1.2f, 1f, 0.5f);
            yield return A("Haro").Fall(true);
            yield return Shot(Player.position, Player.forward * 3f + Vector3.up * 1.5f);

            yield return ui.Lines("Vael", "¿Este viejo era tu familia? Te recogió como a un perro herido.");
            yield return Memory("Recuerdo 1", "Ren, de niño, despierta vendado en casa de Haro. Haro, sentado junto a la cama, le muestra por fin su cara: es el guerrero de aquel sueño.",
                "Haro", "No sé quién eras. Pero desde hoy te llamas Ren. Y esta es tu casa.");
            yield return ui.Lines("Vael", "Siempre fuiste un extraño aquí.");
            yield return Memory("Recuerdo 2", "En el mercado los vecinos murmuran y apartan a sus hijos: «No es de aquí». «Lo trajeron de la torre». En el gremio no lo dejan entrar. Haro se planta delante del niño.",
                "Haro", "Es mi nieto. Quien tenga algo que decir, que me lo diga a mí.");
            yield return ui.Lines("Haro", "(en el suelo, con lo último que le queda) Ren… la guardia…");
            yield return Memory("Recuerdo 3", "En el patio, Ren (12 años) y Haro practican con espadas de madera. Ren cae y se levanta una y otra vez.",
                "Haro", "La guardia alta. La espada no sirve para odiar, sirve para proteger a los tuyos.");
            yield return ui.Lines("Haro", "…alta.");
            yield return ui.Bark("", "(Haro muere.)", 2f);
            yield return A("Vael").Strike(Player.position, 2f, 0.12f);
            yield return ui.Fade(Color.black, 0.85f, 0.4f);
        }

        IEnumerator Memory(string title, string scene, string who, string line)
        {
            ui.SetMemoryTint(0.55f);
            yield return ui.Fade(Color.white, 0.6f, 0.25f);
            yield return ui.Fade(Color.white, 0f, 0.4f);
            yield return ui.Lines(title, scene, who, line);
            ui.SetMemoryTint(0f);
        }

        IEnumerator S06_Dragon()
        {
            Cutscene();
            PlacePlayerIfResumed(6, Points.TrainingYard, Points.Fountain);
            Show("Vael");
            if (firstScene == 6) { Show("Haro"); A("Haro").Place(Player.position + Player.forward * 1.2f); StartCoroutine(A("Haro").Fall(true, 0.01f)); }
            yield return ui.Fade(Color.black, 0f, 1.2f);
            yield return ui.Title("", "(Silencio. Un latido. Los tatuajes de Ren se encienden por primera vez.)", 1.6f);
            controls.Apply(StoryKeys.Sword);
            yield return WaitKey("Pulsa  R", () => controls.SwordEquipped);
            Cutscene();
            A("Vael").Face(Player.position);
            yield return Shot(A("Vael").transform.position, (Player.position - A("Vael").transform.position).normalized * 3f + Vector3.up * 1.6f);
            yield return ui.Lines(
                "Vael", "(con los ojos abiertos de par en par, encantado) Ahí está. Eso es lo que él quería ver.",
                "Ren", "Te voy a matar.",
                "Vael", "Primero juega con mis mascotas.");
            yield return A("Vael").Arc(Points.Fountain, 8f, 1.2f);
            Hide("Vael");
        }

        IEnumerator S07_Waves()
        {
            PlacePlayerIfResumed(7, Points.TrainingYard, Points.MarketStreet);
            Play(Keys(7));
            if (!controls.SwordEquipped) yield return WaitKey("Pulsa  2  para invocar la espada (poder)", () => controls.SwordEquipped);
            yield return Wave(Points.TrainingYard + Vector3.forward * 2f, 2, "Clic izquierdo: combo de 3 golpes", CreatureHealth);

            Show("Milo", "Tavi");
            A("Milo").Place(Points.MarketStreet + Vector3.left * 2f); A("Tavi").Place(Points.MarketStreet + Vector3.left * 3f);
            yield return Reach(Points.MarketStreet + Vector3.right * 4f, "Milo y Tavi están acorralados en el mercado", 6f);
            controls.Apply(Keys(7) | StoryKeys.Flash);
            yield return Wave(Points.MarketStreet, 3, "C: destello (dash hacia el enemigo)", CreatureHealth);
            Cutscene();
            A("Tavi").Face(Player.position);
            yield return Shot(A("Tavi").transform.position, new Vector3(2f, 1.5f, 2f), 0.6f);
            yield return ui.Lines(
                "Tavi", "¿Ren? ¿El cargador? ¿Qué te pasó en los brazos?",
                "Ren", "No lo sé. Entren a la casa. Ahora.");
            Hide("Milo", "Tavi");

            Play(Keys(7) | StoryKeys.Flash | StoryKeys.Throw);
            Show("Daren");
            A("Daren").Place(Points.Stairs + new Vector3(6f, 0, 0));
            yield return Reach(Points.Stairs, "Sigue hacia la escalinata", 6f);
            StartCoroutine(ui.Bark("Daren", "(escondido, en voz baja) …¿Ese es el cargador?", 3f));
            yield return Wave(Points.Stairs, 3, "Z: lanzar la espada", CreatureHealth);
            Hide("Daren");

            controls.Apply(Keys(8));
            yield return Reach(Points.BeforePlaza, "Avanza hacia la plaza", 6f);
            yield return Wave(Points.BeforePlaza, 5, "X: espada cargada · combínalo todo", CreatureHealth);
        }

        // --- Vael boss (placeholder: darkened creature) ---
        Health vael;
        StoryKeys fightKeys;

        IEnumerator S08_VaelPhase1()
        {
            PlacePlayerIfResumed(8, Points.BeforePlaza, Points.Fountain);
            Cutscene();
            Show("Vael", "Sora");
            A("Vael").Place(Points.Fountain); A("Vael").Face(Player.position);
            A("Sora").Place(Points.PlazaCorner); StartCoroutine(A("Sora").Fall(true, 0.01f));
            yield return Shot(A("Vael").transform.position, (Player.position - A("Vael").transform.position).normalized * 3f + Vector3.up * 1.5f);
            yield return ui.Lines(
                "Vael", "¿Ya? Qué rápido aprendes. Igual que antes.",
                "Ren", "¡Cállate!");
            Hide("Vael");
            vael = Creature(A("Vael").transform.position, VaelHealth, EnemyRank.Boss, 1.15f, VaelDamageScale, 1.15f);
            if (vael)
            {
                vael.gameObject.name = "Vael (reserva: criatura oscurecida)";
                Darken(vael.gameObject);
                vael.MinimumHealth = VaelHealth * 0.6f;
            }
            Play(fightKeys = Keys(8));
            if (!controls.SwordEquipped) yield return WaitKey("Pulsa  2  para invocar la espada (poder)", () => controls.SwordEquipped, 20f);
            bool firstHit = false;
            if (vael) vael.Damaged += r => { if (!firstHit && r.Change.Applied > 20f) { firstHit = true; StartCoroutine(ui.Bark("Vael", "…Interesante.", 2f)); } };
            yield return Fight("Derrota a Vael", 0.6f);
        }

        IEnumerator Fight(string objective, float untilFraction)
        {
            ui.SetObjective(objective);
            while (vael && vael.CurrentHealth > vael.MaximumHealth * untilFraction + 0.5f) yield return null;
            ui.SetObjective("");
        }

        void Darken(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials; // instances: the shared assets are never touched
                foreach (var m in mats)
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(0.18f, 0.12f, 0.22f));
                    else if (m.HasProperty("_Color")) m.color *= new Color(0.18f, 0.12f, 0.22f);
                }
                r.materials = mats;
            }
            var label = StoryActor.Create("Vael", Color.black, go.transform.position, 0.01f, go.transform);
            label.transform.localPosition = Vector3.up * 1.9f;
        }

        void FreezeVael(bool frozen)
        {
            if (!vael) return;
            foreach (var b in vael.GetComponentsInChildren<ForestCreatureBrain>(true)) b.enabled = !frozen;
            foreach (var c in vael.GetComponentsInChildren<ForestCreatureCombo>(true)) c.enabled = !frozen;
            foreach (var a in vael.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) if (a.enabled && a.isOnNavMesh) a.isStopped = frozen;
        }

        IEnumerator S09_Transformation()
        {
            if (!vael) yield return S08_VaelPhase1(); // resumed at scene 9: rebuild the fight
            FreezeVael(true);
            Cutscene();
            yield return Shot(Player.position, Player.forward * 2.5f + Vector3.up * 1.2f);
            yield return ui.Bark("", "(Ren cae de rodillas. Recuerda la voz de Haro.)", 2.4f);
            ui.SetMemoryTint(0.4f);
            yield return ui.Lines("Haro", "La guardia alta.");
            ui.SetMemoryTint(0f);
            cam.Release(Player);
            var asc = controls.Ascension as AscensionTransformation;
            bool started = false;
            if (asc) asc.Started += () => started = true;
            controls.Apply(StoryKeys.Ascension | StoryKeys.Sword);
            yield return WaitKey("Pulsa  Y  — Ascenso Dorado", () => started || !asc, 25f);
            yield return new WaitForSeconds(1.5f);
            Cutscene();
            yield return ui.Lines("Vael", "¿Dorado…? Eso no lo tenías antes.");
            var v = controls.PowerSlash as SkillVAbility;
            bool slashed = false;
            if (v) v.Started += () => slashed = true;
            Play(Keys(9));
            FreezeVael(false);
            if (vael) vael.MinimumHealth = VaelHealth * 0.3f;
            if (!controls.SwordEquipped) yield return WaitKey("Pulsa  2  para invocar la espada (poder)", () => controls.SwordEquipped, 20f);
            yield return WaitKey("Pulsa  V  — Power Slash", () => slashed || !v, 25f);
            yield return Fight("¡Acaba con Vael!", 0.3f);
        }

        IEnumerator S10_FullPower()
        {
            FreezeVael(true);
            Cutscene();
            if (vael) yield return Shot(vael.transform.position, (Player.position - vael.transform.position).normalized * 3.5f + Vector3.up * 1.6f);
            yield return ui.Lines("Vael", "(se limpia la sangre, ya sin sonreír) Vale. Basta de juegos.");
            StoryWorld.RedSky(dayAtmosphere);
            if (PlayerHealth) PlayerHealth.MinimumHealth = 1f; // scripted defeat: Ren cannot die here
            if (vael)
            {
                vael.MinimumHealth = vael.CurrentHealth; // invulnerable from now on
                foreach (var c in vael.GetComponentsInChildren<ForestCreatureCombo>(true))
                {
                    var s = Instantiate(c.Settings);
                    s.Damage = (float[])c.Settings.Damage.Clone();
                    for (int i = 0; i < s.Damage.Length; i++) s.Damage[i] *= Phase3DamageScale;
                    c.Settings = s;
                }
            }
            Play(Keys(10));
            FreezeVael(false);
            float end = Time.time + Phase3Seconds;
            ui.SetObjective("Resiste");
            while (Time.time < end && PlayerHealth && PlayerHealth.CurrentHealth > 1.01f) yield return null;
            ui.SetObjective("");
            FreezeVael(true);
            (controls.Ascension as AscensionTransformation)?.Revert();
            Cutscene();
            yield return ui.Fade(Color.black, 0.7f, 0.3f);
            yield return ui.Fade(Color.black, 0f, 0.6f);
        }

        IEnumerator S11_Sora()
        {
            Cutscene();
            var vPos = vael ? vael.transform.position : Points.Fountain;
            if (vael) vael.gameObject.SetActive(false);
            Show("Vael", "Sora");
            A("Vael").Place(Player.position + Player.forward * 1.5f); A("Vael").Face(Player.position);
            yield return Shot(Player.position, Player.right * 3f + Vector3.up * 1.4f);
            yield return ui.Bark("", "(Vael levanta a Ren del cuello.)", 2f);
            StartCoroutine(A("Sora").Fall(false));
            yield return A("Sora").MoveTo(Player.position + Player.right * 2f, 4f);
            A("Sora").Face(A("Vael").transform.position);
            yield return ui.Lines(
                "Sora", "Somos dos. ¿Seguro que quieres seguir?",
                "Vael", "(los mira a los dos y suelta a Ren) Hoy no. Él aún no está listo.",
                "Vael", "(se aleja hacia la torre envuelto en energía oscura) Me divertiré contigo después… hermanito.");
            yield return A("Vael").Arc(Points.WallTop + Vector3.back * 10f, 12f, 1.6f, snap: false);
            Hide("Vael", "Sora");
            if (PlayerHealth) PlayerHealth.MinimumHealth = 0f;
            foreach (var go in spawned) if (go) go.SetActive(false);
            yield return ui.Fade(Color.black, 1f, 1.5f);
        }

        IEnumerator S12_Night()
        {
            Cutscene();
            ui.SetFade(Color.black, 1f);
            StoryWorld.Night(dayAtmosphere);
            SafeZone.Refill(Player);
            StoryWorld.Tomb(StoryActor.Snap(Points.TrainingYard), props);
            StoryWorld.Backpack(StoryActor.Snap(Points.GateInside + Vector3.right * 1.5f), props);
            PlacePlayer(Points.TrainingYard + Vector3.back * 2.5f, Points.TrainingYard);
            var sword = controls.Invocation as Presentation.SwordInvocation.SwordInvocationController;
            yield return Shot(StoryActor.Snap(Points.TrainingYard), new Vector3(-4f, 2.2f, -3f), 0.01f);
            yield return ui.Fade(Color.black, 0f, 2f);
            yield return ui.Bark("", "(Noche. Lluvia intensa. Una tumba sencilla, con la espada de Haro clavada en la tierra.)", 3.5f);

            Play(StoryKeys.Move);
            var box = StoryWorld.CrystalBox(StoryActor.Snap(Points.HaroDoor), props);
            yield return Reach(Points.HaroDoor, "Entra en casa de Haro", 2.2f);
            Cutscene();
            yield return Shot(box.transform.position, new Vector3(1.5f, 1.2f, 1.5f), 0.6f);
            yield return ui.Lines("", "Una caja con el cristal que llevaba cuando lo encontraron, y una nota de Haro:",
                "Haro", "Si algún día preguntas de dónde vienes, empieza por aquí.");
            Destroy(box);
            SaveService.Current.Story.SetFlag("ch1.flag.crystal", true);

            Play(StoryKeys.Move);
            yield return Reach(Points.GateInside, "Sal de Asteria");
            yield return Reach(Points.TowerDoor, "Camina hasta la torre", 3.5f);

            Cutscene();
            yield return cam.Move(Points.TowerDoor + towerFacing * 30f + Vector3.Cross(Vector3.up, towerFacing) * 10f + Vector3.up * 4f, Points.TowerBase + Vector3.up * 80f, 3f);
            yield return ui.Fade(Color.black, 1f, 1f);
            BuildTowerInterior();
            PlacePlayer(Points.TowerInterior, Points.TowerInterior + Vector3.forward * 10f);
            yield return Shot(Player.position, Player.forward * 2f + Vector3.up * 1.6f, 0.01f);
            yield return ui.Fade(Color.black, 0f, 2f);
            yield return ui.Bark("", "(Decenas de ojos se encienden en la oscuridad.)", 2.6f);
            yield return ui.Lines("Ren", "(en voz baja) Vael… Voy por ti.");
            controls.Apply(StoryKeys.Sword);
            yield return WaitKey("Pulsa  R", () => !sword || sword.IsEquipped || sword.IsInvoking);
            yield return new WaitForSeconds(0.6f);
            ui.SetFade(Color.black, 1f);
            ui.SetLetterbox(0f);
            yield return ui.Title("Capítulo 1", "La caída de Asteria", 3f);
            StoryWorld.Restore(dayAtmosphere);
        }

        void BuildTowerInterior()
        {
            var room = new GameObject("Interior_Torre (reserva)").transform;
            room.SetParent(props, false);
            Vector3 c = Points.TowerInterior;
            var dark = new Color(0.04f, 0.035f, 0.05f);
            StoryWorld.Prop(PrimitiveType.Cube, "Suelo", c + Vector3.down * 0.5f, new Vector3(30f, 1f, 30f), dark, 0f, room, collider: true);
            for (int i = 0; i < 4; i++)
            {
                var dir = Quaternion.Euler(0, 90 * i, 0) * Vector3.forward;
                var wall = StoryWorld.Prop(PrimitiveType.Cube, "Muro", c + dir * 15f + Vector3.up * 6f, new Vector3(30f, 12f, 1f), dark, 0f, room, collider: true);
                wall.transform.rotation = Quaternion.LookRotation(dir);
            }
            StoryWorld.Prop(PrimitiveType.Cube, "Techo", c + Vector3.up * 12f, new Vector3(30f, 1f, 30f), dark, 0f, room, collider: true);
            StoryWorld.Eyes(c + Vector3.forward * 4f, 28, 12f, room);
            var l = new GameObject("Luz_Tenue").AddComponent<Light>();
            l.transform.SetParent(room, false); l.transform.position = c + Vector3.up * 3f;
            l.color = new Color(0.5f, 0.3f, 0.9f); l.range = 10f; l.intensity = 1.2f;
        }
    }
}
