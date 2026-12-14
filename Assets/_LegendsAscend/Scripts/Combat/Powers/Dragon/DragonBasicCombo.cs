using System.Collections.Generic;
using LegendsAscend.Presentation.SwordCombo;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
namespace LegendsAscend.Combat.Powers.Dragon {
// The owning style selector calls TrySetEquipped only after resolving unlocked power.
// No unlock decision, extra input binding, physics driver or VFX is created here.
[DefaultExecutionOrder(275),DisallowMultipleComponent]
public sealed class DragonBasicCombo:MonoBehaviour {
 public DragonBasicSettings Settings;
 public SwordComboAttack Sword;
 public bool Equipped {get;private set;}
 public bool IsAttacking=>index>=0;
 public bool IsEnding=>ending;
 public int CurrentAttack=>index+1;
 public int AttackCount {get;private set;}
 public int Hits {get;private set;}
 public float AttackTime=>time;
 public float OutputWeight=>IsAttacking?Mathf.SmoothStep(0,1,weight):0;
 Transform hand,indexFinger,pinky;
 public const string Prefix="Dragon.Basic";
 public const string Finisher="Dragon.BasicFinisher";
 public static bool IsDragonHit(string id)=>id!=null&&id.StartsWith(Prefix,System.StringComparison.Ordinal);
 PlayableGraph graph;AnimationMixerPlayable mixer;AnimationPlayableOutput output;
 AnimationClipPlayable clip,previous;float fade,time,weight;int index=-1,pending;
 bool ending,contact,ownsLock,savedSuppression;uint swing;
 // 10-12 (Claude): avance según los pasos del clip + arrastre del enemigo enganchado; la locomoción se pausa como en
 // el básico de espada y se devuelve siempre en Stop.
 Transform hips;bool lockedLocomotion;float travelScale=1f,verticalSpeed;int airFrames;Vector2 lastTravel;
 Vector3 fwd,right;CombatReaction hooked;
 public int CarryFrames {get;private set;}
 public float Travelled {get;private set;}
 readonly HashSet<IDamageable> struck=new HashSet<IDamageable>();
 public bool Initialize(){
  if(!Sword)Sword=GetComponent<SwordComboAttack>();
  if(!Settings)Settings=Resources.Load<DragonBasicSettings>(DragonBasicSettings.ResourcePath);
  if(!Sword||!Settings||!Settings.Valid)return false;
  if(graph.IsValid())return true;
  foreach(var t in Sword.Animator.GetComponentsInChildren<Transform>(true)){
   if(t.name=="Hips"&&!hips)hips=t;
   if(t.name=="Right_Hand")hand=t;else if(t.name=="Right_IndexProximal")indexFinger=t;else if(t.name=="Right_PinkyProximal")pinky=t;
  }
  graph=PlayableGraph.Create(name+"_DragonBasics");
  mixer=AnimationMixerPlayable.Create(graph,2);
  output=AnimationPlayableOutput.Create(graph,"Dragon basics",Sword.Animator);output.SetSourcePlayable(mixer);output.SetWeight(0);
  return true;
 }
 public bool TrySetEquipped(bool equipped){
  if(IsAttacking||!Initialize()||Sword.IsAttacking||Sword.Invocation.IsInvoking||Sword.Invocation.ExternalLock)return false;
  if(Equipped==equipped)return true;
  if(equipped){savedSuppression=Sword.SuppressBasicInput;Sword.SuppressBasicInput=true;}
  else Sword.SuppressBasicInput=savedSuppression;
  Equipped=equipped;return true;
 }
 void Update(){
  if(!Equipped||!Settings||!Sword)return;
  var inv=Sword.Invocation;
  var health=GetComponent<Health>();var reaction=GetComponent<CombatReaction>();
  bool hurt=(health&&!health.IsAlive)||(reaction&&reaction.Locked);
  if(hurt||!inv.IsEquipped||inv.IsInvoking||!Sword.isActiveAndEnabled||Sword.Locomotion.IsRolling||Sword.Locomotion.IsAirborne){Stop();return;}
  bool press=Sword.LightPressedThisFrame&&(!Sword.RequireLockedCursor||Cursor.lockState==CursorLockMode.Locked);
  if(index<0){
   if(press&&!inv.ExternalLock&&!Sword.IsAttacking&&Sword.Body.isGrounded&&Sword.Locomotion.enabled&&!Sword.Locomotion.IsRolling&&!Sword.Locomotion.IsAirborne){
    inv.ExternalLock=true;ownsLock=true;Begin(0);
   }
   return;
  }
  var b=Settings.Blows[index];
  if(press&&!ending&&index<Settings.Blows.Length-1&&BasicChainWindow.Open(time,b.End,1f,b.Start))pending=1;
  if(!ending){
   time=Mathf.Min(time+Time.deltaTime,b.End);
   if(!contact&&time>=b.Impact){contact=true;Impact();}
   if(!Advance(b))return;
   if(time>=b.End){if(pending>0&&index<Settings.Blows.Length-1){pending--;Begin(index+1);b=Settings.Blows[index];}else{ending=true;ReleaseLocomotion();}}
   weight=Mathf.MoveTowards(weight,1,Time.deltaTime/Mathf.Max(.001f,Settings.BlendIn));
  }else {weight=Mathf.MoveTowards(weight,0,Time.deltaTime/Mathf.Max(.001f,Settings.BlendOut));if(weight==0){Stop();return;}}
  // Clamp at the segment boundary: the next strike inside the source take never leaks into the exit blend.
  clip.SetTime(time);
  fade=Mathf.Max(0,fade-Time.deltaTime);float f=fade/Mathf.Max(.001f,Settings.ChainBlend);
  mixer.SetInputWeight(0,1-f);mixer.SetInputWeight(1,f);output.SetWeight(Mathf.SmoothStep(0,1,weight));
 }
 void Begin(int next){
  if(previous.IsValid()){graph.Disconnect(mixer,1);previous.Destroy();}
  if(clip.IsValid()){graph.Disconnect(mixer,0);previous=clip;graph.Connect(previous,0,mixer,1);fade=Settings.ChainBlend;}
  if(index<0){   // desde reposo: pausar la locomoción y fijar ejes y escala del avance
   var loco=Sword.Locomotion;if(loco&&loco.enabled){loco.enabled=false;lockedLocomotion=true;}
   fwd=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;right=Vector3.Cross(Vector3.up,fwd);
   travelScale=hips?Mathf.Clamp((hips.position.y-transform.position.y)/Mathf.Max(.05f,Settings.SourceHipsHeight),.2f,5f):1f;
   verticalSpeed=0;airFrames=0;hooked=null;
  }
  index=next;time=Settings.Blows[index].Start;lastTravel=SampleTravel(Settings.Blows[index],time);ending=contact=false;AttackCount++;swing++;struck.Clear();
  clip=AnimationClipPlayable.Create(graph,Settings.Blows[index].Clip);clip.SetApplyFootIK(false);clip.SetSpeed(0);clip.SetTime(time);
  graph.Connect(clip,0,mixer,0);mixer.SetInputWeight(0,1);graph.Play();
 }
 void Impact(){
  var b=Settings.Blows[index];Vector3 origin=transform.position+Vector3.up*Settings.Height,center=origin+transform.forward*Settings.Forward;
  foreach(var c in Physics.OverlapSphere(center,Settings.Radius,~0,QueryTriggerInteraction.Collide)){
   var d=c.GetComponentInParent<IDamageable>();
   if(d==null||!d.IsAlive||!d.DamageRoot||d.DamageRoot.IsChildOf(transform)||transform.IsChildOf(d.DamageRoot)||!struck.Add(d))continue;
   Vector3 point=c.ClosestPoint(center),delta=point-origin;bool blocked=false;
   foreach(var h in Physics.RaycastAll(origin,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))
    if(!h.transform.IsChildOf(transform)&&!h.transform.IsChildOf(d.DamageRoot)){blocked=true;break;}
   if(!blocked&&d.TakeDamage(new DamageRequest(gameObject,swing,index==Settings.Blows.Length-1?Finisher:Prefix+(index+1),b.Damage,point,false)).Applied){Hits++;var r=d.DamageRoot.GetComponent<CombatReaction>();if(r)hooked=r;}
  }
 }
 // Mueve el MISMO CharacterController con el avance del clip (colisiones y gravedad reales). false = combo abortado.
 bool Advance(DragonBasicSettings.Blow b){
  float dt=Time.deltaTime;var body=Sword.Body;
  Vector2 p=SampleTravel(b,time),dl=(p-lastTravel)*travelScale;lastTravel=p;
  Vector3 d=fwd*dl.x+right*dl.y;
  bool hook=hooked&&hooked.Health&&hooked.Health.IsAlive;
  if(hook&&(!Settings.CarryTarget||!hooked.CanBeCarried)){
   // receptor lanzado/derribado o sin arrastre: avanzar solo hasta HookedMinGap (nunca pasarle por encima)
   Vector3 to=Vector3.ProjectOnPlane(hooked.transform.position-transform.position,Vector3.up);
   float along=Vector3.Dot(to,fwd),step=Vector3.Dot(d,fwd);
   if(along>0f&&step>0f&&along-step<Settings.HookedMinGap)d-=fwd*(step-Mathf.Max(0f,along-Settings.HookedMinGap));
  }
  verticalSpeed=body.isGrounded?-2f:verticalSpeed+Sword.Locomotion.gravity*dt;
  Vector3 before=transform.position;
  body.Move(d+Vector3.up*(verticalSpeed*dt));
  Vector3 moved=Vector3.ProjectOnPlane(transform.position-before,Vector3.up);Travelled+=moved.magnitude;
  // el receptor enganchado recibe lo que el atacante avanzó DE VERDAD (pared o borde frenan a los dos)
  if(hook&&Settings.CarryTarget&&hooked.CanBeCarried&&moved.sqrMagnitude>1e-8f){
   if(moved.sqrMagnitude>d.sqrMagnitude)moved=moved.normalized*d.magnitude;
   hooked.CarryAlong(moved,transform);CarryFrames++;
  }
  airFrames=body.isGrounded?0:airFrames+1;
  if(airFrames>=3){Stop();return false;}   // el avance salió de un borde: la locomoción se encarga de la caída
  return true;
 }
 static Vector2 SampleTravel(DragonBasicSettings.Blow b,float t){
  var f=b.TravelForward;if(f==null||f.Length==0)return Vector2.zero;var s=b.TravelSide;
  float x=Mathf.Max(0f,t)*30f;int i=Mathf.Min(Mathf.FloorToInt(x),f.Length-1),j=Mathf.Min(i+1,f.Length-1);float u=Mathf.Clamp01(x-i);
  float side=s!=null&&s.Length==f.Length?Mathf.Lerp(s[i],s[j],u):0f;
  return new Vector2(Mathf.Lerp(f[i],f[j],u),side);
 }
 void ReleaseLocomotion(){
  if(lockedLocomotion&&Sword&&Sword.Locomotion){
   Sword.Locomotion.ResetAfterExternalAction(false,airFrames>0?verticalSpeed:0f,airFrames>0);Sword.Locomotion.enabled=true;
  }
  lockedLocomotion=false;
 }
 void Stop(){
  ReleaseLocomotion();hooked=null;
  if(ownsLock&&Sword&&Sword.Invocation)Sword.Invocation.ExternalLock=false;ownsLock=false;
  index=-1;pending=0;ending=contact=false;weight=0;
  if(output.IsOutputValid())output.SetWeight(0);if(graph.IsValid())graph.Stop();
  if(previous.IsValid()){graph.Disconnect(mixer,1);previous.Destroy();previous=default;}
  if(clip.IsValid()){graph.Disconnect(mixer,0);clip.Destroy();clip=default;}fade=0;
 }
 void LateUpdate(){
  if(!IsAttacking||!hand||!indexFinger||!pinky||!Sword.Invocation.Weapon)return;
  var w=Sword.Invocation.Weapon.transform;Vector3 axis=(indexFinger.position-pinky.position).normalized;
  Vector3 flat=Vector3.ProjectOnPlane(hand.forward,axis);if(flat.sqrMagnitude<1e-6f)flat=Vector3.ProjectOnPlane(hand.right,axis);
  if(axis.sqrMagnitude>.5f&&flat.sqrMagnitude>1e-6f)w.localRotation=Quaternion.Slerp(Quaternion.identity,Quaternion.Inverse(w.parent.rotation)*Quaternion.LookRotation(flat.normalized,axis),OutputWeight);
 }
 void OnDisable(){Stop();if(Equipped&&Sword)Sword.SuppressBasicInput=savedSuppression;Equipped=false;}
 void OnDestroy(){if(graph.IsValid())graph.Destroy();}
 [ContextMenu("Preview Dragon basics (Play Mode only)")]
 void Preview(){if(Application.isPlaying)TrySetEquipped(true);}
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Install(){
  AddAll();UnityEngine.SceneManagement.SceneManager.sceneLoaded-=Loaded;UnityEngine.SceneManagement.SceneManager.sceneLoaded+=Loaded;
 }
 static void Loaded(UnityEngine.SceneManagement.Scene s,UnityEngine.SceneManagement.LoadSceneMode m)=>AddAll();
 static void AddAll(){foreach(var s in FindObjectsByType<SwordComboAttack>(FindObjectsInactive.Include))if(!s.GetComponent<DragonBasicCombo>())s.gameObject.AddComponent<DragonBasicCombo>();}
}
}
