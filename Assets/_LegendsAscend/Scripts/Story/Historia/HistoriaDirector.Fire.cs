using System.Collections;
using LegendsAscend.Combat;
using LegendsAscend.Demo;
using LegendsAscend.Mundo;
using LegendsAscend.Personajes;
using LegendsAscend.Progression;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;

namespace LegendsAscend.Story
{
    public sealed partial class HistoriaDirector
    {
        PortalMundo toFire,fromFire;
        FireVaults vaults;
        Transform fireEntrance;
        StoryActor waiting;
        bool duel,defending;
        float readout;
        int spawnIndex,dragonKills;
        const int DragonGoal=10, DragonPack=3;
        public ShadowBrother Brother {get;private set;}
        public int DragonKills=>dragonKills;
        public int Retries {get;private set;}
        Vector3 Gate=>fromFire.transform.position+Vector3.forward*6;
        Vector3 Arena=>Gate+Vector3.forward*13;

        void RecoverStandby()
        {
            // Solo fuera del combate compartido. La rueda consulta la vida de la raíz inactiva.
            if(together || duel)return;
            if(!zoeRoot){EnsureZoeRoot();zoeRoot.gameObject.SetActive(false);}
            var standby=Player==renRoot?zoeRoot:renRoot;
            var life=standby.GetComponentInChildren<Health>(true);
            if(life && !life.IsAlive)life.ReviveWounded(.35f);
        }
        void ReturnChoice()
        {
            EnableSwap();
            if(!swap.Pulsada || !CanChoose())return;
            RecoverStandby();
            swap.Abrir(Player,ChooseReturn,renRoot,zoeRoot);
        }
        // Cada héroe retoma su camino en Asteria hasta la reunión con Daigo.
        Pose? renRoad, zoeRoad;
        Coroutine yardArrival;
        bool Gathering => Mission==5 && world.Actual==0 && (!Flag("fire.brief") ||
            (Flag("fire.won") && Phase!="fuego.cierre"));
        void ChooseReturn(Transform dest)
        {
            if(!CanChoose() || together || dest==Player)return;
            if(Player.TryGetComponent<PhoenixFlight>(out var flight) && flight.Flying)flight.Exit();
            var pos=Player.position;float yaw=Player.eulerAngles.y;
            if(Gathering)
            {
                var last=dest==renRoot ? renRoad : zoeRoad;
                var here=new Pose(pos,Quaternion.Euler(0,yaw,0));
                if(Player==renRoot)renRoad=here;else zoeRoad=here;
                if(last.HasValue){pos=last.Value.position;yaw=last.Value.rotation.eulerAngles.y;}
            }
            PlayerRespawn.Place(dest,pos,yaw);
            ChangeHero(dest==zoeRoot);
            PlayerRespawn.Place(Player,pos,yaw);ApplyKeys();
            if(Finished)controls.Unlock(StoryKeys.All);
            else if(Mission==5 && world.Actual==0){if(!Gathering)PlaceTownPartner();}
            else
            {
                if(ren){ren.gameObject.SetActive(false);Destroy(ren.gameObject);}
                ren=Actor(Player==zoeRoot?"Ren":"Zoe",Ground(EscortPosition));
            }
            Story.SetFlag("hist.fire.returnZoe",Player==zoeRoot);Persist();
        }
        void StopArrival()
        {
            if(yardArrival==null)return;
            StopCoroutine(yardArrival);yardArrival=null;
            if(mansionDoor)mansionDoor.HeldOpen=false;
        }
        void PlaceTownPartner(bool arrive=false)
        {
            StopArrival();
            var end=Yard+Vector3.right*2;
            var start=waiting ? waiting.transform.position : end;
            if(waiting){waiting.gameObject.SetActive(false);Destroy(waiting.gameObject);}
            if(arrive && mansionDoor)start=Ground(mansionDoor.Threshold+Vector3.forward*2);
            waiting=Actor(Player==zoeRoot?"Ren":"Zoe",start);
            waiting.Face(Yard);
            if(FlatDistance(start,end)>.3f)yardArrival=StartCoroutine(WalkToYard(waiting.transform,end));
            renRoad=zoeRoad=null;
        }
        void BeginFire(bool loading)
        {
            if(!renRoot.GetComponent<PersonajeJugable>())renRoot.gameObject.AddComponent<PersonajeJugable>();
            if(Player==renRoot)PersonajeJugable.Seleccionar(renRoot.GetComponent<PersonajeJugable>());
            if(Flag("done"))Story.SetFlag("hist.done",false);
            if(!vaults)vaults=FindAnyObjectByType<FireVaults>(FindObjectsInactive.Include);
            if(!fireEntrance)
                foreach(var pass in FindObjectsByType<Hielo.AsteriaCavePassage>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                    if(pass.transform.parent.parent.name=="CuevaE")fireEntrance=pass.transform;
            if(vaults && Flag("fire.cores"))vaults.ShowBraziers(true,true);
            if(Flag("fire.town"))
            {
                PrepareTown(true);
                return;
            }
            if(Flag("fire.enter"))
            {
                SafeAt(2,Gate);PlacePlayer(2,Gate);
                PrepareFireWorld();
                return;
            }
            if(!zoeRoot){EnsureZoeRoot();zoeRoot.gameObject.SetActive(false);}
            bool wantZoe=Flag("fire.returnZoe");
            if((Player==zoeRoot)!=wantZoe)ChangeHero(wantZoe);
            SafeAt(0,Yard+Vector3.back*4);
            if(loading)PlacePlayer(0,safe);
            ApplyKeys();
            CaptainAt(Yard+Vector3.forward*2);
            captain.Place(Yard+Vector3.forward*2);
            renRoad=zoeRoad=null;
            if(Flag("fire.brief"))PlaceTownPartner();
            captain.Face(Yard);
            EnableSwap();
            Phase="fuego.capitan";
        }
        void StopFire()
        {
            if(Brother)Destroy(Brother.gameObject);
            Brother=null;
            if(duel && respawn)respawn.enabled=true;
            StopArrival();
            if(waiting)Destroy(waiting.gameObject);
            waiting=null;duel=defending=false;
            if(vaults)vaults.HideBraziers();
        }
        void FireUpdate()
        {
            if(world.Viajando)return;
            if(world.Actual==0)
            {
                if(Flag("fire.won"))
                {
                    if(!Flag("fire.town"))PrepareTown(false);
                    if(Phase=="fuego.cierre")
                    {
                        if(!HasDialogue)CompleteMission();
                        return;
                    }
                    ReturnChoice();
                    Objective("Vuelve al pueblo y habla con el capitán",captain.transform.position);
                    if(Near(captain.transform.position,3.5f) && health.IsAlive)
                    {
                        PlaceTownPartner(true);
                        captain.Face(Player.position);
                        Phase="fuego.cierre";
                        Objective("");
                        ui.SetPrompt("");
                        Say("FIRE_CierreDaigo","FIRE_CierreRen");
                    }
                    return;
                }
                ReturnChoice();
                if(!Flag("fire.brief"))
                {
                    Objective("Vuelve al pueblo y reúnete con el capitán",Yard);
                    if(Near(Yard,5)){PlaceTownPartner(true);Say("FIRE_CuatroLlamas","FIRE_PanRen","FIRE_PanZoe"); Mark("fire.brief");}
                }
                else
                {
                    Phase="fuego.portal";
                    bool outside=Player.position.y>-1 && fireEntrance && FlatDistance(Player.position,fireEntrance.position)>12;
                    Objective(outside?"Entra en la cueva este de Asteria":"Cruza el portal de Fuego · E",outside?fireEntrance.position:toFire.transform.position);
                }
                return;
            }
            if(world.Actual!=2)return;
            if(!Flag("fire.enter"))
            {
                SafeAt(2,Gate);Mark("fire.enter");PrepareFireWorld();
            }
            if(Flag("fire.won"))
            {
                Phase="fuego.regreso";
                ReturnChoice();Objective("Regresa a Asteria · Alt para elegir héroe · E para cruzar",fromFire.transform.position);
            }
            else if(duel)DuelUpdate();
            else if(!Flag("fire.held"))Defend();
            else if(!Flag("fire.cores"))LightFlames();
            else
            {
                Phase="fuego.reunion";Objective("Vuelve con Zoe al portal de salida",Gate);
                if(Near(Gate,7) && health.IsAlive)
                {
                    if(waiting)waiting.gameObject.SetActive(false);
                    busy=true;missionRoutine=StartCoroutine(Challenge());
                }
            }
        }
        void PrepareFireWorld()
        {
            HideTeam();StopArrival();if(waiting)Destroy(waiting.gameObject);
            if(ren)ren.gameObject.SetActive(false);
            foreach(var nav in navmeshes)if(nav.valid)nav.Remove();
            navmeshes.Clear();navcentres.Clear();
            Physics.SyncTransforms();
            if(Flag("fire.won"))
            {
                // Una partida reanudada con Ren también necesita la segunda opción del relevo.
                if(!zoeRoot){EnsureZoeRoot();zoeRoot.gameObject.SetActive(false);}
                if(Flag("fire.returnZoe") && Player!=zoeRoot)ChangeHero(true);
                PlacePlayer(2,Gate);
                ren=Actor(Player==zoeRoot?"Ren":"Zoe",Gate+Vector3.right*2);
                ApplyKeys();return;
            }
            if(Flag("fire.duel")){StartDuel();return;}
            if(!Flag("fire.held"))
            {
                if(Player!=zoeRoot)ChangeHero(true);
                PlacePlayer(2,Gate);ApplyKeys();
                Say("FIRE_GuardiaZoe");ResetDefense();
            }
            else BeginSearch();
        }
        void PrepareTown(bool loading)
        {
            if(ren){Destroy(ren.gameObject);ren=null;}
            if(!zoeRoot){EnsureZoeRoot();zoeRoot.gameObject.SetActive(false);}
            if(!renRoot.GetComponent<PersonajeJugable>())renRoot.gameObject.AddComponent<PersonajeJugable>();
            if((Player==zoeRoot)!=Flag("fire.returnZoe"))ChangeHero(Flag("fire.returnZoe"));
            PersonajeJugable.Seleccionar(Player.GetComponent<PersonajeJugable>());
            SafeAt(0,Yard+Vector3.back*4);
            if(loading)PlacePlayer(0,safe);
            ApplyKeys();
            CaptainAt(Yard+Vector3.forward*2);
            captain.Face(Yard);
            EnableSwap();
            if(Finished)return;
            Phase="fuego.informe";
            renRoad=zoeRoad=null;
            if(!Flag("fire.town"))Mark("fire.town");
        }
        void FreePlay(bool loading)
        {
            if(!vaults)vaults=FindAnyObjectByType<FireVaults>(FindObjectsInactive.Include);
            if(vaults && Flag("fire.cores"))vaults.ShowBraziers(true,true);
            PrepareTown(loading);
            RecoverStandby();
            controls.Unlock(StoryKeys.All);
            RestoreAmbient();
            ShowLevelGoal();
            if(!loading)missionRoutine=StartCoroutine(ui.Title("Historia completada","Exploración libre · Alt para cambiar de héroe",3f));
        }
        void ShowLevelGoal()
        {
            // El héroe inactivo puede no haberse creado aún. Ambos usan la misma curva.
            var xp=Save.SaveService.Current.Player;
            var levels=renRoot.GetComponent<HeroResources>().Level;
            const int cap=HeroResources.StoryLevelCap;
            Objective($"Alcanza el nivel {cap} con ambos\nRen  {levels.LevelForXp(xp.TotalXp)}/{cap}    Zoe  {levels.LevelForXp(xp.ZoeTotalXp)}/{cap}");
        }

        void RewardFreePlayKill(DamageReport report)
        {
            if(!report.Change.WasKilled || !report.Request.Source || !Player ||
                !report.Request.Source.transform.IsChildOf(Player) || !(report.Target is Health victim) ||
                !victim.GetComponentInParent<KillReward>() ||
                !Player.TryGetComponent<HeroResources>(out var hero) || hero.Level.IsMaxLevel)return;

            // Provisional. La experiencia crece con el coste del nivel, sin cambiar la curva guardada.
            bool beast=victim.GetComponentInParent<Enemies.Beasts.BeastAttackFx>();
            int gain=Mathf.Max(beast?150:35,Mathf.CeilToInt(hero.Level.XpToNextLevel/(beast?4f:8f)));
            int before=hero.Level.Level;
            hero.Reward(gain);
            if(hero.Level.Level!=before)ShowLevelGoal();
            Persist();
        }

        void ResetDefense()
        {
            ClearEnemies();
            spawnIndex=dragonKills=0;
            ui.SetPrompt("");
            defending=true;Phase="fuego.defensa";
            Defend();
        }
        void Defend()
        {
            if(!health.IsAlive){if(defending){defending=false;ClearEnemies();}return;}
            if(!defending){ResetDefense();return;}
            if(dragonKills>=DragonGoal)
            {
                defending=false;ClearEnemies();
                Mark("fire.held");BeginSearch();
                return;
            }
            int missing=DragonPack-Alive("fire.dragons");
            for(int i=0;i<missing;i++)
            {
                // Reponer cada hueco en el siguiente cuadro, fuera del callback de muerte.
                float angle=(spawnIndex++%3-1)*62f;
                var direction=Quaternion.AngleAxis(angle,Vector3.up)*Vector3.forward;
                SpawnGroup("fire.dragons",DemoBeasts.Kind.Dragon,1,Gate+direction*16);
            }
            if(missing>0)Objective($"Zoe · Derrota a 10 dragones · {dragonKills}/{DragonGoal}",Gate);
        }
        void BeginSearch()
        {
            if(Player.TryGetComponent<PhoenixFlight>(out var flight) && flight.Flying)flight.Exit();
            if(Player!=renRoot)ChangeHero(false);
            ApplyKeys();PlacePlayer(2,Gate+Vector3.forward*3);
            waiting=Actor("Zoe",Gate+Vector3.right*2);waiting.Face(Player.position);
            vaults.ShowBraziers(Flag("fire.west"),Flag("fire.east"),Flag("fire.ash"),Flag("fire.embers"));
            watch=-1;
            for(int i=2;i<4;i++)watchKills[i]=CountCleared("fire.watch."+i+".",FireVaults.Guards(i));
            Phase="fuego.cuevas";
        }
        readonly int[] watchKills=new int[4];
        int watch=-1;
        float nextWatch;
        void LightFlames()
        {
            int lit=0,id=-1;
            float nearest=float.MaxValue;
            for(int i=0;i<FireVaults.Flags.Length;i++)
            {
                if(vaults.Lit(i)){lit++;continue;}
                float distance=FlatDistance(Player.position,vaults.Site(i));
                if(distance<nearest){nearest=distance;id=i;}
            }
            if(id<0){Mark("fire.cores");return;}
            var core=vaults.Site(id);
            int total=FireVaults.Guards(id);
            if(watch>=0 && (watch!=id || nearest>70))
            {
                RetireGroup("fire.watch");watch=-1;
            }
            if(total>watchKills[id] && nearest<=45)
            {
                watch=id;
                int missing=total-watchKills[id]-Alive("fire.watch");
                if(missing>0 && Time.time>=nextWatch && health.IsAlive)
                {
                    nextWatch=Time.time+1;
                    for(int k=0;k<missing;k++)
                    {
                        var offset=Quaternion.Euler(0,360f*k/total,0)*Vector3.forward*(k%2==0?12:17);
                        SpawnGroup("fire.watch",DemoBeasts.Kind.Dragon,1,core+offset);
                    }
                }
                ui.SetPrompt("");
                Objective($"Ren · Llamas {lit}/4\nDerrota a los dragones del santuario · {watchKills[id]}/{total}",core);
                return;
            }
            bool close=Near(core,2.6f);
            ui.SetPrompt(close?"Presiona la tecla E para encender la llama":"");
            Objective($"Ren · Enciende las llamas · {lit}/4\nPresiona la tecla I para localizar los signos ?",id<2 && nearest>=17?FireVaults.Entrance(id):core);
            if(!close || !interact.WasPressedThisFrame() || !health.IsAlive)return;
            using(RefFx.Tint(new Color(2,1,.35f),new Color(1,.2f,.04f)))
            {
                RefFx.Converge(core+Vector3.up,2,18,.45f);
                RefFx.Sparks(core+Vector3.up*1.1f,26,1,4,.72f,Vector3.up,.5f);
                RefFx.Ring(core+Vector3.up*.13f,Vector3.up,.6f,2.6f,.55f);
            }
            vaults.Ignite(id);ui.SetPrompt("");
            Story.SetFlag("hist."+FireVaults.Flags[id],true);
            if(lit==3)Mark("fire.cores");else Persist();
        }
        IEnumerator Challenge()
        {
            Phase="fuego.aparicion";Objective("");ui.SetPrompt("");
            if(!QaFastVoices)
            {
                controls.Apply(StoryKeys.None);
                controls.Locomotion.BeginConversation(Player.position,Arena);
                while(HasDialogue)yield return null;
                yield return ui.Fade(Color.black,1,.25f);
                controls.Locomotion.EndConversation();
            }
            StartDuel(!QaFastVoices);
            if(!QaFastVoices)yield return BrotherEntrance();
            Mark("fire.duel");busy=false;
        }
        void StartDuel(bool entrance=false)
        {
            if(Brother)Destroy(Brother.gameObject);
            duel=true;
            if(!zoeRoot)ChangeHero(true);
            if(Player!=renRoot)ChangeHero(false);
            respawn.enabled=false;
            var z=zoeRoot.GetComponent<PersonajeJugable>();
            zoeRoot.gameObject.SetActive(true);
            var zp=zoeRoot.GetComponent<PlayerRespawn>();if(zp)zp.enabled=false;
            var rh=renRoot.GetComponent<Health>();var zh=z.Health;
            rh.ReviveWounded(1);zh.ReviveWounded(1);
            PlayerRespawn.Place(zoeRoot,Arena+Vector3.left*3,0);
            PlacePlayer(2,Arena+Vector3.right*2);
            PersonajeJugable.Seleccionar(renRoot.GetComponent<PersonajeJugable>());
            rh.Companion=zh;zh.Companion=rh;together=true;EnableSwap();
            ApplyKeys();
            Brother=ShadowBrother.Create(Arena+Vector3.forward*9,rh,zh,entrance);
            if(entrance)return;
            FrameBrother();
            Phase="fuego.hermano";readout=0;
        }
        IEnumerator BrotherEntrance()
        {
            var cam=Camera.main;
            var orbit=controls.OrbitCamera;
            float oldFov=cam.fieldOfView;
            controls.Apply(StoryKeys.None);
            controls.Locomotion.BeginConversation(Player.position,Brother.transform.position);
            orbit.enabled=false;
            var hidden=new System.Collections.Generic.List<Canvas>();
            foreach(var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if(canvas.isRootCanvas && canvas.enabled && canvas.renderMode!=RenderMode.WorldSpace &&
                    !canvas.transform.IsChildOf(ui.transform)){hidden.Add(canvas);canvas.enabled=false;}
            var storyCanvas=ui.GetComponentInChildren<Canvas>();
            var mini=storyCanvas.transform.Find("Minimapa");
            var aim=storyCanvas.transform.Find("MiraCentral");
            if(mini)mini.gameObject.SetActive(false);
            if(aim)aim.gameObject.SetActive(false);
            foreach(var map in FindObjectsByType<UI.RuedaMapas>(FindObjectsSortMode.None))
                if(map.enabled){held.Add(map);map.enabled=false;}
            var key=new GameObject("Luz del umbral").AddComponent<Light>();
            key.type=LightType.Point;key.range=2.8f;key.shadows=LightShadows.None;
            key.color=new Color(.78f,.85f,1);
            float renHeight=Player.GetComponent<CharacterController>().height;
            try
            {
                float clock=0;
                bool boom=false,walk=false,stopped=false,spoken=false;
                string last="";float shot=0;
                Vector3 previous=cam.transform.position,focus=Brother.transform.position;
                while(Brother)
                {
                    float dt=Time.deltaTime; clock+=dt;
                    ui.SetFade(Color.black,1-Mathf.SmoothStep(0,1,clock/.32f));
                    if(!boom && clock>=.47f){boom=true;Brother.Arrive();}
                    if(!walk && clock>=1.17f){walk=true;Brother.WalkIn(0);}
                    if(walk && !stopped)
                    {
                        float k=Mathf.Clamp01((clock-1.17f)/5.9f);
                        Brother.WalkIn(k);stopped=k>=1;
                    }
                    if(!spoken && clock>2.15f)
                    {
                        spoken=true;Say("FIRE_Hermanito","FIRE_Sorpresa","FIRE_Memoria","FIRE_Duda","FIRE_Traicion","FIRE_Respuesta");
                    }
                    if(spoken && stopped && !HasDialogue)break;
                    string id=StoryVoice.LastId;
                    bool renShot=id=="FIRE_Sorpresa" || id=="FIRE_Duda" || id=="FIRE_Respuesta";
                    if(id!=last){last=id;shot=0;}
                    shot+=dt;
                    var root=renShot?Player:Brother.transform;
                    float height=renShot?renHeight:Brother.Height;
                    var face=root.position+Vector3.up*height*(renShot?.89f:.88f);
                    var view=renShot?Vector3.forward:Vector3.back;
                    key.transform.position=face+view*.94f+Vector3.right*.42f+Vector3.up*.19f;
                    key.intensity=renShot?.55f:3.7f*Mathf.SmoothStep(0,1,(clock-.66f)/1.6f);
                    float push=Mathf.SmoothStep(0,1,shot/5);
                    Vector3 pos=face+view*(1.44f-push*.31f)+Vector3.right*(.51f-push*.14f)+Vector3.down*.055f;
                    if(clock<4.7f)
                    {
                        float k=Mathf.SmoothStep(0,1,(clock-.5f)/4.2f);
                        pos=Vector3.Lerp(root.position+new Vector3(1.8f,.32f,-5.5f),pos,k);
                        face=Vector3.Lerp(root.position+Vector3.up*height*.48f,face,k);
                        if(boom)pos+=Vector3.up*(Mathf.Sin(clock*69)*.08f*Mathf.Exp(-6*(clock-.47f)));
                    }
                    float blend=shot<=dt || clock<.4f?1f:1-Mathf.Exp(-dt*13);
                    previous=Vector3.Lerp(previous,pos,blend);focus=Vector3.Lerp(focus,face,blend);
                    cam.fieldOfView=clock<4.7f?Mathf.Lerp(38,26,Mathf.SmoothStep(0,1,clock/4.7f)):26;
                    cam.transform.SetPositionAndRotation(previous,Quaternion.LookRotation(focus-previous));
                    yield return null;
                }
                yield return ui.Fade(Color.black,1,.24f);
            }
            finally
            {
                if(key)Destroy(key.gameObject);
                foreach(var c in hidden)if(c)c.enabled=true;
                if(mini)mini.gameObject.SetActive(true);
                if(aim)aim.gameObject.SetActive(true);
                if(cam)cam.fieldOfView=oldFov;
                if(orbit)orbit.enabled=true;
                EndPractice();
            }
            FrameBrother();
            yield return ui.Fade(Color.black,0,.32f);
            ApplyKeys();Brother.BeginFight();Phase="fuego.hermano";readout=0;
        }
        void FrameBrother()
        {
            var cam=controls.OrbitCamera;
            if(!cam || !Brother)return;
            var away=Vector3.ProjectOnPlane(Player.position-Brother.transform.position,Vector3.up);
            cam.Set(Player.position+cam.followOffset,Mathf.Clamp(cam.distance,5f,7f),
                Vector3.SignedAngle(cam.frontDirection,away,Vector3.up)+5.5f,4.5f);
        }
        void DuelUpdate()
        {
            if(!Brother)return;
            if(!Brother.Life.IsAlive && (health.IsAlive || health.Companion.IsAlive))
            {
                busy=true;missionRoutine=StartCoroutine(AfterDuel());return;
            }
            if(!health.IsAlive)
            {
                if(health.Companion && health.Companion.IsAlive)
                {
                    ChangeHero(Player==renRoot,true);ApplyKeys();FrameBrother();readout=0;
                }
                else
                {
                    busy=true;missionRoutine=StartCoroutine(RetryDuel());return;
                }
            }
            SwitchPartner();
            if(Time.time>=readout)
            {
                readout=Time.time+.15f;
                string hint=Brother.State switch
                {
                    ShadowBrother.Action.Blink or ShadowBrother.Action.Counter => "¡Contraataque! · Esquiva hacia un lado",
                    ShadowBrother.Action.Exposed => "Está expuesto · Ataca ahora",
                    ShadowBrother.Action.Mark => "Sal de la línea de ataque",
                    ShadowBrother.Action.Aim => "Muévete de lado",
                    _ => ""
                };
                ui.SetPrompt(hint);
                Objective($"Hermano de Ren  ·  {Mathf.CeilToInt(Brother.Life.CurrentHealth/Brother.Life.MaximumHealth*100)}%\nSolo las habilidades le hacen daño\n"+(health.Companion.IsAlive?"Alt · Cambiar de héroe":"Solo quedas tú"),Brother.transform.position);
            }
        }
        IEnumerator RetryDuel()
        {
            Phase="fuego.reintento";ui.SetPrompt("");
            yield return AwaitRetry("Repite el duelo con ambos héroes");
            if(choice==2)yield break;
            if(Brother)Brother.gameObject.SetActive(false);
            EndPartnership();
            StartDuel();
            PlayerRespawn.ResetHero(renRoot);
            PlayerRespawn.ResetHero(zoeRoot);
            Retries++;
            CloseDefeat();
            ui.SetPrompt("");busy=false;
        }
        IEnumerator AfterDuel()
        {
            Phase="fuego.despedida";ui.SetPrompt("");
            Objective("El hermano de Ren se retira");
            if(!health.IsAlive && health.Companion.IsAlive)ChangeHero(Player==renRoot,true);
            duel=false;respawn.enabled=true;
            Story.SetFlag("hist.fire.returnZoe",Player==zoeRoot);
            FinishPartnership();
            DropHealing(Brother.transform.position);
            FrameBrother();Brother.Leave();Say("FIRE_Despedida");
            if(Player.TryGetComponent<HeroResources>(out var pool))pool.Reward(400);
            Mark("fire.won");
            yield return new WaitForSeconds(1.48f);
            if(Brother)Destroy(Brother.gameObject);Brother=null;
            while(HasDialogue)yield return null;
            busy=false;
        }
    }
}
