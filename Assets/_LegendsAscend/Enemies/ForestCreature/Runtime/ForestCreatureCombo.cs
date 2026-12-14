using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Experimental.Animations;
using LegendsAscend.Combat;
namespace LegendsAscend.Enemies {
public sealed class ForestCreatureCombo:MonoBehaviour {
public ForestComboSettings Settings; public Health Health; public CombatReaction Reaction; public Animator Animator;
public Health Target; public CombatReaction TargetReaction; public Transform[] Claws;
bool anticipating,captured;float anticipation;
public bool IsAnticipating=>anticipating;
public bool IsAttacking=>anticipating || index>=0 || ExternalAttack;
// Ataque de otro componente (especial del yeti): el motor se detiene y el cerebro no inicia el combo mientras dure.
[System.NonSerialized] public bool ExternalAttack;
// Cuando el corte emite una onda, solo esa onda resuelve el contacto.
[System.NonSerialized] public bool WaveContact;
/// <summary>Empieza el zarpazo i (0..2).</summary>
public event System.Action<int> Swing;
public event System.Action<int> Cut;
/// <summary>Zarpazo i aplicado al objetivo en ese punto.</summary>
public event System.Action<int,Vector3> Struck;
string AttackName(int i)=>(Settings && !string.IsNullOrEmpty(Settings.AttackPrefix)?Settings.AttackPrefix:"Forest.Claw")+(i+1);
// remate lanzador: suelta la captura justo antes del golpe para que la reacción lo lance (no empuja)
void PrepareLast(int i){if(i==2 && Settings.LaunchOnLast && captured && TargetReaction){TargetReaction.CancelCapture();captured=false;}}
void AfterHit(int i,Vector3 p){Landed++;if(i==2 && !Settings.LaunchOnLast)TargetReaction.Push(transform.forward*Settings.LastPush);Struck?.Invoke(i,p);} public int CurrentHit=>index+1; public int Landed {get;private set;}
int index=-1; float time,cooldown;bool struck;uint swing; PlayableGraph graph;AnimationPlayableOutput output;AnimationClipPlayable clip;AnimatorControllerPlayable controller;float fade;
void Awake(){if(Animator){Animator.applyRootMotion=false;graph=PlayableGraph.Create(name+"_ClawCombo");output=AnimationPlayableOutput.Create(graph,"Claws",Animator);output.SetWeight(0);output.SetSortingOrder(10);output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);if(Settings && Settings.Controller){controller=AnimatorControllerPlayable.Create(graph,Settings.Controller);output.SetSourcePlayable(controller);}graph.Play();}}
void OnEnable(){if(Health)Health.Died+=Death;}
void OnDisable(){if(Health)Health.Died-=Death;Cancel();}
void OnDestroy(){if(graph.IsValid())graph.Destroy();}
void Death(Health h){Cancel();}
[ContextMenu("Probar combo (solo Play)")] void PreviewCombo(){if(Application.isPlaying)TryBegin();}
// Turnos de ataque compartidos por todos los enemigos del grupo (por objetivo): evita combos simultáneos.
static readonly System.Collections.Generic.List<ForestCreatureCombo> attackers=new System.Collections.Generic.List<ForestCreatureCombo>();
public static int AttackersOn(Health target,ForestCreatureCombo except){int n=0;foreach(var a in attackers)if(a && a!=except && a.Target==target)n++;return n;}
/// <summary>Hay turno libre para atacar a su objetivo (o ya lo tiene).</summary>
public bool HasTurn=>!Settings || !Target || attackers.Contains(this) || AttackersOn(Target,this)<Settings.MaxAttackersPerTarget;
public bool TryBegin(){
 if(!HasTurn)return false;
 if(!Settings || !Health || !Health.IsAlive || !Target || !Target.gameObject.activeInHierarchy || !Target.IsAlive || !TargetReaction || TargetReaction.Locked || IsAttacking || Time.time<cooldown || (Reaction && Reaction.Locked))return false;
 if(Settings.Clips.Length!=3 || System.Array.Exists(Settings.Clips,c=>!c))return false;
 if(Reaction && Reaction.Body && !Reaction.Body.isGrounded)return false;
 Vector3 d=Target.transform.position-transform.position;
 if(d.magnitude>Settings.Range || Vector3.Angle(transform.forward,Vector3.ProjectOnPlane(d,Vector3.up))>Settings.FacingAngle || Blocked())return false;
 anticipating=true;anticipation=0;captured=false;if(!attackers.Contains(this))attackers.Add(this);return true;
}
bool Commit(){
 Vector3 d=Target.transform.position-transform.position;
 if(d.magnitude>Settings.Range || Vector3.Angle(transform.forward,Vector3.ProjectOnPlane(d,Vector3.up))>Settings.FacingAngle || Blocked() || TargetReaction.Locked)return false;
 d.y=0;if(d.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(d);
 if(Animator)Animator.speed=1;
 Begin(0);return true;
}
static readonly RaycastHit[] blockHits=new RaycastHit[16];
bool Blocked(){
 var a=transform.position+Vector3.up*.6f;var b=Target.transform.position+Vector3.up*.6f;
 int n=Physics.RaycastNonAlloc(a,(b-a).normalized,blockHits,(b-a).magnitude,~0,QueryTriggerInteraction.Ignore);   // sin asignaciones por cuadro
 for(int i=0;i<n;i++)if(!blockHits[i].transform.IsChildOf(transform) && !blockHits[i].transform.IsChildOf(Target.transform))return true;
 return false;
}
void Begin(int i){index=i;time=0;struck=false;swing++;Swing?.Invoke(i);
 if(controller.IsValid()){controller.SetSpeed(Settings.PlaybackSpeed);controller.CrossFadeInFixedTime("Claw"+(i+1),Settings.Blend,0,0);output.SetSourcePlayable(controller);}else{if(clip.IsValid())clip.Destroy();clip=AnimationClipPlayable.Create(graph,Settings.Clips[i]);clip.SetApplyFootIK(false);clip.SetTime(0);clip.SetSpeed(Settings.PlaybackSpeed);output.SetSourcePlayable(clip);}if(i==0)fade=Mathf.Max(fade,0f);}   // entra con fundido en Update (antes peso 1 en un cuadro)
void Update(){
 if(anticipating){
 if(!Health.IsAlive || !Target || !Target.IsAlive || (Reaction && Reaction.Locked)){Cancel();return;}
 anticipation+=Time.deltaTime;if(anticipation<Settings.Telegraph)return;
 anticipating=false;if(!Commit()){anticipating=true;Cancel();}return;
 }
 if(index<0){if(fade>0){fade=Mathf.MoveTowards(fade,0,Time.deltaTime/.18f);output.SetWeight(fade);}return;}
 if(!Health.IsAlive || !Target || !Target.gameObject.activeInHierarchy || !Target.IsAlive || (Reaction && Reaction.Locked) || (!WaveContact && TargetReaction && TargetReaction.State!=CombatReaction.Phase.Normal && TargetReaction.State!=CombatReaction.Phase.Ready)){Cancel();return;}
 fade=Mathf.MoveTowards(fade,1,Time.deltaTime/Mathf.Max(.01f,Settings.Blend));output.SetWeight(fade);
 float prev=time;time+=Time.deltaTime*Settings.PlaybackSpeed;   // ventanas en tiempo de clip
 if((prev==0 || prev<Settings.ContactStart[index]) && time>=Settings.ContactStart[index] && time>prev)Cut?.Invoke(index);
 if(WaveContact){
  if(time>=Settings.ChainAt[index]){if(index<2)Begin(index+1);else Cancel();}
  return;
 }
 Vector3 toT=Vector3.ProjectOnPlane(Target.transform.position-transform.position,Vector3.up);
 // paso de entrada en el primer zarpazo: la garra llega al objetivo (el mismo CharacterController, sin atravesar)
 if(index==0 && !struck && time<=Settings.ContactEnd[0] && toT.magnitude>Settings.StepInDistance && Reaction && Reaction.Body && Reaction.Body.enabled){
  float step=Mathf.Min(toT.magnitude-Settings.StepInDistance,Settings.StepInSpeed*Time.deltaTime);
  Reaction.Body.Move(toT.normalized*step);transform.rotation=Quaternion.LookRotation(toT.normalized);
 }
 // atrapado tras el primer impacto: los golpes 2 y 3 conectan sí o sí en su ventana (el jugador está retenido delante)
 if(!struck && captured && index>0 && time>=Settings.ContactStart[index] && TargetReaction.State==CombatReaction.Phase.Normal){
  struck=true;var p=Target.transform.position+Vector3.up;PrepareLast(index);
  var rr=Target.TakeDamage(new DamageRequest(gameObject,swing,AttackName(index),Settings.Damage[index],p,RollCritical(index)));
  if(rr.Applied)AfterHit(index,p);
 }
 // primer zarpazo: si en su ventana el objetivo está delante y al alcance, conecta aunque la esfera de la garra no lo roce
 if(!struck && index==0 && time>=Settings.ContactStart[0] && prev<=Settings.ContactEnd[0] && toT.magnitude<=Settings.Range && Vector3.Angle(transform.forward,toT)<=Settings.FacingAngle && !Blocked()){
  struck=true;var r0=Target.TakeDamage(new DamageRequest(gameObject,swing,AttackName(0),Settings.Damage[0],Target.transform.position+Vector3.up,RollCritical(0)));
  if(r0.Applied){Struck?.Invoke(0,Target.transform.position+Vector3.up);Landed++;float remaining=(Settings.ChainAt[0]-time+Settings.ChainAt[1]+Settings.ChainAt[2])/Settings.PlaybackSpeed+.15f;captured=TargetReaction.Capture(remaining);}
 }
 if(!struck && time>=Settings.ContactStart[index] && prev<=Settings.ContactEnd[index] && !Blocked()){
 // La ventana temporal y el contacto físico de la garra son necesarios.
 foreach(var claw in Claws)if(claw){
 var cols=Physics.OverlapSphere(claw.position,Settings.ClawRadius,~0,QueryTriggerInteraction.Collide);
 foreach(var c in cols)if(c.GetComponentInParent<Health>()==Target){
 struck=true;PrepareLast(index);var r=Target.TakeDamage(new DamageRequest(gameObject,swing,AttackName(index),Settings.Damage[index],claw.position,RollCritical(index)));
 // primer impacto que hace daño (no si el jugador es inmune, p. ej. con X): queda atrapado para los 3 golpes
 if(r.Applied && index==0 && !captured){float remaining=(Settings.ChainAt[0]-time+Settings.ChainAt[1]+Settings.ChainAt[2])/Settings.PlaybackSpeed+.15f;captured=TargetReaction.Capture(remaining);}
 if(r.Applied)AfterHit(index,claw.position);break;
 } if(struck)break;
 }}
 if(time>=Settings.ChainAt[index]){if(index<2)Begin(index+1);else Cancel();}
}
// crítico del zarpazo (provisional): no cambia el daño; la reacción de la víctima cae y se levanta
bool RollCritical(int i)=>Settings.CriticalChance!=null && i>=0 && i<Settings.CriticalChance.Length && Random.value<Settings.CriticalChance[i];
public void Cancel(){attackers.Remove(this);if(!anticipating && index<0)return;anticipating=false;index=-1;cooldown=Time.time+(Settings?Settings.Cooldown:0);if(captured && TargetReaction)TargetReaction.CancelCapture();captured=false;}
}
}