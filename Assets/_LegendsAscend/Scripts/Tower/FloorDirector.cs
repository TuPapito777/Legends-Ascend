using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Progression;
using LegendsAscend.Save;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Tower
{
    /// <summary>
    /// Dirige un piso de la torre: genera la isla, coloca al jugador, crea la misión, los refuerzos, los peligros y el
    /// portal; gestiona la muerte (reintentar el piso, sin perder nivel) y el paso al siguiente piso con guardado.
    /// </summary>
    public sealed class FloorDirector : MonoBehaviour
    {
        [Header("Referencias (las asigna el constructor del Editor)")]
        public VolcanicArena Arena;
        public EnemySpawner Spawner;
        public TowerHud Hud;
        public Transform Player;
        public Health PlayerHealth;
        public Material WarningMaterial;
        [Tooltip("Piso a usar al pulsar Play directamente en esta escena (0 = el de FloorSession).")]
        public int EditorTestFloor;

        FloorDefinition def;
        ArenaInfo info;
        FloorPortal portal;
        float elapsed, nextReinforcement, deadAt = -1f;
        bool open, finished;
        int shardsTaken;
        readonly List<CaptureAltar> altars = new List<CaptureAltar>();
        Health guardian; bool guardianEnraged;
        readonly List<Health> elites = new List<Health>();
        int streak, bestStreak; float lastKill = -99f;
        PlayerProgression progression;
        Vector3 lastSafe; float lastSafeYaw, nextSafeCheck;
        readonly HashSet<MazeHint> shownHints = new HashSet<MazeHint>();
        readonly List<string> fragmentIds = new List<string>();
        int fragmentsBefore;
        HuntDirector hunt;
        TemporaryBossEvent wanderer;
        public HuntDirector Hunt => hunt;
        public TemporaryBossEvent Wanderer => wanderer;

        // lectura para pruebas y UI
        public FloorDefinition Definition => def;
        public ArenaInfo Info => info;
        public FloorPortal Portal => portal;
        public bool PortalOpen => open;
        public int ShardsTaken => shardsTaken;
        public MissionTwists Twists => twists;
        MissionTwists twists;
        public bool Finished => finished;
        public Health Guardian => guardian;
        public IReadOnlyList<CaptureAltar> Altars => altars;
        public IReadOnlyList<Health> Elites => elites;

        void Start()
        {
            Time.timeScale = 1f;
            if (EditorTestFloor > 0 && Application.isEditor && FloorSession.Floor <= 1) FloorSession.Floor = EditorTestFloor;
            def = FloorCatalog.Get(FloorSession.Floor);
            LavaImpacts.Reset();
            info = Arena.BuildMaze(def);
            lastSafe = info.Spawn; lastSafeYaw = info.SpawnYaw;
            Atmosphere();

            PlayerRespawn.Place(Player, info.Spawn + Vector3.up * 0.1f, info.SpawnYaw);
            SnapCamera();
            progression = PlayerProgressionSetup.AttachTo(Player.gameObject, null, false);
            TowerTechniques.Attach(Player.gameObject, progression, Hud);
            Hud.SetProgression(progression);
            if (progression) progression.RequireSafeZoneToReassign = false;   // en la torre no hay zona segura: el inventario funciona siempre
            // en la torre la Z alcanza ~20 m: basta para los paneles rúnicos, pero no para saltarse el laberinto apuntando a la cima
            var zThrow = Player.GetComponentInChildren<SwordThrow.SwordThrowAbility>(true);
            if (zThrow && zThrow.Settings) { zThrow.Settings = Instantiate(zThrow.Settings); zThrow.Settings.MaxDistance = 20f; }
            if (PlayerHealth) { PlayerHealth.Died += OnPlayerDied; PlayerHealth.Damaged += r => LavaImpacts.Push(Player.position); }

            Spawner.Player = Player;
            Spawner.Configure(def);
            Spawner.BiomeTint = Tint(def.Biome, false);
            Spawner.DropChance = def.DropChance;
            Spawner.BeamMaterial = Arena.Current.Crystal;
            Spawner.EnemyDied += OnEnemyDied;
            portal = FloorPortal.Create(Arena.Root, info.Portal, Quaternion.LookRotation(info.Spawn - info.Portal).eulerAngles.y, Arena.Current.Accent, Arena.Current.Crystal);
            portal.Player = Player;
            portal.Entered += OnPortalEntered;

            SetupMission();
            twists = MissionTwists.Attach(this);   // giros de misión, manadas, pinzas y marcas del minimapa
            SpawnFragments();
            for (int i = 0; i < def.InitialEnemies; i++) SpawnCommon(far: true, anywhere: true);
            nextReinforcement = Time.time + Mathf.Max(def.RespawnEvery, 3f);

            if (def.MeteorEvery > 0f) SkyHazard();
            LavaVents();
            Pressure();
            Weather();
            Hud.RestartRequested += Restart;
            Hud.MenuRequested += ToMenu;
            Hud.ContinueRequested += Continue;
            bool newBiome = def.Number == 6 || def.Number == 11 || def.Number == 16;
            Hud.ShowBanner(def.Title, (newBiome ? FloorCatalog.BiomeName(def.Biome) + " · " : "") + def.Subtitle);
            if (def.Echoes != null && def.Echoes.Length > 0) Hud.ShowSequence(def.Echoes, 4.5f, 5f);
            Menu.UiKit.ShowCursor(false);
        }

        /// <summary>Coloca la cámara detrás del jugador al instante (tras teletransportarlo).</summary>
        void SnapCamera()
        {
            var cam = Camera.main ? Camera.main.GetComponent<Testing.ProtagonistaOrbitCamera>() : null;
            if (!cam) return;
            cam.Set(Player.position + cam.followOffset, cam.distance, Player.eulerAngles.y + 180f, 12f);
        }

        void Atmosphere()
        {
            Color fog, sky, eq, ground, sun; float density, sunI;
            switch (def.Biome)
            {
                case BiomeKind.Forest: fog = new Color(0.2f, 0.32f, 0.24f); density = 0.007f; sky = new Color(0.6f, 0.78f, 0.65f); eq = new Color(0.36f, 0.5f, 0.38f); ground = new Color(0.22f, 0.3f, 0.18f); sun = new Color(1f, 0.97f, 0.8f); sunI = 1.6f; break;
                case BiomeKind.Ice: fog = new Color(0.62f, 0.72f, 0.82f); density = 0.009f; sky = new Color(0.7f, 0.8f, 0.95f); eq = new Color(0.5f, 0.6f, 0.7f); ground = new Color(0.6f, 0.65f, 0.7f); sun = new Color(0.85f, 0.92f, 1f); sunI = 1.5f; break;
                case BiomeKind.Arcane: fog = new Color(0.16f, 0.07f, 0.24f); density = 0.007f; sky = new Color(0.58f, 0.42f, 0.85f); eq = new Color(0.36f, 0.22f, 0.5f); ground = new Color(0.4f, 0.18f, 0.5f); sun = new Color(0.85f, 0.7f, 1f); sunI = 1.4f; break;
                default: fog = new Color(0.28f, 0.09f, 0.06f); density = 0.0085f; sky = new Color(0.55f, 0.22f, 0.16f); eq = new Color(0.32f, 0.12f, 0.09f); ground = new Color(0.45f, 0.12f, 0.03f); sun = new Color(1f, 0.62f, 0.42f); sunI = 1.6f; break;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (Arena.Current != null && Arena.Current.Sky) fog = Color.Lerp(fog, Arena.Current.Sky.GetColor("_HorizonColor"), 0.6f);
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = density * def.FogMultiplier;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = eq; RenderSettings.ambientGroundColor = ground;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { l.color = sun; l.intensity = sunI; }
            var cam = Camera.main;
            var skyMat = Arena.Current != null ? Arena.Current.Sky : null;
            if (skyMat) { RenderSettings.skybox = skyMat; DynamicGI.UpdateEnvironment(); }
            if (cam) { cam.clearFlags = skyMat ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor; cam.backgroundColor = fog; cam.farClipPlane = Mathf.Max(cam.farClipPlane, 400f); }
            AnimeStyle(def.Biome, skyMat ? skyMat.GetColor("_HorizonColor") : fog);
        }

        /// <summary>Valores globales del shader anime del entorno (sombreado en bandas, tinte de sombra, borde) por bioma.</summary>
        static void AnimeStyle(BiomeKind b, Color horizon)
        {
            Color tint = b == BiomeKind.Forest ? new Color(0.62f, 0.78f, 0.7f) : b == BiomeKind.Ice ? new Color(0.68f, 0.76f, 0.95f)
                       : b == BiomeKind.Arcane ? new Color(0.62f, 0.5f, 0.9f) : new Color(0.85f, 0.55f, 0.55f);
            Shader.SetGlobalFloat("_AnimeBand", 0.75f);
            Shader.SetGlobalFloat("_AnimeThreshold", 0.3f);
            Shader.SetGlobalFloat("_AnimeSoftness", 0.06f);
            Shader.SetGlobalVector("_AnimeShadowTint", tint.linear);
            Shader.SetGlobalFloat("_AnimeRim", 0.12f);
            Shader.SetGlobalFloat("_AnimeRimPower", 4f);
            Shader.SetGlobalFloat("_AnimeSpecular", 0.4f);
        }

        static Color Tint(BiomeKind b, bool boss)
        {
            switch (b)
            {
                case BiomeKind.Forest: return boss ? new Color(0.5f, 0.9f, 0.4f, 1f) : new Color(0.78f, 1f, 0.72f, 1f);
                case BiomeKind.Ice: return boss ? new Color(0.6f, 0.85f, 1.3f, 1f) : new Color(0.8f, 0.92f, 1.15f, 1f);
                case BiomeKind.Arcane: return boss ? new Color(0.6f, 0.3f, 1f, 1f) : new Color(0.82f, 0.62f, 1.1f, 1f);
                default: return boss ? new Color(1f, 0.5f, 0.35f, 1f) : new Color(1, 1, 1, 0);
            }
        }

        /// <summary>Peligro del cielo según el bioma: meteoritos, esporas, carámbanos o rayos arcanos.</summary>
        void SkyHazard()
        {
            var m = gameObject.AddComponent<MeteorShower>();
            m.Target = Player; m.Every = def.MeteorEvery; m.Warning = WarningMaterial;
            m.Damage = 22f + def.Number * 3f;
            var mats = Arena.Current;
            switch (def.Biome)
            {
                case BiomeKind.Forest: m.Rock = mats.Crystal; m.FallScale = Vector3.one * 0.7f; m.FlashColor = new Color(0.5f, 1f, 0.4f); m.Damage *= 0.8f; m.Radius = 3.6f; break;
                case BiomeKind.Ice: m.Rock = mats.Crystal; m.FallMesh = LowPolyMesh.Frustum(5, 0.03f, 0.55f, 3.2f, 0.1f, new System.Random(def.Seed)); m.FallScale = Vector3.one; m.Spin = false; m.FlashColor = new Color(0.6f, 0.85f, 1f); m.Telegraph = 1.2f; break;
                case BiomeKind.Arcane: m.Rock = mats.Crystal; m.FallMesh = LowPolyMesh.Frustum(6, 0.12f, 0.7f, 9f, 0f, new System.Random(def.Seed)); m.FallScale = Vector3.one; m.Spin = false; m.FlashColor = new Color(0.8f, 0.4f, 1f); m.Telegraph = 1.0f; m.Radius = 2.8f; m.Damage *= 1.2f; break;
                default: m.Rock = mats.Hazard; m.FireTrail = true; break;
            }
        }

        /// <summary>Partículas de ambiente alrededor del jugador: brasas, luciérnagas, nieve o motas arcanas.</summary>
        void Weather()
        {
            var mat = Arena.Current.Particle;
            if (!mat) return;
            var go = new GameObject("Clima");
            go.transform.SetParent(Player, false);
            go.transform.localPosition = Vector3.up * 6f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 900;
            var em = ps.emission; var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(40f, 8f, 40f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            switch (def.Biome)
            {
                case BiomeKind.Forest:
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 1f, 0.3f), new Color(1f, 0.9f, 0.3f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f); main.startLifetime = 6f; main.startSpeed = 0f; em.rateOverTime = 40f;
                    vel.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f); vel.y = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f); vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f); break;
                case BiomeKind.Ice:
                    main.startColor = new Color(1f, 1f, 1f, 0.85f); main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f); main.startLifetime = 5f; main.startSpeed = 0f; em.rateOverTime = 260f;
                    vel.x = new ParticleSystem.MinMaxCurve(1.5f, 3f); vel.y = new ParticleSystem.MinMaxCurve(-3f, -2f); vel.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f); break;
                case BiomeKind.Arcane:
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.3f, 1f), new Color(0.3f, 0.6f, 1f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.25f); main.startLifetime = 5f; main.startSpeed = 0f; em.rateOverTime = 70f;
                    vel.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f); vel.y = new ParticleSystem.MinMaxCurve(0.4f, 1.2f); vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f); break;
                default:
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.5f, 0.1f), new Color(1f, 0.8f, 0.3f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f); main.startLifetime = 4f; main.startSpeed = 0f; em.rateOverTime = 70f;
                    shape.position = new Vector3(0, -6f, 0);
                    vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f); vel.y = new ParticleSystem.MinMaxCurve(0.8f, 2f); vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f); break;
            }
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
        }

        /// <summary>Racha: muertes encadenadas en menos de 4 s. Cada 5 de racha da monedas extra.</summary>
        void OnEnemyDied(Health h)
        {
            streak = Time.time - lastKill <= 4f ? streak + 1 : 1;
            lastKill = Time.time;
            bestStreak = Mathf.Max(bestStreak, streak);
            Hud.SetStreak(streak);
            if (streak >= 5 && streak % 5 == 0)
            {
                int bonus = streak * 2;
                if (progression) progression.AddCoins(bonus);
                Hud.ShowMessage($"¡Racha x{streak}!  +{bonus} monedas", 2f);
            }
        }

        void SetupMission()
        {
            switch (def.Mission)
            {
                case MissionKind.ShardHunt:
                    var spots = new List<Vector3>(info.HighPoints);
                    while (spots.Count < def.Shards && info.GroundPoints.Count > 0) spots.Add(info.GroundPoints[spots.Count % info.GroundPoints.Count] + Vector3.up * 1.2f);
                    // los más alejados entre sí primero
                    var chosen = new List<Vector3>();
                    while (chosen.Count < def.Shards && spots.Count > 0)
                    {
                        int best = 0; float bestD = -1f;
                        for (int i = 0; i < spots.Count; i++)
                        {
                            float d = Vector3.Distance(spots[i], info.Spawn);
                            foreach (var c in chosen) d = Mathf.Min(d, Vector3.Distance(spots[i], c));
                            if (d > bestD) { bestD = d; best = i; }
                        }
                        chosen.Add(spots[best]); spots.RemoveAt(best);
                    }
                    for (int i = 0; i < chosen.Count; i++)
                    {
                        var s = PortalShard.Create(Arena.Root, chosen[i], Arena.Current.Crystal, i);
                        s.Player = Player;
                        s.Collected += x => { shardsTaken++; Hud.ShowMessage($"Fragmento {shardsTaken}/{def.Shards}", 2f); if (hunt) hunt.TriggerAmbush(x.transform.position, hunt.AmbushChance); };
                    }
                    break;
                case MissionKind.Altars:
                    for (int i = 0; i < info.AltarPoints.Count; i++)
                    {
                        var a = CaptureAltar.Create(Arena.Root, info.AltarPoints[i], Arena.Current.Accent, Arena.Current.Crystal, i);
                        a.Player = Player; a.Seconds = def.AltarSeconds;
                        a.Activated += _ => { Hud.ShowMessage("¡Altar activado!", 2f); SpawnCommon(far: false); SpawnCommon(far: false); };
                        altars.Add(a);
                    }
                    break;
                case MissionKind.Guardian:
                    guardian = Spawner.Spawn(info.Center, def.GuardianHealth, EnemyRank.Boss, 1.8f + (def.Number / 5 - 1) * 0.15f, 1.8f, 1f, Tint(def.Biome, true));
                    if (guardian) Hud.TrackBoss(guardian, def.GuardianName);
                    else Debug.LogError("FloorDirector: no se pudo crear el guardián del piso " + def.Number, this);
                    break;
                case MissionKind.Elites:
                    var used = new List<Vector3>();
                    for (int i = 0; i < def.EliteCount && info.GroundPoints.Count > 0; i++)
                    {
                        Vector3 best = info.GroundPoints[0]; float bestD = -1f;
                        foreach (var p in info.GroundPoints)
                        {
                            float d = Vector3.Distance(p, info.Spawn);
                            foreach (var u in used) d = Mathf.Min(d, Vector3.Distance(p, u) * 1.5f);
                            if (d > bestD) { bestD = d; best = p; }
                        }
                        used.Add(best);
                        var e = Spawner.SpawnElite(best, def.EnemyHealth * 3.2f, VolcanicArena.HazardGlow(def.Biome));
                        if (e) elites.Add(e);
                    }
                    break;
            }
        }

        /// <summary>Fragmentos de Piedra al final de las ramas del laberinto (se recogen una vez por partida).</summary>
        void SpawnFragments()
        {
            for (int i = 0; i < info.FragmentSpots.Count; i++)
            {
                string id = "floor" + def.Number + ".frag." + i;
                fragmentIds.Add(id);
                var go = new GameObject("FragmentoDePiedra_" + i);
                go.SetActive(false);
                go.transform.SetParent(Arena.Root, false);
                go.transform.position = info.FragmentSpots[i];
                // modelo Meshy del Fragmento de Piedra (28-11-2026: antes una roca de cristal + luz fuerte que se leía como una bombilla)
                var vis = new GameObject("Piedra"); vis.transform.SetParent(go.transform, false);
                if (!LegendsAscend.Pickups.PickupArt.Spawn(LegendsAscend.Pickups.PickupKind.StoneFragment, vis.transform, 0.55f))
                {
                    vis.transform.localScale = new Vector3(0.55f, 0.75f, 0.55f);
                    vis.AddComponent<MeshFilter>().sharedMesh = LowPolyMesh.Rock(new System.Random(def.Seed + i), 0.25f);
                    vis.AddComponent<MeshRenderer>().sharedMaterial = Arena.Current.Crystal;
                }
                var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.4f, 0.95f, 1f); l.range = 3.5f; l.intensity = 0.7f; l.shadows = LightShadows.None;
                var beam = new GameObject("Haz"); beam.transform.SetParent(go.transform, false);
                beam.AddComponent<MeshFilter>().sharedMesh = LowPolyMesh.Frustum(6, 0.05f, 0.01f, 30f, 0f, new System.Random(2));
                beam.AddComponent<MeshRenderer>().sharedMaterial = Arena.Current.Crystal;
                var col = go.AddComponent<SphereCollider>(); col.radius = 1.3f; col.isTrigger = true;
                var pick = go.AddComponent<StoneFragmentPickup>(); pick.PickupId = id; pick.Amount = 1;
                go.SetActive(true);
                vis.AddComponent<Floater>().Init(0.2f, 2.2f, 70f);
            }
            foreach (var id in fragmentIds) if (SaveService.Current.World.IsCollected(id)) fragmentsBefore++;
        }

        /// <summary>Refuerzos junto a un punto (fase 2 del guardián): ignora el tope de enemigos simultáneos.</summary>
        void SpawnNear(Vector3 center, float radius)
        {
            var close = info.GroundPoints.FindAll(p => Vector3.Distance(p, center) < radius && Vector3.Distance(p, center) > 3f);
            if (close.Count == 0) close = info.GroundPoints.FindAll(p => Vector3.Distance(p, center) < radius * 2f);
            foreach (var e in Spawner.Alive) if (e) close.RemoveAll(p => Vector3.Distance(p, e.transform.position) < 2.5f);   // sin solaparse
            if (close.Count > 0) Spawner.Spawn(close[Random.Range(0, close.Count)], def.EnemyHealth, EnemyRank.Common);
        }

        void SpawnCommon(bool far, bool anywhere = false)
        {
            if (info.GroundPoints.Count == 0 || Spawner.Alive.Count >= def.MaxAlive) return;
            if (anywhere)
            {   // al empezar: repartidos por las arenas del laberinto, esperando al jugador
                Spawner.Spawn(info.GroundPoints[(Spawner.Alive.Count * 7 + 3) % info.GroundPoints.Count], def.EnemyHealth, EnemyRank.Common);
                return;
            }
            // solo donde los enemigos pueden llegar al jugador (misma isla del NavMesh) y no encima de él
            if (!NavMesh.SamplePosition(Player.position, out var me, 2.5f, NavMesh.AllAreas)) return;
            var path = new NavMeshPath();
            for (int t = 0; t < 16; t++)
            {
                var p = info.GroundPoints[Random.Range(0, info.GroundPoints.Count)];
                float d = Vector3.Distance(p, Player.position);
                if (d < (far ? 10f : 6f) || d > 60f) continue;
                if (!NavMesh.CalculatePath(me.position, p, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                Spawner.Spawn(p, def.EnemyHealth, EnemyRank.Common);
                return;
            }
        }

        void Update()
        {
            if (finished || def == null) return;
            if (deadAt >= 0f)
            {
                if (Time.time - deadAt > 3.5f) Restart();
                return;
            }
            elapsed += Time.deltaTime;

            // punto de control: la última plataforma pisada
            if (Time.time >= nextSafeCheck)
            {
                nextSafeCheck = Time.time + 0.25f;
                var cc = Player.GetComponent<CharacterController>();
                if (cc && cc.isGrounded)
                    foreach (var b in info.SafeTops)
                    {
                        Vector3 p = Player.position;
                        if (p.x > b.min.x + 0.5f && p.x < b.max.x - 0.5f && p.z > b.min.z + 0.5f && p.z < b.max.z - 0.5f && Mathf.Abs(p.y - b.max.y) < 0.6f)
                        { lastSafe = new Vector3(p.x, b.max.y + 0.1f, p.z); lastSafeYaw = Player.eulerAngles.y; break; }
                    }
            }
            // caer al vacío: daño y vuelta a la última plataforma pisada
            if (Player.position.y < info.LavaSeaY + 2f)
            {
                PlayerHealth.TakeDamage(new DamageRequest(gameObject, 0, "Env.Abyss", PlayerHealth.MaximumHealth * 0.15f, Player.position));
                if (PlayerHealth.IsAlive) { PlayerRespawn.Place(Player, lastSafe, lastSafeYaw); SnapCamera(); Hud.ShowMessage("Vuelves a la última plataforma", 1.6f); }
            }
            // avisos de mecánica (la primera vez que te acercas a cada tipo de paso)
            foreach (var h in info.Hints)
                if (!shownHints.Contains(h) && Vector3.Distance(Player.position, h.Position) < h.Radius)
                { shownHints.Add(h); Hud.ShowSequence(new[] { h.Text }, 6f, 0f); }
            Spawner.KillBelow(info.LavaSeaY + 1f);

            if (!open && def.RespawnEvery > 0f && Time.time >= nextReinforcement)
            {
                nextReinforcement = Time.time + def.RespawnEvery;
                SpawnCommon(far: true);
            }

            if (guardian && !guardianEnraged && guardian.IsAlive && guardian.CurrentHealth <= guardian.MaximumHealth * 0.4f)
            {
                guardianEnraged = true;
                Hud.ShowMessage("¡El Guardián se enfurece!", 3f);
                for (int i = 0; i < 3; i++) SpawnNear(guardian.transform.position, 12f);
                var mm = GetComponent<MeteorShower>(); if (mm) mm.Every *= 0.5f;
            }

            // 5 veces por segundo: los textos del objetivo y la consulta de fragmentos asignaban cadenas en cada cuadro
            if (Time.time >= nextObjective) { nextObjective = Time.time + 0.2f; UpdateObjective(); }
        }
        float nextObjective;

        void UpdateObjective()
        {
            string mission = "", detail = ""; bool done = false;
            switch (def.Mission)
            {
                case MissionKind.Purge:
                    int purged = Spawner.Kills + (twists ? twists.BonusKills : 0);   // el alfa de una manada vale +2
                    mission = "Purga a las criaturas"; detail = $"Derrotadas: {Mathf.Min(purged, def.PurgeGoal)} / {def.PurgeGoal}";
                    done = purged >= def.PurgeGoal; break;
                case MissionKind.ShardHunt:
                    mission = "Recupera los fragmentos del portal"; detail = $"Fragmentos: {shardsTaken} / {def.Shards}   (sigue los haces de luz)";
                    done = shardsTaken >= def.Shards; break;
                case MissionKind.Survive:
                    float left = Mathf.Max(0f, def.SurviveSeconds - elapsed);
                    mission = "Sobrevive a la lluvia de fuego"; detail = $"El portal despierta en {Mathf.CeilToInt(left)} s";
                    done = left <= 0f; break;
                case MissionKind.Altars:
                    int active = 0; float best = 0f;
                    foreach (var a in altars) { if (a.Active) active++; else best = Mathf.Max(best, a.Progress); }
                    mission = "Activa los altares (quédate dentro)"; detail = $"Altares: {active} / {altars.Count}" + (best > 0f ? $"   ·   {Mathf.RoundToInt(best * 100)} %" : "");
                    done = altars.Count > 0 && active >= altars.Count; break;
                case MissionKind.Elites:
                    int down = 0; foreach (var e in elites) if (!e || !e.IsAlive) down++;
                    mission = "Caza a los campeones marcados"; detail = $"Campeones: {down} / {elites.Count}   (sigue los haces de luz)";
                    done = elites.Count > 0 && down >= elites.Count; break;
                case MissionKind.Guardian:
                    mission = "Derrota al " + def.GuardianName;
                    detail = guardian ? $"Vida: {Mathf.CeilToInt(guardian.CurrentHealth)} / {Mathf.CeilToInt(guardian.MaximumHealth)}" : "";
                    done = guardian && !guardian.IsAlive; break;   // sin guardián es un error de montaje: el portal no se abre
            }
            if (open) { mission = "¡Portal abierto!"; detail = "Entra en el portal para ascender"; }
            if (fragmentIds.Count > 0)
            {
                int got = 0; foreach (var id in fragmentIds) if (SaveService.Current.World.IsCollected(id)) got++;
                detail += "\nFragmentos de Piedra: " + got + " / " + fragmentIds.Count;
                if (got > fragmentsBefore) { fragmentsBefore = got; Hud.ShowMessage("¡Fragmento de Piedra!", 2f); }
            }
            Hud.SetObjective(mission, detail);
            if (done && !open)
            {
                open = true;
                portal.Unlock();
                Hud.ShowMessage("¡El portal de ascensión se ha abierto!", 3.5f);
            }
        }

        /// <summary>Lava que salta: un respiradero en cada celda de LavaViva (solo actúa con el jugador cerca).</summary>
        void LavaVents()
        {
            if (def.Biome != BiomeKind.Volcanic || info.LavaCells.Count == 0) return;
            var parent = new GameObject("LavaQueSalta").transform; parent.SetParent(Arena.Root, false);
            foreach (var c in info.LavaCells)
            {
                var v = new GameObject("Respiradero").AddComponent<LavaBurstVent>();
                v.transform.SetParent(parent, false); v.transform.position = c;
                v.Player = Player; v.Lava = Arena.Current.Hazard; v.Warning = WarningMaterial;
                v.Damage = 12f + def.Number * 2f;   // provisional
            }
        }

        /// <summary>Emboscadas, cazador por calma y Errante temporal. Pausados en el combate del guardián y al terminar.</summary>
        void Pressure()
        {
            System.Func<bool> allowed = () => !finished && deadAt < 0f && !(guardian && guardian.IsAlive && Vector3.Distance(Player.position, guardian.transform.position) < 35f);
            hunt = gameObject.AddComponent<HuntDirector>();
            hunt.Spawner = Spawner; hunt.Player = Player; hunt.PlayerHealth = PlayerHealth; hunt.Allowed = allowed;
            hunt.EnemyHealth = def.EnemyHealth; hunt.MaxAlive = def.MaxAlive + 3;
            wanderer = gameObject.AddComponent<TemporaryBossEvent>();
            wanderer.Spawner = Spawner; wanderer.Player = Player; wanderer.Allowed = allowed;
            wanderer.BossHealth = def.EnemyHealth * 5f; wanderer.Glow = VolcanicArena.HazardGlow(def.Biome);
        }

        void OnPlayerDied(Health h)
        {
            if (finished || deadAt >= 0f) return;
            deadAt = Time.time;
            FloorSession.Deaths++;
            SaveService.Save();   // regla del GDD: morir no hace perder nivel ni equipo
            Hud.ShowMessage("Has caído… Reintentando el piso", 3.5f);
        }

        void OnPortalEntered()
        {
            if (finished) return;
            finished = true;
            var world = SaveService.Current.World;
            int next = Mathf.Min(def.Number + 1, 100);
            world.Floor = Mathf.Min(next, FloorCatalog.LastFloorOfMilestone);
            world.HighestFloorReached = Mathf.Max(world.HighestFloorReached, next);
            SaveService.Save();
            if (def.Number >= FloorCatalog.LastFloorOfMilestone)
                Hud.ShowEnd("¡TRAMO COMPLETADO!", $"Has superado los primeros {FloorCatalog.LastFloorOfMilestone} pisos de la Torre de la Ascensión.\n" +
                            $"Caídas: {FloorSession.Deaths}.\nLos siguientes pisos llegarán pronto.", null, Menu.UiKit.Gold);
            else
                Hud.ShowEnd($"PISO {def.Number} SUPERADO", $"Tiempo: {Mathf.FloorToInt(elapsed / 60)}:{Mathf.FloorToInt(elapsed % 60):00}   ·   Criaturas derrotadas: {Spawner.Kills}   ·   Mejor racha: x{bestStreak}\nProgreso guardado.",
                            $"Ascender al piso {next}", Menu.UiKit.Gold);
        }

        void Continue()
        {
            FloorSession.Floor = Mathf.Min(def.Number + 1, FloorCatalog.LastFloorOfMilestone);
            Load(FloorSession.FloorScene);
        }

        void Restart() => Load(FloorSession.FloorScene);
        void ToMenu() => Load(FloorSession.MenuScene);

        static void Load(string scene)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(scene);
        }

        void OnDestroy()
        {
            if (PlayerHealth) PlayerHealth.Died -= OnPlayerDied;
            if (Spawner) Spawner.EnemyDied -= OnEnemyDied;
        }
    }
}
