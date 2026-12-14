using UnityEngine;
using UnityEngine.AI;
using LegendsAscend.Combat;
namespace LegendsAscend.Enemies {
[DefaultExecutionOrder(-30)]
public sealed class ForestCreatureBrain:MonoBehaviour {
public enum Mode { Idle, Alert, Chase, Search, Attack, Recovery, Interrupted, Dead, Traverse, Retreat, Flank, Lurk, Intercept, Throw, Evade }
// Escuadra (ForestSquad): rol táctico asignado cada 0,4 s; emboscada propia; contadores para QA.
[System.NonSerialized]public ForestSquad.Role Role;
public bool Engaged=>remembered && !lurking && Health && Health.IsAlive;
public bool Lurking=>lurking;
public ForestRockThrow Rock=>rock;
[System.NonSerialized] public bool BlockRockThrows;
public int Ambushes {get;private set;}public int Shouts {get;private set;}public int Evades {get;private set;}public int RocksThrown {get;private set;}
bool lurking,planComplete=true,sawSwing;Vector3 lurkPoint;float lurkSince,pounceUntil,evadeUntil,nextThrow,unreachableSince;Vector3 evadeDir;int lastSwingIndex;CombatController targetCombat;ForestRockThrow rock;
// Grupo (ForestPack): en cola de ataque desde QueuedAt; SlotAngle = puesto asignado alrededor del objetivo.
public bool Queued {get;private set;}public bool Ready {get;private set;}public float QueuedAt {get;private set;}[System.NonSerialized]public float SlotAngle=float.NaN;
public int Retreats {get;private set;}public int Feints {get;private set;}
// Patrón propio opcional (guardián): mientras está ocupado el cerebro no mueve ni ataca.
[System.NonSerialized]public ForestGuardianMoves Special;
float retreatUntil,pendingRetreat,lastHurt,feintAt,feintUntil,turnSince;int hurtStreak;
public ForestBrainSettings Settings;public ForestCreatureMotor Motor;public ForestCreatureCombo Combo;public NavMeshAgent Agent;public Health Health;public CombatReaction Reaction;public Transform Target;public ForestTraversalLink[] Links;
public Mode State {get;private set;}public Vector3 LastKnown {get;private set;}public bool Visible {get;private set;}
public int Repaths {get;private set;}public int Captures {get;private set;}public float TurnAngle {get;private set;}
float punishUntil;
float senseAt,lastSeen=-999,alertUntil,attackAfter,searchStart,searchAt;Vector3 seenPosition,estimatedVelocity;bool remembered,wasAttacking;
ForestTraversalLink selected,failedLink;float failedUntil;NavMeshPath scratch;
// Cada cerebro necesita su propio planificador: las copias del prefab apuntaban al mismo "Forest Path Planner"
// externo y se sobrescribían posición y ruta. El primero usa el de la escena; los demás crean una copia propia.
static readonly System.Collections.Generic.HashSet<NavMeshAgent> claimedPlanners=new System.Collections.Generic.HashSet<NavMeshAgent>();
GameObject ownPlanner;
void ClaimPlanner(){
 claimedPlanners.RemoveWhere(a=>!a);
 if(Agent && claimedPlanners.Contains(Agent) && Agent.transform!=transform){
  ownPlanner=Instantiate(Agent.gameObject,Agent.transform.parent);ownPlanner.name=Agent.gameObject.name+" ("+name+")";
  Agent=ownPlanner.GetComponent<NavMeshAgent>();
 }
 if(Agent)claimedPlanners.Add(Agent);
}
void OnDestroy(){if(Agent)claimedPlanners.Remove(Agent);if(ownPlanner)Destroy(ownPlanner);}
void Awake(){ClaimPlanner();scratch=new NavMeshPath();if(Target)seenPosition=Target.position;Agent.updatePosition=false;Agent.updateRotation=false;Agent.autoTraverseOffMeshLink=false;}
public void SetTarget(Transform target){
 Combo.Cancel();Target=target;remembered=false;lastSeen=-999;senseAt=0;selected=null;estimatedVelocity=Vector3.zero;seenPosition=target?target.position:Vector3.zero;
 lurking=false;Role=ForestSquad.Role.None;if(rock)rock.Cancel();targetCombat=target?target.GetComponentInChildren<CombatController>():null;
 Combo.Target=target?target.GetComponent<Health>():null;Combo.TargetReaction=target?target.GetComponent<CombatReaction>():null;Motor.Target=target;Motor.TargetBody=target?target.GetComponent<CharacterController>():null;
}
// Aviso externo (emboscada, cazador por calma): recuerda la posición dada como si la hubiera visto; luego decide su IA normal.
public void AlertAt(Vector3 position){if(!Target)return;LastKnown=position;seenPosition=position;lastSeen=Time.time;searchStart=0;if(!remembered){remembered=true;alertUntil=Time.time+.25f;}}
void OnEnable(){ForestPack.Add(this);if(Health){Health.Damaged+=OnHurt;Health.Died+=OnDeath;}}
void OnDeath(Health h){ForestSquad.MemberDied(this);}
void OnDisable(){ForestPack.Remove(this);if(Health){Health.Damaged-=OnHurt;Health.Died-=OnDeath;}Queued=false;if(Motor)Motor.DesiredVelocity=Vector3.zero;if(Agent && Agent.enabled && Agent.isOnNavMesh)Agent.ResetPath();}
// Golpe del objetivo: probabilidad de retroceder al recuperarse (más alta con golpes seguidos; menor si tiene patrón propio).
void OnHurt(DamageReport r){
 if(!r.Applied || !Target || !r.Request.Source || !Settings || r.Request.Source.transform.root!=Target.root)return;
 if(Settings.AlertOnHit && !Visible)AlertAt(Target.position);
 hurtStreak=Time.time-lastHurt<1.2f?hurtStreak+1:1;lastHurt=Time.time;
 float chance=Mathf.Clamp01(Settings.RetreatChance*hurtStreak)*(Special ? 0.3f : 1f);
 if(lurking){Pounce();return;}
 if(Random.value<chance)pendingRetreat=Time.time+1.5f;
}
// Moral (ForestSquad.MemberDied): retrocede unos segundos mirando al objetivo, sin atacar. Los jefes no vacilan.
public void Falter(float seconds,string mark="?"){
 if(!Health || !Health.IsAlive || Special || seconds<=0 || (Combo && Combo.IsAttacking))return;
 retreatUntil=Mathf.Max(retreatUntil,Time.time+seconds);attackAfter=Mathf.Max(attackAfter,retreatUntil+.3f);Retreats++;Falters++;
 if(lurking)lurking=false;
 ForestAlertMark.Show(transform,mark,new Color(.75f,.85f,1f),Mathf.Min(1.2f,seconds));
}
public int Falters {get;private set;}
// La emboscada salta: grita, avisa a las emboscadas cercanas y carga con un impulso de velocidad.
public void Pounce(){
 if(!lurking || !Target)return;lurking=false;pounceUntil=Time.time+1.6f;LastKnown=Target.position;lastSeen=Time.time;alertUntil=Time.time+.05f;Ambushes++;senseAt=0;
 ForestAlertMark.Show(transform,"!!",new Color(1f,.2f,.15f));
 if(Settings){ForestSquad.Shout(this,Target.position,Settings.ShoutRadius);ForestSquad.SpringTrap(this,15f);}
}
// Busca cobertura cercana (fuera de la vista del objetivo, alcanzable, sin alejarse) para emboscar.
bool FindCover(out Vector3 point){
 point=default;float best=float.PositiveInfinity;if(scratch==null)scratch=new NavMeshPath();Vector3 eye=Target.position+Vector3.up*1.6f;float myDist=Vector3.Distance(transform.position,Target.position);
 NavMeshHit origin;if(!NavMesh.SamplePosition(transform.position,out origin,1f,NavMesh.AllAreas))return false;
 for(int i=0;i<16;i++){   // solo en el primer avistamiento: coste acotado
  float a=Random.Range(0f,Mathf.PI*2f),r=Random.Range(1.5f,10f);NavMeshHit h;
  if(!NavMesh.SamplePosition(transform.position+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*r,out h,1.5f,NavMesh.AllAreas))continue;
  float d=Vector3.Distance(h.position,Target.position);
  if(d<Settings.PounceDistance+1f || d>myDist+2f || !ForestSquad.Occluded(eye,h.position+Vector3.up*1.1f,Target,transform))continue;
  if(!NavMesh.CalculatePath(origin.position,h.position,NavMesh.AllAreas,scratch) || scratch.status!=NavMeshPathStatus.PathComplete)continue;
  if(d<best){best=d;point=h.position;}
 }
 return best<float.PositiveInfinity;
}
bool ShouldAmbush(){
 if(!Settings.SquadTactics || Special || Random.value>=Settings.AmbushChance)return false;
 Vector3 me=transform.position-Target.position;me.y=0;
 if(me.magnitude<Settings.AmbushMinDistance || Vector3.Angle(ForestSquad.Facing(Target),me)<60f)return false;   // ya le está mirando: carga
 return FindCover(out lurkPoint);
}
// Oído: el objetivo corre o esquiva cerca aunque no se le vea.
bool Hear(){
 if(!Motor.TargetBody || Settings.HearRadius<=0)return false;
 float speed=Vector3.ProjectOnPlane(Motor.TargetBody.velocity,Vector3.up).magnitude;
 return speed>=Settings.HearSpeed && (Target.position-transform.position).sqrMagnitude<Settings.HearRadius*Settings.HearRadius;
}
// Esquiva lateral: el objetivo empieza un golpe y esta criatura (sin turno) está delante y cerca.
bool TryEvade(Vector3 to){
 if(!targetCombat || Settings.EvadeChance<=0){sawSwing=false;return false;}
 bool swinging=targetCombat.IsAttacking;int idx=targetCombat.ComboIndex;
 bool fresh=swinging && (!sawSwing || idx!=lastSwingIndex);sawSwing=swinging;lastSwingIndex=idx;
 if(!fresh || to.magnitude>3.2f || to.sqrMagnitude<.01f)return false;
 Vector3 fromTarget=-to;fromTarget.y=0;var tf=Target.forward;tf.y=0;
 if(Vector3.Angle(tf,fromTarget)>55f || Random.value>=Settings.EvadeChance*(targetCombat.IsHeavyAttack?1.4f:1f))return false;
 Vector3 side=Vector3.Cross(Vector3.up,to.normalized)*CircleSide;
 evadeDir=(side*.8f-to.normalized*.6f).normalized;if(WallTowards(evadeDir,1.2f))evadeDir=(-side*.8f-to.normalized*.6f).normalized;
 if(WallTowards(evadeDir,1.2f))return false;
 evadeUntil=Time.time+.35f;Evades++;return true;
}
bool WallTowards(Vector3 dir,float distance){NavMeshHit h;return NavMesh.Raycast(transform.position,transform.position+dir*distance,out h,NavMesh.AllAreas);}
bool Sight(){
 if(!Target || !Target.gameObject.activeInHierarchy || Vector3.Distance(transform.position,Target.position)>Settings.Detection)return false;
 // dos alturas: a media altura y a la de la cabeza (los bancos o jardineras bajas no tapan la vista)
 return Ray(.7f,.6f) || Ray(1.6f,1.5f);
}
bool Ray(float from,float to){
 // otros enemigos no tapan la visión (ForestSquad.Occluded los ignora); sin asignaciones por llamada
 return !ForestSquad.Occluded(transform.position+Vector3.up*from,Target.position+Vector3.up*to,transform,Target);
}
void Plan(Vector3 goal){
 if(scratch==null)scratch=new NavMeshPath();   // recarga de scripts en Play deja nulos los campos no serializados
 NavMeshHit origin,dest;
 if(!Agent.enabled || !NavMesh.SamplePosition(transform.position,out origin,.8f,NavMesh.AllAreas))return;
 if(Agent.transform!=transform){if(!Agent.Warp(origin.position))return;}else{if(!Agent.isOnNavMesh)return;Agent.nextPosition=origin.position;}selected=null;
 if(!NavMesh.SamplePosition(goal,out dest,2,NavMesh.AllAreas))return;
 bool direct=NavMesh.CalculatePath(origin.position,dest.position,NavMesh.AllAreas,scratch) && scratch.status==NavMeshPathStatus.PathComplete;planComplete=direct;
 float directLength=0;if(direct){var corners=scratch.corners;for(int i=1;i<corners.Length;i++)directLength+=Vector3.Distance(corners[i-1],corners[i]);}
 if(Links!=null){
 float best=direct?directLength:float.PositiveInfinity;
 foreach(var link in Links){if(!link || !link.isActiveAndEnabled || (link==failedLink && Time.time<failedUntil) || Vector3.Distance(transform.position,link.Start)>16 || !link.DestinationClear(Motor.Body) || Vector3.Distance(link.End,goal)>=Vector3.Distance(link.Start,goal)-.3f)continue;
 if(!NavMesh.CalculatePath(origin.position,link.Start,NavMesh.AllAreas,scratch) || scratch.status!=NavMeshPathStatus.PathComplete)continue;
 float cost=Vector3.Distance(transform.position,link.Start)+Vector3.Distance(link.Start,link.End)+2*Vector3.Distance(link.End,goal);
 if(cost<best-.5f){best=cost;selected=link;}}
 }
 if(selected)planComplete=true;
 Agent.SetDestination(selected?selected.Start:dest.position);Repaths++;
}
// No cambiar de blanco a mitad de un ataque ya anunciado.
float nearestAt;
void SelectNearestHero(){
 if(Time.time<nearestAt || Combo.IsAttacking || (Special && Special.Busy) || (rock && rock.Busy) || Motor.Traversal)return;
 nearestAt=Time.time+.14f;
 var heroes=Personajes.PersonajeJugable.Todos;
 if(heroes.Count==0 || !Target || !Target.GetComponent<Personajes.PersonajeJugable>())return;
 Transform best=null;
 float range=float.PositiveInfinity;
 for(int i=0;i<heroes.Count;i++){
  var p=heroes[i];
  if(!p || !p.isActiveAndEnabled || !p.Health || !p.Health.IsAlive || p.gameObject.scene!=gameObject.scene)continue;
  float d=(p.transform.position-transform.position).sqrMagnitude;
  if(d<range || (d==range && p.transform==Target)){range=d;best=p.transform;}
 }
 if(!best || best==Target)return;
 bool alerted=Engaged;
 SetTarget(best);
 if(alerted)AlertAt(best.position);
}
void Update(){
 if(!Settings || !Motor || !Agent || !Health)return;
 Motor.DesiredVelocity=Vector3.zero;Queued=false;
 if(Agent.enabled && Agent.isOnNavMesh && Motor.Grounded)Agent.nextPosition=transform.position;
 if(!Health.IsAlive){State=Mode.Dead;Motor.StopTraversal();return;}
 if(Reaction.Locked){State=Mode.Interrupted;Motor.StopTraversal();if(Agent.isOnNavMesh)Agent.ResetPath();return;}
 SelectNearestHero();
 if(!Target || !Target.gameObject.activeInHierarchy || !Combo.Target || !Combo.Target.IsAlive){State=Mode.Idle;return;}
 if(Motor.Traversal){State=Mode.Traverse;return;}
 if(Special && Special.Busy){State=Mode.Attack;return;}
 if(Combo.IsAttacking){State=Mode.Attack;wasAttacking=true;QueuedAt=0;return;}
 ForestSquad.Tick(Target,Settings);
 if(rock && rock.Busy){State=Mode.Throw;Vector3 aim=Target.position-transform.position;aim.y=0;Face(aim);return;}
 if(wasAttacking){wasAttacking=false;float pressure=ForestSquad.Pressure(Target);ForestPack.AttackEnded(Target,Settings.TokenGap/pressure);punishUntil=Time.time+Settings.PunishWindow;attackAfter=Time.time+Settings.BetweenCombos/Mathf.Lerp(.5f,1.5f,Settings.Aggressiveness)/pressure;}
 // tras un golpe (ya recuperado del aturdimiento): retrocede mirando al objetivo; si hay muro detrás, se aparta de lado
 if(pendingRetreat>Time.time && Motor.Grounded && Time.time>=punishUntil){pendingRetreat=0;retreatUntil=Time.time+Settings.RetreatSeconds;attackAfter=Mathf.Max(attackAfter,retreatUntil+.25f);Retreats++;}
 if(Time.time<retreatUntil && Motor.Grounded){
  Vector3 from=Target.position-transform.position;from.y=0;
  if(from.sqrMagnitude>.01f){
   Face(from);Vector3 away=-from.normalized;
   if(WallTowards(away,1.2f))away=Vector3.Cross(Vector3.up,from.normalized)*CircleSide;
   if(!WallTowards(away,1.2f)){State=Mode.Retreat;Motor.DesiredVelocity=away*Settings.RetreatSpeed;return;}
  }
  retreatUntil=0;
 }
 if(Time.time<evadeUntil && Motor.Grounded){
  Vector3 at=Target.position-transform.position;at.y=0;Face(at);
  if(!WallTowards(evadeDir,1f)){State=Mode.Evade;Motor.DesiredVelocity=evadeDir*Settings.RetreatSpeed*1.25f;return;}
  evadeUntil=0;
 }
 if(Time.time<punishUntil){State=Mode.Recovery;return;}
 bool sensing=Time.time>=senseAt;
 if(sensing){
 float elapsed=Mathf.Max(.02f,Settings.Repath);senseAt=Time.time+elapsed;
 Visible=Sight();
 bool heard=!Visible && Hear();
 if(heard){LastKnown=Target.position;seenPosition=Target.position;lastSeen=Time.time;searchStart=0;if(!remembered){remembered=true;alertUntil=Time.time+Mathf.Max(.2f,Settings.ReactionTime);if(ForestSquad.Shout(this,Target.position,Settings.ShoutRadius)>0)Shouts++;}}
 if(Visible){estimatedVelocity=Vector3.Lerp(estimatedVelocity,(Target.position-seenPosition)/elapsed,.35f);estimatedVelocity=Vector3.ClampMagnitude(estimatedVelocity,8);seenPosition=Target.position;LastKnown=Target.position;lastSeen=Time.time;
 if(!remembered){alertUntil=Time.time+Mathf.Max(.2f,Settings.ReactionTime+Random.Range(-Settings.ReactionVariation,Settings.ReactionVariation));remembered=true;
 // primer avistamiento: emboscar si está lejos y no le mira; si no, gritar al grupo y cargar
 if(ShouldAmbush()){lurking=true;lurkSince=Time.time;Plan(lurkPoint);}
 else if(ForestSquad.Shout(this,Target.position,Settings.ShoutRadius)>0)Shouts++;}
 searchStart=0;}
 }
 if(!remembered){State=Mode.Idle;return;}
 if(Time.time<alertUntil){State=Mode.Alert;return;}
 if(lurking){
  // emboscada: quieto tras la cobertura (o acercándose a ella sigilosamente) hasta que el objetivo se acerca, le descubre o se cansa
  State=Mode.Lurk;Vector3 tt=Target.position-transform.position;tt.y=0;
  bool spotted=Visible && tt.magnitude<12f && Vector3.Angle(ForestSquad.Facing(Target),-tt)<30f;
  if(tt.magnitude<Settings.PounceDistance || spotted || Time.time-lurkSince>Settings.AmbushMaxWait || tt.magnitude>Settings.Detection*1.5f)Pounce();
  else{
   Vector3 lp=lurkPoint-transform.position;lp.y=0;
   if(lp.magnitude>.4f && Agent.isOnNavMesh && !Agent.pathPending && Agent.hasPath){Vector3 st=Agent.steeringTarget-transform.position;st.y=0;if(st.sqrMagnitude>.01f){Face(st);Motor.DesiredVelocity=st.normalized*Settings.WalkSpeed*1.3f;}}
   else Face(tt);
   return;
  }
 }
 Vector3 goal=LastKnown;
 if(Visible)goal+=estimatedVelocity*Settings.Prediction;
 if(Visible && Settings.SquadTactics){
  Vector3 flat=Target.position-transform.position;flat.y=0;
  if(Role==ForestSquad.Role.Interceptor)goal=Target.position+ForestSquad.TargetVelocity(Target)*Settings.InterceptLead;   // corta la huida
  else if(Role==ForestSquad.Role.Flanker && flat.magnitude>Combo.Settings.WaitRing+2f)goal=ForestSquad.BehindPoint(Target,Combo.Settings.WaitRing);   // llega por la espalda
 }
 if(!Visible && Time.time-lastSeen>Settings.Memory){
 if(searchStart==0)searchStart=Time.time;
 if(Time.time-searchStart>Settings.SearchSeconds){remembered=false;State=Mode.Idle;return;}
 State=Mode.Search;
 if(Time.time>=searchAt){searchAt=Time.time+1.2f;float a=(Time.time-searchStart)*2;NavMeshHit h;if(NavMesh.SamplePosition(LastKnown+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*2,out h,2,NavMesh.AllAreas))Plan(h.position);}
 } else {
 State=Role==ForestSquad.Role.Interceptor && Visible?Mode.Intercept:Mode.Chase;
 if(sensing)Plan(goal);
 }
 Vector3 to=(Visible?Target.position:LastKnown)-transform.position;to.y=0;
 // grupo: cerca del objetivo hace cola; solo ataca a quien le toca y el resto rodea en su puesto
 float ring=Combo.Settings.WaitRing;
 // el lanzador espera más lejos: su radio de "cerca" incluye su distancia de espera (si no, oscila entre perseguir y esperar)
 bool near=Visible && Motor.Grounded && to.magnitude<ring+3f+(Role==ForestSquad.Role.Thrower?Settings.ThrowerStandOff:0f);
 Ready=Combo.HasTurn && Time.time>=attackAfter && !(Settings.PreferThrower && to.magnitude>ring);   // el hondero a distancia no ocupa la cola de turnos
 if(!near)QueuedAt=0;else{Queued=true;if(QueuedAt<=0)QueuedAt=Time.time;}
 bool turnNow=near && Combo.HasTurn && Time.time>=attackAfter && ForestPack.GapOver(Target) && ForestPack.IsNext(this);
 if(near && !turnNow && TryEvade(to)){State=Mode.Evade;return;}   // quien tiene el turno no esquiva: ataca
 if(TryThrow(to)){State=Mode.Throw;return;}
 if(Settings.Coordinate && near && ForestPack.Count(Target)>1){
  // el hondero no busca el cuerpo a cuerpo: solo pelea si el objetivo se le echa encima
  bool myTurn=turnNow && !(Settings.PreferThrower && to.magnitude>ring);
  if(!myTurn){turnSince=0;Flank(to,ring,sensing);return;}
  if(turnSince<=0)turnSince=Time.time;else if(Time.time-turnSince>Settings.QueueTimeout){QueuedAt=Time.time;turnSince=0;}  // no logra alcanzarlo: cede el turno al siguiente
 } else {
 // con turno pero esperando el siguiente combo: lo sigue pegado (sin retroceder al anillo); si se aleja, persigue abajo
 if(Visible && Motor.Grounded && Settings.FollowDuringCooldown && Combo.HasTurn && Time.time<attackAfter && to.magnitude<=Settings.FollowDistance){
  Face(to);return;
 }
 // sin turno de ataque (otro enemigo ya ataca) o aún esperando entre combos: rodear en el anillo mirándolo
 if(Visible && Motor.Grounded && (!Combo.HasTurn || (!Settings.FollowDuringCooldown && Time.time<attackAfter)) && to.magnitude<Combo.Settings.WaitRing+1.5f){
  State=Mode.Chase;Face(to);
  float err=to.magnitude-Combo.Settings.WaitRing;
  Vector3 radial=to.normalized*Mathf.Clamp(err,-1f,1f);
  Vector3 side=Vector3.Cross(Vector3.up,to.normalized)*CircleSide*.5f;   // cada uno rodea hacia un lado
  Motor.DesiredVelocity=Vector3.ClampMagnitude(radial+side,1f)*Settings.WalkSpeed;
  return;
 }
 }
 if(Visible && Motor.Grounded && Mathf.Abs(Target.position.y-transform.position.y)<MeleeHeightTolerance && to.magnitude<=Mathf.Min(Settings.AttackDistance,Combo.Settings.Range) && Time.time>=attackAfter){
 Face(to);
 if(TurnAngle<12 && Combo.TryBegin()){Captures++;QueuedAt=0;turnSince=0;State=Mode.Attack;wasAttacking=true;return;}
 }
 if(State==Mode.Recovery){Face(to);return;}
 if(selected && Vector3.Distance(transform.position,selected.Start)<.35f){
 if(Motor.TryTraverse(selected)){State=Mode.Traverse;selected=null;return;}failedLink=selected;failedUntil=Time.time+2;selected=null;senseAt=Time.time+.5f;return;
 }
 if(Agent.isOnNavMesh && !Agent.pathPending && Agent.hasPath){
 Vector3 d=Agent.steeringTarget-transform.position;d.y=0;
 if(d.magnitude>Settings.Precision){Face(d);Motor.DesiredVelocity=d.normalized*(State==Mode.Search?Settings.WalkSpeed:ChaseSpeed());}
 }
}
// Persecución: igual que el objetivo (carrera incluida), nunca por debajo de Speed ni por encima de MaxFollowSpeed.
[System.NonSerialized] public float MeleeHeightTolerance=.2f;
float ChaseSpeed(){
 float boost=Time.time<pounceUntil?Settings.PounceBoost:1f;
 return BaseChaseSpeed()*boost;
}
float BaseChaseSpeed(){
 if(!Settings.MatchTargetSpeed || !Motor.TargetBody)return Settings.Speed;
 float target=Vector3.ProjectOnPlane(Motor.TargetBody.velocity,Vector3.up).magnitude;
 return Mathf.Clamp(target*Settings.FollowSpeedFactor,Settings.Speed,Mathf.Max(Settings.Speed,Settings.MaxFollowSpeed));
}
// Espera su turno en el puesto repartido por ForestPack, mirando al objetivo; de vez en cuando amaga acercándose.
void Flank(Vector3 to,float ring,bool sensing){
 State=Mode.Flank;Face(to);
 if(feintAt<=0)feintAt=Time.time+Random.Range(1.5f,Settings.FeintEvery);
 if(Time.time>=feintAt){feintAt=Time.time+Settings.FeintEvery*Random.Range(.7f,1.3f);feintUntil=Time.time+.45f;Feints++;}
 bool feint=Time.time<feintUntil;
 // flanqueador: espera en la espalda del objetivo; lanzador: más lejos, fuera del alcance de la espada
 Vector3 slot=ForestPack.SlotPoint(this,Role==ForestSquad.Role.Thrower?ring+Settings.ThrowerStandOff:(feint?ring*.62f:ring));
 if(Role==ForestSquad.Role.Flanker)slot=ForestSquad.BehindPoint(Target,feint?ring*.62f:ring);
 Vector3 d=slot-transform.position;d.y=0;
 // si el puesto queda tras un muro, rodea por la NavMesh en lugar de en línea recta
 NavMeshHit wall;
 if(d.magnitude>.6f && NavMesh.Raycast(transform.position,slot,out wall,NavMesh.AllAreas)){
  if(sensing)Plan(slot);
  if(Agent.isOnNavMesh && !Agent.pathPending && Agent.hasPath){d=Agent.steeringTarget-transform.position;d.y=0;}
 }
 Vector3 sep=ForestPack.Separation(this,1.4f);
 if(d.magnitude<.3f && sep.sqrMagnitude<.01f)return;
 float speed=feint || d.magnitude>3f?Settings.Speed:Settings.WalkSpeed;
 Vector3 dir=d.magnitude>.3f?d.normalized:Vector3.zero;
 Motor.DesiredVelocity=Vector3.ClampMagnitude(dir+sep*.8f,1f)*speed;
}
// Roca: el lanzador del grupo, o cualquiera si el objetivo está fuera de su alcance (subido a un muro, sin ruta) más de 1,2 s.
bool TryThrow(Vector3 to){
 if(BlockRockThrows || !Settings.Throws || Special || !Visible || !Motor.Grounded || Combo.IsAttacking)return false;
 bool unreachable=!planComplete || Target.position.y-transform.position.y>2.2f;
 if(!unreachable)unreachableSince=0;else if(unreachableSince<=0)unreachableSince=Time.time;
 bool stuck=unreachableSince>0 && Time.time-unreachableSince>1.2f;
 if(Role!=ForestSquad.Role.Thrower && !stuck)return false;
 if(!stuck && ForestCreatureCombo.AttackersOn(Combo.Target,Combo)>0)return false;   // no apilar la roca sobre el combo de un aliado (revisión Codex)
 float d=to.magnitude;
 if(d<Settings.ThrowMinDistance || d>Settings.ThrowMaxDistance || Time.time<nextThrow || !ForestSquad.ThrowAllowed(Target))return false;
 if(!rock)rock=ForestRockThrow.For(this);
 if(!rock.Begin())return false;
 nextThrow=Time.time+Settings.ThrowCooldown*Random.Range(.8f,1.2f);RocksThrown++;ForestSquad.Thrown(Target,Settings.ThrowTelegraph+.2f);Face(to);return true;
}
float circleSide;
float CircleSide=>circleSide!=0?circleSide:(circleSide=Random.value<.5f?-1f:1f);
void Face(Vector3 direction){if(direction.sqrMagnitude<.001f)return;var desired=Quaternion.LookRotation(direction);TurnAngle=Quaternion.Angle(transform.rotation,desired);transform.rotation=Quaternion.RotateTowards(transform.rotation,desired,Settings.TurnSpeed*Time.deltaTime);}
}
}