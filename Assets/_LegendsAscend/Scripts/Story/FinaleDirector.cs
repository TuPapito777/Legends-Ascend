using System.Collections;
using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using LegendsAscend.Progression;
using LegendsAscend.Testing;
using LegendsAscend.Tower;
using LegendsAscend.Vfx.Ascension;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Story
{
    /// <summary>
    /// TEST scene of the saga finale (Floor 100, Docs/HISTORIA_SAGA.md §3), playable with placeholders on a copy of
    /// Asteria (26-11-2026). Steps: the brothers ask Ren to join → 2-vs-1 fight → the energy breaks the prison →
    /// the father fails to seal it, the villain strikes him and crushes the brothers → the father tells the truth and
    /// gives Ren his energy → the three brothers fight the villain. It never writes the save file (test only).
    /// Names marked with * are proposals pending approval (Draven*, Morvath*).
    /// </summary>
    public sealed class FinaleDirector : MonoBehaviour
    {
        [Header("Referencias (las asigna StorySceneBuilder)")]
        public Transform Player;
        public Health PlayerHealth;
        public EnemySpawner Spawner;
        public Vector3 Center = new Vector3(0f, 0.4f, -27f);
        public Vector3 Prison = new Vector3(12f, 0.4f, -20f);

        [Header("Balance provisional (prueba)")]
        public float BrotherHealth = 1400f;
        public float VaelDamageScale = 1.3f, DravenDamageScale = 1.5f;
        [Range(0.05f, 0.9f)] public float BrothersStopAt = 0.25f;
        public float VillainHealth = 7000f, VillainDamageScale = 2.1f, VillainScale = 2.3f;
        public float AllyDamage = 28f, AllyEvery = 2.6f;
        public float MinionEvery = 22f, MinionHealth = 220f;
        public int MaxMinions = 4;
        public float FightTimeout = 300f;

        /// <summary>Step to resume after a death (0 = from the beginning). Reset by <see cref="StoryFlow.PlayFinaleTest"/>.</summary>
        public static int ResumeStep;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { ResumeStep = 0; }

        StoryUi ui; StoryControls controls; StoryCamera cam; ProtagonistaOrbitCamera orbit;
        StoryWorld.Atmosphere atmosphere;
        Transform props;
        readonly Dictionary<string, StoryActor> cast = new Dictionary<string, StoryActor>();
        readonly List<GameObject> cage = new List<GameObject>();
        readonly List<Health> minions = new List<Health>();
        Health vael, draven, villain;
        bool restarting;

        public int Step { get; private set; }
        public bool Finished { get; private set; }
        public Health Villain => villain;
        public Health Vael => vael;
        public Health Draven => draven;

        void Start()
        {
            Time.timeScale = 1f;
            orbit = Camera.main ? Camera.main.GetComponent<ProtagonistaOrbitCamera>() : null;
            cam = new StoryCamera(Camera.main, orbit);
            ui = StoryUi.Create();
            controls = StoryControls.Create(Player.gameObject, orbit);
            controls.Apply(StoryKeys.None);
            props = new GameObject("Final_Reservas").transform;
            atmosphere = StoryWorld.Capture();
            StoryWorld.RedSky(atmosphere);
            PlayerProgressionSetup.AttachTo(Player.gameObject, null, false);
            if (PlayerHealth) PlayerHealth.Died += OnPlayerDied;
            if (Spawner)
            {
                Spawner.Player = Player;
                Spawner.Configure(new FloorDefinition { Number = 100, Title = "Piso 100", SpeedMultiplier = 1.05f, DamageMultiplier = 1.25f, BetweenCombos = 3.5f, EnemyHealth = MinionHealth });
            }
            BuildArena();
            BuildCast();
            Menu.UiKit.ShowCursor(false);
            StartCoroutine(Run(Mathf.Clamp(ResumeStep, 0, 2)));
        }

        void OnDestroy() { if (PlayerHealth) PlayerHealth.Died -= OnPlayerDied; }

        // ------------------------------------------------------------------ setup
        void BuildArena()
        {
            Center = StoryActor.Snap(Center); Prison = StoryActor.Snap(Prison);
            // ring of obsidian pillars with embers: the top of the tower
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f;
                var p = Center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 19f;
                StoryWorld.Prop(PrimitiveType.Cylinder, "Pilar_Piso100", p + Vector3.up * 5f, new Vector3(1.4f, 5f, 1.4f), new Color(0.08f, 0.05f, 0.07f), 0f, props);
                StoryWorld.Prop(PrimitiveType.Sphere, "Brasa", p + Vector3.up * 10.4f, Vector3.one * 0.9f, new Color(1f, 0.35f, 0.1f), 3f, props);
            }
            // prison: bars + chains around the sealed villain
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                var p = Prison + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.6f;
                cage.Add(StoryWorld.Prop(PrimitiveType.Cylinder, "Barrote_Prision", p + Vector3.up * 2.5f, new Vector3(0.25f, 2.5f, 0.25f), new Color(0.3f, 0.28f, 0.35f), 0.4f, props));
            }
            for (int i = 0; i < 4; i++)
            {
                var chain = StoryWorld.Prop(PrimitiveType.Cube, "Cadena_Prision", Prison + Vector3.up * (1.2f + i * 1.1f), new Vector3(5.6f, 0.18f, 0.18f), new Color(0.75f, 0.6f, 0.2f), 1.2f, props);
                chain.transform.rotation = Quaternion.Euler(0, i * 45f, 0);
                cage.Add(chain);
            }
        }

        void BuildCast()
        {
            Add("Vael", new Color(0.05f, 0.04f, 0.06f), Center + new Vector3(-2f, 0, 4f), 1.8f);
            Add("Draven*", new Color(0.2f, 0.2f, 0.24f), Center + new Vector3(2f, 0, 4f), 1.95f);
            Add("Padre", new Color(0.32f, 0.12f, 0.4f), Center + new Vector3(0, 0, 9f), 1.95f);
            Add("Morvath*", new Color(0.12f, 0.02f, 0.02f), Prison, 3.4f);
        }

        void Add(string name, Color c, Vector3 p, float h) => cast[name] = StoryActor.Create(name, c, p, h, props);
        StoryActor A(string name) => cast[name];

        // ------------------------------------------------------------------ flow
        void Play() { cam.Release(Player); controls.Apply(StoryKeys.All); ui.SetLetterbox(0f); }
        void Cutscene() { controls.Apply(controls.Current & StoryKeys.Sword); ui.SetLetterbox(1f); ui.SetPrompt(""); }

        IEnumerator Run(int from)
        {
            yield return ui.Fade(Color.black, 0f, 0.8f);
            if (from <= 0) { Step = 0; yield return Intro(); }
            if (from <= 1) { Step = ResumeStep = 1; yield return BrothersFight(); yield return Release(); yield return Truth(); }
            else yield return SkipToFinal();
            Step = ResumeStep = 2;
            yield return FinalFight();
            yield return Ending();
        }

        void OnPlayerDied(Health _) { if (!restarting && !Finished) StartCoroutine(Restart()); }

        IEnumerator Restart()
        {
            restarting = true;
            controls.Apply(StoryKeys.None);
            yield return ui.Title("Has caído", "Reintentando…", 1.2f);
            yield return ui.Fade(Color.black, 1f, 0.6f);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        void PlacePlayer(Vector3 p, Vector3 face)
        {
            p = StoryActor.Snap(p);
            var d = Vector3.ProjectOnPlane(face - p, Vector3.up);
            PlayerRespawn.Place(Player, p + Vector3.up * 0.1f, d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d).eulerAngles.y : 0f);
            if (!cam.Active) cam.Release(Player);
        }

        IEnumerator Shot(Vector3 subject, Vector3 offset, float seconds = 0.8f) =>
            cam.Move(subject + offset, subject + Vector3.up * 1.4f, seconds);

        Health Spawn(string label, Vector3 p, float hp, float scale, float dmg, float speed, Color tint)
        {
            if (!Spawner) return null;
            var h = Spawner.Spawn(p, hp, EnemyRank.Boss, scale, dmg, speed, tint);
            if (!h) return null;
            var root = h.GetComponentInParent<KillReward>() is KillReward kr && kr ? kr.gameObject : h.gameObject;
            root.name = label + " (reserva)";
            var tag = StoryActor.Create(label, Color.black, root.transform.position, 0.01f, root.transform);
            tag.transform.localPosition = Vector3.up * (1.9f * scale / Mathf.Max(0.01f, root.transform.localScale.y));
            return h;
        }

        static void Freeze(Health h, bool frozen)
        {
            if (!h) return;
            var root = h.GetComponentInParent<KillReward>() is KillReward kr && kr ? kr.gameObject : h.gameObject;
            foreach (var b in root.GetComponentsInChildren<ForestCreatureBrain>(true)) b.enabled = !frozen;
            foreach (var c in root.GetComponentsInChildren<ForestCreatureCombo>(true)) c.enabled = !frozen;
            foreach (var g in root.GetComponentsInChildren<ForestGuardianMoves>(true)) g.enabled = !frozen;
            foreach (var a in root.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) if (a.enabled && a.isOnNavMesh) a.isStopped = frozen;
        }

        static void Remove(Health h)
        {
            if (!h) return;
            var root = h.GetComponentInParent<KillReward>() is KillReward kr && kr ? kr.gameObject : h.gameObject;
            Object.Destroy(root);
        }

        // ------------------------------------------------------------------ 1. the offer
        IEnumerator Intro()
        {
            Cutscene();
            PlacePlayer(Center + new Vector3(0, 0, -7f), Center);
            A("Vael").Face(Player.position); A("Draven*").Face(Player.position); A("Padre").Face(Player.position);
            yield return Shot(Center + Vector3.forward * 4f, new Vector3(0, 2.5f, -9f), 1.4f);
            yield return ui.Title("Piso 100", "La cima de la torre", 2f);
            yield return ui.Lines(
                "Draven*", "Has llegado a la cima, Ren. Padre sabía que lo harías.",
                "Vael", "Cien pisos para venir a vernos. Qué detalle.",
                "Padre", "Eres mi hijo. Tu sitio está aquí, con tus hermanos.",
                "Draven*", "Únete a nosotros. La torre es nuestra herencia… y también la tuya.");
            yield return Shot(Player.position, Player.forward * 2.6f + Vector3.up * 1.3f);
            yield return ui.Lines(
                "Ren", "Asteria ardió por vuestra herencia. Haro murió por ella.",
                "Ren", "No.");
            yield return Shot(A("Vael").transform.position, (Player.position - A("Vael").transform.position).normalized * 3f + Vector3.up * 1.4f);
            yield return ui.Lines(
                "Vael", "Siempre tan noble. Qué aburrido.",
                "Draven*", "Entonces será por la fuerza.");
        }

        // ------------------------------------------------------------------ 2. two against one
        IEnumerator BrothersFight()
        {
            PlacePlayer(Center + new Vector3(0, 0, -7f), Center);
            A("Vael").SetVisible(false); A("Draven*").SetVisible(false);
            A("Padre").Place(Center + new Vector3(0, 0, 9f)); A("Padre").SetVisible(true);
            vael = Spawn("Vael", Center + new Vector3(-2.5f, 0, 3f), BrotherHealth, 1.15f, VaelDamageScale, 1.2f, new Color(0.25f, 0.2f, 0.3f, 1f));
            draven = Spawn("Draven*", Center + new Vector3(2.5f, 0, 3f), BrotherHealth, 1.35f, DravenDamageScale, 1f, new Color(0.45f, 0.45f, 0.5f, 1f));
            if (vael) vael.MinimumHealth = BrotherHealth * BrothersStopAt;
            if (draven)
            {
                draven.MinimumHealth = BrotherHealth * BrothersStopAt;
                var g = ForestGuardianMoves.Attach(draven.GetComponentInParent<KillReward>() ? draven.GetComponentInParent<KillReward>().gameObject : draven.gameObject);
                if (g) { g.SlamCooldown = 11f; g.EnrageAt = 0f; } // Draven: charges and slams, no shock wave yet
            }
            Play();
            if (!controls.SwordEquipped) StartCoroutine(Hint("Pulsa  2  para invocar la espada (poder)", () => controls.SwordEquipped, 8f));
            ui.SetObjective("Resiste a Vael y Draven*");
            bool rumble = false;
            float end = Time.time + FightTimeout;
            while (Time.time < end && (Above(vael) || Above(draven)))
            {
                float k = Mathf.InverseLerp(2f, 2f * BrothersStopAt, Fraction(vael) + Fraction(draven));
                foreach (var c in cage) if (c) c.transform.localPosition += Random.insideUnitSphere * 0.004f * k; // the prison trembles
                if (!rumble && k > 0.5f) { rumble = true; StartCoroutine(ui.Bark("", "(Las cadenas de la prisión vibran con cada golpe…)", 3f)); }
                yield return null;
            }
            ui.SetObjective("");
        }

        bool Above(Health h) => h && h.IsAlive && h.CurrentHealth > h.MaximumHealth * BrothersStopAt + 0.5f;
        static float Fraction(Health h) => h ? h.CurrentHealth / h.MaximumHealth : 0f;

        IEnumerator Hint(string text, System.Func<bool> done, float seconds)
        {
            ui.SetPrompt(text);
            float end = Time.time + seconds;
            while (!done() && Time.time < end) yield return null;
            ui.SetPrompt("");
        }

        // ------------------------------------------------------------------ 3. the prison breaks
        IEnumerator Release()
        {
            Freeze(vael, true); Freeze(draven, true);
            Cutscene();
            var vp = vael ? vael.transform.position : Center + Vector3.left * 3f;
            var dp = draven ? draven.transform.position : Center + Vector3.right * 3f;
            Remove(vael); Remove(draven); vael = draven = null;
            A("Vael").Place(vp); A("Draven*").Place(dp); A("Vael").SetVisible(true); A("Draven*").SetVisible(true);
            A("Vael").Face(Player.position); A("Draven*").Face(Player.position);
            yield return Shot(Prison, new Vector3(-6f, 3f, -6f), 1f);
            yield return ui.Bark("", "(La energía del combate golpea la prisión. Las cadenas estallan.)", 2.4f);
            yield return Shatter();
            yield return ui.Fade(Color.white, 0.8f, 0.15f);
            yield return ui.Fade(Color.white, 0f, 0.5f);
            A("Morvath*").SetVisible(true); A("Morvath*").Face(Center);
            yield return ui.Lines("Padre", "¡No…! ¡Las cadenas!");
            yield return A("Padre").MoveTo(Prison + (Center - Prison).normalized * 6f, 6f);
            A("Padre").Face(Prison);
            var beam = StoryWorld.Prop(PrimitiveType.Cylinder, "Sello_Padre", Vector3.zero, Vector3.one, new Color(0.7f, 0.4f, 1f), 4f, props);
            PlaceBeam(beam, A("Padre").transform.position + Vector3.up * 1.4f, A("Morvath*").transform.position + Vector3.up * 1.8f, 0.35f);
            yield return Shot(A("Padre").transform.position, new Vector3(-3f, 2f, -3f), 0.6f);
            yield return ui.Lines(
                "Padre", "¡Vuelve a tu prisión!",
                "Morvath*", "Siglos encerrado… y me libera la rabia de tus propios hijos.",
                "Morvath*", "Tu sello ya no basta, traidor.");
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { beam.transform.localScale = new Vector3(0.35f * (1f - t / 0.8f), beam.transform.localScale.y, 0.35f * (1f - t / 0.8f)); yield return null; }
            Destroy(beam);
            yield return A("Morvath*").Strike(A("Padre").transform.position, 3f, 0.16f);
            yield return A("Padre").Arc(A("Padre").transform.position + (A("Padre").transform.position - Prison).normalized * 6f, 2f, 0.6f);
            yield return A("Padre").Fall(true);
            yield return Shot(A("Vael").transform.position, new Vector3(0, 2f, -4f), 0.5f);
            yield return ui.Lines("Vael", "¡Padre!", "Draven*", "¡Maldito!");
            var mp = A("Morvath*").transform.position;
            StartCoroutine(A("Vael").MoveTo(mp + Vector3.left * 2f, 9f));
            yield return A("Draven*").MoveTo(mp + Vector3.right * 2f, 9f);
            yield return A("Morvath*").Strike(mp + Vector3.left, 1.5f, 0.14f);
            StartCoroutine(A("Vael").Arc(mp + (mp - Center).normalized * -9f + Vector3.left * 4f, 3f, 0.7f));
            yield return A("Draven*").Arc(mp + (mp - Center).normalized * -9f + Vector3.right * 4f, 3f, 0.7f);
            StartCoroutine(A("Vael").Fall(true)); yield return A("Draven*").Fall(true);
            yield return ui.Lines("Morvath*", "Tres herederos y un padre. Ninguno a mi altura.");
        }

        IEnumerator Shatter()
        {
            var from = new List<Vector3>(); var to = new List<Vector3>();
            foreach (var c in cage) { from.Add(c ? c.transform.position : Prison); to.Add((c ? c.transform.position : Prison) + (Random.onUnitSphere + Vector3.up) * 6f); }
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                for (int i = 0; i < cage.Count; i++) if (cage[i]) { cage[i].transform.position = Vector3.Lerp(from[i], to[i], t / 0.5f); cage[i].transform.Rotate(300f * Time.deltaTime, 0, 200f * Time.deltaTime); }
                yield return null;
            }
            foreach (var c in cage) if (c) Destroy(c);
            cage.Clear();
        }

        static void PlaceBeam(GameObject beam, Vector3 a, Vector3 b, float width)
        {
            beam.transform.position = (a + b) * 0.5f;
            beam.transform.up = (b - a).normalized;
            beam.transform.localScale = new Vector3(width, (b - a).magnitude * 0.5f, width);
        }

        // ------------------------------------------------------------------ 4. the truth
        IEnumerator Truth()
        {
            var padre = A("Padre").transform.position;
            PlacePlayer(padre + (Center - padre).normalized * 1.6f, padre);
            yield return Shot(padre, new Vector3(2.2f, 1.2f, 2.2f), 0.9f);
            ui.SetMemoryTint(0.25f);
            yield return ui.Lines(
                "Padre", "Ren… acércate. No me queda mucho.",
                "Padre", "Morvath* quería poder para destruir el mundo. Me uní a otros para encerrarlo aquí, en la cima.",
                "Padre", "Y después… los traicioné. Me quedé con su poder. De esa traición nació la torre.",
                "Ren", "¿Todo esto… por eso?",
                "Padre", "El cristal que llevas puede contenerlo. Toma lo que me queda. Es lo último que puedo darte.");
            ui.SetMemoryTint(0f);
            yield return ui.Fade(new Color(1f, 0.85f, 0.4f), 0.85f, 0.4f);
            A("Padre").SetVisible(false);
            yield return ui.Fade(new Color(1f, 0.85f, 0.4f), 0f, 1f);
            yield return ui.Lines("Ren", "…Gracias, padre.");
            cam.Release(Player);
            var asc = controls.Ascension as AscensionTransformation;
            bool started = false;
            if (asc) asc.Started += () => started = true;
            controls.Apply(StoryKeys.Ascension | StoryKeys.Sword);
            ui.SetPrompt("Pulsa  Y  — absorbe la energía de tu padre");
            float end = Time.time + 25f;
            while (!started && asc && Time.time < end) yield return null;
            ui.SetPrompt("");
            yield return new WaitForSeconds(1.2f);
            Cutscene();
            A("Vael").Place(Player.position + Player.right * -2.5f + Player.forward * -1f); A("Draven*").Place(Player.position + Player.right * 2.5f + Player.forward * -1f);
            StartCoroutine(A("Vael").Fall(false)); yield return A("Draven*").Fall(false);
            A("Vael").Face(A("Morvath*").transform.position); A("Draven*").Face(A("Morvath*").transform.position);
            yield return Shot(Player.position, Player.forward * 4f + Vector3.up * 1.6f);
            yield return ui.Lines(
                "Vael", "…Ren.",
                "Draven*", "Por padre. Esta vez, los tres juntos.",
                "Ren", "Juntos.");
        }

        IEnumerator SkipToFinal()
        {
            foreach (var c in cage) if (c) Destroy(c);
            cage.Clear();
            A("Padre").SetVisible(false);
            PlacePlayer(Center + new Vector3(0, 0, -4f), Prison);
            A("Vael").Place(Player.position + Vector3.left * 2.5f); A("Draven*").Place(Player.position + Vector3.right * 2.5f);
            A("Morvath*").SetVisible(true);
            yield return ui.Lines("Draven*", "Otra vez. ¡Los tres juntos!");
        }

        // ------------------------------------------------------------------ 5. the three brothers vs. the villain
        IEnumerator FinalFight()
        {
            var at = A("Morvath*").transform.position;
            A("Morvath*").SetVisible(false);
            villain = Spawn("Morvath*", at, VillainHealth, VillainScale, VillainDamageScale, 1.1f, new Color(0.6f, 0.1f, 0.12f, 1f));
            if (villain)
            {
                var root = villain.GetComponentInParent<KillReward>() ? villain.GetComponentInParent<KillReward>().gameObject : villain.gameObject;
                var g = ForestGuardianMoves.Attach(root);
                if (g) { g.ChargeCooldown = 5f; g.SlamCooldown = 6.5f; g.EnrageAt = 0.5f; g.WaveRadius = 14f; g.BetweenMoves = 1.6f; }
            }
            Play();
            if (!controls.SwordEquipped) StartCoroutine(Hint("Pulsa  2  para invocar la espada (poder)", () => controls.SwordEquipped, 8f));
            StartCoroutine(Allies());
            float nextMinions = Time.time + MinionEvery; bool half = false, third = false;
            float end = Time.time + FightTimeout * 2f;
            while (villain && villain.IsAlive && Time.time < end)
            {
                float f = Fraction(villain);
                ui.SetObjective($"Derrota a Morvath*  ({Mathf.CeilToInt(f * 100f)} %)");
                if (!half && f < 0.5f) { half = true; StartCoroutine(ui.Bark("Morvath*", "¡Basta! ¡Arded con vuestro padre!", 2.6f)); }
                if (!third && f < 0.25f) { third = true; StartCoroutine(ui.Bark("Vael", "¡Ahora, Ren! ¡Está cediendo!", 2.4f)); }
                if (Time.time >= nextMinions)
                {
                    nextMinions = Time.time + MinionEvery;
                    minions.RemoveAll(m => !m || !m.IsAlive);
                    for (int i = 0; i < 2 && minions.Count < MaxMinions; i++)
                    {
                        float a = Random.value * Mathf.PI * 2f;
                        var h = Spawner ? Spawner.Spawn(Center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 14f, MinionHealth, EnemyRank.Common) : null;
                        if (h) minions.Add(h);
                    }
                }
                yield return null;
            }
            ui.SetObjective("");
        }

        /// <summary>Placeholder allies: the brothers circle the villain and land scripted hits (no own AI yet).
        /// The "Env." prefix makes CombatReaction take the damage without a hit reaction, so allies never stun-lock the boss.</summary>
        IEnumerator Allies()
        {
            int turn = 0; uint swing = 81000;
            while (villain && villain.IsAlive && !Finished)
            {
                var who = A(turn++ % 2 == 0 ? "Vael" : "Draven*");
                Vector3 v = villain.transform.position;
                float a = Random.value * Mathf.PI * 2f;
                yield return who.MoveTo(v + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.8f, 10f);
                if (!villain || !villain.IsAlive) break;
                yield return who.Strike(villain.transform.position, 0.8f, 0.12f);
                if (villain && villain.IsAlive && villain.CurrentHealth > villain.MaximumHealth * 0.02f) // the last blow is Ren's
                    villain.TakeDamage(new DamageRequest(who.gameObject, swing++, "Env.AllyBrother", AllyDamage, villain.transform.position + Vector3.up));
                yield return new WaitForSeconds(AllyEvery * 0.5f);
            }
        }

        // ------------------------------------------------------------------ 6. ending
        IEnumerator Ending()
        {
            Finished = true;
            foreach (var m in minions) Remove(m);
            minions.Clear();
            Cutscene();
            if (PlayerHealth) PlayerHealth.MinimumHealth = 1f;
            yield return Shot(Player.position, Player.forward * 3.5f + Vector3.up * 1.5f, 1f);
            StoryWorld.Restore(atmosphere);
            yield return ui.Lines(
                "Draven*", "Se acabó.",
                "Vael", "…No te acostumbres a que te ayude.",
                "Ren", "La torre ya no es de nadie.");
            yield return ui.Fade(Color.black, 1f, 1.2f);
            yield return ui.Title("Fin", "Prueba del final — personajes y escenario de reserva", 2.5f);
            ResumeStep = 0;
            SceneManager.LoadScene(0);
        }
    }
}
