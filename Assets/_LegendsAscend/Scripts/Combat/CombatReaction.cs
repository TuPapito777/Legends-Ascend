using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Experimental.Animations;
using LegendsAscend.Testing;
namespace LegendsAscend.Combat {
// Estado físico compartido. El motor existente llama StepMotion; la presentación solo lee este estado.
[DefaultExecutionOrder(12000)]
public sealed class CombatReaction : MonoBehaviour {
public enum Phase { Ready, Normal, Slam, Rise, Hold, Fall, Recover, Dead, Slide }
public Health Health; public CharacterController Body; public Animator Animator;
public CombatReactionSettings Settings;
[Tooltip("Canonical Ren skeleton: enables existing humanoid pose corrections on Generic clips.")]
public bool UseGenericBoneMapping;
[System.NonSerialized] public bool LaunchOnSkillV;
bool SupportsHumanoidPose => Animator && (Animator.isHuman || UseGenericBoneMapping);
readonly System.Collections.Generic.Dictionary<HumanBodyBones,Transform> genericPoseBones = new System.Collections.Generic.Dictionary<HumanBodyBones,Transform>();
Transform ResolveHumanBone(HumanBodyBones id) {
 if(!Animator || id==HumanBodyBones.LastBone)return null;
 if(Animator.isHuman)return Animator.GetBoneTransform(id);
 if(!UseGenericBoneMapping)return null;
 if(genericPoseBones.TryGetValue(id,out var cached))return cached;
 string name=id.ToString().Replace("Little","Pinky");
 if(name.StartsWith("Left"))name=name.Insert(4,"_");
 else if(name.StartsWith("Right"))name=name.Insert(5,"_");
 Transform found=null;
 foreach(var t in Animator.GetComponentsInChildren<Transform>(true))if(t.name==name){found=t;break;}
 genericPoseBones[id]=found;return found;
}

CombatReactionSettings CriticalSettings => Settings && Settings.CriticalSource ? Settings.CriticalSource : Settings;
readonly ReactionWallGate wallGate=new ReactionWallGate();
ReactionWallGate.Ticket wallTicket;
float wallUntil=-99f, wallPoseAt=-99f, wallPoseInterruptedAt=float.PositiveInfinity;
Vector3 wallPoint, wallNormal; bool seqWall;
float WallPoseDuration => Mathf.Clamp(CriticalSettings.WallStunTime,.38f,.8f);
float WallExitBlend => Mathf.Min(Mathf.Clamp(Settings.WallSlamIdleBlend,.06f,.24f),WallPoseDuration-.22f);
float WallInterruptBlend => Mathf.Clamp(Settings.WallSlamInterruptBlend,.02f,.15f);
public MonoBehaviour[] InterruptedActions;
public ProtagonistaTestLocomotion Motor;
public Transform PosePivot;
public bool ExternallyDriven;
[Tooltip("Prueba de reacciones: la víctima no se desplaza horizontalmente al recibir golpes (solo gira y reacciona).")]
public bool PinnedInPlace;
public bool SuppressImpactPresentation {get;private set;}
// el retroceso del crítico (derribo, rebote, golpes aéreos, lanzamiento) puede ignorar PinnedInPlace por ajustes
bool CritMoves => !PinnedInPlace || (Settings && Settings.CritIgnoresPin);
[Tooltip("Ajuste de pies (IK) durante la reacción normal. Desactivar si la pose del clip debe verse tal cual.")]
public bool PlantFeetDuringReaction=true;
[Header("Arrastre por combo (provisional)")]
[Tooltip("Distancia mínima/máxima (m) a la que el receptor se mantiene delante del atacante mientras éste lo arrastra con su combo.")]
public float CarryHoldMin=1.1f, CarryHoldMax=1.7f;
[Tooltip("Rapidez (1/s) con la que el receptor se recoloca delante del atacante (sigue su trayectoria).")]
public float CarrySharpness=10f;
public int CarryFrames {get;private set;}
public Phase State {get;private set;}
public int NormalVariant {get;private set;}
public int GroundImpacts {get;private set;}
public event System.Action<Vector3,Vector3> GroundContact;
/// <summary>Choque contra una pared durante el deslizamiento del remate (punto, normal de la pared).</summary>
public event System.Action<Vector3,Vector3> WallContact;
public int WallImpacts {get;private set;}
/// <summary>Aturdido contra la pared tras el deslizamiento: el siguiente golpe sí entra (ventana corta para seguir el combo).</summary>
public bool IsWallStunned => State==Phase.Slide && wallStun;
public bool InWallRecovery => Settings && (IsWallStunned || critWallUntil>Time.time ||
 (!Locked && float.IsPositiveInfinity(wallPoseInterruptedAt) && Time.time-wallPoseAt<WallPoseDuration));
public Vector3 LastGroundPoint {get;private set;}
public Vector3 LastGroundNormal {get;private set;}
public int Bounces {get;private set;}
/// <summary>Deslizamientos de remate iniciados (QA).</summary>
public int Slides {get;private set;}
/// <summary>Deslizándose tras el remate del combo (no se puede capturar ni arrastrar).</summary>
public bool IsSliding => State==Phase.Slide;
public bool Locked => State!=Phase.Ready;
/// <summary>Derribado o en el aire tras un crítico (Slam/Rise/Hold/Fall): el atacante no debe pasarle por debajo.</summary>
public bool IsJuggled => State==Phase.Slam || State==Phase.Rise || State==Phase.Hold || State==Phase.Fall;
/// <summary>Puede acompañar el avance del atacante: de pie o en el aire del juggle (no derribándose ni en el suelo).</summary>
public bool CanBeCarried => !launched && (State==Phase.Normal || State==Phase.Ready || State==Phase.Rise || State==Phase.Hold || State==Phase.Fall);
bool CritState => State==Phase.Slam || State==Phase.Rise || State==Phase.Hold || State==Phase.Fall || State==Phase.Recover;
public float CriticalWeight => critW;
public float CriticalTilt => critTilt;
// incluye la pose del deslizamiento (canal 4): quien respeta la reacción (SwordArmPoser) tampoco la pisa
public float VisualWeight => Mathf.Max(outW,slideW);
float visualAge=10f, visualDuration, peakTime;
Transform[] feet=new Transform[2]; Vector3[] planted=new Vector3[2]; Vector3[] kneePoles=new Vector3[2]; Vector3 plantOrigin; Quaternion plantRotation; float hipHeight;
float age, holdUntil, chainAge, velocity, captureUntil;
Vector3 push; Quaternion face; bool facing;
Vector3 normalRecoil; float normalRecoilAge=-1f;
ReactionFootSupport footSupport;
// juggle en arco: dirección de retroceso del último golpe e inclinación aérea suavizada
Vector3 hitBack; float airTilt;
bool Arc => Settings && Settings.CriticalFlow && Settings.HoverJuggle && Settings.ArcJuggle;
bool InAirState => State==Phase.Rise || State==Phase.Hold || State==Phase.Fall;
// lanzamiento fuerte: pendiente (crítico que lanzará al rebotar), en curso (techo y frenado propios) y ya usado en
// este crítico (no se encadenan lanzamientos infinitos)
bool launchPending, launched, launchUsed;
/// <summary>En vuelo por un lanzamiento fuerte (último básico tras el crítico / remate de V).</summary>
public bool IsLaunched => launched;
float Ceiling => launched?Mathf.Max(Settings.JuggleMaxHeight,Settings.LaunchHeight):Settings.JuggleMaxHeight;
bool IsLauncher(string attack)=>InList(Settings.LaunchAttacks,attack);
bool IsCriticalLauncher(string attack)=>InList(Settings.CriticalLaunchAttacks,attack);
bool InList(string[] list,string attack){if(!Arc || list==null || string.IsNullOrEmpty(attack))return false;foreach(var a in list)if(a==attack)return true;return false;}
// lanza desde la altura actual hasta LaunchHeight, alejándose del atacante
void Launch(){
 float h=transform.position.y-groundY,dh=Settings.LaunchHeight-h;
 launched=true;launchUsed=true;launchPending=false;
 pendingCarry=Vector3.zero;carryAttacker=null;carryUntil=-1f;   // el arrastre del combo no debe contrarrestar el lanzamiento
 velocity=Mathf.Max(velocity,dh>0f?Mathf.Sqrt(2f*Settings.ArcGravity*dh):0f);State=Phase.Rise;age=0;
 if(CritMoves)push=hitBack*Settings.LaunchKnockback;
}
// Anti-bloqueo: si el motor que debe avanzar la reacción no lo hace (desactivado, cuerpo desactivado...), la
// reacción avanza sola; y nunca dura más de MaxLockAfterHit desde el último golpe (salvo muerte).
const float DriverTimeout=.25f, MaxLockAfterHit=6f;
float lastStep, lastHitTime;
bool[] restore;
PlayableGraph graph; AnimationPlayableOutput output;
// dos canales: cada golpe nuevo funde desde la reacción anterior (sin reiniciar la pose de golpe)
AnimationMixerPlayable mixer; readonly AnimationClipPlayable[] slots=new AnimationClipPlayable[2]; int slot=-1; float fadeT, outW;
// ComboFlow: tiempo de clip y edad propios de cada canal (el canal anterior sigue moviéndose durante la mezcla)
readonly float[] slotTime=new float[2], slotAge=new float[2], slotFrom=new float[2]; readonly AnimationClip[] slotClip=new AnimationClip[2]; bool flowBlend;
// crítico: canal 2 del mezclador (pose del clip), inclinación de derribo suavizada y descenso de cadera
AnimationClipPlayable critPlayable; float critW, critTime, critTilt, critKick, slamDelay, standHip=-1f, groundY;
// pulido post-crítico: canal 3 = pose anterior congelada para fundir cambios de tramo; sacudida por envolvente (sin
// rebobinar la pose); tramo aéreo con progreso propio (nunca congelado); recuperación desde la pose de aterrizaje real
AnimationClipPlayable critPrev; float critFade, critShown, airS, airClock, hitT=-1f, hitAmp=1f, recoverFrom;
// nuevo golpe con una sacudida aún activa: sube desde el valor actual hasta el nuevo pico (sin caer a cero)
void Kick(float amp){
 float cur=HitEnvelope()*hitAmp;amp=Mathf.Max(amp,cur);hitAmp=Mathf.Max(.001f,amp);
 hitT=Mathf.Asin(Mathf.Clamp01(cur/hitAmp))*2f/Mathf.PI*Mathf.Max(.005f,Settings.AirHitRise);
}
Phase lastCritState=Phase.Ready;
// pesos base de los canales normales (el crítico los escala sin acumular) e intensidad del golpe actual (remate más fuerte)
readonly float[] baseW=new float[2]; float curIntensity=-1f, flowTarget=-1f;
void SetSlotW(int i,float w){baseW[i]=w;mixer.SetInputWeight(i,w);}
bool IsFinisher(string attack){if(Settings.FinisherAttacks==null || string.IsNullOrEmpty(attack))return false;foreach(var a in Settings.FinisherAttacks)if(a==attack)return true;return false;}
// sacudida de un golpe tras el crítico: sube en AirHitRise (pico con la pasada de la hoja) y vuelve en AirHitReturn
float HitEnvelope(){
 if(hitT<0f)return 0f;float rise=Mathf.Max(.005f,Settings.AirHitRise);
 return hitT<rise?Mathf.Sin(hitT/rise*Mathf.PI*.5f):1f-Mathf.SmoothStep(0,1,(hitT-rise)/Mathf.Max(.01f,Settings.AirHitReturn));
}
// cambia el tramo de la pose del crítico fundiendo desde la pose mostrada (nunca un salto de un cuadro)
void SetCritTime(float t){
 // si ya hay un fundido dominado por la pose anterior, se conserva esa pose como origen (no se sobrescribe)
 if(critPrev.IsValid() && critW>.01f && Mathf.Abs(t-critShown)>.02f){if(critFade<.5f)critPrev.SetTime(critShown);critFade=1f;}
 critTime=t;critShown=t;
}
// arrastre: desplazamiento pedido por el atacante este cuadro (se aplica con el mismo CharacterController)
Vector3 pendingCarry; Transform carryAttacker; float carryUntil=-1f, carryHold;
Quaternion pivotRest; Vector3 pivotPos;
bool normalClipActive;
void Awake(){ if(Animator && Body)footSupport=new ReactionFootSupport(Animator,Body,transform); if(PosePivot){pivotRest=PosePivot.localRotation;pivotPos=PosePivot.localPosition;}
 if(Animator){
 CacheWallFingerRest();
 var ts=Animator.GetComponentsInChildren<Transform>();
 feet[0]=System.Array.Find(ts,t=>t.name=="Left_Foot" || t.name=="LeftFoot"); feet[1]=System.Array.Find(ts,t=>t.name=="Right_Foot" || t.name=="RightFoot");
 Animator.applyRootMotion=false;graph=PlayableGraph.Create(name+"_Reaction");output=AnimationPlayableOutput.Create(graph,"Reaction",Animator);mixer=AnimationMixerPlayable.Create(graph,ChCount);output.SetSourcePlayable(mixer);output.SetWeight(0);output.SetSortingOrder(20);output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);graph.Play();}
}
void OnEnable(){if(Health){Health.Damaged+=Hit;Health.Died+=Death;Health.Changed+=Revived;}}
// 05-12-2026: revivir (reaparición del jugador, RestoreFull) estando muerto: sale de Dead y del cadáver como al
// desactivar/activar (limpia pesos y pose, devuelve controles y motor); antes se quedaba bloqueado tumbado
void Revived(Health h){if(h && h.IsAlive && (State==Phase.Dead || corpse || (seqMode && seqLethal)) && isActiveAndEnabled){enabled=false;enabled=true;}}
 void OnDisable(){RestoreWallSlamPivot();wallSlamSequence=wallSlamContact=false;wallSlamPoseWeight=0f;wallSlamCollider=null;stepAge=recoveryHitAge=-1f;wallTicket=null;seqWall=false;wallPoseAt=critWallUntil=-99f;outW=0;slideW=slideBlend=wallW=critWallW=0f;corpse=false;seqMode=seqLethal=false;seqKind=SeqKind.None;normalClipActive=false;
 velocity=critW=critTilt=0f;pendingCarry=Vector3.zero;carryAttacker=null;carryUntil=-1f;
 for(int ch=0;ch<ChCount;ch++)chW[ch]=0f;if(mixer.IsValid())for(int i=0;i<mixer.GetInputCount();i++)mixer.SetInputWeight(i,0f);   // Codex #2: nothing stale on re-enable (wallGate keeps its marks)
 if(output.IsOutputValid())output.SetWeight(0);if(Health){Health.Damaged-=Hit;Health.Died-=Death;Health.Changed-=Revived;} Release(); }
void OnDestroy(){wallGate.Clear();if(graph.IsValid())graph.Destroy();}
void Death(Health h){
 if(State==Phase.Slide && seqMode){seqLethal=true;return;}   // ya lanzado: termina con la secuencia de muerte
 Lock();State=Phase.Dead;age=0;captureUntil=0;}
void Lock(){
 if(restore==null){restore=new bool[InterruptedActions.Length];for(int i=0;i<restore.Length;i++)restore[i]=InterruptedActions[i] && InterruptedActions[i].enabled;
 foreach(var b in InterruptedActions)if(b)b.enabled=false;
 if(Motor)Motor.enabled=true;
 }
}
void Release(){
 if(PosePivot && !Animator){PosePivot.localRotation=pivotRest;PosePivot.localPosition=pivotPos;}
 // La salida visual termina su recuperación aunque el bloqueo físico haya terminado.
 if(restore!=null){for(int i=0;i<restore.Length;i++)if(InterruptedActions[i])InterruptedActions[i].enabled=restore[i];restore=null;}
 if(Motor){Motor.ResetAfterExternalAction(false,velocity,Body && !Body.isGrounded);Motor.AlignMoveDirToFacing();}
 State=Phase.Ready;captureUntil=0;push=Vector3.zero;normalRecoilAge=-1f;facing=false;launched=launchPending=launchUsed=false;wallStun=false;
}
public bool Capture(float seconds){
 if(!Health || !Health.IsAlive || !Body)return false;
 // también desde la reacción normal del golpe que acaba de recibir (el combo atrapa tras su primer impacto)
 bool fromHit=Locked && State==Phase.Normal;
 if(!fromHit && (Locked || !Body.isGrounded))return false;
 Lock();if(!fromHit)normalClipActive=false;State=Phase.Normal;age=0;captureUntil=Time.time+seconds;lastHitTime=Time.time;lastStep=Time.time;push=Vector3.zero;return true;}
public void CancelCapture(){captureUntil=0;if(State==Phase.Normal)Release();}
/// <summary>El atacante que tiene enganchado a este receptor le transmite su avance de este cuadro (sigue su trayectoria).</summary>
public void CarryAlong(Vector3 displacement,Transform attacker){
 if(!attacker || !Body || !Health || !Health.IsAlive)return;
 if(carryAttacker!=attacker || Time.time>carryUntil+.3f){
  carryAttacker=attacker;
  carryHold=Mathf.Clamp(Vector3.ProjectOnPlane(transform.position-attacker.position,Vector3.up).magnitude,CarryHoldMin,CarryHoldMax);
 }
 pendingCarry+=Vector3.ProjectOnPlane(displacement,Vector3.up);carryUntil=Time.time+.2f;
}
void ApplyCarry(float dt){
 if(Time.time>carryUntil || !carryAttacker || !Body || !Body.enabled || !Health.IsAlive || !CanBeCarried){pendingCarry=Vector3.zero;return;}
 bool inAir=State==Phase.Rise || State==Phase.Hold || State==Phase.Fall;
 // delante del atacante, en su dirección actual (si gira con WASD el receptor sigue la nueva trayectoria)
 Vector3 fwd=Vector3.ProjectOnPlane(carryAttacker.forward,Vector3.up);if(fwd.sqrMagnitude<1e-4f)fwd=transform.position-carryAttacker.position;fwd=Vector3.ProjectOnPlane(fwd,Vector3.up).normalized;
 // recolocación en ARCO alrededor del atacante (en línea recta cruzaría su cápsula y quedaría bloqueado)
 float k=1f-Mathf.Exp(-CarrySharpness*dt);
 Vector3 off=Vector3.ProjectOnPlane(transform.position-carryAttacker.position,Vector3.up);
 if(off.sqrMagnitude<1e-4f)off=fwd*carryHold;
 Vector3 newOff=Vector3.Slerp(off.normalized,fwd,k)*Mathf.Lerp(off.magnitude,carryHold,k);
 Vector3 corr=Vector3.ProjectOnPlane(carryAttacker.position+newOff-transform.position,Vector3.up);
 // ligera presión hacia abajo (como el motor): mantiene isGrounded y evita el parpadeo a AirLoop
 float y0=transform.position.y;
 Body.Move(pendingCarry+corr+(inAir?Vector3.zero:Vector3.down*(2f*dt)));pendingCarry=Vector3.zero;CarryFrames++;   // en el aire solo horizontal
 // en el aire la cápsula podía 'trepar' por la del atacante al empujarla: se anula cualquier subida del arrastre
 if(inAir && Settings && Settings.HoverJuggle){float rise=transform.position.y-y0;if(rise>.0005f)Body.Move(Vector3.down*rise);}
}
public void Push(Vector3 speed){if(PinnedInPlace)return;push=Vector3.ProjectOnPlane(speed,Vector3.up);}
void Hit(DamageReport r){
 SuppressImpactPresentation=LegendsAscend.Combat.Powers.Dragon.DragonBasicCombo.IsDragonHit(r.Request.AttackName);
 if(!Settings)return;
 var ticket=wallGate.Observe(r.Request.Source,r.Request.SwingId,r.Request.AttackName,Time.time);
 if(!Health.IsAlive){wallTicket=ticket;LethalLaunch(r);return;}
 if(r.Request.AttackName!=null && r.Request.AttackName.StartsWith("Env.")){return;}   // daño ambiental continuo (lava de la torre): resta vida sin reacción, para no bloquear la huida
 // A new spell can knock a target away even during another flight or its recovery.
 string attack=r.Request.AttackName;
 bool magic=attack=="Zoe.Basic" || attack=="Zoe.Twin" || attack=="Zoe.Nova";
 if((magic || (LaunchOnSkillV && attack=="SkillV.Final")) && !Motor && !PinnedInPlace &&
    Body && Body.enabled && Settings.UseLaunchClips && Settings.FlyClip && graph.IsValid() && !wallSlamSequence){
  Vector3 towards=FaceSource(r);
  Vector3 away=towards.sqrMagnitude>.0001f?-towards.normalized:Vector3.ProjectOnPlane(r.Request.Source?r.Request.Source.transform.forward:-transform.forward,Vector3.up).normalized;
  wallTicket=ticket;Lock();lastHitTime=lastStep=Time.time;normalClipActive=false;
  StartSlide(away,magic?ForceFor(attack):Settings.SlideDistance,false);return;
 }
  bool fromRecovery=Settings.RecoveryHitBlend>0f && seqMode && !InWallRecovery && !seqWall &&
                    !wallSlamSequence && Body && Body.isGrounded;
 if(State==Phase.Slide){
   if(IsCritFall){if(HitDuringCritFall(r))return;}
   // 04-12 (usuario): el cuerpo viene hacia el atacante (golpe delante del recorrido): corta y reacciona ya
   else if(IncomingHit(r)){fromRecovery=Settings.RecoveryHitBlend>0f;IncomingInterrupts++;}
   // El lanzamiento conserva su recorrido de vuelo y recuperación aunque entren más golpes (de lado o desde detrás).
   else if(!wallStun || (seqMode && !seqWall)){lastHitTime=Time.time;return;}
  if(wallStun){
   wallPoseInterruptedAt=Time.time;
   wallStun=seqWall=false;seqFade=WallInterruptBlend;
  }
 }
 if(critWallUntil>Time.time){critWallUntil=-1f;wallPoseInterruptedAt=Time.time;}
 wallTicket=ticket;
 bool airborne=State==Phase.Rise || State==Phase.Hold || State==Phase.Fall;
 Phase prevState=State; float prevAge=age; Lock(); age=0; lastHitTime=Time.time; lastStep=Time.time;
 // Las reacciones son frontales: la víctima gira hacia el atacante (desde un costado la animación se rompía).
  Vector3 toSrc=FaceSource(r);
 if(r.Request.IsCritical && CritBackReady){StartCritBack();return;}   // 03-12: crítico = caída corta hacia atrás → levantada (sin salir despedido)
 if(r.Request.IsCritical && CritFallReady){StartCritFall(false);return;}   // crítico: caída hacia delante → levantada explosiva
 // juggle a altura fija: un crítico que llega con el cuerpo ya en el aire, derribándose o aún tumbado no reabre
 // el derribo (cada nuevo derribo volvía a rebotar y el cuerpo subía cada vez más); se trata como golpe más fuerte
 bool critBusy=airborne || State==Phase.Slam || (State==Phase.Recover && prevAge<Settings.Recovery*Settings.CritFloorFraction);
 if(Settings.CriticalFlow && r.Request.IsCritical && !(Settings.HoverJuggle && critBusy)){
  // derribo: en el suelo, caída visual corta hasta que la espalda toca el terreno; en el aire, cae desde su altura
  bool grounded=Body && Body.isGrounded && !airborne;
  normalClipActive=false;push=Vector3.zero;State=Phase.Slam;chainAge=0;hitT=-1f;
  launched=false;launchUsed=false;launchPending=IsCriticalLauncher(r.Request.AttackName);   // remate de V: lanza al rebotar
  slamDelay=grounded?Settings.GroundKnockdownTime:0f;velocity=grounded?-2f:-Settings.SlamSpeed;
  if(Arc && CritMoves)push=hitBack*(Settings.CritKnockback*.5f);   // el derribo ya lo desplaza hacia atrás
  EnsureCritPlayable();SetCritTime(Settings.CritImpactStart);return;}   // desde el aire funde desde la pose aérea
 // remate crítico lanzador (V) sobre un enemigo ya derribándose o en el aire: también lo lanza (una vez por crítico)
 if(r.Request.IsCritical && !launchUsed && IsCriticalLauncher(r.Request.AttackName)){
  if(State==Phase.Slam){launchPending=true;age=prevAge;Kick(1.25f);return;}   // lanza al rebotar
  if(airborne){Launch();Kick(1.4f);return;}
 }
 if(Settings.CriticalFlow && State==Phase.Slam){age=prevAge;Kick(1f);return;}   // no retrasa el derribo   // durante el derribo un golpe no lo cancela
 // relanzar solo mientras sigue tumbado (antes de apoyar las manos) y dentro del juggle; si no, sacudida sin reabrir
 if(Settings.CriticalFlow && State==Phase.Recover && !(prevAge<Settings.Recovery*Settings.CritFloorFraction && chainAge<Settings.MaximumAirHold)){age=prevAge;Kick(1f);return;}
 if(Settings.CriticalFlow && State==Phase.Recover){
  // aún en el suelo tras el crítico: un golpe lo relanza con un rebote pequeño (el combo sigue vivo); la pose
  // vuelve al final del tramo aéreo (el más cercano a la de suelo) fundiendo, sin retroceder medio clip de golpe
  State=Phase.Rise;age=0;velocity=Mathf.Sqrt(2*(Arc?Settings.ArcGravity:Settings.Gravity)*.35f);
  if(Arc && CritMoves)push=hitBack*Settings.AirKnockback;
  hoverY=groundY+Mathf.Min(.35f,JuggleHeight());
  if(!launchUsed && ((!ticket.Spent && IsLauncher(r.Request.AttackName)) || (r.Request.IsCritical && IsCriticalLauncher(r.Request.AttackName))))Launch();   // último básico / remate de V con el enemigo tumbado
  Kick(1f);SetCritTime(Settings.CritAirEnd);EnterAir();lastCritState=Phase.Rise;return;}   // progreso aéreo explícito (no deducido por cuadro)
 if(airborne && Arc && !launchUsed && !ticket.Spent && IsLauncher(r.Request.AttackName)){Launch();Kick(1.4f);return;}   // último básico en el aire
 if(airborne && Arc){
  // golpe en el aire (arco): pequeño salto acotado que conserva parte de la subida (nunca un tirón) y retroceso;
  // pasado ArcMaxAirTime solo sacude y empuja: sigue cayendo, el combo aéreo no es infinito
  if(chainAge<Settings.ArcMaxAirTime){
   float h=transform.position.y-groundY,top=Mathf.Min(Settings.JuggleMaxHeight,h+Settings.AirPopHeight),dh=top-h;
   float pop=dh>0f?Mathf.Sqrt(2f*Settings.ArcGravity*dh):0f;
   velocity=Mathf.Max(velocity>0f?velocity:velocity*.3f,pop);State=velocity>0f?Phase.Rise:Phase.Fall;age=0;}
  if(CritMoves)push=hitBack*Settings.AirKnockback;
  Kick(r.Request.IsCritical?1.25f:1f);return;}
 if(airborne){ if(chainAge<Settings.MaximumAirHold){State=Phase.Hold;holdUntil=Mathf.Min(chainAge+Settings.Suspension,Settings.MaximumAirHold);
  if(Settings.CriticalFlow && Settings.HoverJuggle){
   // golpe en el aire: sin impulso vertical; el cuerpo se mantiene (o vuelve con suavidad) a la altura fija del juggle
   // hoverY = cima del último rebote (fijada al empezar la subida); los golpes nunca la elevan
   if(prevState!=Phase.Hold)hoverVel=velocity;   // recoge la subida/caída con continuidad (sin frenazo de un cuadro)
   hoverVel-=Settings.AirHitDip;   // el golpe lo hunde unos centímetros y el amortiguador lo devuelve a su altura
   holdUntil=Mathf.Max(holdUntil,Mathf.Min(chainAge+Settings.AirHitMinHold,Settings.MaximumAirHold+Settings.AirHitMinHold));
   Kick(r.Request.IsCritical?1.25f:1f);}
  else if(Settings.CriticalFlow){
   // golpe en el aire: pequeño impulso (con tope de altura) y sacudida; no reinicia el derribo
   // vuelve exactamente a la altura del rebote (nunca más arriba): impulso justo para recuperar lo que cayó
   float h=transform.position.y-groundY,target=Mathf.Min(Settings.BounceHeight,Settings.JuggleMaxHeight),dh=target-h;
   float gH=Mathf.Max(.1f,Settings.Gravity*Settings.HoldGravityScale);
   velocity=dh>0f?Mathf.Sqrt(2f*gH*dh):0f;
   // un golpe al final del juggle no lo deja caer en el mismo instante (suspensión mínima, acotada)
   holdUntil=Mathf.Max(holdUntil,Mathf.Min(chainAge+Settings.AirHitMinHold,Settings.MaximumAirHold+Settings.AirHitMinHold));
   Kick(1f);}   // sacudida por envolvente sobre la pose continua (antes rebobinaba 0,12 s del clip en un cuadro)
  } return; }
 if(r.Request.IsCritical){normalClipActive=false;push=Vector3.zero; State=Phase.Slam; velocity=-Settings.SlamSpeed;chainAge=0;return;}
 // remate del combo con la víctima de pie: deslizamiento largo alejándose del atacante (anti-abuso)
 // remate (SlideAttacks) o habilidad con fuerza de lanzamiento (LaunchForces)
 float force=r.Request.AttackName==LegendsAscend.Combat.Powers.Dragon.DragonBasicCombo.Finisher?Settings.SlideDistance:ForceFor(r.Request.AttackName);
 if((force>0f || (!ticket.Spent && IsSlideAttack(r.Request.AttackName))) && Body && Body.enabled && Body.isGrounded && toSrc.sqrMagnitude>1e-4f && (!PinnedInPlace || Settings.SlideIgnoresPin)){StartSlide(-toSrc.normalized,force>0f?force:Settings.SlideDistance,false);return;}
 State=Phase.Normal;
 bool chained=Settings.ComboFlow && normalClipActive && outW>.001f;
 if(Settings.ComboFlow?!chained:(visualAge>=visualDuration || !normalClipActive)){
  plantedDuringRecovery=fromRecovery && slideW>.001f;
  if(plantedDuringRecovery)BeginRecoveryHitBlend();
  if(!plantedDuringRecovery){plantOrigin=transform.position;plantRotation=transform.rotation;hipHeight=PosePivot?PosePivot.position.y-transform.position.y:0;for(int i=0;i<2;i++)if(feet[i]){planted[i]=feet[i].position;var f=feet[i];kneePoles[i]=transform.InverseTransformDirection(Vector3.ProjectOnPlane(f.parent.position-f.parent.parent.position,f.position-f.parent.parent.position).normalized);}}
 }
 bool finisher=IsFinisher(r.Request.AttackName);flowTarget=finisher?Settings.FinisherIntensity:Settings.FlowIntensity;
 visualAge=0;visualDuration=Settings.VisualDuration*(finisher?1.15f:1f);peakTime=finisher?.25f:.18f;
 // tras encarar al atacante el golpe siempre es frontal: alternar las dos variantes evita repetir la misma
 NormalVariant=1-NormalVariant;
 // La captura retiene el combo, sin congelar la cápsula mientras los pies reaccionan.
 push=Vector3.zero;normalRecoilAge=0f;
 normalRecoil=!PinnedInPlace && toSrc.sqrMagnitude>1e-4f?-toSrc.normalized*(finisher?Mathf.Max(Settings.NormalKnockback,Settings.FinisherKnockback):Settings.NormalKnockback):Vector3.zero;
 if(Animator && Settings.NormalClips!=null && Settings.NormalClips.Length>NormalVariant && Settings.NormalClips[NormalVariant] && graph.IsValid()){
 int next=slot<0?0:1-slot;
 if(slots[next].IsValid()){graph.Disconnect(mixer,next);slots[next].Destroy();}
 slots[next]=AnimationClipPlayable.Create(graph,Settings.NormalClips[NormalVariant]);slots[next].SetApplyFootIK(false);slots[next].SetSpeed(0);
 // encadenado: arranca en una pose ya 'golpeada' (nunca vuelve al neutro del primer cuadro)
 slotClip[next]=Settings.NormalClips[NormalVariant];slotAge[next]=0;slotFrom[next]=chained?Settings.ChainStart:0;slotTime[next]=slotFrom[next];slots[next].SetTime(slotTime[next]);
 graph.Connect(slots[next],0,mixer,next);SetSlotW(next,slot<0 || (Settings.ComboFlow && !chained)?1f:0f);
 if(Settings.ComboFlow && !chained && slots[1-next].IsValid())SetSlotW(1-next,0f);
 slot=next;fadeT=0;normalClipActive=true;flowBlend=chained;   // pesos actualizados antes de evaluar Animator
 }
}
void Update(){
 RestoreWallSlamPivot();
 if(Settings)wallGate.Tick(State==Phase.Ready,Time.time,CriticalSettings.WallRearmQuietTime);
 ApplyCarry(Time.deltaTime);
 UpdateVisualWeight();
 if(!Locked)return;
 bool driven=Motor || ExternallyDriven;
 if(!driven || Time.time-lastStep>DriverTimeout)Advance(Time.deltaTime);   // respaldo cada cuadro si el motor no la avanza
}
/// <summary>Llamado por el motor dueño de la cápsula (protagonista o criatura) cada cuadro.</summary>
public bool StepMotion(float dt){ if(!Locked)return false; lastStep=Time.time; return Advance(dt); }
bool Advance(float dt){
 if(!Locked)return false;
 if(State!=Phase.Dead && Time.time-Mathf.Max(lastHitTime,captureUntil)>MaxLockAfterHit){Release();return false;}
 // Subpasos para conservar el rebote y las colisiones durante cuadros largos del Editor.
 float remaining=Mathf.Clamp(dt,0,.5f);
 while(remaining>.00001f){float step=Mathf.Min(remaining,1f/60f);remaining-=step;if(!StepMotionSlice(step))break;}
 return true;
}
// juggle a altura fija: cima del rebote y velocidad del amortiguador de la suspensión
float hoverY, hoverVel;
float JuggleHeight()=>Mathf.Max(0f,Mathf.Min(Settings.BounceHeight,Settings.JuggleMaxHeight));
// techo duro: ninguna fuente (arrastre contra la cápsula del atacante, rampas...) eleva el cuerpo por encima del juggle
void ClampJuggleCeiling(){
 if(!Settings.CriticalFlow || !Settings.HoverJuggle || !Body || !Body.enabled)return;
 if(State!=Phase.Rise && State!=Phase.Hold && State!=Phase.Fall)return;
 float excess=transform.position.y-(groundY+Ceiling);
 if(excess>.005f){Body.Move(Vector3.down*excess);if(velocity>0f)velocity=0f;}
}
bool StepMotionSlice(float dt){
 if(!Locked)return false;
 if(!Settings)return true;
 if(!Body || !Body.enabled){
  if(wallSlamSequence && seqWall){age+=dt;seqTime+=dt;return StepWallSlam(dt);}
  // cuerpo desactivado por otra acción: el tiempo sigue corriendo (antes se congelaba aquí)
  age+=dt;
  if(State==Phase.Normal && age>=Settings.NormalDuration && Time.time>=captureUntil){Release();return false;}
  if(State==Phase.Slide && age>=Settings.SlideDuration+Settings.SlideRecover){Release();return false;}   // sin cuerpo no se desplaza, pero termina a su hora
  return true;
 }
 age+=dt;
 if(State==Phase.Slide)return StepSlide(dt);
 if(State==Phase.Rise || State==Phase.Hold || State==Phase.Fall)chainAge+=dt;
 if(State==Phase.Normal){velocity=Body.isGrounded?-2:velocity-Settings.Gravity*dt;if(age>=Settings.NormalDuration && Time.time>=captureUntil){Release();return false;}}
 else if(State==Phase.Slam){velocity=Settings.CriticalFlow && age<slamDelay?-2f:-Settings.SlamSpeed;}
 else if(Arc && InAirState){velocity-=Settings.ArcGravity*dt;}   // arco: gravedad siempre activa, sin suspensión fija
 else if(State==Phase.Fall && Settings.CriticalFlow && Settings.HoverJuggle){
  // la caída tras la suspensión arranca suave (la gravedad entra en FallEaseIn s), sin el tirón de un cuadro
  float g=Mathf.SmoothStep(.15f,1f,age/Mathf.Max(.01f,Settings.FallEaseIn));velocity-=Settings.Gravity*g*dt;}
 else if(State==Phase.Rise || State==Phase.Fall || State==Phase.Dead){velocity-=Settings.Gravity*dt;}
 else if(State==Phase.Hold && Settings.CriticalFlow && Settings.HoverJuggle){
  // suspensión a altura fija: se acerca a hoverY con amortiguación crítica (sin el vaivén de impulsos por golpe)
  float y=transform.position.y,ny=Mathf.SmoothDamp(y,hoverY,ref hoverVel,Mathf.Max(.02f,Settings.HoverSmoothTime),Mathf.Infinity,dt);
  velocity=(ny-y)/dt;
  if(chainAge>=holdUntil || chainAge>=Settings.MaximumAirHold+Settings.AirHitMinHold){State=Phase.Fall;age=0;}}
 else if(State==Phase.Hold){velocity=Settings.CriticalFlow?Mathf.MoveTowards(velocity,-Settings.HoldSinkSpeed,Settings.Gravity*Settings.HoldGravityScale*dt):0;if(chainAge>=holdUntil || chainAge>=Settings.MaximumAirHold+(Settings.CriticalFlow?Settings.AirHitMinHold:0f)){State=Phase.Fall;age=0;}}
 else velocity=-2;
 if(Settings.CriticalFlow && (State==Phase.Rise || State==Phase.Hold) && velocity>0f){
  float room=groundY+Ceiling-transform.position.y;   // techo real del juggle en cada subpaso (más alto si fue lanzado)
  if(room<=0f)velocity=0f;else if(velocity*dt>room)velocity=room/dt;
 }
 if(critWallUntil>Time.time){velocity=0f;push=Vector3.zero;}   // pegado a la pared un instante (ventana para seguir el combo)
 else if(Arc && (InAirState || State==Phase.Slam) && CriticalSettings.WallStun && push.magnitude>=CriticalSettings.CritWallMinSpeed){
  Vector3 pd=push.normalized;
  if(WallAhead(pd,push.magnitude*dt+Body.skinWidth+.05f,out var ch) && TryWallImpact(ch.point,ch.normal,push.magnitude,CriticalSettings.CritWallMinSpeed)){
   critWallUntil=wallUntil;
   push=pd*(Mathf.Max(0f,ch.distance-Body.skinWidth)/Mathf.Max(dt,1e-4f));velocity=0f;   // llega justo a la pared en este paso
   if(State==Phase.Rise)State=Phase.Fall;   // ya no sube: tras pegarse, cae
   Kick(1.3f);
  }
 }
 var flags=Body.Move((Vector3.up*velocity+push)*dt+StepNormalRecoil(dt));
 push=Vector3.MoveTowards(push,Vector3.zero,(Arc && (InAirState || State==Phase.Slam)?(launched?Settings.LaunchPushDecay:Settings.AirPushDecay):20f)*dt);   // en el aire sigue retrocediendo
 bool ground=(flags&CollisionFlags.Below)!=0 || Body.isGrounded;
 if((flags&CollisionFlags.Above)!=0 && velocity>0){velocity=0;if(State!=Phase.Dead)State=Phase.Fall;}
 ClampJuggleCeiling();
 if(State==Phase.Slam && ground && (!Settings.CriticalFlow || age>=slamDelay)){groundY=transform.position.y;GroundImpacts++;ReportGround();Bounces++;State=Phase.Rise;age=0;
  float bounce=Settings.CriticalFlow && Settings.HoverJuggle?JuggleHeight():Mathf.Max(0,Settings.BounceHeight);
  velocity=Mathf.Sqrt(2*(Arc?Settings.ArcGravity:Settings.Gravity)*bounce);hoverY=groundY+bounce;
  if(Arc && CritMoves)push=hitBack*Settings.CritKnockback;   // rebota alejándose del atacante
  if(launchPending)Launch();   // crítico lanzador (remate de V): el rebote se convierte en el lanzamiento
  if(Settings.CriticalFlow && Settings.GroundHitKick>0f)Kick(Settings.GroundHitKick);}   // sacudida del choque contra el suelo
 else if(Arc && State==Phase.Rise && velocity<=0){State=Phase.Fall;age=0;}   // cima del arco: cae (sin quedarse suspendido)
 else if(State==Phase.Rise && velocity<=0){State=Phase.Hold;holdUntil=Mathf.Min(chainAge+Settings.Suspension,Settings.MaximumAirHold);age=0;hoverVel=0f;}
 else if((State==Phase.Fall || (Settings.CriticalFlow && State==Phase.Hold && velocity<=0)) && ground){groundY=transform.position.y;launched=false;State=Phase.Recover;age=0;GroundImpacts++;ReportGround();}
 else if(State==Phase.Recover && age>=Settings.Recovery)Release();
 return true;
}
// Integrado por el mismo ?rbitro f?sico, independiente de Capture y del reloj visual.
// La integral de la curva triangular de StepNormalRecoil es velocidad inicial × duración / 2.
public void SetNormalRecoilDistance(Vector3 direction,float distance){
 if(State!=Phase.Normal || PinnedInPlace || !CriticalSettings || normalRecoilAge<0f)return;
 normalRecoil=Vector3.ProjectOnPlane(direction,Vector3.up).normalized*(2f*Mathf.Clamp(distance,0f,8f)/Mathf.Max(.02f,CriticalSettings.NormalRecoilDuration));
}
Vector3 StepNormalRecoil(float dt){
 if(State!=Phase.Normal || normalRecoilAge<0f || PinnedInPlace)return Vector3.zero;
 // La espada ya transmite un arrastre expl?cito: no luchar contra ese movimiento de combo.
 if(carryAttacker && Time.time<=carryUntil){normalRecoilAge=-1f;return Vector3.zero;}
 float duration=Mathf.Max(.02f,CriticalSettings.NormalRecoilDuration);
 float a=Mathf.Clamp01(normalRecoilAge/duration);normalRecoilAge+=dt;float b=Mathf.Clamp01(normalRecoilAge/duration);
 var step=normalRecoil*(duration*((b-.5f*b*b)-(a-.5f*a*a)));
 if(b>=1f)normalRecoilAge=-1f;
 return step;
}
void ReportGround(){
 RaycastHit best=new RaycastHit();bool found=false;
 foreach(var h in Physics.RaycastAll(Body.bounds.center,Vector3.down,Body.height*.5f+.3f,~0,QueryTriggerInteraction.Ignore)){
 if(h.transform.IsChildOf(transform) || h.normal.y<.1f)continue;
 if(!found || h.distance<best.distance){best=h;found=true;}
 }
 if(found){LastGroundPoint=best.point;LastGroundNormal=best.normal;GroundContact?.Invoke(best.point,best.normal);}
}
void UpdateVisualWeight(){
 if(!output.IsOutputValid() || !Settings)return;
 if(Settings.ComboFlow){UpdateComboFlow();UpdateCritical(Time.deltaTime);UpdateSlideVisual(Time.deltaTime);return;}
 float bi=Mathf.Max(.01f,Settings.ReactionBlendIn);
 fadeT+=Time.deltaTime;float x=Mathf.SmoothStep(0,1,fadeT/bi);
 if(slot>=0){SetSlotW(slot,slots[1-slot].IsValid()?x:1f);if(slots[1-slot].IsValid())SetSlotW(1-slot,1-x);}
 visualAge+=Time.deltaTime;
 float k=Mathf.Clamp01(visualAge/Mathf.Max(.01f,visualDuration));
 // Comprimir el comienzo del clip: el pico llega antes de perder peso.
 if(slot>=0 && slots[slot].IsValid()){
 float clipTime=visualAge<.10f?Mathf.Lerp(0,peakTime,visualAge/.10f):Mathf.Lerp(peakTime,Settings.NormalClips[NormalVariant].length,Mathf.Clamp01((visualAge-.10f)/Mathf.Max(.01f,visualDuration-.10f)));
 slots[slot].SetTime(clipTime);
 }
 float target=(State==Phase.Normal || State==Phase.Ready) && normalClipActive?1-Mathf.SmoothStep(0,1,(k-.42f)/.58f):0;
 outW=Mathf.MoveTowards(outW,target,Time.deltaTime/bi);output.SetWeight(outW);
 UpdateCritical(Time.deltaTime);
 UpdateSlideVisual(Time.deltaTime);
}
// Línea de tiempo continua por canal: impacto seco hasta el pico, aturdimiento lento (sin congelar) mientras puede
// llegar otro golpe, y recuperación natural con fundido a Idle solo cuando ya no llegan golpes.
float AdvanceSlot(int i,float dt){
 if(!slots[i].IsValid() || !slotClip[i])return 0;
 float before=slotAge[i];slotAge[i]+=dt;float len=slotClip[i].length,peak=Mathf.Min(Settings.ClipPeak,len),snap=Mathf.Max(.01f,Settings.ImpactSnap);
 if(slotAge[i]<=snap)slotTime[i]=Mathf.Lerp(slotFrom[i],peak,Mathf.Sin(slotAge[i]/snap*Mathf.PI*.5f));
 else{
  // solo el tiempo posterior al impacto avanza la recuperación (un cuadro largo no la adelanta), en subpasos
  float rest=before<snap?slotAge[i]-snap:dt;if(before<snap)slotTime[i]=peak;
  while(rest>1e-5f){float st=Mathf.Min(rest,1f/60f);rest-=st;float sp=Mathf.Lerp(Settings.StaggerSpeed,Settings.RecoverySpeed,Mathf.SmoothStep(0,1,(slotTime[i]-(Settings.RecoveryStart-.06f))/.12f));slotTime[i]=Mathf.Min(len,Mathf.Max(slotTime[i],peak)+st*sp);}
 }
 slots[i].SetTime(slotTime[i]);
 // peso del canal según su recuperación (1 hasta RecoveryStart, luego se funde con Idle al terminar el clip)
 return 1f-Mathf.SmoothStep(0,1,(slotTime[i]-Settings.RecoveryStart)/Mathf.Max(.01f,len-Settings.RecoveryStart));
}
void UpdateComboFlow(){
 float dt=Time.deltaTime;visualAge+=dt;
 if(slot<0 || !normalClipActive){
  // 02-12 (QA CombatFeel_Run01): al pasar de la reacción normal al deslizamiento del remate el peso caía (0,92->0,57->1,0) mientras
  // subía el del deslizamiento y la pose temblaba 2-3 fotogramas: se mantiene hasta que el deslizamiento cubre la pose, y con la
  // misma intensidad que tenía (antes saltaba de outW*intensidad a outW)
  bool handOff=State==Phase.Slide && slideW<.99f;
  if(!handOff)outW=Mathf.MoveTowards(outW,0,dt/.1f);
  for(int i=0;i<2;i++)mixer.SetInputWeight(i,baseW[i]);
  output.SetWeight(outW*(curIntensity>0f?curIntensity:1f));return;}
 int prev=1-slot;bool blending=flowBlend && slots[prev].IsValid() && fadeT<Settings.ChainBlend;
 fadeT+=dt;
 float wCur=AdvanceSlot(slot,dt);
 if(slots[prev].IsValid()){
  if(blending){AdvanceSlot(prev,dt);float x=Mathf.SmoothStep(0,1,fadeT/Mathf.Max(.01f,Settings.ChainBlend));SetSlotW(slot,x);SetSlotW(prev,1-x);}
  else{SetSlotW(slot,1);SetSlotW(prev,0);}
 } else SetSlotW(slot,1);
 bool normal=State==Phase.Normal || State==Phase.Ready;
 float target=normal?wCur:0;
 // sube rápido si llega un golpe durante el fundido; baja siguiendo la recuperación del clip (sin escalón);
 // salida interrumpida (muerte, crítico): desvanecer, nunca cortar de golpe
 if(target>outW)outW=Mathf.MoveTowards(outW,target,dt/Mathf.Max(.01f,Settings.ReactionBlendIn));
 else outW=normal?target:Mathf.MoveTowards(outW,0,dt/.15f);
 // intensidad del golpe actual (remate algo más fuerte), fundida en la misma mezcla del encadenado
 if(flowTarget<=0f)flowTarget=Settings.FlowIntensity;if(curIntensity<0f)curIntensity=flowTarget;
 curIntensity=Mathf.MoveTowards(curIntensity,flowTarget,dt/Mathf.Max(.01f,Settings.ChainBlend));
 output.SetWeight(outW*curIntensity);
}
// El cuerpo del crítico se apoya en la base de la cápsula: su punto más bajo queda a GroundClearance sobre ella
// (toca el suelo en el impacto, flota a la altura real del rebote en el aire, nunca se hunde ni queda flotando).
Transform[] alignBones; float alignOff;
const float GroundClearance=.08f;
void GroundAlign(){
 if(!Animator || !PosePivot)return;
 if(alignBones==null){
  var ids=new[]{HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.Head,HumanBodyBones.LeftHand,HumanBodyBones.RightHand,
   HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot,HumanBodyBones.LeftLowerArm,HumanBodyBones.RightLowerArm};
  var list=new System.Collections.Generic.List<Transform>();
  if(SupportsHumanoidPose)foreach(var id in ids){var b=ResolveHumanBone(id);if(b)list.Add(b);}
  alignBones=list.ToArray();
 }
 if(alignBones.Length==0)return;
 float minY=float.MaxValue;foreach(var b in alignBones)minY=Mathf.Min(minY,b.position.y);
 float baseY=Body?transform.position.y+Body.center.y-Body.height*.5f:transform.position.y;
 float off=Mathf.Clamp(minY-(baseY+GroundClearance),-.8f,.8f);
 alignOff=Mathf.Lerp(alignOff,off,1f-Mathf.Exp(-25f*Time.deltaTime));
 PosePivot.position-=Vector3.up*(alignOff*critW);
}
// Brazos abiertos mientras el golpe lo domina (derribo, aire, suelo); se cierran al levantarse para apoyar las manos.
Transform armL, armR, elbowL, elbowR, chestB; bool armsCached;
void SpreadArms(){
 if(Settings.ArmSpread<=0f || !Animator || !SupportsHumanoidPose)return;
 if(!armsCached){armsCached=true;armL=ResolveHumanBone(HumanBodyBones.LeftUpperArm);armR=ResolveHumanBone(HumanBodyBones.RightUpperArm);elbowL=ResolveHumanBone(HumanBodyBones.LeftLowerArm);elbowR=ResolveHumanBone(HumanBodyBones.RightLowerArm);chestB=ResolveHumanBone(HumanBodyBones.Chest);if(!chestB)chestB=ResolveHumanBone(HumanBodyBones.Spine);}
 if(!armL || !armR || !chestB)return;
 float w;
 if(State==Phase.Slam)w=Mathf.Clamp01(age/Mathf.Max(.08f,slamDelay));
 else if(State==Phase.Recover){float k=age/Mathf.Max(.05f,Settings.Recovery),ff=Settings.CritFloorFraction;w=1f-Mathf.SmoothStep(0,1,(k-ff)/.25f);}
 else if(CritState)w=1f; else w=0f;
 w*=Settings.ArmSpread*critW;
 if(w<=.001f)return;
 for(int ai=0;ai<2;ai++){
  var arm=ai==0?armL:armR;var elbow=ai==0?elbowL:elbowR;if(!elbow)continue;
  Vector3 dir=(elbow.position-arm.position).normalized;
  Vector3 outDir=Vector3.ProjectOnPlane(arm.position-chestB.position,chestB.up);   // lateral, alejándose del torso
  if(outDir.sqrMagnitude<1e-6f)continue;outDir.Normalize();
  Vector3 want=Vector3.Slerp(dir,outDir,w);
  arm.rotation=Quaternion.FromToRotation(dir,want)*arm.rotation;
 }
}
void EnsureCritPlayable(){
 if(critPlayable.IsValid() || !Settings.CriticalClip || !graph.IsValid())return;
 critPlayable=AnimationClipPlayable.Create(graph,Settings.CriticalClip);critPlayable.SetApplyFootIK(false);critPlayable.SetSpeed(0);
 graph.Connect(critPlayable,0,mixer,2);mixer.SetInputWeight(2,0);
 critPrev=AnimationClipPlayable.Create(graph,Settings.CriticalClip);critPrev.SetApplyFootIK(false);critPrev.SetSpeed(0);
 graph.Connect(critPrev,0,mixer,3);mixer.SetInputWeight(3,0);
}
// Tramo aéreo con progreso propio: recorre el tramo con salida suave y después oscila despacio en su parte final
// (cuerpo suelto, nunca rígido); al caer termina el tramo. Siempre con velocidad acotada: sin saltos entre fases.
void EnterAir(){
 float range=Mathf.Max(.01f,Settings.CritAirEnd-Settings.CritAirStart),T1=range/.5f;
 if(critTime<Settings.CritAirStart-.02f)SetCritTime(Settings.CritAirStart);   // rebote antes de completar el derribo: funde
 airS=Mathf.Clamp01((critTime-Settings.CritAirStart)/range);airClock=airS*T1;
}
void AdvanceAir(float dt){
 float range=Mathf.Max(.01f,Settings.CritAirEnd-Settings.CritAirStart),T1=range/.5f;
 airClock+=dt;
 // cayendo con el tramo aéreo ya completo: la pose sigue avanzando despacio hacia el aterrizaje (no se congela)
 if(State==Phase.Fall && airS>=.999f){critTime=Mathf.Min(Mathf.Max(critTime,Settings.CritAirEnd)+dt*.35f,Mathf.Lerp(Settings.CritAirEnd,Settings.CritLandStart,.5f));return;}
 float target;
 if(State==Phase.Fall)target=1f;
 else if(airClock<T1)target=airClock/T1;   // ritmo constante hasta el final del tramo (sin frenada antes del vaivén)
 else target=1f-Settings.AirLoopDepth*(.5f-.5f*Mathf.Cos((airClock-T1)*2f*Mathf.PI/Mathf.Max(.2f,Settings.AirLoopPeriod)));
 airS=Mathf.MoveTowards(airS,target,dt*1.5f);
 float t=Mathf.Lerp(Settings.CritAirStart,Settings.CritAirEnd,airS);
 if(critTime>Settings.CritAirEnd+.02f)SetCritTime(t);else critTime=t;   // relanzado durante la caída: funde
}
// Pose del crítico sincronizada con la fase física: impacto->derribo mientras cae, pose aérea durante rebote/suspensión
// (los golpes en el aire la sacuden), aterrizaje/recuperación al tocar el suelo y fundido final a la locomoción.
void UpdateCritical(float dt){
 if(!Settings.CriticalFlow)return;
 bool crit=CritState;
 float fs=Settings.CritFadeStart;
 float target=!crit?0f:State==Phase.Recover?1f-Mathf.SmoothStep(0,1,(age/Mathf.Max(.05f,Settings.Recovery)-fs)/Mathf.Max(.05f,1f-fs)):1f;
 // entrada al crítico fundida en CritBlendIn (con 0,06 s la cadera saltaba ~15° por cuadro al empezar el derribo)
 critW=Mathf.MoveTowards(critW,target,dt/(target>critW?Mathf.Max(.02f,Settings.CritBlendIn):.15f));
 if(hitT>=0f){hitT+=dt;if(hitT>Settings.AirHitRise+Settings.AirHitReturn)hitT=-1f;}
 float env=HitEnvelope()*hitAmp;critKick=Settings.AirHitKick*env;
 bool inAir=State==Phase.Rise || State==Phase.Hold || State==Phase.Fall;
 bool wasAir=lastCritState==Phase.Rise || lastCritState==Phase.Hold || lastCritState==Phase.Fall;
 if(inAir && !wasAir)EnterAir();
 if(State==Phase.Recover && lastCritState!=Phase.Recover)recoverFrom=critTime;   // pose real al tocar el suelo
 lastCritState=State;
 if(crit){
  if(State==Phase.Slam){
   // impacto seco que se frena (breve suspensión) y caída que acelera contra el suelo (antes: ritmo lineal ×2,4)
   float x=Mathf.Clamp01(age/Mathf.Max(.12f,slamDelay)),sh=Mathf.Clamp(Settings.CritImpactShare,.05f,.95f);
   float peak=Mathf.Clamp(Settings.CritImpactPeak,Settings.CritImpactStart,Settings.CritKnockdown);
   critTime=x<sh?Mathf.Lerp(Settings.CritImpactStart,peak,Mathf.Sin(x/sh*Mathf.PI*.5f))
                // SmoothStep: llega al suelo sin la velocidad máxima de clip de la curva cuadrática, que
                // chocaba con el ritmo lento del tramo aéreo (salto de cadera al empezar el rebote)
                :Mathf.Lerp(peak,Settings.CritKnockdown,Mathf.SmoothStep(0f,1f,(x-sh)/(1f-sh)));
  }
  else if(State==Phase.Recover){
   // primero tumbado con los brazos abiertos (aturdido); solo después apoya las manos y se levanta.
   // Progreso lineal desde la pose de aterrizaje (antes reutilizaba el resultado anterior: corría y se congelaba)
   float k=Mathf.Clamp01(age/Mathf.Max(.05f,Settings.Recovery)),ff=Mathf.Max(.01f,Settings.CritFloorFraction);
   critTime=k<ff?Mathf.Lerp(recoverFrom,Settings.CritLandStart,k/ff)
                 :Mathf.Lerp(Settings.CritLandStart,Settings.CritLandEnd,Mathf.Clamp01((k-ff)/Mathf.Max(.05f,Settings.CritFadeStart+.15f-ff)));
  }
  else AdvanceAir(dt);
 }
 // el golpe aéreo empuja la pose un poco hacia atrás y la devuelve con la misma envolvente (sin saltos)
 // (también al aterrizar: la sacudida se extingue sola, nunca se retira de golpe)
 critShown=Mathf.Max(0f,critTime-(crit?Settings.AirHitPoseNudge*env:0f));
 if(critFade>0f)critFade=Mathf.MoveTowards(critFade,0f,dt/Mathf.Max(.01f,Settings.CritJumpBlend));
 if(critPlayable.IsValid()){
  // pesos absolutos desde la base de cada canal (antes se multiplicaban cada cuadro y se desvanecían en 3 cuadros).
  // Sin reacción normal debajo, los canales críticos suman 1 y la entrada/salida la lleva el peso de la salida.
  float normalBase=0f;for(int i=0;i<2;i++)if(slots[i].IsValid())normalBase+=baseW[i];
  float share=normalBase>.001f?critW:(critW>0f?1f:0f);
  float wPrev=critPrev.IsValid()?share*critFade:0f;
  critPlayable.SetTime(critShown);mixer.SetInputWeight(2,share-wPrev);if(critPrev.IsValid())mixer.SetInputWeight(3,wPrev);
  for(int i=0;i<2;i++)if(slots[i].IsValid())mixer.SetInputWeight(i,baseW[i]*(1f-critW));
 }
 if(critW>0f)output.SetWeight(Mathf.Max(output.GetWeight(),critW));
}
void LateUpdate(){
 UpdateReactionPose();
 if(Settings && PoseEvaluatedThisFrame())ApplySymmetricWallArms();
 if(Settings && Settings.NormalArmSpreadDegrees>0f && outW>.001f && !CritState && State!=Phase.Slide && !wallStun && PoseEvaluatedThisFrame())ApplyNormalArmSpread(outW);
 if(Settings && stepAge>=0f && PoseEvaluatedThisFrame())ApplyExitStep();
 if(Settings && wallSlamContact)ApplyWallSlamPose();
 ApplyRecoveryHitBlend(Time.deltaTime);
 if(!WallSlamPoseActive && footSupport!=null && Settings && VisualWeight>.001f && PoseEvaluatedThisFrame())footSupport.Apply(CriticalSettings.FootWallClearance);
 if(Settings && !seqMode && slideW>.001f && PosePivot && PoseEvaluatedThisFrame())
  SeqGroundClamp(.045f,Mathf.SmoothStep(0f,1f,slideW/.35f));
}
// ---- 03-12 (usuario: el pie no se movía natural al levantarse): paso de salida de la recuperación ----
// El clip termina agachado con un pie atrás y en el fundido a Idle ese pie resbalaba ~35 cm por el suelo. Cada pie sale
// de donde estaba y llega a donde lo pone la pose mezclada por un arco corto; al final coincide con ella (sin salto).
// Solo presentación: no mueve la raíz. Se suelta en 0,08 s si llega otro golpe o el cuerpo se mueve/gira.
readonly Transform[] stepHip=new Transform[2],stepKnee=new Transform[2],stepFoot=new Transform[2];
readonly Vector3[] stepFrom=new Vector3[2];
bool stepBones;float stepAge=-1f,stepDur,stepRelease=-1f,stepRootYaw;Vector3 stepRootPos;
void BeginExitStep(){
 stepAge=-1f;
 if(!Settings.RecoverExitStep || !Animator || !SupportsHumanoidPose)return;
 if(!stepBones){
  stepBones=true;
  stepFoot[0]=ResolveHumanBone(HumanBodyBones.LeftFoot);stepKnee[0]=ResolveHumanBone(HumanBodyBones.LeftLowerLeg);stepHip[0]=ResolveHumanBone(HumanBodyBones.LeftUpperLeg);
  stepFoot[1]=ResolveHumanBone(HumanBodyBones.RightFoot);stepKnee[1]=ResolveHumanBone(HumanBodyBones.RightLowerLeg);stepHip[1]=ResolveHumanBone(HumanBodyBones.RightUpperLeg);
 }
 for(int i=0;i<2;i++){if(!stepFoot[i] || !stepKnee[i] || !stepHip[i])return;stepFrom[i]=stepFoot[i].position;}   // última pose completa de la recuperación
 stepAge=0f;stepRelease=-1f;stepDur=Mathf.Max(.05f,seqFade-Mathf.Max(0f,seqExitTime));stepRootPos=transform.position;stepRootYaw=transform.eulerAngles.y;
}
void ApplyExitStep(){
 float dt=Time.deltaTime;stepAge+=dt;
 float x=Mathf.Clamp01(stepAge/stepDur);
 if(x>=1f){stepAge=-1f;return;}
 bool moved=(transform.position-stepRootPos).sqrMagnitude>.0009f || Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y,stepRootYaw))>5f;
 if(stepRelease<0f && (State!=Phase.Ready || moved))stepRelease=0f;
 float w=1f;
 if(stepRelease>=0f){stepRelease+=dt;w=1f-Mathf.SmoothStep(0f,1f,stepRelease/.08f);if(w<=0f){stepAge=-1f;return;}}
 // 04-12: elevación sin²(πx): misma altura máxima, pero el pie sale y se posa con velocidad vertical cero (con sin(πx)
 // llegaba bajando a ~0,8 m/s y la pierna giraba ~450°/s hasta detenerse en seco al terminar el paso)
 float e=Mathf.SmoothStep(0f,1f,x),sx=Mathf.Sin(Mathf.PI*x),lift=sx*sx;
 for(int i=0;i<2;i++){
  Transform f=stepFoot[i],k=stepKnee[i],h=stepHip[i];
  Vector3 anim=f.position,travel=Vector3.ProjectOnPlane(anim-stepFrom[i],Vector3.up);
  Vector3 target=Vector3.Lerp(stepFrom[i],anim,e)+Vector3.up*(Mathf.Min(Settings.ExitStepHeight,travel.magnitude*.4f)*lift);
  target=Vector3.Lerp(anim,target,w);
  if((target-anim).sqrMagnitude<1e-6f)continue;
  Vector3 pole=k.position-(h.position+anim)*.5f;if(pole.sqrMagnitude<1e-6f)pole=transform.forward;
  Quaternion rot=f.rotation;
  ReactionFootSupport.SolveLimb(h,k,f,target,pole);
  f.rotation=rot;
 }
}
void UpdateReactionPose(){
 // giro hacia el atacante en LateUpdate (orden 12000): ningún sistema de locomoción lo sobrescribe después
 if(Locked && facing && Settings){
  // giro suavizado (rápido al inicio, sin frenazo final)
  float dt=Time.deltaTime;
  float angle=Quaternion.Angle(transform.rotation,face);
  float turn=angle*(1f-Mathf.Exp(-Settings.FaceTurnSharpness*dt));
  if(Settings.RecoveryHitBlend>0f && !IsLaunchSequence)turn=Mathf.Min(turn,Mathf.Max(90f,Settings.HitTurnMaxSpeed)*dt);
  transform.rotation=Quaternion.RotateTowards(transform.rotation,face,turn);
  if(Quaternion.Angle(transform.rotation,face)<.5f){transform.rotation=face;facing=false;}
 }
 ApplySlidePose();
 // Los pies de una pose tumbada no sirven como anclajes para el golpe de pie.
 if(PlantFeetDuringReaction && !plantedDuringRecovery && normalClipActive && outW>0 && (State==Phase.Normal || State==Phase.Ready))PlantFeet();
 ApplyWallImpactPose();
 if(WallSlamPoseActive)return;   // la nueva pared resuelve pivote y suelo al final de LateUpdate
 if(PosePivot && normalClipActive && outW>.01f && PoseEvaluatedThisFrame())SeqGroundClamp();
 if(PosePivot && Settings && Settings.CriticalFlow){
  // inclinación de derribo suavizada (sin saltos) + sacudida de golpes aéreos; vuelve a 0 durante la recuperación
  if(State==Phase.Ready && critTilt<.01f){standHip=PosePivot.position.y-transform.position.y;if(Body && Body.isGrounded)groundY=transform.position.y;}
  float tgt=0f;
  if(State==Phase.Slam || State==Phase.Rise || State==Phase.Hold || State==Phase.Fall)tgt=Settings.LyingTilt;
  else if(State==Phase.Recover)tgt=Settings.LyingTilt*(1f-Mathf.SmoothStep(0,1,age/Mathf.Max(.05f,Settings.Recovery)));
  float rate=State==Phase.Slam?Settings.TiltSharpness*(slamDelay>0?1.6f:1f):Settings.TiltSharpness;
  critTilt=State==Phase.Recover?Mathf.Min(critTilt,tgt):Mathf.Lerp(critTilt,tgt,1f-Mathf.Exp(-rate*Time.deltaTime));
  // arco: el cuerpo se va echando hacia atrás al pasar de la subida a la caída (lee como lanzado, no colgado);
  // vuelve a 0 suave al tocar el suelo. No afecta a la bajada de cadera de 'tumbado' (solo usa critTilt)
  float airTgt=0f;
  if(Arc && InAirState)airTgt=Mathf.Lerp(Settings.ArcTiltRise,Settings.ArcTiltFall,Mathf.InverseLerp(3f,-3f,velocity));
  airTilt=Mathf.Lerp(airTilt,airTgt,1f-Mathf.Exp(-(airTgt>airTilt?9f:6f)*Time.deltaTime));
  float tilt=critTilt+critKick+airTilt;
  if(tilt>.01f){
   float lie=Mathf.Clamp01(critTilt/Mathf.Max(1f,Settings.LyingTilt));
   if(standHip>0f)PosePivot.position-=Vector3.up*(Mathf.Max(0f,standHip-Settings.LyingHipHeight)*lie);
   PosePivot.rotation=Quaternion.AngleAxis(-tilt,transform.right)*PosePivot.rotation;
  }
  if(critW>.01f){SpreadArms();GroundAlign();}
  critWallW=Mathf.MoveTowards(critWallW,critWallUntil>Time.time?1f:0f,Time.deltaTime/(critWallUntil>Time.time?.06f:WallExitBlend));
  if(critWallW>.001f && PoseEvaluatedThisFrame())ArmsOut(critWallW*Mathf.Clamp01(CriticalSettings.WallArmSpread));
  if(CritState || tilt>.01f)return;
 }
 if(!Locked || !PosePivot || !Settings || State==Phase.Slide)return;
 // Reserva de poses controladas para Fall Flat ausente y Animator Generic; nunca mueve la raíz.
 float pitch=0,roll=0;
 if(State==Phase.Normal){
 // envolvente seca: sube rápido hasta el pico (impacto) y se recupera suave
 float k=Mathf.Clamp01(age/Settings.NormalDuration), pk=Settings.NormalPeak;
 float w=k<pk?Mathf.Sin(k/pk*Mathf.PI*.5f):Mathf.SmoothStep(1f,0f,(k-pk)/(1f-pk));
 pitch=-Settings.NormalTilt*w;roll=(NormalVariant==0?-1:1)*Settings.NormalTilt*.45f*w;
 if(normalClipActive)return;}
 else if(State!=Phase.Dead){pitch=State==Phase.Recover?Mathf.Lerp(-80,0,Mathf.Clamp01(age/Settings.Recovery)):-80;}
 // Offset sobre la pose evaluada, conservando la orientación propia del rig.
 PosePivot.localRotation=(Animator?PosePivot.localRotation:pivotRest)*Quaternion.Euler(pitch,0,roll);
}
// ---- Deslizamiento del remate (anti-abuso del combo de 3 golpes) ----
// La víctima sale despedida por el suelo encarando al atacante: velocidad máxima al principio, frenada suave en
// los últimos metros; pose = frenada (RunStop) inclinada hacia delante. Mientras se desliza no se captura, no se
// arrastra y los golpes no la reinician. Al pararse queda de pie SlideRecover s y vuelve a actuar.
Vector3 slideDir; float slideX, slideHold, slideAir, slideW;
// impacto contra pared: aturdimiento corto con brazos abiertos; progreso propio del clip (no salta al chocar)
float critWallUntil=-1f, critWallW;
bool wallStun; float wallW, wallKick=-1f, leanCur, clipX, slideBlend;
readonly Transform[] armUpper=new Transform[2], armLower=new Transform[2], armHand=new Transform[2];
AnimationClipPlayable slidePlayable;
bool IsSlideAttack(string attack){if(!Settings.FinisherSlide || Settings.SlideAttacks==null || string.IsNullOrEmpty(attack))return false;foreach(var a in Settings.SlideAttacks)if(a==attack)return true;return false;}
void StartSlide(Vector3 dir){StartSlide(dir,Settings.SlideDistance,false);}
void StartSlide(Vector3 dir,float distance,bool lethal){
 normalRecoilAge=-1f;
 BeginLaunch(distance,lethal);
 State=Phase.Slide;age=0;slideX=0f;slideHold=0f;slideAir=0f;velocity=-2f;slideDir=Vector3.ProjectOnPlane(dir,Vector3.up).normalized;
 captureUntil=0;push=Vector3.zero;pendingCarry=Vector3.zero;carryAttacker=null;carryUntil=-1f;   // el arrastre del combo no lo contrarresta
 launched=launchPending=false;normalClipActive=false;Slides++;wallStun=false;clipX=0f;
 if(!seqMode && !slidePlayable.IsValid() && Settings.SlideClip && graph.IsValid()){
  slidePlayable=AnimationClipPlayable.Create(graph,Settings.SlideClip);slidePlayable.SetApplyFootIK(false);slidePlayable.SetSpeed(0);
  graph.Connect(slidePlayable,0,mixer,4);mixer.SetInputWeight(4,0);
 }
}
// ---- Secuencias de reacción con clips (sin Root Motion: el desplazamiento solo lo aplica el código) ----
//  Lanzamiento: vuelo (FlyClip) → recuperación (RecoverClip → Idle) o muerte (DeathClip, se queda en la pose final).
//  Caída crítica: caída hacia delante (CritFallClip) hasta el pre-impacto → levantada (StandUpClip → Idle);
//                 si el crítico es letal, la caída completa y se queda en la pose final.
// Cada clip tiene su canal en el mezclador (5 vuelo, 6 recuperación/muerte, 7 caída, 8 levantada); los pesos se funden
// siempre hacia su objetivo (entre clips, entre secuencias y hacia Idle), sin saltos de pose aunque lleguen golpes
// seguidos. Reutilizable en cualquier humanoide con CombatReaction: basta con asignar los clips en sus ajustes.
public enum SeqKind { None, Launch, CritFall }
const int ChFly=5, ChSecond=6, ChFall=7, ChStand=8;
const int ChWallImpact=9, ChWallRecover=10, ChWallDeath=11, ChWallTail=12, ChFallAlternate=16, ChCount=17;
int fallChannel=ChFall;
bool plantedDuringRecovery;
SeqKind seqKind; bool seqMode, seqLethal, corpse, liftApplied, seqCritBack, seqStandRecover; int seqStage; float seqTime, flyDur, launchDist, aTime, bTime, seqFade=.1f;
float seqExitTime=-1f, seqExitWeight;
readonly float[] chW=new float[ChCount]; readonly AnimationClipPlayable[] chPlay=new AnimationClipPlayable[ChCount]; readonly AnimationClip[] chClip=new AnimationClip[ChCount];
/// <summary>En la secuencia de lanzamiento con clips (vuelo/recuperación/muerte).</summary>
public bool IsLaunchSequence => seqMode && seqKind==SeqKind.Launch && State==Phase.Slide;
/// <summary>Cayendo o levantándose tras un crítico (vulnerable).</summary>
public bool IsCritFall => seqMode && seqKind==SeqKind.CritFall && State==Phase.Slide;
/// <summary>Tumbado en la pose final de una secuencia de muerte.</summary>
public bool IsCorpse => corpse;
public int LaunchStage => seqStage;
public SeqKind Sequence => seqMode?seqKind:SeqKind.None;
public int CritFalls {get;private set;}
float ForceFor(string attack){
 if(attack=="Elf.Frost3")return 5.5f;
 if(attack=="Zoe.Basic")return 2.6f;
 if(attack=="Zoe.Twin")return 6f;
 if(attack=="Zoe.Nova")return 9f;
 if(!Settings.UseLaunchClips || Settings.LaunchForces==null || string.IsNullOrEmpty(attack))return 0f;
 foreach(var f in Settings.LaunchForces)if(f.Attack==attack)return Mathf.Max(0f,f.Distance);
 return 0f;
}
bool CritFallReady => Settings.UseCritFall && Settings.CritFallClip && graph.IsValid() && Body && Body.enabled;
bool CritBackReady => Settings.CritBack && Settings.FlyClip && Settings.RecoverClip && graph.IsValid() && Body && Body.enabled;
public int CritBacks {get;private set;}
// crítico no letal: retroceso corto hacia atrás con la secuencia de lanzamiento (vuelo → recuperación), en el sitio
void StartCritBack(){
 Vector3 dir=hitBack.sqrMagnitude>.5f?hitBack:-Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
 StartSlide(dir,Settings.CritBackDistance,false);
 if(!seqMode)return;
 seqCritBack=true;CritBacks++;
 flyDur=Mathf.Max(.15f,Settings.CritBackFly);aTime=Settings.CritBackFlyStart;liftApplied=true;   // sin elevación extra: no sale arrojado
}
void SetChannel(int ch,AnimationClip clip){
 if(chClip[ch]==clip && chPlay[ch].IsValid())return;
 if(chPlay[ch].IsValid()){graph.Disconnect(mixer,ch);chPlay[ch].Destroy();}
 chClip[ch]=clip;chW[ch]=0f;
 if(clip){chPlay[ch]=AnimationClipPlayable.Create(graph,clip);chPlay[ch].SetApplyFootIK(false);chPlay[ch].SetSpeed(0);graph.Connect(chPlay[ch],0,mixer,ch);mixer.SetInputWeight(ch,0f);}
}
int ChannelA => wallSlamSequence?ChWallImpact:(seqKind==SeqKind.CritFall?fallChannel:ChFly);
int ChannelB => wallSlamSequence?(seqLethal?ChWallDeath:ChWallRecover):(seqKind==SeqKind.CritFall?ChStand:ChSecond);
void LethalLaunch(DamageReport r){
 // Damaged llega antes de Died. No reiniciar vuelo ni rebobinar la recuperación visible.
 if(wallSlamSequence && seqWall && State==Phase.Slide){
  seqLethal=true;seqWall=wallStun=false;seqStage=1;seqTime=0f;
  seqFade=WallInterruptBlend;
  SetChannel(ChWallDeath,Settings.DeathClip);bTime=Mathf.Clamp(Settings.DeathStart,0f,Settings.DeathClip.length);
  return;
 }
 if(!Settings.UseLaunchClips && !Settings.UseCritFall)return;
 bool crit=r.Request.IsCritical;
 // crítico letal: caída hacia delante completa (sin lanzar)
 if(crit && CritFallReady){
  if(seqMode && seqKind==SeqKind.CritFall && seqStage==0){seqLethal=true;return;}   // ya cayendo: termina la caída muerto
  Lock();age=0;lastHitTime=Time.time;lastStep=Time.time;normalClipActive=false;FaceSource(r);StartCritFall(true);return;
 }
 if(seqMode && seqKind==SeqKind.CritFall && seqStage==0 && State==Phase.Slide){seqLethal=true;return;}   // muere mientras cae
 if(!Settings.UseLaunchClips || !Settings.LaunchOnLethalHit || !Settings.FlyClip || !Body || !Body.enabled || !graph.IsValid())return;
 if(seqMode && seqKind==SeqKind.Launch && State==Phase.Slide){   // ya en vuelo o recuperándose: termina muriendo
  bool was=seqLethal;seqLethal=true;if(!was && seqStage==1)EnterSecond();return;}
 Vector3 toSrc=FaceSource(r);
 Vector3 dir=toSrc.sqrMagnitude>1e-4f?-toSrc.normalized:-Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
 string a=r.Request.AttackName;
 float d=Mathf.Max(Settings.LethalDistance,Mathf.Max(ForceFor(a),IsSlideAttack(a)?Settings.SlideDistance:0f));
 Lock();age=0;lastHitTime=Time.time;lastStep=Time.time;normalClipActive=false;
 StartSlide(dir,d,true);
}
// 04-12 (usuario: «viene hacia nosotros y le atacamos, primero termina la animación»): golpe que llega por delante del
// recorrido de un lanzamiento no letal (vuelo o recuperación). Los de lado o desde detrás no lo cortan (antiabuso).
public int IncomingInterrupts {get;private set;}
bool IncomingHit(DamageReport r){
 if(!Settings.IncomingHitInterrupts || !IsLaunchSequence || seqLethal || seqWall || wallStun || wallSlamSequence || seqStage>1 || !r.Request.Source)return false;
 Vector3 toSrc=Vector3.ProjectOnPlane(r.Request.Source.transform.position-transform.position,Vector3.up);
 return toSrc.sqrMagnitude>1e-4f && Vector3.Dot(toSrc.normalized,slideDir)>=Settings.IncomingHitMinDot;
}
Vector3 FaceSource(DamageReport r){
 Vector3 toSrc=r.Request.Source?Vector3.ProjectOnPlane(r.Request.Source.transform.position-transform.position,Vector3.up):Vector3.zero;
 if(toSrc.sqrMagnitude>1e-4f){face=Quaternion.LookRotation(toSrc.normalized,Vector3.up);facing=true;hitBack=-toSrc.normalized;}
 return toSrc;
}
void BeginLaunch(float distance,bool lethal){
 seqMode=Settings.UseLaunchClips && Settings.FlyClip && graph.IsValid();
 if(!seqMode)return;
 BeginSeq(SeqKind.Launch,lethal,Settings.SlideBlendIn);
 launchDist=Mathf.Max(0f,distance);liftApplied=false;launchSpeedCap=0f;
 flyDur=Mathf.Max(.2f,Settings.FlyDuration*Mathf.Lerp(Settings.FlyDurationScale.x,Settings.FlyDurationScale.y,Mathf.Clamp01(launchDist/10f)));
 SetChannel(ChFly,Settings.FlyClip);aTime=Settings.FlyStart;
}
// Z de puño (10-12-2026): el atacante redirige el vuelo que su golpe acaba de iniciar (antes del primer paso): dirección
// horizontal y distancia total del vuelo, con un tope de velocidad propio para que el tope común no lo acorte.
float launchSpeedCap;
public bool RetargetLaunch(Vector3 dir,float distance,float maxSpeed){
 if(!IsLaunchSequence || seqStage!=0 || slideX>0f || seqLethal)return false;
 dir=Vector3.ProjectOnPlane(dir,Vector3.up);if(dir.sqrMagnitude<1e-4f)return false;
 slideDir=dir.normalized;launchDist=Mathf.Max(0f,distance);launchSpeedCap=Mathf.Max(0f,maxSpeed);
 flyDur=Mathf.Max(.2f,Settings.FlyDuration*Mathf.Lerp(Settings.FlyDurationScale.x,Settings.FlyDurationScale.y,Mathf.Clamp01(launchDist/10f)));
 return true;
}
public float LaunchDistance => launchDist;
public float FlightDuration => flyDur;
void BeginSeq(SeqKind kind,bool lethal,float blendIn){
 wallSlamSequence=false;
 seqCritBack=false;seqWall=false;seqStandRecover=false;
 seqKind=kind;seqMode=true;corpse=false;seqLethal=lethal;seqStage=0;seqTime=0f;seqExitTime=-1f;seqFade=Mathf.Max(.01f,blendIn);
}
// crítico: caída hacia delante (hacia donde mira, es decir, hacia el atacante) y levantada; vulnerable todo el tiempo
void StartCritFall(bool lethal){
 normalRecoilAge=-1f;
 BeginSeq(SeqKind.CritFall,lethal,CriticalSettings.CritFallBlendIn);CritFalls++;
 State=Phase.Slide;age=0;slideX=0f;slideHold=0f;slideAir=0f;velocity=-2f;
 Vector3 fwd=facing?face*Vector3.forward:transform.forward;slideDir=Vector3.ProjectOnPlane(fwd,Vector3.up).normalized;
 captureUntil=0;push=Vector3.zero;pendingCarry=Vector3.zero;carryAttacker=null;carryUntil=-1f;
 launched=launchPending=false;normalClipActive=false;wallStun=false;
 // Si otro crítico llega durante el fundido de salida, el clip visible sigue en su instante.
 if(Settings.RecoveryHitBlend>0f && chW[fallChannel]>0f)
  fallChannel=fallChannel==ChFall?ChFallAlternate:ChFall;
 SetChannel(fallChannel,Settings.CritFallClip);aTime=CriticalSettings.CritFallStart;
}
float CritFallTarget => seqLethal?(CriticalSettings.CritFallFullEnd>0f?Mathf.Min(CriticalSettings.CritFallFullEnd,Settings.CritFallClip.length):Settings.CritFallClip.length):CriticalSettings.CritLinkTime;
float CritFallRate => (CriticalSettings.CritLinkTime-CriticalSettings.CritFallStart)/Mathf.Max(.05f,CriticalSettings.CritFallDuration);
// golpe recibido durante la caída/levantada del crítico: devuelve true si queda resuelto aquí
bool HitDuringCritFall(DamageReport r){
 lastHitTime=Time.time;
 if(r.Request.IsCritical && CritFallReady){
  if(seqStage>=1){FaceSource(r);StartCritFall(false);}   // otro crítico interrumpe la levantada (fundido desde la pose actual)
  else if(Settings.RecoveryHitBlend>0f)FaceSource(r);
  return true;   // cayendo: no reinicia la caída (sin saltos)
 }
 if(Settings.RecoveryHitBlend>0f){
  if(Body && Body.isGrounded)return false;
  FaceSource(r);
 }
 string a=r.Request.AttackName;
 if(IsSlideAttack(a) || ForceFor(a)>0f)return false;   // el remate/lanzamiento sí lo saca de la caída (los canales se funden, sin corte: Codex #1)
 return true;   // básicos y habilidades: reciben daño sin reiniciar la animación
}
// Guardar la pose visible con sus correcciones de suelo. Volver a mezclar solo los clips perdía
// esas correcciones y producía un salto de cadera al abandonar una pose baja.
Transform[] recoveryBones;
Vector3[] recoveryPositions;
Quaternion[] recoveryRotations;
float recoveryHitAge=-1f,recoveryHitDuration;
void BeginRecoveryHitBlend(){
 recoveryHitDuration=Mathf.Max(.06f,Settings.RecoveryHitBlend);
 if(!Animator || !SupportsHumanoidPose || !PoseEvaluatedThisFrame()){
  seqFade=recoveryHitDuration;seqExitTime=-1f;
  return;
 }
 if(recoveryBones==null){
  var bones=new System.Collections.Generic.List<Transform>();
  for(int i=0;i<(int)HumanBodyBones.LastBone;i++){
   var bone=ResolveHumanBone((HumanBodyBones)i);
   if(bone && bone!=Animator.transform && bone!=transform)bones.Add(bone);
  }
  if(PosePivot && PosePivot!=Animator.transform && PosePivot!=transform && !bones.Contains(PosePivot))bones.Add(PosePivot);
  recoveryBones=bones.ToArray();
  recoveryPositions=new Vector3[bones.Count];
  recoveryRotations=new Quaternion[bones.Count];
 }
 for(int i=0;i<recoveryBones.Length;i++){
  var bone=recoveryBones[i];
  recoveryPositions[i]=bone.localPosition;
  recoveryRotations[i]=bone.localRotation;
 }
 recoveryHitAge=0f;
 stepAge=-1f;
 ClearSequenceVisual();
}
void ApplyRecoveryHitBlend(float dt){
 if(recoveryHitAge<0f)return;
 recoveryHitAge+=dt;
 if(recoveryHitAge>=recoveryHitDuration){recoveryHitAge=-1f;return;}
 if(!PoseEvaluatedThisFrame())return;
 float weight=Mathf.SmoothStep(0f,1f,recoveryHitAge/recoveryHitDuration);
 for(int i=0;i<recoveryBones.Length;i++){
  var bone=recoveryBones[i];
  bone.localPosition=Vector3.Lerp(recoveryPositions[i],bone.localPosition,weight);
  bone.localRotation=Quaternion.Slerp(recoveryRotations[i],bone.localRotation,weight);
 }
 if(PosePivot)SeqGroundClamp();
}
void EnterSecond(){
 seqStage=1;seqTime=0f;
 if(seqKind==SeqKind.CritFall){
  seqStandRecover=Settings.CritStandUsesRecover && Settings.RecoverClip;   // 03-12: la misma levantada que el lanzamiento
  SetChannel(ChStand,seqStandRecover?Settings.RecoverClip:Settings.StandUpClip);
  if(seqStandRecover)SetRecoverFootIK(ChStand);
  bTime=seqStandRecover?Settings.RecoverStart:CriticalSettings.StandStart;seqFade=Mathf.Max(.01f,CriticalSettings.CritLinkBlend);return;}
 SetChannel(ChSecond,seqLethal?Settings.DeathClip:Settings.RecoverClip);
 if(!seqLethal)SetRecoverFootIK(ChSecond);
 bTime=seqLethal?Settings.DeathStart:Settings.RecoverStart;seqFade=Mathf.Max(.01f,Settings.LinkBlend);
}
void SetRecoverFootIK(int ch){if(chPlay[ch].IsValid())chPlay[ch].SetApplyFootIK(Settings.RecoverFootIK);}
// retroceso normalizado de la recuperación (0..1). Siguiendo el clip: velocidad constante y frenada suave en el último tramo
float RecoverSlideCurve(float t){
 t=Mathf.Clamp01(t);
 if(!Settings.RecoverSlideFollowsClip)return 1f-(1f-t)*(1f-t);
 float k=Mathf.Clamp(Settings.RecoverSlideStopTail,0f,.6f);if(k<=1e-4f)return t;
 float a=1f-k,total=a+k*.5f;   // velocidad 1 hasta a, después baja linealmente a 0 en t=1
 if(t<=a)return t/total;
 float u=(t-a)/k;return (a+k*(u-.5f*u*u))/total;
}
float RecoverPoseProgress(float t)=>Settings.RecoverSlideFollowsClip?RecoverSlideCurve(t):Mathf.Clamp01(t);
float SecondDuration => Motor && !seqLethal && !seqWall && !wallStun && (seqStandRecover || seqKind==SeqKind.Launch)
 ? Mathf.Max(.16f,BaseSecondDuration*.74f) : BaseSecondDuration;
float BaseSecondDuration => seqKind==SeqKind.CritFall?(seqStandRecover?Settings.RecoverDuration:CriticalSettings.StandDuration):(seqLethal?Settings.DeathDuration:(seqCritBack?Settings.CritBackRecover:Settings.RecoverDuration));
// movimiento de un paso con bordes, paredes (efectos de impacto) y gravedad propia
void MoveAlong(Vector3 want,float dt,bool wallFx){
 Vector3 moveDir=want.sqrMagnitude>1e-8f?want.normalized:slideDir;
 velocity=Body.isGrounded && velocity<=0f?-2f:velocity-Settings.Gravity*dt;
 float speed=dt>0f?want.magnitude/dt:0f;
 if(want.sqrMagnitude>1e-8f && Settings.SlideStopsAtLedges && Body.isGrounded){
  Vector3 probe=transform.position+want+moveDir*Body.radius+Vector3.up*(Body.stepOffset+.3f);bool floor=false;
  foreach(var h in Physics.RaycastAll(probe,Vector3.down,Body.stepOffset+.3f+Mathf.Max(.6f,Body.stepOffset*2f),~0,QueryTriggerInteraction.Ignore))
   if(!h.transform.IsChildOf(transform) && h.normal.y>=.5f){floor=true;break;}
  if(!floor){slideX=1f;want=Vector3.zero;}
 }
 if(want.sqrMagnitude>1e-8f && WallAhead(moveDir,want.magnitude+Body.skinWidth+.05f,out var wh)){
  want=moveDir*Mathf.Min(want.magnitude,Mathf.Max(0f,wh.distance-Body.skinWidth));slideX=1f;
  if(wallFx && !seqLethal && TryWallImpact(wh.point,wh.normal,speed,CriticalSettings.WallStunMinSpeed)){
   if(!TryBeginWallSlam(wh)){
    wallStun=true;seqWall=true;seqStage=1;seqTime=0f;seqFade=.07f;
    SetChannel(ChSecond,Settings.SlideClip?Settings.SlideClip:(Settings.NormalClips.Length>0?Settings.NormalClips[0]:null));
    bTime=Settings.SlideClip?Settings.SlideClipStart:Settings.ClipPeak;
   }
  }
 }
 Body.Move(want+Vector3.up*(velocity*dt));
}
bool StepLaunch(float dt){
 seqTime+=dt;
 if(seqWall){
  if(wallSlamSequence)return StepWallSlam(dt);
  if(Settings.SlideClip){
   float end=Mathf.Min(Settings.SlideClipEnd,Settings.SlideClip.length);
   float progress=(seqTime-Mathf.Max(.02f,CriticalSettings.WallPoseIn))/Mathf.Max(.05f,WallPoseDuration-WallExitBlend);
   bTime=Mathf.SmoothStep(Settings.SlideClipStart,end,progress);
  }
  velocity=Body.isGrounded?-2f:velocity-Settings.Gravity*dt;Body.Move(Vector3.up*(velocity*dt));
  if(Time.time>=wallUntil){seqWall=false;wallStun=false;seqFade=WallExitBlend;Release();return false;}
  return true;
 }
 if(seqKind==SeqKind.CritFall)return StepCritFall(dt);
 if(seqStage==0){
  if(!liftApplied){liftApplied=true;float lift=Settings.FlyLiftPerMeter*launchDist;if(lift>.01f)velocity=Mathf.Sqrt(2f*Settings.Gravity*lift);}
  aTime=seqCritBack?Mathf.Lerp(Settings.CritBackFlyStart,Settings.CritBackFlyEnd,Mathf.Clamp01(seqTime/flyDur)):Mathf.Lerp(Settings.FlyStart,Settings.FlyEnd,launchSpeedCap>0f?Mathf.Max(slideX,Mathf.Clamp01(seqTime/(flyDur*2f))):Mathf.Clamp01(seqTime/flyDur));   // redirigido: la pose sigue al recorrido
  Vector3 want=Vector3.zero;
  if(slideX<1f){float x0=slideX;slideX=Mathf.Min(1f,slideX+dt/flyDur);Vector3 full=slideDir*(launchDist*(SlideCurve(slideX)-SlideCurve(x0)));want=CapStep(full,dt);
   if(want.sqrMagnitude<full.sqrMagnitude*.999f)slideX=x0+(slideX-x0)*(want.magnitude/full.magnitude);}   // Codex #12: the speed cap keeps the distance (retimed)
  MoveAlong(want,dt,true);
  // vuelo redirigido (Z de puño): no pasa a la recuperación hasta recorrer la distancia pedida (máx. el doble del tiempo)
  if(!seqWall && seqTime>=flyDur && (launchSpeedCap<=0f || slideX>=1f || seqTime>=flyDur*2f))EnterSecond();
  return true;
 }
 if(seqStage==1){
  float d2=Mathf.Max(.05f,SecondDuration);
  float t0=Mathf.Clamp01((seqTime-dt)/d2),t1=Mathf.Clamp01(seqTime/d2);
  bTime=seqLethal?Mathf.Lerp(Settings.DeathStart,Settings.DeathEnd,t1):Mathf.Lerp(Settings.RecoverStart,Settings.RecoverEnd,RecoverPoseProgress(t1));   // Codex 03-12: las piernas frenan con el cuerpo
  Vector3 want=Vector3.zero;
  float backslide=seqCritBack?Settings.CritBackSlide:Settings.RecoverSlideDistance;
  if(!seqLethal && backslide>0f)want=slideDir*(backslide*(RecoverSlideCurve(t1)-RecoverSlideCurve(t0)));   // backslide que frena (al ritmo del clip si RecoverSlideFollowsClip)
  MoveAlong(want,dt,false);
  if(seqTime>=d2)return FinishSeq();
  return true;
 }
 return true;
}
bool StepCritFall(float dt){
 if(seqStage==0){
  float a0=aTime,target=CritFallTarget;
  aTime=Mathf.Min(target,aTime+dt*CritFallRate);
  // desplazamiento de la caída hacia delante, repartido sobre el tramo de clip recorrido (frena al final)
  float span=Mathf.Max(.01f,CriticalSettings.CritLinkTime-CriticalSettings.CritFallStart);
  float x0=Mathf.Clamp01((a0-CriticalSettings.CritFallStart)/span),x1=Mathf.Clamp01((aTime-CriticalSettings.CritFallStart)/span);
  Vector3 want=slideDir*(CriticalSettings.CritFallDistance*((1f-(1f-x1)*(1f-x1))-(1f-(1f-x0)*(1f-x0))));
  MoveAlong(want,dt,false);
  if(aTime>=target-1e-4f){
   if(seqLethal){seqStage=2;State=Phase.Dead;corpse=true;age=0f;velocity=0f;return true;}   // crítico letal: se queda en la pose final
   EnterSecond();
  }
  return true;
 }
 if(seqStage==1){
  float d2=Mathf.Max(.05f,SecondDuration);
  if(seqStandRecover){
   // levantada = recuperación del lanzamiento: retrocede (lejos del atacante; slideDir mira hacia él) al ritmo del clip
   float t0=Mathf.Clamp01((seqTime-dt)/d2),t1=Mathf.Clamp01(seqTime/d2);
   bTime=Mathf.Lerp(Settings.RecoverStart,Settings.RecoverEnd,RecoverPoseProgress(t1));
   MoveAlong(-slideDir*(Mathf.Max(0f,Settings.RecoverSlideDistance)*(RecoverSlideCurve(t1)-RecoverSlideCurve(t0))),dt,false);
  }
  else{bTime=Mathf.Lerp(CriticalSettings.StandStart,CriticalSettings.StandEnd,Mathf.Clamp01(seqTime/d2));MoveAlong(Vector3.zero,dt,false);}
  if(seqTime>=d2)return FinishSeq();
  return true;
 }
 return true;
}
bool FinishSeq(){
 if(wallSlamSequence && !seqLethal){seqStage=2;seqWall=wallStun=false;seqFade=wallSlamExit;BeginExitStep();Release();return false;}
 seqStage=2;
 if(seqLethal){State=Phase.Dead;corpse=true;age=0f;velocity=0f;return true;}   // se queda en la pose final de muerte
 seqFade=Mathf.Max(.01f,seqKind==SeqKind.CritFall && !seqStandRecover?CriticalSettings.CritIdleBlend:Settings.RecoverIdleBlend);   // con la recuperación: su misma salida a Idle
 if(seqStandRecover || (seqKind==SeqKind.Launch && !seqCritBack))BeginExitStep();   // 03-12: paso de salida en vez de resbalar
 Release();return false;   // superviviente: vuelve a Idle con fundido y a actuar
}
void UpdateLaunchVisual(float dt){
 bool active=(State==Phase.Slide && seqMode) || corpse;
 int a=ChannelA,b=ChannelB;
 int cur=seqStage==0?a:(chPlay[b].IsValid()?b:a);
 float duration=Mathf.Max(.01f,seqFade),step=dt/duration,sum=0f;
 if(active){
  for(int ch=ChFly;ch<ChCount;ch++)chW[ch]=Mathf.MoveTowards(chW[ch],ch==cur?1f:0f,step);
  if(EarlyRecoverExit){
   // 04-12: el fundido a Idle empieza mientras la recuperación termina (sin parada entre clip y fundido); al soltar
   // el bloqueo la misma curva continúa en la rama de abajo (seqExitTime ya en marcha)
   if(seqExitTime<0f){seqExitTime=0f;seqExitWeight=slideW;seqFade=Mathf.Max(.01f,Settings.RecoverIdleBlend);}
   seqExitTime+=dt;
   slideW=seqExitWeight*(1f-Mathf.SmoothStep(0f,1f,seqExitTime/Mathf.Max(.01f,seqFade)));
  }else{
  slideW=Mathf.MoveTowards(slideW,1f,step);
  seqExitTime=-1f;
  }
 }else{
  // Soltar el control y terminar el fundido son eventos distintos. La última mezcla sigue hacia
  // la pose de locomoción con velocidad de mezcla cero en ambos extremos.
  if(seqExitTime<0f){seqExitTime=0f;seqExitWeight=slideW;}
  seqExitTime+=dt;
  slideW=seqExitWeight*(1f-Mathf.SmoothStep(0f,1f,seqExitTime/duration));
 }
 if(!active && slideW<=0f){
  ClearSequenceVisual();
  return;
 }
 if(chPlay[a].IsValid())chPlay[a].SetTime(aTime);
 if(seqStage>=1 && chPlay[b].IsValid())chPlay[b].SetTime(bTime);
 mixer.SetInputWeight(4,0f);
 for(int ch=ChFly;ch<ChCount;ch++)sum+=SequenceChannelWeight(ch);
 float share=MixSlideWithReaction(sum>1e-4f?slideW:0f);
 for(int ch=ChFly;ch<ChCount;ch++)mixer.SetInputWeight(ch,sum>1e-4f?share*SequenceChannelWeight(ch)/sum:0f);
}
// recuperación no letal (lanzamiento o levantada del crítico con RecoverClip) en su tramo final
bool EarlyRecoverExit{get{
 if(Settings.RecoverExitOverlap<=0f || seqStage!=1 || seqLethal || seqWall || wallStun || wallSlamSequence || State!=Phase.Slide)return false;
 if(!(seqKind==SeqKind.Launch || seqStandRecover))return false;
 float d2=Mathf.Max(.05f,SecondDuration);
 return seqTime>=d2-Mathf.Min(Settings.RecoverExitOverlap,d2*.5f);
}}
void ClearSequenceVisual(){
 seqMode=false;seqKind=SeqKind.None;wallSlamSequence=false;slideW=slideBlend=0f;
 for(int ch=ChFly;ch<ChCount;ch++){chW[ch]=0f;mixer.SetInputWeight(ch,0f);}
}
float SequenceChannelWeight(int ch)=>wallSlamContact || Settings.ComboFlow?Mathf.SmoothStep(0f,1f,chW[ch]):chW[ch];

// Conservar el peso de locomoción cuando el siguiente golpe entra durante el fundido. Los canales
// del mixer suman uno y la salida aplica una sola vez el peso combinado de la reacción.
float MixSlideWithReaction(float weight){
 float normalSum=0f;
 for(int i=0;i<4;i++)normalSum+=mixer.GetInputWeight(i);
 float normalWeight=normalSum>1e-4f?output.GetWeight()*(1f-weight):0f;
 float total=normalWeight+weight;
 float scale=normalSum>1e-4f && total>1e-4f?normalWeight/(total*normalSum):0f;
 for(int i=0;i<4;i++)mixer.SetInputWeight(i,mixer.GetInputWeight(i)*scale);
 output.SetWeight(total);
 return total>1e-4f?weight/total:0f;
}

// ---- 04-12: pose de suelo reinterpretada como choque de espalda contra pared ----
// Estado solo de esta reacción; no renueva ni consume tickets. CriticalSource no activa esta ruta en el jugador.
bool wallSlamSequence,wallSlamContact;
Collider wallSlamCollider;
float wallSlamImpact,wallSlamHold,wallSlamRecover,wallSlamExit,wallSlamDetachWeight,wallSlamPoseWeight;
Quaternion wallSlamRotation;
Vector3 wallSlamUp,wallSlamTangent;
bool wallSlamPivotWritten;
Vector3 wallSlamBeforePos,wallSlamAfterPos;
Quaternion wallSlamBeforeRot,wallSlamAfterRot;
bool WallSlamPoseActive => wallSlamContact && ((wallSlamSequence && seqWall) || wallSlamPoseWeight>.001f);

// El pivote puede ser una cadera animada o un contenedor visual no animado.
// Retirar únicamente nuestra escritura si nadie la sustituyó; así tampoco se acumula fuera de cámara.
void RestoreWallSlamPivot(){
 if(!wallSlamPivotWritten || !PosePivot)return;
 if((PosePivot.localPosition-wallSlamAfterPos).sqrMagnitude<1e-10f)PosePivot.localPosition=wallSlamBeforePos;
 if(Quaternion.Angle(PosePivot.localRotation,wallSlamAfterRot)<.001f)PosePivot.localRotation=wallSlamBeforeRot;
 wallSlamPivotWritten=false;
}
bool WallSlamSupported(Collider surface){
 if(!surface || !surface.enabled || !surface.gameObject.activeInHierarchy || !Body)return false;
 Vector3 n=wallNormal;
 float height=Body.bounds.size.y,reach=Body.bounds.extents.magnitude+height;
 // Torso y zona alta: un murete que solo toca las piernas no sostiene una espalda completa.
 for(int i=0;i<2;i++){
  Vector3 p=Body.bounds.center+Vector3.up*(i==0?0f:height*Mathf.Clamp(Settings.WallSlamSupportHeight,.1f,.45f));
  Vector3 origin=p+n*reach;
  if(!surface.Raycast(new Ray(origin,-n),out var h,reach*2f) || Vector3.Dot(h.normal,n)<.85f)return false;
 }
 return true;
}
bool TryBeginWallSlam(RaycastHit hit){
 if(!Settings.WallSlamUsesFloorImpact || !Settings.UseLaunchClips || !Animator || !SupportsHumanoidPose ||
    !PosePivot || PosePivot==transform || !PosePivot.IsChildOf(transform) ||
    !Settings.FlyClip || !Settings.RecoverClip || !Settings.DeathClip || !graph.IsValid() ||
    !WallSlamSupported(hit.collider))return false;
 // Jamás reasignar ni rebobinar un canal que todavía contribuye a una mezcla anterior.
 for(int ch=ChWallImpact;ch<ChCount;ch++)if(chW[ch]>0f)return false;
 float recoverEnd=Mathf.Clamp(Settings.RecoverEnd,0f,Settings.RecoverClip.length);
 float recoverStart=Mathf.Clamp(Settings.WallRecoverStart,0f,recoverEnd);
 if(recoverEnd-recoverStart<.01f)return false;
 wallHip=FindBone(HumanBodyBones.Hips,"Hips");
 wallChest=FindBone(HumanBodyBones.Chest,"Chest");wallHead=FindBone(HumanBodyBones.Head,"Head");
 if(!wallHip)return false;
 Vector3 sourceHead=Vector3.ProjectOnPlane(transform.TransformDirection(Settings.WallImpactFloorHeadAxis),Vector3.up);
 if(sourceHead.sqrMagnitude<1e-6f)sourceHead=-Vector3.ProjectOnPlane(transform.forward,Vector3.up);
 wallSlamUp=Vector3.ProjectOnPlane(Vector3.up,wallNormal).normalized;
 if(sourceHead.sqrMagnitude<1e-6f || wallSlamUp.sqrMagnitude<.5f)return false;
 // Mapea (cabeza del cuerpo tumbado, normal del suelo) a (arriba de pared, normal de pared).
 // Incluye el giro de una víctima que llega de lado; no presupone que transform.right sea tangente.
 wallSlamRotation=Quaternion.LookRotation(wallSlamUp,wallNormal)*Quaternion.Inverse(Quaternion.LookRotation(sourceHead.normalized,Vector3.up));
 wallSlamTangent=Vector3.Cross(wallSlamUp,wallNormal).normalized;
 float total=WallPoseDuration;
 wallSlamImpact=Mathf.Clamp(Settings.WallSlamImpactTime,.02f,.08f);
 wallSlamExit=WallExitBlend;
 wallSlamHold=Mathf.Min(Mathf.Clamp(Settings.WallSlamHoldTime,.02f,.25f),total-wallSlamImpact-wallSlamExit-.1f);
 wallSlamRecover=total-wallSlamImpact-wallSlamHold-wallSlamExit;
 wallSlamSequence=wallSlamContact=true;wallSlamCollider=hit.collider;
 wallStun=seqWall=true;seqStage=0;seqTime=0f;seqFade=wallSlamImpact;
 wallSlamPoseWeight=wallSlamDetachWeight=0f;facing=false;velocity=0f;
 wallUntil=Time.time+total-wallSlamExit;
 // Aparcar las contribuciones anteriores sin recrearlas ni cambiarles el tiempo.
 // Los canales normales de secuencia quedan libres si un golpe interrumpe incluso durante la entrada.
 for(int ch=ChFly;ch<=ChStand;ch++){
  if(!chPlay[ch].IsValid())continue;
  int tail=ChWallTail+ch-ChFly;SetChannel(tail,null);
  float weight=mixer.GetInputWeight(ch);
  graph.Disconnect(mixer,ch);graph.Connect(chPlay[ch],0,mixer,tail);
  chPlay[tail]=chPlay[ch];chClip[tail]=chClip[ch];chW[tail]=chW[ch];
  mixer.SetInputWeight(tail,weight);mixer.SetInputWeight(ch,0f);
  chPlay[ch]=default;chClip[ch]=null;chW[ch]=0f;
 }
 SetChannel(ChWallImpact,Settings.FlyClip);SetChannel(ChWallRecover,Settings.RecoverClip);
 // Ambos canales estaban ocultos. El FlyClip de salida queda en su instante actual.
 aTime=Mathf.Clamp(Settings.WallImpactPoseTime,0f,Settings.FlyClip.length);bTime=recoverStart;
 chPlay[ChWallImpact].SetTime(aTime);chPlay[ChWallRecover].SetTime(bTime);
 SetRecoverFootIK(ChWallRecover);
 return true;
}
bool StepWallSlam(float dt){
 float holdEnd=wallSlamImpact+wallSlamHold;
 // Si desaparece el apoyo (borde, pared móvil/desactivada), despegar antes sin otro contacto/VFX.
 if(seqStage==0 && !WallSlamSupported(wallSlamCollider))seqTime=Mathf.Max(seqTime,holdEnd);
 if(seqStage==0 && seqTime>=holdEnd){
  seqStage=1;wallSlamDetachWeight=wallSlamPoseWeight;
  seqFade=Mathf.Clamp(Settings.WallSlamRecoverBlend,.02f,Mathf.Min(.2f,wallSlamRecover));
 }
 if(seqStage==1){
  float end=Mathf.Clamp(Settings.RecoverEnd,0f,Settings.RecoverClip.length);
  float start=Mathf.Clamp(Settings.WallRecoverStart,0f,end);
  // Un solo recorrido hacia delante; ni voltereta completa ni reinicio del tiempo del canal visible.
  float t=Mathf.Clamp01((seqTime-holdEnd)/wallSlamRecover);
  bTime=Mathf.Max(bTime,Mathf.SmoothStep(start,end,t));
 }
 if(Body && Body.enabled){
  float g=Settings.Gravity*(seqStage==0?Mathf.Clamp01(Settings.WallSlamHoldGravity):1f);
  velocity=Body.isGrounded && velocity<=0f?-2f:Mathf.Min(0f,velocity)-g*dt;
  Body.Move(Vector3.up*(velocity*dt));
 }
 if(seqTime>=holdEnd+wallSlamRecover)return FinishSeq();
 return true;
}
void ApplyWallSlamPose(){
 bool active=wallSlamSequence && seqWall && State==Phase.Slide && !seqLethal;
 float holdEnd=wallSlamImpact+wallSlamHold;
 if(active && seqStage==0)wallSlamPoseWeight=Mathf.SmoothStep(0f,1f,seqTime/Mathf.Max(.02f,wallSlamImpact));
 else if(active){
  float detach=Mathf.Clamp(Settings.WallSlamDetachTime,.02f,Mathf.Max(.02f,Mathf.Min(wallSlamRecover,seqFade)));
  wallSlamPoseWeight=wallSlamDetachWeight*(1f-Mathf.SmoothStep(0f,1f,(seqTime-holdEnd)/detach));
 }
 else wallSlamPoseWeight=Mathf.MoveTowards(wallSlamPoseWeight,0f,Time.deltaTime/WallInterruptBlend);
 if(wallSlamPoseWeight<=.001f || !PosePivot || !wallHip || !PoseEvaluatedThisFrame())return;
 wallSlamBeforePos=PosePivot.localPosition;wallSlamBeforeRot=PosePivot.localRotation;
 float w=wallSlamPoseWeight;
 Quaternion q=Quaternion.Slerp(Quaternion.identity,wallSlamRotation,w);
 Vector3 anchor=wallHip.position;
 PosePivot.position=anchor+q*(PosePivot.position-anchor);PosePivot.rotation=q*PosePivot.rotation;
 float t=active?seqTime:holdEnd;
 float pulse=Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/Mathf.Max(.02f,wallSlamImpact)));
 float sink=Mathf.SmoothStep(0f,1f,(t-wallSlamImpact)/Mathf.Max(.01f,wallSlamHold));
 PosePivot.position+=(-wallSlamUp*Mathf.Clamp(Settings.WallSlamVisualSlide,0f,.15f)*sink+
                      wallNormal*Mathf.Clamp(Settings.WallSlamRebound,0f,.1f)*pulse)*w;
 if(wallChest)wallChest.position-=wallSlamUp*(Mathf.Clamp(Settings.WallSlamCompression,0f,.05f)*pulse*w);
 if(wallHead)wallHead.rotation=Quaternion.AngleAxis(-Mathf.Clamp(Settings.WallSlamHeadKick,0f,25f)*pulse*w,wallSlamTangent)*wallHead.rotation;
 // Después de rotar: suelo real y pared FINITA, incluyendo extremidades; nunca proyectar contra un plano infinito.
 for(int pass=0;pass<2;pass++){
  SeqGroundClamp();
  if(!wallSlamCollider || !wallSlamCollider.enabled)continue;
  float clearance=Mathf.Clamp(Settings.WallSlamClearance,.01f,.15f),under=0f;
  foreach(var bone in clampBones){
   if(!bone)continue;
   float depth=Vector3.Dot(bone.position-wallPoint,wallNormal);
   Vector3 onPlane=bone.position-wallNormal*depth;
   var ray=new Ray(onPlane+wallNormal*(clearance+.1f),-wallNormal);
   if(wallSlamCollider.Raycast(ray,out var hit,clearance+.2f) && Vector3.Dot(hit.normal,wallNormal)>.85f)
    under=Mathf.Max(under,clearance-Vector3.Dot(bone.position-hit.point,wallNormal));
  }
  if(under>0f)PosePivot.position+=wallNormal*Mathf.Min(under,Mathf.Clamp(Settings.WallSlamMaxCorrection,.01f,.6f));
 }
 SeqGroundClamp();
 wallSlamAfterPos=PosePivot.localPosition;wallSlamAfterRot=PosePivot.localRotation;wallSlamPivotWritten=true;
}

// recorrido normalizado (0..1): tramo a velocidad constante y frenada con derivada 1-smoothstep (llega a 0 sin tirón)
float SlideCurve(float x){
 float a=Mathf.Clamp(Settings.SlideHoldFraction,0f,.9f);
 if(Settings.SlidePower>1f){
  // golpe intenso: salida a velocidad máxima y caída tipo potencia (los últimos metros muy lentos), sin tirón
  float pw=Settings.SlidePower,tot=a+(1f-a)/pw;
  if(x<=a)return x/tot;
  float v=Mathf.Clamp01((x-a)/(1f-a));return (a+(1f-a)/pw*(1f-Mathf.Pow(1f-v,pw)))/tot;
 }
 float total=a+(1f-a)*.5f;
 if(x<=a)return x/total;
 float u=Mathf.Clamp01((x-a)/(1f-a));return (a+(1f-a)*(u-u*u*u+.5f*u*u*u*u))/total;
}
// 03-12 fluidity: caps the per-frame travel (slide / flight) with a short ease-in, so a near wall is reached visibly
Vector3 CapStep(Vector3 want,float dt){
 float max=Settings.SlideMaxSpeed;if(launchSpeedCap>0f && seqMode && seqKind==SeqKind.Launch && seqStage==0)max=Mathf.Max(max,launchSpeedCap);if(max<=0f || dt<=0f)return want;
 max*=Mathf.Lerp(.35f,1f,Mathf.SmoothStep(0f,1f,age/Mathf.Max(.01f,Settings.SlideEaseIn)));
 float lim=max*dt;return want.sqrMagnitude>lim*lim?want.normalized*lim:want;
}
bool StepSlide(float dt){
 if(seqMode)return StepLaunch(dt);
 if(slideX<1f){
  float x0=slideX;slideX=Mathf.Min(1f,slideX+dt/Mathf.Max(.1f,Settings.SlideDuration));
  Vector3 full=slideDir*(Mathf.Max(0f,Settings.SlideDistance)*(SlideCurve(slideX)-SlideCurve(x0)));Vector3 want=CapStep(full,dt);
  if(want.sqrMagnitude<full.sqrMagnitude*.999f)slideX=x0+(slideX-x0)*(want.magnitude/full.magnitude);   // Codex #12
  // borde de plataforma delante: se detiene en lugar de caer al vacío
  if(Settings.SlideStopsAtLedges && Body.isGrounded && want.sqrMagnitude>1e-8f){
   Vector3 probe=transform.position+want+slideDir*Body.radius+Vector3.up*(Body.stepOffset+.3f);
   bool floor=false;
   foreach(var h in Physics.RaycastAll(probe,Vector3.down,Body.stepOffset+.3f+Mathf.Max(.6f,Body.stepOffset*2f),~0,QueryTriggerInteraction.Ignore))
    if(!h.transform.IsChildOf(transform) && h.normal.y>=.5f){floor=true;break;}   // suelo real (ni la propia cápsula ni una pared)
   if(!floor){slideX=1f;want=Vector3.zero;}
  }
  velocity=Body.isGrounded?-2f:velocity-Settings.Gravity*dt;
  float speed=dt>0f?want.magnitude/dt:0f;
  // pared delante (barrido de la cápsula antes de mover): antes solo contaba si el controlador quedaba casi parado,
  // y en paredes oblicuas resbalaba a lo largo sin impacto
  bool hitWall=false;Vector3 wp=Vector3.zero,wn=-slideDir;
  if(want.sqrMagnitude>1e-8f && WallAhead(slideDir,want.magnitude+Body.skinWidth+.05f,out var wh)){
   want=slideDir*Mathf.Min(want.magnitude,Mathf.Max(0f,wh.distance-Body.skinWidth));hitWall=true;wp=wh.point;wn=wh.normal;
  }
  Vector3 before=transform.position;
  var flags=Body.Move(want+Vector3.up*(velocity*dt));
  float moved=Vector3.ProjectOnPlane(transform.position-before,Vector3.up).magnitude;
  if(!hitWall && (flags&CollisionFlags.Sides)!=0 && moved<want.magnitude*.35f && WallProbe(out wp,out wn))hitWall=true;   // reserva
  if(hitWall){   // choca con una pared: se para ahí
   slideX=1f;
   // con velocidad suficiente: impacto (efectos) y aturdimiento corto contra la pared; con enfriamiento para que
   // la pared no se convierta en un bucle infinito de combo
   if(TryWallImpact(wp,wn,speed,CriticalSettings.WallStunMinSpeed)){wallStun=true;slideHold=0f;}
  }
  slideAir=Body.isGrounded?0f:slideAir+dt;
  if(slideAir>.3f){Release();return false;}   // cayó igualmente (rampa, empujón): el motor continúa la caída
  return true;
 }
 velocity=Body.isGrounded?-2f:velocity-Settings.Gravity*dt;Body.Move(Vector3.up*(velocity*dt));
 slideHold+=dt;if(wallStun?Time.time>=wallUntil:slideHold>=Settings.SlideRecover){Release();return false;}
 return true;
}
// pose: canal 4 del mezclador; los demás canales se escalan por (1-peso) para que sumen 1
void UpdateSlideVisual(float dt){
 float wallAge=Time.time-wallPoseAt,poseIn=Mathf.Clamp(CriticalSettings.WallPoseIn,.02f,.12f);
 float interrupted=1f-Mathf.SmoothStep(0f,1f,(Time.time-wallPoseInterruptedAt)/WallInterruptBlend);
 wallW=Mathf.SmoothStep(0f,1f,wallAge/poseIn)*
       (1f-Mathf.SmoothStep(0f,1f,(wallAge-2f*poseIn)/(WallPoseDuration-2f*poseIn)))*interrupted;
 if(seqMode || corpse){UpdateLaunchVisual(dt);return;}
 bool on=State==Phase.Slide;
 if(!on && slideBlend<=0f)return;
 float blendOut=wallAge<WallPoseDuration? (float.IsPositiveInfinity(wallPoseInterruptedAt)?WallExitBlend:WallInterruptBlend):Settings.SlideBlendOut;
 slideBlend=Mathf.MoveTowards(slideBlend,on?1f:0f,dt/Mathf.Max(.01f,on?Settings.SlideBlendIn:blendOut));
 slideW=Mathf.SmoothStep(0f,1f,slideBlend);

 if(wallKick>=0f){wallKick+=dt;if(wallKick>.35f)wallKick=-1f;}
 // Tras el impacto breve, terminar la frenada mientras baja el peso hacia la locomoción.
 if(wallAge<WallPoseDuration && (wallStun || !on))clipX=Mathf.Max(clipX,Mathf.SmoothStep(0f,1f,(wallAge-poseIn)/(WallPoseDuration-poseIn)));
 if(on && !wallStun)clipX=Mathf.Max(clipX,SlideCurve(Mathf.Clamp01(age/Mathf.Max(.1f,Settings.SlideDuration))));
 if(!slidePlayable.IsValid() || !Settings.SlideClip)return;
 float end=Mathf.Min(Settings.SlideClipEnd,Settings.SlideClip.length);
 slidePlayable.SetTime(Mathf.Lerp(Settings.SlideClipStart,end,clipX));
 mixer.SetInputWeight(4,MixSlideWithReaction(slideW));
}
// Pies plantados: huesos de pierna (humanoide o cadena pie→rodilla→muslo) y altura del tobillo de pie, medida en
// reposo como la mínima observada (el pie apoyado), con reserva proporcional a la cápsula.
readonly Transform[] legFoot=new Transform[2], legKnee=new Transform[2], legThigh=new Transform[2];
readonly float[] standAnkle={-1f,-1f}; int ankleSamples; bool legsCached;
readonly Quaternion[] slideFootRot=new Quaternion[2]; readonly Vector3[] slideGoal=new Vector3[2];
void CacheLegs(){
 legsCached=true;
 for(int i=0;i<2;i++){
  Transform f=null;
  if(Animator && SupportsHumanoidPose)f=ResolveHumanBone(i==0?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
  if(!f)f=feet[i];
  if(f && f.parent && f.parent.parent){legFoot[i]=f;legKnee[i]=f.parent;legThigh[i]=f.parent.parent;}
 }
}
// suelo bajo el cuerpo (ignora colliders propios); reserva: base de la cápsula
float SlideGroundY(){
 float best=float.NegativeInfinity;
 if(Body){
  Vector3 o=Body.bounds.center;float len=Body.bounds.extents.y+.6f;
  foreach(var h in Physics.RaycastAll(o,Vector3.down,len,~0,QueryTriggerInteraction.Ignore)){
   if(h.transform.IsChildOf(transform) || h.normal.y<.3f)continue;
   if(h.point.y>best)best=h.point.y;
  }
  if(float.IsNegativeInfinity(best))best=Body.bounds.min.y-Body.skinWidth;
 } else best=transform.position.y;
 return best;
}
void SampleStandingAnkles(){
 if(ankleSamples>=90 || !legsCached || State!=Phase.Ready || slideW>0f || outW>.01f || !Body || !Body.enabled || !Body.isGrounded)return;
 if(Time.frameCount%3!=0)return;
 float g=SlideGroundY();ankleSamples++;
 for(int i=0;i<2;i++)if(legFoot[i]){float h=legFoot[i].position.y-g;if(h>.005f && (standAnkle[i]<0f || h<standAnkle[i]))standAnkle[i]=h;}
}
// Inclinación hacia el atacante girando la cadera alrededor de un punto del suelo entre los pies, y después IK de
// dos huesos para que ambos pies queden apoyados en el suelo (deslizan con el cuerpo, sin flotar ni hundirse).
void ApplySlidePose(){
 if(!legsCached)CacheLegs();
 SampleStandingAnkles();
 if((seqMode || corpse) && Settings && slideW>.001f && PosePivot && PoseEvaluatedThisFrame()){if(!WallSlamPoseActive)SeqExitAwareClamp();return;}   // la secuencia trae su pose: solo evita atravesar el suelo
 if(!Settings || slideW<=.001f || !PosePivot || seqMode || corpse)return;
 // fuera de cámara el Animator puede no reescribir los huesos (culling): girarlos aquí se acumularía cada cuadro
 if(!PoseEvaluatedThisFrame())return;
 float x=State==Phase.Slide?slideX:1f,hold=Settings.SlideLeanHold;
 float leanTarget=Settings.SlideLean*slideW*(1f-Mathf.SmoothStep(0f,1f,(x-hold)/Mathf.Max(.01f,1f-hold)));
 // impacto: el torso se echa hacia atrás un instante (recibe el golpe) y después se inclina para frenar
 if(State==Phase.Slide && !wallStun && Settings.SlideImpactTime>0f && age<Settings.SlideImpactTime*2f)
  leanTarget=Mathf.Lerp(-Settings.SlideImpactRecoil*slideW,leanTarget,Mathf.SmoothStep(0f,1f,(age-Settings.SlideImpactTime)/Settings.SlideImpactTime));
 // contra la pared: espalda a la pared (inclinación hacia atrás) + sacudida del choque que decae
 float kick=wallKick>=0f?Mathf.Sin(Mathf.Clamp01(wallKick/.35f)*Mathf.PI)*(1f-Mathf.Clamp01(wallKick/.35f)):0f;
 leanTarget=Mathf.Lerp(leanTarget,-CriticalSettings.WallLean-14f*kick,wallW);
 leanCur=Mathf.Lerp(leanCur,leanTarget,1f-Mathf.Exp(-16f*Time.deltaTime));   // sin saltos al chocar o pararse
 float lean=leanCur;
 float g=SlideGroundY();
 Vector3 pivot=transform.position;int n=0;Vector3 sum=Vector3.zero;
 for(int i=0;i<2;i++)if(legFoot[i]){sum+=legFoot[i].position;n++;slideFootRot[i]=legFoot[i].rotation;}
 if(n>0)pivot=sum/n;pivot.y=g;
 if(Mathf.Abs(lean)>.01f){
  var q=Quaternion.AngleAxis(lean,transform.right);
  PosePivot.position=pivot+q*(PosePivot.position-pivot);PosePivot.rotation=q*PosePivot.rotation;
 }
 float plant=slideW*Mathf.Clamp01(Settings.SlidePlantFeet);
 if(plant<=.001f || n<2){if(wallW>.001f)ArmsOut(wallW*Mathf.Min(.5f,CriticalSettings.WallArmSpread));return;}
 float fallback=Body?Body.height*Mathf.Abs(transform.lossyScale.y)*.06f:.08f;
 // objetivos: misma posición horizontal (tras la inclinación), tobillo a su altura de pie sobre el suelo
 float drop=0f;
 for(int i=0;i<2;i++){
  var f=legFoot[i];var k=legKnee[i];var t=legThigh[i];
  slideGoal[i]=f.position;slideGoal[i].y=g+(standAnkle[i]>0f?standAnkle[i]:fallback);
  float reach=(Vector3.Distance(t.position,k.position)+Vector3.Distance(k.position,f.position))*.995f;
  float horizontal=Vector3.ProjectOnPlane(slideGoal[i]-t.position,Vector3.up).sqrMagnitude;
  drop=Mathf.Max(drop,t.position.y-(slideGoal[i].y+Mathf.Sqrt(Mathf.Max(0f,reach*reach-horizontal))));
 }
 // la cadera baja lo necesario para que ambas piernas lleguen al suelo (rodillas flexionadas, nunca estiradas de golpe)
 if(drop>0f)PosePivot.position-=Vector3.up*(Mathf.Min(drop,.4f)*plant);
 for(int i=0;i<2;i++){
  var foot=legFoot[i];var knee=legKnee[i];var thigh=legThigh[i];
  Vector3 target=Vector3.Lerp(foot.position,slideGoal[i],plant);
  float a=Vector3.Distance(thigh.position,knee.position),b=Vector3.Distance(knee.position,foot.position);
  Vector3 dir=target-thigh.position;float d=Mathf.Clamp(dir.magnitude,.001f,(a+b)*.999f);dir.Normalize();
  Vector3 pole=Vector3.ProjectOnPlane(knee.position-thigh.position,dir);   // conserva el sentido de flexión actual
  if(pole.sqrMagnitude<1e-6f)pole=Vector3.ProjectOnPlane(transform.forward,dir);
  pole.Normalize();float along=(a*a+d*d-b*b)/(2f*d);
  Vector3 bend=thigh.position+dir*along+pole*Mathf.Sqrt(Mathf.Max(0f,a*a-along*along));
  thigh.rotation=Quaternion.FromToRotation(knee.position-thigh.position,bend-thigh.position)*thigh.rotation;
  knee.rotation=Quaternion.FromToRotation(foot.position-knee.position,target-knee.position)*knee.rotation;
  // planta con la orientación del clip (sin la inclinación del cuerpo): apoyada en el suelo, no de puntillas
  foot.rotation=Quaternion.Slerp(foot.rotation,slideFootRot[i],plant);
 }
 if(wallW>.001f)ArmsOut(wallW*Mathf.Min(.5f,CriticalSettings.WallArmSpread));
}
// Secuencia de lanzamiento: ningún hueso por debajo del suelo (mezclas entre poses tumbadas, rodada, de pie)
Transform[] clampBones;
// 04-12: durante el fundido a Idle la elevación sobre el suelo se retira con el mismo peso que la pose (antes el margen
// bajaba de 8 a 2,5 cm con el peso: la cadera caía ~5 cm y después subía a Idle, un rebote visible al levantarse)
float seqClampLift;
void SeqExitAwareClamp(){
 if(seqExitTime<0f || corpse){seqClampLift=SeqGroundClamp();return;}
 float fade=seqExitWeight>1e-4f?Mathf.Clamp01(slideW/seqExitWeight):0f;
 float lift=Mathf.Max(seqClampLift*fade,GroundUnder(.025f));
 if(lift>0f)PosePivot.position+=Vector3.up*Mathf.Min(lift,.6f);
}
float GroundUnder(float clearance){
 if(clampBones==null)SeqGroundClamp(0f,0f);   // inicializa la lista sin mover nada
 if(clampBones.Length==0)return 0f;
 float low=float.MaxValue;foreach(var b in clampBones)low=Mathf.Min(low,b.position.y);
 return Mathf.Max(0f,SlideGroundY()+clearance-low);
}
float SeqGroundClamp(float? preferredClearance=null,float correctionWeight=1f){
 if(clampBones==null){
  var list=new System.Collections.Generic.List<Transform>();
  if(Animator && SupportsHumanoidPose)foreach(var id in new[]{HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.Head,HumanBodyBones.LeftHand,HumanBodyBones.RightHand,HumanBodyBones.LeftLowerArm,HumanBodyBones.RightLowerArm,
   HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot,HumanBodyBones.LeftToes,HumanBodyBones.RightToes,HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg}){var b=ResolveHumanBone(id);if(b)list.Add(b);}
  if(Animator && !SupportsHumanoidPose)foreach(var t in Animator.GetComponentsInChildren<Transform>())
   if(t.name=="Hips" || t.name=="Spine" || t.name=="Chest" || t.name=="Head" || t.name.EndsWith("_Hand") || t.name.EndsWith("_LowerArm") || t.name.EndsWith("_Foot") || t.name.EndsWith("_Toes") || t.name.EndsWith("_LowerLeg"))list.Add(t);
  clampBones=list.ToArray();
 }
 if(clampBones.Length==0)return 0f;
 float g=SlideGroundY(),low=float.MaxValue;
 foreach(var b in clampBones)low=Mathf.Min(low,b.position.y);
 float clearance=preferredClearance??Mathf.Lerp(.025f,GroundClearance,Mathf.Clamp01(slideW));
 float under=(g+clearance)-low;   // radio de manos/pies/espalda; se libera con el fundido
 float lift=under>0f?Mathf.Min(under,.6f)*correctionWeight:0f;
 if(lift>0f)PosePivot.position+=Vector3.up*lift;
 return lift;
}
Renderer[] poseRenderers;
bool PoseEvaluatedThisFrame(){
 if(!Animator || Animator.cullingMode==AnimatorCullingMode.AlwaysAnimate)return true;
 if(poseRenderers==null)poseRenderers=Animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
 if(poseRenderers.Length==0)return true;
 foreach(var r in poseRenderers)if(r && r.isVisible)return true;
 return false;
}
// barrido de la cápsula (sin la parte baja de los escalones) en una dirección horizontal: pared casi vertical que se
// encara con ≥ ~70° de incidencia (las tangentes dejan resbalar). Ignora los colliders propios.
bool WallAhead(Vector3 dir,float dist,out RaycastHit best){
 best=default;if(!Body || dist<=0f)return false;
 dir=Vector3.ProjectOnPlane(dir,Vector3.up);if(dir.sqrMagnitude<1e-6f)return false;dir.Normalize();
 float sy=Mathf.Abs(transform.lossyScale.y),sx=Mathf.Abs(transform.lossyScale.x),r=Body.radius*sx*.95f;
 Vector3 c=transform.TransformPoint(Body.center);float half=Mathf.Max(0f,Body.height*sy*.5f-r);
 Vector3 top=c+Vector3.up*half,bottom=c-Vector3.up*half+Vector3.up*Mathf.Min(Body.stepOffset*sy,half*2f);
 bool found=false;
 foreach(var h in Physics.CapsuleCastAll(bottom,top,r,dir,dist,~0,QueryTriggerInteraction.Ignore)){
  if(h.transform.IsChildOf(transform) || h.distance<=0f || Mathf.Abs(h.normal.y)>.6f)continue;
  if(h.collider.GetComponentInParent<Health>() || Physics.GetIgnoreCollision(Body,h.collider) || Physics.GetIgnoreLayerCollision(gameObject.layer,h.collider.gameObject.layer))continue;   // Codex #3: characters are not walls
  if(Vector3.Dot(dir,-Vector3.ProjectOnPlane(h.normal,Vector3.up).normalized)<.34f)continue;
  if(!found || h.distance<best.distance){best=h;found=true;}
 }
 return found;
}
// pared detrás del cuerpo en la dirección del deslizamiento (ignora colliders propios)
bool WallProbe(out Vector3 point,out Vector3 normal){
 point=transform.position;normal=-slideDir;
 if(!Body)return false;
 float best=float.MaxValue;bool found=false;float len=Body.radius*Mathf.Abs(transform.lossyScale.x)+.6f;
 for(int k=0;k<2;k++){
  Vector3 o=Body.bounds.center+Vector3.up*(k==0?0f:Body.bounds.extents.y*.5f);
  foreach(var h in Physics.RaycastAll(o,slideDir,len,~0,QueryTriggerInteraction.Ignore)){
   if(h.transform.IsChildOf(transform) || Mathf.Abs(h.normal.y)>.6f)continue;
   if(h.distance<best){best=h.distance;point=h.point;normal=h.normal;found=true;}
  }
 }
 return found;
}
// This is the sole wall event/lock entry point for legacy slides, launches and aerial criticals.
// The original combo ticket stays spent even if a later hit changes the current reaction.
bool TryWallImpact(Vector3 point,Vector3 normal,float speed,float minimum){
 if(!CriticalSettings.WallStun || speed<minimum || wallTicket==null || !wallTicket.TryConsume())return false;
 wallSlamContact=false;
 wallPoseAt=Time.time;wallPoseInterruptedAt=float.PositiveInfinity;
 wallUntil=Time.time+WallPoseDuration-WallExitBlend;
 wallPoint=point;wallNormal=normal.normalized;wallKick=0f;
 pendingCarry=Vector3.zero;carryAttacker=null;carryUntil=-1f;
 WallImpacts++;WallContact?.Invoke(point,normal);return true;
}
Transform wallChest,wallHead,wallHip;
void ApplyWallImpactPose(){
 if(wallSlamContact)return;
 if(!Settings || wallW<=.001f || !PosePivot || !PoseEvaluatedThisFrame() || (Health && !Health.IsAlive))return;
 if(!wallChest)wallChest=FindBone(HumanBodyBones.Chest,"Chest");
 if(!wallHead)wallHead=FindBone(HumanBodyBones.Head,"Head");
 if(!wallHip)wallHip=FindBone(HumanBodyBones.Hips,"Hips");
 float t=Mathf.Max(0f,Time.time-wallPoseAt);
 float recoil=Mathf.Sin(Mathf.Clamp01(t/.22f)*Mathf.PI)*Mathf.Exp(-8f*t);
 if(wallHip)wallHip.position-=Vector3.up*(.025f*wallW);
 if(wallChest)wallChest.rotation=Quaternion.AngleAxis(-(6f+12f*recoil)*wallW,transform.right)*wallChest.rotation;
 if(wallHead)wallHead.rotation=Quaternion.AngleAxis(-16f*recoil*wallW,transform.right)*wallHead.rotation;
 // Presentation remains on the free side of the contact plane; the capsule still owns collision.
 float under=0f;
 if(wallChest)under=Mathf.Max(under,.04f-Vector3.Dot(wallChest.position-wallPoint,wallNormal));
 if(wallHead)under=Mathf.Max(under,.04f-Vector3.Dot(wallHead.position-wallPoint,wallNormal));
 if(under>0f)PosePivot.position+=wallNormal*Mathf.Min(.2f,under);
 SeqGroundClamp();
}
readonly Quaternion[] palmFrameInverse=new Quaternion[2];
readonly bool[] palmFrameCached=new bool[2];
Transform[] wallFingers; Quaternion[] wallFingerRest;
void CacheWallFingerRest(){
 var list=new System.Collections.Generic.List<Transform>();
 if(SupportsHumanoidPose){
  foreach(HumanBodyBones id in System.Enum.GetValues(typeof(HumanBodyBones))){
   string n=id.ToString();
   if(n.Contains("Thumb") || n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") || n.Contains("Little")){var b=ResolveHumanBone(id);if(b)list.Add(b);}
  }
 }else foreach(var b in Animator.GetComponentsInChildren<Transform>()){
  string n=b.name;if((n.StartsWith("Left_") || n.StartsWith("Right_")) && (n.Contains("Thumb") || n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") || n.Contains("Pinky")))list.Add(b);
 }
 wallFingers=list.ToArray();wallFingerRest=new Quaternion[wallFingers.Length];
 for(int i=0;i<wallFingers.Length;i++)wallFingerRest[i]=wallFingers[i].localRotation;
}
void ApplySymmetricWallArms(){
 if(wallSlamContact)return;   // conservar los brazos del impacto de suelo; el protagonista mantiene su IK anterior
 if(wallW<=.001f || !PosePivot || (Health && !Health.IsAlive))return;
 ArmsOut(0f); // cache each rig's explicit arm bones, without applying a pose
 if(!armUpper[0] || !armUpper[1] || !armLower[0] || !armLower[1] || !armHand[0] || !armHand[1])return;
 float weight=wallW;
 Vector3 normal=Vector3.ProjectOnPlane(wallNormal,Vector3.up).normalized;
 if(normal.sqrMagnitude<.5f)return;
 Vector3 right=Vector3.Cross(Vector3.up,normal);
 float height=Body?Body.height*Mathf.Abs(transform.lossyScale.y):1f;
 Vector3 center=(armUpper[0].position+armUpper[1].position)*.5f;
 center+=normal*(.085f*height-Vector3.Dot(center-wallPoint,normal));
 center-=Vector3.up*(.02f*height);
 float length=float.MaxValue;
 for(int i=0;i<2;i++)length=Mathf.Min(length,Vector3.Distance(armUpper[i].position,armLower[i].position)+Vector3.Distance(armLower[i].position,armHand[i].position));
 float width=Mathf.Abs(Vector3.Dot(armUpper[1].position-armUpper[0].position,right))*.5f+length*.65f;
 for(int i=0;i<2;i++){
  var hand=armHand[i];float side=i==0?-1f:1f;
  if(!palmFrameCached[i]){
   var middle=FindBone(i==0?HumanBodyBones.LeftMiddleProximal:HumanBodyBones.RightMiddleProximal,i==0?"Left_MiddleProximal":"Right_MiddleProximal");
   var index=FindBone(i==0?HumanBodyBones.LeftIndexProximal:HumanBodyBones.RightIndexProximal,i==0?"Left_IndexProximal":"Right_IndexProximal");
   var little=FindBone(i==0?HumanBodyBones.LeftLittleProximal:HumanBodyBones.RightLittleProximal,i==0?"Left_PinkyProximal":"Right_PinkyProximal");
   Vector3 finger=middle?hand.InverseTransformDirection(middle.position-hand.position):Vector3.forward;
   Vector3 across=index && little?hand.InverseTransformDirection(index.position-little.position):Vector3.right;
   Vector3 palm=Vector3.Cross(finger,across)*side;
   if(finger.sqrMagnitude<1e-8f || palm.sqrMagnitude<1e-8f){finger=Vector3.forward;palm=Vector3.up;}
   palmFrameInverse[i]=Quaternion.Inverse(Quaternion.LookRotation(finger,palm));palmFrameCached[i]=true;
  }
  Quaternion before=hand.rotation;
  Vector3 target=center+right*(side*width);
  Vector3 pole=right*side+normal*.5f-Vector3.up*.35f;
  ReactionFootSupport.SolveLimb(armUpper[i],armLower[i],hand,Vector3.Lerp(hand.position,target,weight),pole);
  Quaternion desired=Quaternion.LookRotation(Vector3.up,-normal)*palmFrameInverse[i];
  hand.rotation=Quaternion.Slerp(before,desired,weight);
 }
 // Both open palms use their own rig's reference finger frames, including the sword hand.
 if(wallFingers!=null)for(int i=0;i<wallFingers.Length;i++)if(wallFingers[i])wallFingers[i].localRotation=Quaternion.Slerp(wallFingers[i].localRotation,wallFingerRest[i],weight);
}
Transform FindBone(HumanBodyBones id,string name){
 Transform b=null;if(Animator && SupportsHumanoidPose)b=ResolveHumanBone(id);
 if(!b && Animator)foreach(var t in Animator.GetComponentsInChildren<Transform>())if(t.name==name){b=t;break;}
 return b;
}
// brazos abiertos contra la pared: hacia los lados, algo arriba y atrás; antebrazo casi estirado
// 10-12 (usuario): en el golpe normal los brazos quedaban pegados al torso. Abducción suave del brazo (giro alrededor
// del eje adelante del personaje, hacia fuera), sumada a la pose del clip y con el peso visible de la reacción. Solo
// presentación: no mueve la raíz ni cambia daño.
void ApplyNormalArmSpread(float w){
 if(!armUpper[0] && !armUpper[1])ArmsOut(0f);   // resuelve y guarda los huesos del brazo sin aplicar pose
 float deg=Settings.NormalArmSpreadDegrees*Mathf.SmoothStep(0f,1f,w);
 Vector3 fwd=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
 for(int i=0;i<2;i++){
  var up=armUpper[i];if(!up)continue;
  float side=i==0?-1f:1f;   // en Unity, girar +θ alrededor de adelante lleva un brazo colgando hacia la derecha: el izquierdo usa −θ
  up.rotation=Quaternion.AngleAxis(side*deg,fwd)*up.rotation;
 }
}
void ArmsOut(float w){
 if(!armUpper[0] && !armUpper[1]){
  armUpper[0]=FindBone(HumanBodyBones.LeftUpperArm,"Left_UpperArm");armUpper[1]=FindBone(HumanBodyBones.RightUpperArm,"Right_UpperArm");
  armLower[0]=FindBone(HumanBodyBones.LeftLowerArm,"Left_LowerArm");armLower[1]=FindBone(HumanBodyBones.RightLowerArm,"Right_LowerArm");
  armHand[0]=FindBone(HumanBodyBones.LeftHand,"Left_Hand");armHand[1]=FindBone(HumanBodyBones.RightHand,"Right_Hand");
 }
 for(int i=0;i<2;i++){
  var up=armUpper[i];var lo=armLower[i];var hand=armHand[i];if(!up || !lo)continue;
  float side=i==0?-1f:1f;
  Vector3 want=(transform.right*side*.85f+Vector3.up*.4f-transform.forward*.3f).normalized;
  Vector3 cur=(lo.position-up.position).normalized;
  up.rotation=Quaternion.FromToRotation(cur,Vector3.Slerp(cur,want,w))*up.rotation;
  if(hand){Vector3 c2=(hand.position-lo.position).normalized;Vector3 w2=(want+Vector3.up*.2f).normalized;lo.rotation=Quaternion.FromToRotation(c2,Vector3.Slerp(c2,w2,w))*lo.rotation;}
 }
}
 // Corrección de presentación: ningún desplazamiento de cápsula ni cambios de daño.
 // Se conserva la flexión del clip; el objetivo del pie se libera con el mismo peso de salida.
 void PlantFeet(){
 if(!PosePivot)return;
 var hp=PosePivot.position;hp.y=Mathf.Lerp(hp.y,Mathf.Min(hp.y,transform.position.y+hipHeight),outW);PosePivot.position=hp;
 // La cadera también debe permitir que ambas piernas alcancen sus apoyos.
 float lower=0;
 for(int i=0;i<2;i++){
 var f=feet[i];if(!f || !f.parent || !f.parent.parent)continue;
 var k=f.parent;var t=k.parent;float reach=(Vector3.Distance(t.position,k.position)+Vector3.Distance(k.position,f.position))*.995f;
 var goal=(Settings.ComboFlow?transform.position:plantOrigin)+(transform.rotation*Quaternion.Inverse(plantRotation))*(planted[i]-plantOrigin);
 float horizontal=Vector3.ProjectOnPlane(goal-t.position,Vector3.up).sqrMagnitude;
 float ceiling=goal.y+Mathf.Sqrt(Mathf.Max(0,reach*reach-horizontal));
 lower=Mathf.Max(lower,t.position.y-ceiling);
 }
 PosePivot.position-=Vector3.up*(Mathf.Min(lower,.25f)*outW);
 for(int i=0;i<2;i++){
 var foot=feet[i];if(!foot || !foot.parent || !foot.parent.parent)continue;
 var knee=foot.parent;var thigh=knee.parent;
 var target=(Settings.ComboFlow?transform.position:plantOrigin)+(transform.rotation*Quaternion.Inverse(plantRotation))*(planted[i]-plantOrigin);
 target=Vector3.Lerp(foot.position,target,outW);
 float a=Vector3.Distance(thigh.position,knee.position),b=Vector3.Distance(knee.position,foot.position);
 Vector3 dir=target-thigh.position;float d=Mathf.Clamp(dir.magnitude,.001f,(a+b)*.999f);dir.Normalize();
 Vector3 pole=Vector3.ProjectOnPlane(transform.TransformDirection(kneePoles[i]),dir);
 if(pole.sqrMagnitude<.000001f)pole=Vector3.ProjectOnPlane(transform.forward,dir);
 pole.Normalize();float along=(a*a+d*d-b*b)/(2*d);
 Vector3 bend=thigh.position+dir*along+pole*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
 var rotation=foot.rotation;
 thigh.rotation=Quaternion.FromToRotation(knee.position-thigh.position,bend-thigh.position)*thigh.rotation;
 knee.rotation=Quaternion.FromToRotation(foot.position-knee.position,target-knee.position)*knee.rotation;
 foot.rotation=rotation;
 }
 }

}
}
