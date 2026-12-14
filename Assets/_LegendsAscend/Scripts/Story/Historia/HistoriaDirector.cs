using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LegendsAscend.Combat;
using LegendsAscend.Demo;
using LegendsAscend.Enemies;
using LegendsAscend.Hielo;
using LegendsAscend.Mundo;
using LegendsAscend.Progression;
using LegendsAscend.Save;
using LegendsAscend.Testing;
using LegendsAscend.Tower;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Story
{
    /// <summary>Actos 1–3. Solo montaje runtime; los controladores del jugador conservan su autoridad.</summary>
    public sealed partial class HistoriaDirector : MonoBehaviour
    {
        public static HistoriaDirector Instance { get; private set; }
        public int Mission { get; private set; }
        public string Phase { get; private set; }
        public Transform Player { get; private set; }
        public Vector3 Target => objectiveTarget ?? (Player ? Player.position : Vector3.zero);
        public bool Finished => Mission == HistoriaProgress.Missions.Length;
        public bool QaFastVoices;
        public IReadOnlyList<Health> Enemies => enemies;

        StorySave Story => SaveService.Current.Story;
        HistoriaAssets assets;
        AsteriaOpeningConfig opening;
        MundoZonas world;
        StoryUi ui;
        Vector3? objectiveTarget;
        StoryControls controls;
        Health health;
        PlayerRespawn respawn;
        StoryActor captain, zoe, ren;
        readonly List<StoryActor> soldiers = new List<StoryActor>();
        readonly List<Health> enemies = new List<Health>();
        readonly Dictionary<Health, string> encounters = new Dictionary<Health, string>();
        readonly Dictionary<Health, GameObject> planners = new Dictionary<Health, GameObject>();
        readonly Dictionary<Behaviour, bool> paused = new Dictionary<Behaviour, bool>();
        readonly Queue<string> voices = new Queue<string>();
        readonly List<NavMeshDataInstance> navmeshes = new List<NavMeshDataInstance>();
        readonly List<Vector3> navcentres = new List<Vector3>();
        readonly Dictionary<int, HieloCaveZone> caves = new Dictionary<int, HieloCaveZone>();
        readonly Dictionary<int, Vector3> mouths = new Dictionary<int, Vector3>();
        readonly Dictionary<int, Vector3> farEnds = new Dictionary<int, Vector3>();
        readonly Dictionary<int, Vector3> rooms = new Dictionary<int, Vector3>();
        DemoBeasts beasts;
        NavMeshAgent ambientPlanner;
        PortalMundo toIce, toCity;
        Vector3 iceArrival, cityPortal, icePortal, caveEntrance, caveLanding;
        // Claro al norte del paso nevado. La pose herida comparte la referencia del mapa.
        internal Vector3 RescueArena => new Vector3(40f,21.93f,380f);
        Vector3? restingSpot;
        Vector3 WoundedRen => restingSpot ?? (restingSpot=FindRestingSpot()).Value;
        Vector3 FindRestingSpot()
        {
            var terrain=Terrain.activeTerrain;
            var point=RescueArena+Vector3.forward*12;
            if(!terrain)return Ground(point);
            float best=float.MaxValue;
            for(int i=-8;i<=8;i+=2)
            for(int j=8;j<=16;j+=2)
            {
                var p=RescueArena+new Vector3(i,0,j);
                var y=terrain.SampleHeight(p);
                float slope=Mathf.Max(Mathf.Abs(terrain.SampleHeight(p+Vector3.forward)-y),
                    Mathf.Abs(terrain.SampleHeight(p-Vector3.forward)-y),
                    Mathf.Abs(terrain.SampleHeight(p+Vector3.right)-y),
                    Mathf.Abs(terrain.SampleHeight(p-Vector3.right)-y));
                if(slope>=best)continue;
                best=slope;p.y=y+terrain.transform.position.y;point=p;
            }
            return Ground(point);
        }
        Vector3 house = new Vector3(-23f, 0.2f, -50f);
        Vector3 safe;
        int safeZone;
        float ambientAt, allyAt, followAt;
        bool busy, finalBattle, restoring;
        float oldMinimum;
        Coroutine missionRoutine;
        int missionVersion;
        string originalPlayerTag;
        HistoriaAwakening awakening;
        bool inAmbush;
        public bool Awakening => inAmbush || (awakening && awakening.Playing);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; SceneManager.sceneLoaded -= SceneLoaded; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= SceneLoaded; SceneManager.sceneLoaded += SceneLoaded;
            TryStart(SceneManager.GetActiveScene());
        }
        static void SceneLoaded(Scene scene, LoadSceneMode mode) { if (mode == LoadSceneMode.Single) TryStart(scene); }
        static void TryStart(Scene scene)
        {
            if (scene.name != "Asteria_Mundo" || Instance || AsteriaOpeningDirector.SuppressForTests) return;
            var config = AsteriaOpeningConfig.Load();
            if (!config || !config.Enabled || !config.UseHistoriaV2 || (Application.isEditor && !config.PlayInEditor)) return;
            if (SaveService.Current.Story.GetFlag("hist.m6_fuego")) return;
            new GameObject("Historia_V2").AddComponent<HistoriaDirector>();
        }
        IEnumerator Start()
        {
            Instance = this;
            if (HistoriaProgress.Mission(Story) == 0 && !Flag("awake"))
                awakening = gameObject.AddComponent<HistoriaAwakening>();
            // Deja que arranquen los instaladores de presentación existentes.
            yield return null;
            opening = AsteriaOpeningConfig.Load();
            assets = Resources.Load<HistoriaAssets>("Story/Historia_Assets");
            var p = LegendsAscend.Personajes.PersonajeJugable.Principal();
            world = FindAnyObjectByType<MundoZonas>();
            if (!p || !world || !assets) { Debug.LogError("Historia v2: faltan protagonista, MundoZonas o Historia_Assets. Ejecuta Preparar datos de historia v2."); enabled = false; yield break; }
            var renPlayer = FindObjectsByType<LegendsAscend.Personajes.PersonajeJugable>(FindObjectsSortMode.None).FirstOrDefault(x => x.Nombre == "Ren");
            if (renPlayer) { LegendsAscend.Personajes.PersonajeJugable.Seleccionar(renPlayer); p = renPlayer.GetComponent<ProtagonistaTestLocomotion>(); }
            Player = p.transform;
            originalPlayerTag = Player.tag; Player.tag = "Player";
            foreach (var switcher in FindObjectsByType<LegendsAscend.Personajes.CambioPersonaje>(FindObjectsSortMode.None)) Pause(switcher);
            health = Player.GetComponentInChildren<Health>();
            HeroResources.Install(Player.gameObject,false);
            oldMinimum = health.MinimumHealth;
            controls = Player.GetComponent<StoryControls>();
            if (!controls) controls = StoryControls.Create(Player.gameObject, Camera.main ? Camera.main.GetComponent<ProtagonistaOrbitCamera>() : null);
            controls.UseDragonPower();
            PlayerControlWatchdog.Attach(Player.gameObject);
            ui = StoryUi.Create(); ui.transform.SetParent(transform);
            ui.UseGameplayMissionList();
            respawn = Player.GetComponent<PlayerRespawn>();
            if (!respawn) respawn = Player.gameObject.AddComponent<PlayerRespawn>();
            respawn.SetHealth(health); respawn.Respawned += OnRespawn;
            FindLocations(); FindCaptainSpot();
            foreach (var portal in FindObjectsByType<PortalMundo>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (portal != toIce && portal != toCity) Pause(portal);
            foreach (var s in FindObjectsByType<ZoneBeastSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Pause(s);
            var template = FindObjectsByType<ForestCreatureBrain>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(x => x.name.StartsWith("Plantilla_Criatura"));
            if (!template) { Debug.LogError("Historia v2: no existe plantilla de criatura común."); enabled = false; yield break; }
            var copy = Instantiate(template.gameObject, transform); copy.SetActive(false);
            // La plantilla de Asteria no navega. No registrar agentes en el origen sin suelo
            // ni reactivar el planificador compartido cuando cambia el bioma de la historia.
            ambientPlanner=template.Agent;
            var stub=new GameObject("Planificador_historia");
            stub.SetActive(false);
            var planner=stub.AddComponent<NavMeshAgent>();
            planner.transform.SetParent(transform); planner.enabled=false;
            stub.SetActive(true);
            planner.updatePosition = false; planner.updateRotation = false;
            copy.GetComponent<ForestCreatureBrain>().Agent = planner;
            beasts = DemoBeasts.Create(Player, copy, transform);
            beasts.CommonHealth = assets.ElfHealth; beasts.YetiHealth = assets.YetiHealth; beasts.MinotaurHealth = assets.MinotaurHealth;
            Health.AnyDamaged += OnStoryDamage;
            StartCoroutine(VoiceLoop());
            EnterMission(HistoriaProgress.Mission(Story), true);
        }
        public Vector3 CaveMouth => caveEntrance;
        public Vector3 GalleryStart => caveLanding;
        bool InStoneGallery => Player.position.y<caveEntrance.y-.9f && FlatDistance(Player.position,caveLanding)<145f &&
            Vector3.Dot(Player.position-caveEntrance,Vector3.ProjectOnPlane(caveLanding-caveEntrance,Vector3.up).normalized)>4f;
        void FindLocations()
        {
            foreach (var portal in FindObjectsByType<PortalMundo>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (portal.name == "Portal_a_Fuego") toFire=portal;
                if (portal.name == "Portal_a_Asteria" && HasAncestor(portal.transform,"Portales_Fuego")) fromFire=portal;
                if (portal.name == "Portal_a_Hielo") toIce = portal;
                if (portal.name == "Portal_a_Asteria" && HasAncestor(portal.transform, "Portales_Hielo")) toCity = portal;
            }
            if (!toIce || !toCity) throw new InvalidOperationException("No se encuentran los portales Asteria/Hielo.");
            cityPortal = toIce.transform.position; icePortal = toCity.transform.position;
            iceArrival = icePortal + Vector3.forward * 6f + Vector3.up * 0.15f;
            foreach (var passage in FindObjectsByType<AsteriaCavePassage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (passage.destinationContent && passage.IceRoute)
                { caveEntrance = passage.transform.position; caveLanding = passage.destination.position; }
            foreach (var c in FindObjectsByType<HieloCaveZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!HasAncestor(c.transform, "BiomaHielo")) continue;
                if (int.TryParse(c.name.Substring(c.name.LastIndexOf('_') + 1), out int id)) caves[id] = c;
            }
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!HasAncestor(t, "BiomaHielo")) continue;
                if (t.name.StartsWith("Salida_Cueva_") && int.TryParse(t.name.Substring(13), out int id)) mouths[id] = id==5 ? HieloCaveGate.ZoeEntrance : t.position;
                if(t.name.StartsWith("Corazon_Hielo_") && int.TryParse(t.name.Substring(14),out id))farEnds[id]=t.position;
                if (t.name.StartsWith("Llegada_Sala_") && int.TryParse(t.name.Substring(13), out id)) rooms[id] = t.position;
            }
        }
        static bool HasAncestor(Transform t, string name) { for (; t; t = t.parent) if (t.name == name) return true; return false; }
        void Pause(Behaviour b) { if (!paused.ContainsKey(b)) paused[b] = b.enabled; b.enabled = false; }
        bool Flag(string id) => Story.GetFlag("hist." + id);
        void Mark(string id) { Story.SetFlag("hist." + id, true); Persist(); }
        void Persist()
        {
            Story.SetCheckpoint("historia.v2", !Finished ? HistoriaProgress.Missions[Mission] : "hist.done");
            SaveService.Current.World.SetSafePosition("Asteria_Mundo", "hist.safe." + safeZone, safe, Player ? Player.eulerAngles.y : 0);
            if (!SaveService.Save()) { if (ui) ui.SetPrompt("No se pudo guardar. Consulta el registro de Unity."); }
        }
        void SafeAt(int zone, Vector3 point)
        {
            safeZone = zone; safe = point;
            SaveService.Current.World.SetSafePosition("Asteria_Mundo", "hist.safe." + zone, point, 0);
        }
        public void PlacePlayer(int zone, Vector3 point)
        {
            world.Mostrar(zone);
            PlayerRespawn.Place(Player, point, 0);
            var loco = Player.GetComponent<ProtagonistaTestLocomotion>();
            if (loco) { loco.StopClimbing(); loco.ResetAfterExternalAction(false); }
            var orbit = Camera.main ? Camera.main.GetComponent<ProtagonistaOrbitCamera>() : null;
            if (orbit) orbit.Set(point + orbit.followOffset, orbit.distance,
                Vector3.SignedAngle(orbit.frontDirection, -Player.forward, Vector3.up), 10f);
        }
        void OnRespawn() { world.Mostrar(safeZone); PlayerRespawn.Place(Player, safe, 0); }
        bool EquipFists(bool lightning)
        {
            var fists = Player.GetComponentInChildren<FistCombo.FistComboAttack>(true);
            if (!fists) return false;
            var path = lightning ? FistCombo.FistComboSettings.LightningResourcePath : FistCombo.FistComboSettings.ResourcePath;
            var style = Resources.Load<FistCombo.FistComboSettings>(path);
            return style && (fists.Settings == style || fists.UseSettings(style));
        }

        const StoryKeys AllLightning = StoryKeys.Throw | StoryKeys.Charge | StoryKeys.Flash;

        void ApplyKeys()
        {
            bool trained = Mission > 0 || Flag("practice.lightning");
            bool learning = Flag("practice.fist");
            EquipFists(trained || learning);
            StoryKeys skills = StoryKeys.Move | StoryKeys.Sword | StoryKeys.Combo;
            if (Mission > 0) skills |= StoryKeys.Ascension;
            if (Flag("practice.sword") || trained) skills |= AllLightning | StoryKeys.PowerSlash;
            else
            {
                if (Flag("practice.basic") || Flag("unlock.z")) skills |= StoryKeys.Throw;
                if (Flag("practice.z") || Flag("unlock.x")) skills |= StoryKeys.Charge;
                if (Flag("practice.x") || Flag("unlock.c")) skills |= StoryKeys.Flash;
                if (Flag("practice.c") || Flag("unlock.v")) skills |= StoryKeys.PowerSlash;
            }
            controls.Apply(skills);
            StoryKeys unlocked = trained ? AllLightning : StoryKeys.None;
            if (learning) unlocked |= StoryKeys.Throw;
            if (Flag("practice.bolt")) unlocked |= StoryKeys.Charge;
            if (Flag("practice.storm")) unlocked |= StoryKeys.Flash;
            controls.SetLightning(unlocked);
        }
        public bool HasDialogue => speaking || voices.Count>0;
        void Say(params string[] ids) { foreach (var id in ids) voices.Enqueue(id); }
        IEnumerator VoiceLoop()
        {
            while (true)
            {
                if (voices.Count == 0) { yield return null; continue; }
                string id = voices.Dequeue();
                speaking = true;
                if (QaFastVoices) { StoryVoice.PlayId(id); yield return null; }
                else yield return ui.BarkId(id);
                speaking = false;
            }
        }
        void Objective(string text, Vector3? at = null)
        {
            ui.SetObjective(text); objectiveTarget = at;
        }
        StoryActor Actor(string name, Vector3 point)
        {
            var actor=StoryActor.Create(name, Color.gray, point, 1.75f, transform, assets.Cast);
            if(name=="Zoe" && actor.transform.Find("Modelo") is Transform model)
            {
                // El modelo de prueba trae escala 1,7 y su propio paseo de demostración.
                model.localScale=Vector3.one;
                var visual=model.GetComponentInChildren<Animator>(true);
                if(visual)visual.transform.localScale=Vector3.one*Personajes.PersonajeJugable.EscalaZoe;
                if(model.TryGetComponent<Characters.PaseoDemo>(out var walk))walk.enabled=false;
            }
            // La superficie navegable puede quedar por encima del suelo visible.
            if(name=="Ren" || name=="Zoe")actor.PlaceExact(Ground(actor.transform.position,0f));
            return actor;
        }
        void CaptainAt(Vector3 point)
        {
            if (!captain) captain = Actor("Capitán", point); else { captain.gameObject.SetActive(true); captain.Place(point); }
        }
        Vector3 PortalFront => Vector3.ProjectOnPlane(toIce.transform.forward,Vector3.up).normalized;
        void WelcomeAtPortal()
        {
            // Plataforma de 10 m. El centro queda despejado para entrar o volver por el portal.
            var front=PortalFront;
            var right=Vector3.Cross(Vector3.up,front);
            var arrival=cityPortal+front*3.5f;
            if(soldiers.Count==0)
                foreach(string n in new[]{"Kota","Shin","Tomo"})soldiers.Add(Actor(n,arrival));
            for(int i=0;i<soldiers.Count;i++)
            {
                var actor=soldiers[i];
                actor.gameObject.SetActive(true);
                var spot=arrival+right*(i==0?-2.2f:i==1?1.55f:3.25f);
                if(i!=1)spot-=front*.65f;
                actor.PlaceExact(spot);
                actor.Face(caveLanding);
            }
        }
        void SoldiersAt(Vector3 point)
        {
            if (soldiers.Count == 0) foreach (string n in new[] { "Kota", "Shin", "Tomo" }) soldiers.Add(Actor(n, point));
            for (int i = 0; i < soldiers.Count; i++) { soldiers[i].gameObject.SetActive(true); soldiers[i].Place(point + new Vector3((i - 1) * 2, 0, 2)); }
        }
        readonly List<Coroutine> leaving = new List<Coroutine>();
        void HideTeam()
        {
            // Corta la salida de la cueva: el equipo no debe seguir caminando en el acto de Zoe.
            foreach (var r in leaving) if (r != null) StopCoroutine(r);
            leaving.Clear();
            if (captain) { captain.StopAllCoroutines(); captain.gameObject.SetActive(false); }
            foreach (var s in soldiers) if (s) s.StopAllCoroutines();
             foreach (var s in soldiers) if (s) s.gameObject.SetActive(false); }
        void EnterMission(int index, bool loading = false)
        {
            EndPractice();
            missionVersion++;
            if (missionRoutine != null)
            {
                StopCoroutine(missionRoutine);
                if (awakening) { awakening.enabled = false; Destroy(awakening); awakening = null; }
            }
            StopFire();
            if(index<HistoriaProgress.Missions.Length && ambientPlanner)Pause(ambientPlanner);
            rescueCount=0;
            Mission = index; busy = false; finalBattle = false; health.MinimumHealth = oldMinimum;
            ClearEnemies(); HideTeam(); if (zoe) zoe.gameObject.SetActive(false); if (ren) ren.gameObject.SetActive(false);
            ResetRescue(index);
            ApplyKeys(); ui.SetPrompt("");
            StandCaptain();
            if (index == 0)
            {
                Phase = "despertar";
                var tree = GameObject.Find(opening.TreeName);
                var origin = tree ? tree.transform.position : opening.TreeFallback;
                var side = Vector3.ProjectOnPlane(opening.RestSide, Vector3.up).normalized;
                float radius = 1.06f;
                foreach (var hit in Physics.RaycastAll(origin + side * 5f + Vector3.up, -side, 5f, ~0, QueryTriggerInteraction.Ignore))
                    if (tree && hit.transform.IsChildOf(tree.transform)) radius = 5f - hit.distance;
                var body = Player.GetComponent<CharacterController>();
                float gap = Mathf.Max(0.23f, body ? body.radius * Player.lossyScale.x : 0f) + opening.TrunkGap;
                var point = Ground(origin + side * (radius + gap));
                if (Flag("practice.arrived")) point = Yard + Vector3.back * 3;
                SafeAt(0, point); PlacePlayer(0, point);
                Player.rotation = Quaternion.LookRotation(side);
                var orbit = controls.OrbitCamera;
                if (orbit) orbit.Set(Player.position + orbit.followOffset, orbit.distance,
                    Vector3.SignedAngle(orbit.frontDirection, Quaternion.AngleAxis(74f, Vector3.up) * side, Vector3.up), 10f);
                Objective("Ir al pueblo", Yard);
                missionRoutine = StartCoroutine(WakeThenTutorial());
            }
            else if (index == 1)
            {
                Phase = "cueva"; SafeAt(0, Flag("practice.sword") ? Yard + Vector3.back * 3 : captainSpot + captainFacing * 2.5f);
                if (Flag("practice.sword")) WatchPractice();
                if (loading) PlacePlayer(0, safe);
                missionRoutine = StartCoroutine(ToCave());
            }
            else if (index == 2)
            {
                if(Flag("practice.sword"))WatchPractice();
                Phase = "portal"; SafeAt(0, cityPortal + PortalFront * 4);
                if (loading) PlacePlayer(0, safe);
                WelcomeAtPortal();
                foreach (var soldier in soldiers) soldier.Face(Player.position);
                if (!Flag("portal.greeting")) { Say("VO_PortalLlegada"); Mark("portal.greeting"); }
                Objective("Presiona la tecla E para cruzar el portal con tu equipo", cityPortal);
            }
            else if (index == 3)
            {
                Phase = "hielo"; SafeAt(1, iceArrival); PlacePlayer(1, safe);
                if (!Flag("ice.arrived")) { Say("REN_25", "VO_PortalBuscar"); Mark("ice.arrived"); }
                if(Flag("zoe.found")&&!Flag("zoe.sent")){
                    if(Flag("team.carry"))CollectZoe();
                    else if(Flag("zoe.waiting"))PutDown(Ground(icePortal+Vector3.right*2));
                    else Carry(Player);
                }
                iceReadyAt = -1f;
                teamNoticeUntil = 0;
                teamNotice = "";
                ambientAt=Time.time+IceInterval;
                teamKills=CountCleared("team.elf.",10);
                guardKills=CountCleared("zoe.elf.",5);
                nextPair=0;lowerSpawn=null;
            }
            else if (index == 4)
            {
                lastPatrol=0;
                Phase = Flag("rescue.boss") ? "regreso" : Flag("rescue.ice") ? "rescate" : "casa";
                if (Flag("rescue.ice"))
                {
                    SafeAt(1, Flag("rescue.ren") && !Flag("rescue.boss") ? RescueArena : iceArrival); PlacePlayer(1, safe);
                    if (Flag("rescue.ren") && !Flag("rescue.boss")) JoinRen(WoundedRen,true);
                    else if (Flag("rescue.boss"))
                    {
                        if(!Flag("fire.returnZoe") && Player!=renRoot)ChangeHero(false);
                        ren=Actor(Player==zoeRoot?"Ren":"Zoe",safe+Vector3.right*2);
                    }
                }
                else
                {
                    SafeAt(0, captainSpot + captainFacing * 2f); PlacePlayer(0, safe);
                    missionRoutine=StartCoroutine(WakeInBed());
                    Say("CAP_30", "ZOE_03", "CAP_31", "ZOE_04", "CAP_32", "ZOE_05", "CAP_33", "VO_Zoe7");
                }
                if(!busy)controls.Unlock(StoryKeys.All);
            }
            else if(index==5)BeginFire(loading);
            else
            {
                Phase = "terminado"; Story.SetFlag("hist.done", true);
                FreePlay(loading);
            }
            Persist();
        }
        void CompleteMission()
        {
            Story.SetFlag(HistoriaProgress.Missions[Mission], true);
            EnterMission(Mission + 1);
        }
        IEnumerator SoldierLeaves(StoryActor actor)
        {
            yield return new WaitForSeconds(3);
            yield return Walk(actor, opening.CityGate, 6, false);
            yield return Walk(actor, opening.TownCenter, 6, false);
            if (actor) Destroy(actor.gameObject);
        }
        IEnumerator WakeThenTutorial()
        {
            if (!Flag("awake"))
            {
                if (!awakening) awakening = gameObject.AddComponent<HistoriaAwakening>();
                yield return awakening.Play(Player, controls);
                if (awakening) { Destroy(awakening); awakening = null; }
                ApplyKeys();
                Mark("awake");
            }
            Phase = "tutorial";
            yield return Tutorial();
        }
        IEnumerator Walk(StoryActor actor, Vector3 target, float speed, bool wait)
        {
            int version = missionVersion;
            // Por tramos cortos: se detiene al superar 15 m y no cruza el interior de edificios con una línea larga.
            var path = new NavMeshPath();
            Vector3[] corners = NavMesh.CalculatePath(actor.transform.position, StoryActor.Snap(target, 8), NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete
                ? path.corners : new[] { target };
            foreach (var corner in corners)
                while (actor && version == missionVersion && FlatDistance(actor.transform.position, corner) > 0.4f)
                {
                    if (wait && Vector3.Distance(Player.position, actor.transform.position) > 15) { yield return null; continue; }
                    // Misma velocidad que Ren (caminar o correr); nunca más lento que su paso al caminar.
                    StepOnGround(actor, corner, wait ? PlayerSpeed() : speed);
                    yield return null;
                }
        }
        float PlayerSpeed()
        {
            var loco = Player ? Player.GetComponent<ProtagonistaTestLocomotion>() : null;
            if (!loco) return assets.EscortSpeed;
            return Mathf.Max(loco.walkSpeed, loco.HorizontalVelocity.magnitude);
        }
        /// <summary>Avance horizontal y altura tomada del suelo real: el actor no atraviesa el terreno.</summary>
        static void StepOnGround(StoryActor actor, Vector3 corner, float speed)
        {
            Vector3 pos = actor.transform.position;
            Vector3 flat = Vector3.MoveTowards(new Vector3(pos.x, 0, pos.z), new Vector3(corner.x, 0, corner.z), speed * Time.deltaTime);
            Vector3 next = Ground(new Vector3(flat.x, pos.y, flat.z), actor.DisplayName=="Ren" || actor.DisplayName=="Zoe" ? 0f : .08f);
            // Sin suelo bajo el siguiente paso (borde o hueco): mantiene la altura antes que hundirse.
            if (next.y < pos.y - 1.5f && !HasGround(next)) next.y = pos.y;
            actor.transform.position = next;
            actor.Face(corner);
        }
        static bool HasGround(Vector3 p) => Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore);
        static float FlatDistance(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }
        IEnumerator ToCave()
        {
            WelcomeAtPortal();
            Phase = "cueva.camino";
            Objective("Rescata a Zoe — ve a la cueva del portal de Hielo",caveEntrance);
            while(FlatDistance(Player.position,caveEntrance)>64 && !InStoneGallery) yield return null;
            // La patrulla espera en terreno exterior, antes de la rampa.
            var approach=Vector3.ProjectOnPlane(caveEntrance-caveLanding,Vector3.up).normalized;
            for(int wave=1;wave<=2;wave++)
            {
                string id="ambush"+wave;
                if(Flag(id))continue;
                Phase=id;
                var point=caveEntrance+approach*(wave==1?16f:7f);
                Objective("Derrota a los elfos fuera de la cueva",point);
                while(!Flag(id))
                {
                    if(FlatDistance(Player.position,caveEntrance)<75)
                    {
                        CheckElves(id,point);
                        if(Alive(id)==0)SpawnGroup(id,DemoBeasts.Kind.Common,2,point);
                    }
                    yield return null;
                }
            }
            Phase="cueva.descenso";Objective("Desciende por la galería de piedra",caveLanding);
            while(!InStoneGallery)yield return null;
            Phase = "cueva.portal"; Objective("Reúnete con tu equipo en el portal", cityPortal);
            while (FlatDistance(Player.position, cityPortal) > 12f) yield return null;
            CompleteMission();
        }
        Vector3 captainSpot, captainFacing = Vector3.forward;
        /// <summary>Interior de la mansión: punto central sobre el suelo y orientación hacia la puerta.</summary>
        void FindCaptainSpot()
        {
            mansionDoor=FindObjectsByType<World.AsteriaGate>(FindObjectsInactive.Include)
                .FirstOrDefault(g=>g.name=="Puerta_Mansion");
            if(mansionDoor && !mansionDoor.TryGetComponent<PracticeGlow>(out _))
                mansionDoor.gameObject.AddComponent<PracticeGlow>();
            var interior = GameObject.Find("Mansion/Interior");
            var mansion = GameObject.Find("Mansion");
            Transform root = interior ? interior.transform : mansion ? mansion.transform : null;
            if (!root) { captainSpot = Ground(opening.TownCenter); Debug.LogWarning("Historia v2: no hay Mansion/Interior; capitán en la plaza."); return; }
            var rs = root.GetComponentsInChildren<Renderer>(true);
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(root.position, Vector3.one);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            captainSpot = Ground(new Vector3(b.center.x, b.min.y + 0.6f, b.center.z));
            captainSpot.y=PracticeFloor(captainSpot);
            Vector3 toPlaza = opening.TownCenter - captainSpot; toPlaza.y = 0;
            captainFacing = toPlaza.sqrMagnitude > 0.01f ? toPlaza.normalized : Vector3.forward;
        }
        void StandCaptain()
        {
            CaptainAt(captainSpot);
            captain.StopAllCoroutines();
            // Sin ajuste a NavMesh: dentro de la mansión podría moverlo a la calle.
            captain.PlaceExact(captainSpot);
            captain.Face(captainSpot + captainFacing);
        }
        void Update()
        {
            if (defeatActive || !Player || !beasts || Awakening || Personajes.RuedaPersonajes.Abierta) return;
            if(Finished){ReturnChoice();return;}
            enemies.RemoveAll(h => !h);
            for(int i=enemies.Count-1;i>=0;i--){
                var enemy=enemies[i];
                if(Mission!=5 && !finalBattle && enemy && enemy.IsAlive && (enemy.transform.position-Player.position).sqrMagnitude>10000)
                    RetireEnemy(enemy);
            }
            // Mantener destinos del mundo y habilitar la travesía según la etapa.
            toIce.enabled = Mission == 2 || Mission == 4;
            toCity.enabled = Mission == 4 && Flag("rescue.boss") && Flag("ice.lit");
            if(toFire)toFire.enabled=Mission==5 && Flag("fire.brief") && !Flag("fire.enter");
            if(fromFire)fromFire.enabled=Mission==5 && Flag("fire.won") && !busy;
            if (Time.time >= allyAt) { allyAt = Time.time + assets.AllyInterval; AlliesAttack(); }
            if (Time.time >= followAt)
            {
                followAt = Time.time + 0.4f;
                // La prisionera va en brazos hasta la entrega.
                Follow(ren, (Mission == 4 && Flag("rescue.boss")) || (Mission==5 && Flag("fire.won")));
            }
            if (Mission == 2 && world.Actual == 1 && !world.Viajando && !busy) StartCoroutine(IceEntry());
            else if (Mission == 3 && world.Actual == 1 && !busy) IceUpdate();
            else if (Mission == 4 && !busy) RescueUpdate();
            else if (Mission == 5 && !busy) FireUpdate();
        }
        bool Near(Vector3 p, float radius) => Vector3.Distance(Player.position, p) <= radius;
        IEnumerator IceEntry()
        {
            busy = inAmbush = true;
            Phase = "emboscada.hielo";
            HideTeam(); Objective(""); ui.SetPrompt("");
            ui.SetFade(Color.black, 1);
            StoryVoice.Stop();
            var set = new GameObject("Emboscada · Hielo");
            set.transform.SetParent(transform, false);
            var shot = set.AddComponent<IceAmbush>();
            try
            {
                yield return shot.Play(Player, controls, assets, Ground(iceArrival));
            }
            finally
            {
                if (set) { set.SetActive(false); Destroy(set); }
                inAmbush = false;
            }
            CompleteMission();
            for(float t=0;t<.82f;t+=Time.deltaTime)
            {
                ui.SetFade(Color.black,1-Mathf.SmoothStep(0,1,t/.82f));
                yield return null;
            }
            ui.SetFade(Color.black,0);
        }
        float iceReadyAt, teamNoticeUntil;
        string teamNotice;
        void TeamNotice(string message)
        {
            teamNotice=message;
            teamNoticeUntil=Time.time+3.5f;
        }
        const float IceInterval=30f;
        void RetireGroup(string id)
        {
            for(int i=enemies.Count-1;i>=0;i--)
            {
                var enemy=enemies[i];
                if(enemy && encounters.TryGetValue(enemy,out var group) && group==id)RetireEnemy(enemy);
            }
        }
        int teamKills,guardKills,lastStandKills;
        float nextPair,replaceAt;
        Vector3? lowerSpawn;
        int CountCleared(string prefix,int total)
        {
            int n=0;
            while(n<total && Flag(prefix+(n+1)))n++;
            return n;
        }
        internal Vector3 RescueSite(int id)
        {
            var far=farEnds[id];
            return Ground(far+Vector3.ProjectOnPlane(rooms[id]-far,Vector3.up).normalized*4,0);
        }
        internal Vector3 LowerCamp()
        {
            if(lowerSpawn.HasValue)return lowerSpawn.Value;
            var start=rooms[3];
            var axis=Vector3.ProjectOnPlane(farEnds[3]-start,Vector3.up).normalized;
            var side=Vector3.Cross(Vector3.up,axis);
            var middle=Vector3.Lerp(start,farEnds[3],.46f);
            middle.y=start.y-9.2f;
            EnsureNavigation(middle);
            for(int i=0;i<9;i++)
            {
                var p=middle+axis*((i%3-1)*7)+side*((i/3-1)*7);
                if(!NavMesh.SamplePosition(p,out var nav,4f,NavMesh.AllAreas) || nav.position.y>start.y-5)continue;
                lowerSpawn=nav.position;return nav.position;
            }
            return Ground(middle);
        }
        float nextElfCheck;
        readonly Dictionary<Health,(Vector3 position,float since)> elfWatch=new();
        void CheckElves(string group,Vector3 camp)
        {
            if(Time.time<nextElfCheck)return;
            nextElfCheck=Time.time+1;
            for(int i=enemies.Count-1;i>=0;i--)
            {
                var hp=enemies[i];
                if(!hp || !hp.IsAlive || !encounters.TryGetValue(hp,out var tag) || tag!=group)continue;
                var p=hp.transform.position;
                var lost=!hp.gameObject.activeInHierarchy || p.y<camp.y-6 || FlatDistance(p,camp)>48;
                if(!lost && (!elfWatch.TryGetValue(hp,out var prev) || (p-prev.position).sqrMagnitude>1 ||
                    !Near(camp,30) || Near(p,3.5f)))
                {
                    elfWatch[hp]=(p,Time.time);
                    continue;
                }
                if(!lost && Time.time-elfWatch[hp].since<8)continue;
                RetireEnemy(hp);
                SpawnGroup(group,DemoBeasts.Kind.Common,1,camp+Vector3.forward*2);
                nextPair=Time.time+.5f;
            }
        }
        void ElfPair(string group,int remaining,Vector3 point)
        {
            if(remaining<=0 || !health.IsAlive)return;
            CheckElves(group,point);
            if(Time.time<nextPair || Alive(group)>0)return;
            SpawnGroup(group,DemoBeasts.Kind.Common,Mathf.Min(2,remaining),point);
            nextPair=Time.time+1.1f;
        }
        void IceUpdate()
        {
            if (finalBattle)
            {
                Phase = "cinco_yetis";
                if(health.CurrentHealth<=1f)
                {
                    if(!speaking && voices.Count==0)StartCoroutine(Defeat());
                    return;
                }
                if(Time.time>=replaceAt && Alive("final")<5)
                {
                    var offset=Quaternion.Euler(0,137f*lastStandKills,0)*Vector3.forward*14;
                    SpawnGroup("final",DemoBeasts.Kind.Yeti,1,Ground(Player.position+offset));
                    replaceAt=Time.time+.35f;
                }
                return;
            }
            if(iceReadyAt<0)
            {
                if(HasDialogue)return;
                iceReadyAt=Time.time+3;
                if(!Flag("map.ice") && !Flag("elf.first"))ambientAt=iceReadyAt;
            }
            if(!Flag("map.ice") && !Flag("elf.first"))
            {
                Objective("Encuentra a tu equipo y a Zoe en las dos cuevas con ?");
                ui.SetPrompt("» Presiona la tecla I, elige Hielo y marca un signo ? con clic «");
                if(!UI.RuedaMapas.Guided(1,false) || UI.RuedaMapas.Abierta)return;
                Mark("map.ice");ui.SetPrompt("");
            }
            if(Time.time<iceReadyAt || UI.RuedaMapas.Abierta)return;
            int explored = 0;
            foreach (var pair in caves)
            {
                if (HieloCaveZone.Current == pair.Value && !Flag("cave." + pair.Key)) Mark("cave." + pair.Key);
                if (Flag("cave." + pair.Key)) explored++;
            }
            var interior=HieloCaveZone.Current;
            bool inZoe=caves.TryGetValue(5,out var zc) && interior==zc;
            bool inTeam=caves.TryGetValue(3,out var tc) && interior==tc;
            bool atTeam=inTeam && Near(rooms[3],100);
            if(!inTeam)ui.SetPrompt("");
            if(interior || carrying || Flag("team.carry"))
            {
                if(Alive("ambient")>0)RetireGroup("ambient");
                ambientAt=Time.time+IceInterval;
            }
            else if(Time.time>=ambientAt)
            {
                ambientAt=Time.time+IceInterval;
                if(Alive("ambient")==0)SpawnGroup("ambient",DemoBeasts.Kind.Common,2,Player.position+Player.forward*12);
            }
            if(!inZoe)
            {
                if(Alive("guards")>0)RetireGroup("guards");
                if(Alive("zoe")>0)RetireGroup("zoe");
            }
            if(!inTeam && Alive("team")>0)RetireGroup("team");
            if(inZoe && !Flag("zoe.found"))
            {
                Prison(true);
                if(!Flag("cage.guard") && !Flag("cage.open"))
                {
                    Vector3 site=cage.transform.position;
                    if(Near(site,32))
                    {
                        Vector3 approach=Vector3.ProjectOnPlane(rooms[5]-site,Vector3.up).normalized;
                        if(!Flag("zoe.yeti") && Alive("zoe")==0)
                            SpawnGroup("zoe",DemoBeasts.Kind.Yeti,1,site+approach*3);
                        ElfPair("guards",5-guardKills,site+approach*2);
                    }
                }
            }
            bool escort=Flag("team.met") || Flag("team.20");
            if(atTeam && !escort && !Flag("team.out") && !Flag("team.done"))
            {
                var site=RescueSite(3);
                if(soldiers.Count==0 || !soldiers[0].gameObject.activeSelf)SoldiersAt(site);
                if(teamKills<10)
                {
                    Phase="equipo.elfos";
                    var camp=LowerCamp();
                    ElfPair("team",10-teamKills,camp);
                    var enemy=enemies.FirstOrDefault(x=>x && x.IsAlive && encounters.TryGetValue(x,out var group) && group=="team");
                    Objective($"Baja al fondo de la cueva\nDerrota a 10 elfos · {teamKills}/10",enemy?enemy.transform.position:camp);
                    return;
                }
                if(!Near(site,6))
                {
                    Phase="equipo.reunion";
                    Objective("Cruza al otro extremo de la cueva y reúne a tu equipo",site);
                    return;
                }
                Mark("team.met");escort=true;
                TeamNotice("¡Equipo reunido! Sal de la cueva con tus compañeros");
            }
            if(!inTeam && !escort && soldiers.Count>0 && soldiers[0].gameObject.activeSelf)HideTeam();
            if(inTeam)ui.SetPrompt(escort && !Flag("team.out") && Time.time<teamNoticeUntil ? teamNotice : "");
            if (escort && !Flag("team.out") && inTeam)
            {
                Phase = "equipo.salida";
                if (soldiers.Count == 0 || !soldiers[0].gameObject.activeSelf) SoldiersAt(Player.position + Vector3.forward * 3);
                foreach (var s in soldiers) Follow(s, true);
            }
            if (escort && !Flag("team.out") && !inTeam && Near(mouths[3], 25))
            {
                Mark("team.out"); Say("REN_29");
                TeamNotice("¡Derrota al yeti que bloquea la salida!");
                StartCoroutine(TeamLeaves());
            }
            if (Flag("team.out") && !Flag("team.done") && Alive("exit") == 0 && Near(mouths[3], 45))
                SpawnGroup("exit", DemoBeasts.Kind.Yeti, 1, Ground(mouths[3] + Vector3.forward * 8));
            ArriveAtPortal();
            if (HistoriaProgress.FinalReady(Story, Near(icePortal, 10))) { StartFinal(); return; }
            if(Flag("team.out") && !Flag("team.done") && Near(mouths[3],45) && Time.time<teamNoticeUntil)
                ui.SetPrompt(teamNotice);
            string a = Flag("team.done") ? "Equipo rescatado" :
                Flag("team.out") ? "Derrota al yeti de la salida" :
                escort ? "Sal de la cueva con tu equipo" : "Encuentra a tu equipo";
            string b = Flag("zoe.sent") ? "Zoe está a salvo" : Flag("zoe.waiting") ? "Zoe espera junto al portal" :
                Flag("zoe.found") ? "Lleva a Zoe al portal" : Flag("cage.open") ? "Recoge a Zoe (E)" :
                Flag("cage.guard") ? "Golpea la jaula de hielo" : inZoe ? $"Al fondo · Elfos {guardKills}/5 · Yeti {(Flag("zoe.yeti")?1:0)}/1" : "Encuentra a Zoe";
            Vector3 goal = Flag("team.done") || (!Flag("zoe.found") &&
                (Player.position-mouths[5]).sqrMagnitude < (Player.position-mouths[3]).sqrMagnitude) ? mouths[5] : mouths[3];
            if (inZoe && !Flag("zoe.found")) goal = rooms[5];
            if(Flag("zoe.waiting")&&!Flag("team.done"))goal=mouths[3];
            if (inTeam && !escort) goal = farEnds[3];
            if(inZoe&&!Flag("zoe.found")&&captive)goal=captive.transform.position;
            if (Flag("zoe.found") && (!Flag("zoe.waiting")||Flag("team.done"))) goal = icePortal;
            else if (escort && !Flag("team.out")) goal = mouths[3];
            else if (Flag("team.out") && !Flag("team.done")) goal = mouths[3];
            else if (Flag("team.done") && Flag("zoe.sent")) goal = icePortal;
            Objective(a + "\n" + b + $" · Cuevas exploradas: {explored}/5", goal);
        }
        IEnumerator TeamLeaves()
        {
            SoldiersAt(mouths[3]);
            var list = new List<StoryActor>(soldiers);
            foreach (var a in list) { a.Place(mouths[3]); leaving.Add(StartCoroutine(Leave(a, icePortal))); }
            yield return null;
        }
        IEnumerator Leave(StoryActor actor, Vector3 to)
        {
            int version = missionVersion;
            yield return Walk(actor, to, 5, false);
            if (actor && version == missionVersion) actor.gameObject.SetActive(false);
        }
        void StartFinal()
        {
            finalBattle = true; Phase = "cinco_yetis";
            health.MinimumHealth=1;
            lastStandKills=0;replaceAt=Time.time+.5f;
            RetireGroup("ambient");
            Objective("Protege la retirada · Resiste todo lo que puedas");
            if(!Flag("zoe.sent")){Say("REN_30","ZOE_02","REN_31","VO_Ren8");Mark("zoe.sent");StartCoroutine(Evacuate());}
            SpawnGroup("final", DemoBeasts.Kind.Yeti, 5, Ground(iceArrival + Vector3.forward*9));

        }
        IEnumerator Defeat()
        {
            busy=true;
            respawn.enabled=false;
            health.MinimumHealth=0;
            health.StoryDefeat(new DamageRequest(null,0,"Historia.Sacrificio",health.MaximumHealth*3,Player.position));
            Story.SetFlag("hist.ren.fell",true);
            yield return new WaitForSeconds(.85f);
            yield return ui.Fade(Color.black,1,.55f);
            CompleteMission(); ui.SetFade(Color.black, 0);
        }
        // La primera posición es el objetivo más cercano. Las otras dos se muestran en el radar.
        internal readonly Vector3[] RescuePoints=new Vector3[3];
        int rescueCount;
        internal string RescueLabel {get;private set;}
        internal int RescueCount => Mission==4 && world && world.Actual==1 && !world.Viajando &&
            !busy && !defeatActive && Player && !Personajes.RuedaPersonajes.Abierta ? rescueCount : 0;

        Vector3 TrackRescue(string label,Vector3 point,string group=null)
        {
            RescueLabel=label;
            rescueCount=0;
            float nearest=float.PositiveInfinity;
            if(group!=null)
                foreach(var enemy in enemies)
                {
                    if(!enemy || !enemy.IsAlive || !encounters.TryGetValue(enemy,out var id) || id!=group)continue;
                    var at=enemy.transform.position;
                    float distance=(Player.position-at).sqrMagnitude;
                    if(distance<nearest)
                    {
                        if(rescueCount>0)RescuePoints[rescueCount]=RescuePoints[0];
                        RescuePoints[0]=at;
                        nearest=distance;
                    }
                    else RescuePoints[rescueCount]=at;
                    if(++rescueCount==RescuePoints.Length)break;
                }
            if(rescueCount==0)
            {
                RescuePoints[0]=point;
                rescueCount=1;
            }
            return RescuePoints[0];
        }

        internal static readonly string[] IceFlames={"","hielo.cueva.1.llama","hielo.cueva.2.llama","hielo.cueva.3.llama","hielo.cueva.4.llama","hielo.cueva.5.llama"};
        int lastPatrol;
        void IceFlameMission()
        {
            Phase="rescate.llamas";
            ReturnChoice();
            int complete=0,nearest=0;
            float distance=float.MaxValue;
            bool inside=false;
            var slot=SaveService.Current.World;
            for(int i=1;i<=5;i++)
            {
                if(slot.IsCollected(IceFlames[i])){complete++;continue;}
                if(caves[i]==HieloCaveZone.Current){nearest=i;inside=true;distance=0;continue;}
                float d=FlatDistance(mouths[i],Player.position);
                if(d<distance){nearest=i;distance=d;}
            }
            if(complete==5)
            {
                Mark("ice.lit");Say("VO_ZoeRegreso");
                ui.SetPrompt("");RetireGroup("patrol");return;
            }
            var point=inside?farEnds[nearest]:mouths[nearest];
            if(!HieloCaveZone.Current && distance<48 && lastPatrol!=nearest && health.IsAlive)
            {
                lastPatrol=nearest;
                RetireGroup("patrol");
                var approach=Vector3.ProjectOnPlane(mouths[nearest]-rooms[nearest],Vector3.up).normalized;
                SpawnGroup("patrol",DemoBeasts.Kind.Common,2,point+approach*22);
                SpawnGroup("patrol",DemoBeasts.Kind.Yeti,1,point+approach*30);
            }
            if(HieloCaveZone.Current && Alive("patrol")>0)RetireGroup("patrol");
            Objective($"Enciende las cinco llamas de Hielo · {complete}/5\nAlt para cambiar · Enemigos opcionales",
                TrackRescue(inside?"LLAMA":"CUEVA",point));
        }
        void RescueUpdate()
        {
            if (world.Actual == 0 && Flag("rescue.boss") && Flag("ice.lit") && !world.Viajando) { Story.SetFlag("hist.fire.returnZoe", Player==zoeRoot); CompleteMission(); return; }
            if (world.Actual == 0) { Objective("Zoe — Rescata a Ren · Presiona la tecla E para cruzar el portal de Hielo", cityPortal); return; }
            if (world.Actual != 1 || world.Viajando) return;
            HideTeam();
            if (!Flag("rescue.ice")) { Mark("rescue.ice"); SafeAt(1, iceArrival); Persist(); Say("VO_ZoeHielo"); }
            Vector3 arena = Ground(RescueArena);
            if (!Flag("rescue.yetis"))
            {
                Phase = "rescate.tres_yetis";
                int remaining=Alive("rescue");
                // Preparar la manada antes de que el primer proyectil pueda alcanzarla.
                if (remaining==0 && Near(arena,Personajes.ZoeMagic.ProjectileRange+7f))
                {
                    SpawnGroup("rescue",DemoBeasts.Kind.Yeti,3,arena);
                    remaining=Alive("rescue");
                }
                if(remaining==0)
                    Objective("Cruza las montañas al norte · Busca el ? en el mapa con la tecla I",TrackRescue("ZONA DE YETIS",arena));
                else
                    Objective(remaining==3?"Derrota a los yetis · 0/3":remaining==2?"Derrota a los yetis · 1/3":"Derrota a los yetis · 2/3",
                        TrackRescue("YETI",arena,"rescue"));
            }
            else if (!Flag("rescue.ren"))
            {
                Phase = "rescate.ren";
                if (!ren || !ren.gameObject.activeSelf)
                {
                    PoseWoundedRen();
                }
                Objective("Acércate a Ren para curarlo",TrackRescue("REN",ren.transform.position));
                if (Near(ren.transform.position, 6)) {
                    busy=true;
                    missionRoutine=StartCoroutine(HealRen());
                }
            }
            else if (!Flag("rescue.boss"))
            {
                Phase = "rescate.minotauro";
                if(!health.IsAlive && together)
                {
                    if(!health.Companion || !health.Companion.IsAlive){OfferRespawn(respawn);return;}
                    ChangeHero(Player==renRoot,true);
                    ApplyKeys();
                }
                SwitchPartner();
                if (Alive("boss") == 0 && Near(arena, 40)) SpawnGroup("boss", DemoBeasts.Kind.Minotaur, 1, arena + Vector3.right * 10);
                Objective(health.Companion && health.Companion.IsAlive ? "Derrota al Minotauro · Alt para cambiar de héroe" :
                    "Derrota al Minotauro · Solo quedas tú",TrackRescue("MINOTAURO",arena,"boss"));
            }
            else if(!Flag("ice.lit"))IceFlameMission();
            else { Phase = "regreso"; ReturnChoice(); Objective("Vuelve a Asteria · Alt para elegir héroe · E para cruzar",TrackRescue("PORTAL",icePortal)); }
        }
        Vector3 EscortPosition => Player.position + Player.right * 1.7f - Player.forward * .65f;
        void Follow(StoryActor actor, bool follow)
        {
            if (!follow || !actor || !actor.gameObject.activeInHierarchy) return;
            float d = Vector3.Distance(Player.position, actor.transform.position);
            if (d > 25) { actor.StopAllCoroutines(); actor.PlaceExact(Ground(StoryActor.Snap(EscortPosition),0f)); }
            else if (d > 3) { actor.StopAllCoroutines(); actor.StartCoroutine(FollowStep(actor, EscortPosition)); }
        }
        IEnumerator FollowStep(StoryActor actor, Vector3 to)
        {
            for (float t = 0; t < 0.45f && actor && FlatDistance(actor.transform.position, to) > 0.3f; t += Time.deltaTime)
            { StepOnGround(actor, to, Mathf.Max(PlayerSpeed(), 3f)); yield return null; }
        }
        public int Alive(string group) => enemies.Count(h => h && h.IsAlive && encounters.TryGetValue(h, out var g) && g == group);
        void EnsureNavigation(Vector3 point)
        {
            if (NavMesh.SamplePosition(point, out _, 3, NavMesh.AllAreas)) return;
            if (navcentres.Any(p => Vector3.Distance(p, point) < 25)) return;
            var bounds = new Bounds(point, new Vector3(90, 50, 90));
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(s => s.component && s.component.GetComponentInParent<CharacterController>());
            var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources, bounds, Vector3.zero, Quaternion.identity);
            if (data) { navmeshes.Add(NavMesh.AddNavMeshData(data)); navcentres.Add(point); }
        }
        static Vector3 Ground(Vector3 p, float clearance = .08f)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 8, Vector3.down, 35, ~0, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity; Vector3 result = p;
            foreach (var h in hits)
            {
                if (h.normal.y < 0.55f || h.collider.GetComponentInParent<CharacterController>() || h.collider.GetComponentInParent<StoryActor>() || h.collider.GetComponentInParent<Health>()) continue;
                float diff = Mathf.Abs(h.point.y - p.y);
                if (diff < best) { best = diff; result = h.point + Vector3.up * clearance; }
            }
            return result;
        }
        void ActivateCave(int id)
        {
            if (!caves.TryGetValue(id, out var cave)) return;
            var content = cave.transform.Find("Contenido");
            if (content) content.gameObject.SetActive(true);
            Physics.SyncTransforms();
        }
        void SpawnGroup(string id, DemoBeasts.Kind kind, int count, Vector3 point)
        {
            if (world.Actual == 1 && HieloCaveZone.Current)
                foreach (var pair in caves) if (pair.Value == HieloCaveZone.Current) ActivateCave(pair.Key);
            point = Ground(point); EnsureNavigation(point);
            for (int i = 0; i < count; i++)
            {
                var at = Ground(point + new Vector3((i % 3 - 1) * 3, 0, i / 3 * 3));
                // Nunca crea un planificador sobre vacío: usa el suelo navegable local recién construido.
                if (NavMesh.SamplePosition(at, out var navHit, 15, NavMesh.AllAreas)) at = navHit.position;
                else if (NavMesh.SamplePosition(point, out navHit, 20, NavMesh.AllAreas)) at = navHit.position;
                else { Debug.LogError("Historia v2: encuentro sin suelo navegable: " + id + " " + point); return; }
                var h = beasts.Spawn(kind, at); if (!h) throw new InvalidOperationException("No se pudo generar " + kind);
                if(id=="fire.dragons" || id=="fire.watch")h.SetLevelMaximum(245f);
                var reward=h.GetComponentInParent<KillReward>();
                if(reward)reward.DropChanceOverride=0f;
                if(Guaranteed(kind))guaranteedHealing.Add(h);
                enemies.Add(h); encounters[h] = id; h.Died += EnemyDied;
                var brain = h.GetComponentInParent<ForestCreatureBrain>() ?? h.GetComponentInChildren<ForestCreatureBrain>();
                if (brain)
                {
                    var go = new GameObject("Ruta_" + id); go.transform.SetParent(transform); go.transform.position = at;
                    planners[h] = go;
                    var agent = go.AddComponent<NavMeshAgent>(); agent.updatePosition = false; agent.updateRotation = false;
                    agent.autoTraverseOffMeshLink = false; if (agent.isOnNavMesh) agent.Warp(at);
                    brain.Agent = agent; brain.SetTarget(Player);
                }
                if(brain)brain.BlockRockThrows=world.Actual!=2;
                if (kind == DemoBeasts.Kind.Common && (Mission==1 || Mission==3 || id=="patrol"))
                {
                    var root = h.GetComponentInParent<ForestCreatureBrain>(); var go = root ? root.gameObject : h.gameObject;
                    go.name = "Elfo de hielo";
                    if(brain && !go.GetComponent<FrostElf>()) go.AddComponent<FrostElf>().Setup(brain,Player.GetComponent<ProtagonistaTestLocomotion>());
                }
            }
        }
        readonly HashSet<Health> guaranteedHealing=new HashSet<Health>();
        internal static bool Guaranteed(DemoBeasts.Kind kind)=>kind==DemoBeasts.Kind.Yeti ||
            kind==DemoBeasts.Kind.YetiV2 || kind==DemoBeasts.Kind.Minotaur;
        void DropHealing(Vector3 at)
        {
            var potion=ResourceOrb.HealingDrop(Ground(at)+Vector3.up*.56f);
            // Los mundos comparten coordenadas. El frasco pertenece solo al bioma de la baja.
            var roots=world.Zona(world.Actual).raices;
            foreach(var root in roots)
                if(root && root.activeInHierarchy && (root.name=="BiomaHielo" || root.name=="BiomaFuego" || root.name=="AsteriaExterior_Decor"))
                {potion.transform.SetParent(root.transform,true);break;}
        }
        void EnemyDied(Health h)
        {
            h.Died -= EnemyDied;
            if (!encounters.TryGetValue(h, out string group)) return;
            encounters.Remove(h);elfWatch.Remove(h);
            if (planners.TryGetValue(h, out var planner)) { Destroy(planner); planners.Remove(h); }
            if (restoring) return;
            bool guaranteed=guaranteedHealing.Remove(h);
            if(group=="final")
            {
                lastStandKills++;
                Objective($"Protege la retirada · Yetis derrotados {lastStandKills}");
                replaceAt=Time.time+.65f;
                return;
            }
            if(group=="team" && teamKills<10)Mark("team.elf."+(++teamKills));
            if(group=="guards" && guardKills<5)Mark("zoe.elf."+(++guardKills));
            if(group=="zoe")Mark("zoe.yeti");
            if((group=="guards" || group=="zoe") && guardKills==5 && Flag("zoe.yeti"))
            {
                Mark("cage.guard");UnlockCage();
            }
            if(group!="training" && ResourceOrb.GivesHealing(guaranteed,UnityEngine.Random.value))DropHealing(h.transform.position);
            if(group=="fire.watch" && watch>=2 && watchKills[watch]<FireVaults.Guards(watch))
                Mark("fire.watch."+watch+"."+(++watchKills[watch]));
            if(group=="fire.dragons")dragonKills=Mathf.Min(DragonGoal,dragonKills+1);
            if(group!="final" && group!="training" && Player.TryGetComponent<HeroResources>(out var pool))
                pool.Reward(group=="zoe"||group=="exit"||group=="rescue"||group=="boss"?150:35);
            if (Alive(group) != 0) return;
            switch (group)
            {
                case "ambush1": case "ambush2": Mark(group); break;

                case "exit": Mark("team.done"); break;
                case "rescue":
                    Mark("rescue.yetis");
                    if(!FindAnyObjectByType<World.LightFlashService>())gameObject.AddComponent<World.LightFlashService>();
                    World.LightFlashService.Flash(WoundedRen+Vector3.up*1.2f,new Color(1f,.6f,.12f),9,5,2);
                    Say("VO_ZoePista");
                    break;
                case "boss":
                    if(!health.IsAlive && health.Companion && health.Companion.IsAlive)
                    {
                        ChangeHero(Player==renRoot,true);
                        ApplyKeys();
                    }
                    Story.SetFlag("hist.fire.returnZoe",Player==zoeRoot);
                    Mark("rescue.boss"); FinishPartnership(); Say("VO_RenLlamas","VO_ZoeLlamas"); break;
            }
        }
        void AlliesAttack()
        {
            if ((Mission != 1 && Mission != 3) || (Mission==3 && !Flag("team.met"))) return;
            var allies = new List<StoryActor>(soldiers); if (captain) allies.Add(captain);
            foreach (var ally in allies)
            {
                if (!ally || !ally.gameObject.activeInHierarchy) continue;
                var target = enemies.Where(h => h && h.IsAlive).OrderBy(h => Vector3.Distance(h.transform.position, ally.transform.position)).FirstOrDefault();
                if (!target || Vector3.Distance(target.transform.position, ally.transform.position) > 5) continue;
                ally.StartCoroutine(ally.Strike(target.transform.position, 0.4f));
                target.TakeDamage(new DamageRequest(ally.gameObject, (uint)Time.frameCount, "Historia.Aliado", assets.AllyDamage, target.transform.position));
            }
        }
        void OnStoryDamage(DamageReport report)
        {
            if(Finished){RewardFreePlayKill(report);return;}
            if(Mission!=3 || Flag("joke.yeti") || !report.Request.Source ||
               !report.Request.Source.transform.IsChildOf(renRoot) || !(report.Target is Health target) ||
               !encounters.TryGetValue(target,out var id) || (id!="zoe" && id!="exit"))return;
            Mark("joke.yeti");
            Say("VO_RenYeti");
        }
        void ClearEnemies()
        {
            restoring = true;
            foreach (var h in enemies.ToArray()) if (h)
            {
                h.Died -= EnemyDied;
                var spawner = h.GetComponentInParent<EnemySpawner>(); if (spawner) spawner.Despawn(h); else Destroy(h.gameObject);
            }
            elfWatch.Clear();enemies.Clear(); encounters.Clear(); guaranteedHealing.Clear(); restoring = false;
            foreach (var p in planners.Values) if (p) Destroy(p);
            planners.Clear();
        }
        void RetireEnemy(Health h)
        {
            h.Died -= EnemyDied; encounters.Remove(h);elfWatch.Remove(h); guaranteedHealing.Remove(h); enemies.Remove(h);
            if (planners.TryGetValue(h, out var planner)) { Destroy(planner); planners.Remove(h); }
            var spawner = h.GetComponentInParent<EnemySpawner>();
            if (spawner) spawner.Despawn(h); else Destroy(h.gameObject);
        }
        void RestoreAmbient()
        {
            foreach (var p in paused)
            {
                if(!p.Key || (Finished && p.Key is Personajes.CambioPersonaje))continue;
                if(p.Key==ambientPlanner && p.Value)
                {
                    // Los spawners de zona tienen sus propios agentes. Este solo se necesita
                    // si hay NavMesh para devolver la plantilla al mundo libre.
                    Vector3 origin=ambientPlanner.transform.position;
                    if(!NavMesh.SamplePosition(origin,out var hit,2,NavMesh.AllAreas) &&
                       (!Player || !NavMesh.SamplePosition(Player.position,out hit,12,NavMesh.AllAreas)))continue;
                    ambientPlanner.transform.position=hit.position;
                }
                p.Key.enabled=p.Value;
            }
            if(toFire)toFire.enabled=true; if(fromFire)fromFire.enabled=true;
            paused.Clear(); if (toIce) toIce.enabled = true; if (toCity) toCity.enabled = true;
        }
        void OnDestroy()
        {
            CloseDefeat();
            if (defeatTheme) Destroy(defeatTheme);
            EndPractice();
            StopFire();
            if(swap)Destroy(swap);
            interact?.Dispose();
            Health.AnyDamaged -= OnStoryDamage;
            if (respawn) respawn.Respawned -= OnRespawn;
            if (health) health.MinimumHealth = oldMinimum;
            if (controls) { controls.Unlock(StoryKeys.All); Destroy(controls); }
            if (Player && originalPlayerTag != null) Player.tag = originalPlayerTag;
            RestoreAmbient();
            foreach (var nav in navmeshes) if (nav.valid) nav.Remove();
            if (Instance == this) Instance = null;
        }
#if UNITY_EDITOR
        /// <summary>Solo QA: salto explícito en partida aislada por el menú Editor.</summary>
        public void QaResume()=>EnterMission(HistoriaProgress.Mission(Story),true);
        public void QaJump(int mission)
        {
            foreach (var s in FindObjectsByType<ZoneBeastSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Pause(s);
            foreach (var id in Story.Flags.Where(x => x.StartsWith("hist.")).ToArray()) Story.SetFlag(id, false);
            for (int i = 0; i < Mathf.Clamp(mission, 0, HistoriaProgress.Missions.Length); i++) Story.SetFlag(HistoriaProgress.Missions[i], true);
            voices.Clear(); EnterMission(Mathf.Clamp(mission, 0, HistoriaProgress.Missions.Length), true);
        }
        public void QaKillEnemies()
        {
            foreach (var h in enemies.ToArray()) if (h && h.IsAlive && h.MinimumHealth == 0)
                h.TakeDamage(new DamageRequest(null, (uint)Time.frameCount, "QA.Historia", h.MaximumHealth * 100, h.transform.position));
        }
        public void QaVisitCave(int id)
        {
            if (!caves.TryGetValue(id, out var c)) return;
            world.Mostrar(1); ActivateCave(id); PlacePlayer(1, Ground(rooms[id]));
        }
        public void QaPickUp() => PickUp();
        public void QaDefeat() { if (finalBattle && !busy) StartCoroutine(Defeat()); }
#endif
    }
}
