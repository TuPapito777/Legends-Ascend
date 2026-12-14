using UnityEngine;
using UnityEngine.AI;
using LegendsAscend.Combat;
namespace LegendsAscend.Enemies {
/// <summary>
/// Patrón propio de un guardián (26-11-2026, valores provisionales) sobre el mismo cerebro, motor y combo de la criatura:
/// - Embestida: a media distancia, con línea libre en la NavMesh. Se avisa con una franja en el suelo; si choca con un
///   muro sin alcanzar al objetivo queda aturdido (ventana de castigo).
/// - Golpe en área: cerca del objetivo; un disco rojo avisa del radio antes del impacto.
/// - Con furia (vida ≤ EnrageAt) el golpe lanza además una onda expansiva a ras de suelo que se esquiva saltando,
///   y los tiempos de espera se acortan.
/// Mientras está ocupado el cerebro no mueve ni ataca (<see cref="ForestCreatureBrain.Special"/>); el desplazamiento
/// lo sigue aplicando ForestCreatureMotor. Una reacción a golpe del propio guardián cancela el movimiento.
/// </summary>
[DefaultExecutionOrder(-20)]
public sealed class ForestGuardianMoves:MonoBehaviour {
public enum Move { None, ChargeWindup, Charge, Stunned, SlamWindup, Recover, BarrageWindup, Barrage }
public ForestCreatureBrain Brain;public ForestCreatureMotor Motor;public ForestCreatureCombo Combo;public Health Health;public CombatReaction Reaction;
[Header("Embestida (provisional)")]
public float ChargeMin=5f,ChargeMax=14f,ChargeWindup=.75f,ChargeSpeed=13f,ChargeMaxSeconds=1.1f,ChargeCooldown=7f,ChargeStun=1.3f,ChargeRecover=.5f,ChargeDamageScale=1.2f,ChargePush=9f;
[Header("Golpe en área y onda (provisional)")]
public float SlamRange=3.6f,SlamRadius=4.5f,SlamWindup=.9f,SlamCooldown=9f,SlamRecover=.8f,SlamDamageScale=1.5f,SlamPush=7f;
public float WaveRadius=11f,WaveSpeed=12f,WaveWidth=.9f,WaveDamageScale=.8f;
[Header("Lluvia de rocas (provisional, 28-11-2026)")]
[Tooltip("A distancia o con el objetivo subido (desnivel), marca zonas en el suelo sobre su posición prevista que estallan tras el aviso.")]
public float BarrageMin=6f,BarrageCooldown=11f,BarrageInterval=.45f,BarrageTelegraph=.9f,BarrageRadius=2.2f,BarrageDamageScale=.9f;
public int BarrageCount=3,BarrageCountEnraged=5;
[Header("Furia")]
[Range(0,1)]public float EnrageAt=.4f;[Range(.1f,1)]public float EnragedCooldownScale=.6f;
[Min(0)]public float BetweenMoves=2.5f;
public Move Current {get;private set;}
public bool Busy=>Current!=Move.None;
public bool Enraged=>Health && Health.CurrentHealth<=Health.MaximumHealth*EnrageAt;
public int Barrages {get;private set;}public int Strikes {get;private set;}
public int Charges {get;private set;}public int Slams {get;private set;}public int Waves {get;private set;}public int HitsLanded {get;private set;}public int WallStuns {get;private set;}
struct Strike{public Vector3 p;public float at;public GameObject disc;public uint id;}
readonly System.Collections.Generic.List<Strike> strikes=new System.Collections.Generic.List<Strike>();int barrageLeft;float nextDrop,nextBarrage;
float t,duration,nextCharge,nextSlam,nextAny,waveR=-1;Vector3 dir;bool landed,waveHit;uint swing=70000;
GameObject marker;LineRenderer wave;static Material markerMat;

/// <summary>Añade el patrón al cerebro de <paramref name="root"/> (o lo devuelve si ya lo tiene).</summary>
public static ForestGuardianMoves Attach(GameObject root){
 var b=root?root.GetComponentInChildren<ForestCreatureBrain>(true):null;if(!b)return null;
 if(!b.TryGetComponent(out ForestGuardianMoves g))g=b.gameObject.AddComponent<ForestGuardianMoves>();
 g.Brain=b;g.Motor=b.Motor;g.Combo=b.Combo;g.Health=b.Health;g.Reaction=b.Reaction;b.Special=g;
 g.nextCharge=Time.time+3f;g.nextSlam=Time.time+4f;g.nextBarrage=Time.time+6f;return g;
}
void OnEnable(){if(Brain)Brain.Special=this;}
void OnDisable(){End();StopWave();ClearStrikes();}
void OnDestroy(){ClearStrikes();if(marker)Destroy(marker);if(wave)Destroy(wave.gameObject);if(Brain && Brain.Special==this)Brain.Special=null;}
float BaseDamage=>Combo && Combo.Settings && Combo.Settings.Damage!=null && Combo.Settings.Damage.Length>2?Combo.Settings.Damage[2]:14f;
float Reach=>(Motor && Motor.Body?Motor.Body.radius*transform.lossyScale.x:.5f)+1f;

void Update(){
 if(!Brain || !Motor || !Health)return;
 UpdateWave();UpdateStrikes();
 // cerebro desactivado (cinemática, congelado por la historia): ningún movimiento propio
 if(!Health.IsAlive || !Brain.isActiveAndEnabled || (Combo && !Combo.isActiveAndEnabled) || (Reaction && Reaction.Locked)){if(Busy)End();return;}
 var target=Brain.Target;var th=Combo?Combo.Target:null;
 if(!target || !th || !th.IsAlive){if(Busy)End();return;}
 Vector3 to=target.position-transform.position;to.y=0;float dist=to.magnitude;
 float k=Enraged?EnragedCooldownScale:1f;t+=Time.deltaTime;
 switch(Current){
  case Move.None:
   if(Time.time<nextAny || Combo.IsAttacking || !Brain.Visible || !Motor.Grounded || Motor.Traversal)return;
   if(Time.time>=nextSlam && dist<=SlamRange && Mathf.Abs(target.position.y-transform.position.y)<1.5f){
    Begin(Move.SlamWindup,SlamWindup);nextSlam=Time.time+SlamCooldown*k;marker=Disc(SlamRadius);
   } else if(Time.time>=nextBarrage && (dist>9f || Mathf.Abs(target.position.y-transform.position.y)>=1f)){   // lejos o subido: la lluvia antes que la embestida
    Begin(Move.BarrageWindup,.6f);nextBarrage=Time.time+BarrageCooldown*k;barrageLeft=Enraged?BarrageCountEnraged:BarrageCount;Barrages++;
   } else if(Time.time>=nextCharge && dist>=ChargeMin && dist<=ChargeMax && Mathf.Abs(target.position.y-transform.position.y)<1f && Clear(target.position)){
    Begin(Move.ChargeWindup,ChargeWindup);nextCharge=Time.time+ChargeCooldown*k;dir=to.normalized;marker=Lane();
   } else if(Time.time>=nextBarrage && (dist>=BarrageMin || Mathf.Abs(target.position.y-transform.position.y)>=1f)){
    Begin(Move.BarrageWindup,.6f);nextBarrage=Time.time+BarrageCooldown*k;barrageLeft=Enraged?BarrageCountEnraged:BarrageCount;Barrages++;
   }
   return;
  case Move.BarrageWindup:
   Face(to);if(t>=duration){Begin(Move.Barrage,barrageLeft*BarrageInterval+.1f);nextDrop=0;}
   return;
  case Move.Barrage:
   Face(to);
   if(barrageLeft>0 && Time.time>=nextDrop){
    nextDrop=Time.time+BarrageInterval;barrageLeft--;
    // sobre la posición prevista a media espera: quieto o en línea recta le alcanza; cambiar de rumbo la esquiva
    Vector3 p=target.position+ForestSquad.TargetVelocity(target)*BarrageTelegraph*.5f;
    if(Physics.Raycast(p+Vector3.up*3f,Vector3.down,out var g,8f,~0,QueryTriggerInteraction.Ignore) && !g.transform.IsChildOf(target))p=g.point;
    var d=Marker(PrimitiveType.Cylinder,new Color(1f,.35f,.05f,.4f));d.transform.position=p+Vector3.up*.06f;d.transform.localScale=new Vector3(.2f,.02f,.2f);
    strikes.Add(new Strike{p=p,at=Time.time+BarrageTelegraph,disc=d,id=++swing});
   }
   if(t>=duration)Begin(Move.Recover,.4f);
   return;
  case Move.ChargeWindup:
   if(to.sqrMagnitude>.01f)dir=Vector3.RotateTowards(dir,to.normalized,Mathf.Deg2Rad*120f*Time.deltaTime,0f);
   Face(dir);PlaceLane(dist);
   if(t>=duration){Kill();Begin(Move.Charge,ChargeMaxSeconds);landed=false;swing++;Charges++;}
   return;
  case Move.Charge:
   Face(dir);Motor.DesiredVelocity=dir*ChargeSpeed;Motor.SnapVelocity=true;
   if(!landed && dist<=Reach && Vector3.Angle(dir,to)<70f){landed=true;Deal(th,"Guardian.Charge",BaseDamage*ChargeDamageScale,dir*ChargePush);Begin(Move.Recover,ChargeRecover);return;}
   if(t>.15f && (Motor.LastFlags&CollisionFlags.Sides)!=0 && dist>Reach+.5f){WallStuns++;Begin(Move.Stunned,ChargeStun);return;}   // contra un muro: aturdido
   if(t>=duration)Begin(Move.Recover,ChargeRecover);
   return;
  case Move.SlamWindup:
   Face(to);if(marker){float p=Mathf.Clamp01(t/duration);marker.transform.localScale=new Vector3(SlamRadius*2*p,.02f,SlamRadius*2*p);}
   if(t>=duration){
    Kill();Slams++;swing++;
    if(dist<=SlamRadius && Mathf.Abs(target.position.y-transform.position.y)<1.6f)Deal(th,"Guardian.Slam",BaseDamage*SlamDamageScale,(dist>.05f?to/dist:transform.forward)*SlamPush);
    if(Enraged)StartWave();
    Begin(Move.Recover,SlamRecover);
   }
   return;
  case Move.Stunned: case Move.Recover:
   if(t>=duration)End();
   return;
 }
}
void Begin(Move m,float seconds){Current=m;t=0;duration=seconds;}
void End(){if(Current!=Move.None)nextAny=Time.time+BetweenMoves;Current=Move.None;Kill();}
void Kill(){if(marker)Destroy(marker);marker=null;}
void Face(Vector3 d){d.y=0;if(d.sqrMagnitude>.001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(d),360f*Time.deltaTime);}
bool Clear(Vector3 p){NavMeshHit h;return !NavMesh.Raycast(transform.position,p,out h,NavMesh.AllAreas);}
void Deal(Health th,string attack,float amount,Vector3 push){
 var r=th.TakeDamage(new DamageRequest(gameObject,swing,attack,amount,th.transform.position+Vector3.up));
 if(r.Applied){HitsLanded++;if(Combo.TargetReaction)Combo.TargetReaction.Push(push);}
}

// ---- lluvia de rocas: cada zona crece durante el aviso y estalla una vez (daño si el objetivo está dentro)
void UpdateStrikes(){
 for(int i=strikes.Count-1;i>=0;i--){
  var s=strikes[i];
  float left=s.at-Time.time;
  if(s.disc){float k=1f-Mathf.Clamp01(left/BarrageTelegraph);s.disc.transform.localScale=new Vector3(BarrageRadius*2*Mathf.Lerp(.15f,1f,k),.02f,BarrageRadius*2*Mathf.Lerp(.15f,1f,k));}
  if(left>0)continue;
  strikes.RemoveAt(i);if(s.disc)Destroy(s.disc);Strikes++;
  var th=Combo?Combo.Target:null;
  if(!th || !th.IsAlive || !Brain || !Brain.Target || !Health || !Health.IsAlive)continue;
  Vector3 d=Brain.Target.position-s.p;float dy=d.y;d.y=0;
  if(d.magnitude<=BarrageRadius && Mathf.Abs(dy)<1.8f){uint keep=swing;swing=s.id;Deal(th,"Guardian.Barrage",BaseDamage*BarrageDamageScale,(d.sqrMagnitude>.01f?d.normalized:Vector3.forward)*3f);swing=keep;}
 }
}
void ClearStrikes(){foreach(var s in strikes)if(s.disc)Destroy(s.disc);strikes.Clear();}

// ---- onda expansiva (con furia): anillo a ras de suelo; solo daña a quien está en el suelo al pasar
void StartWave(){waveR=SlamRadius*.6f;waveHit=false;Waves++;swing++;
 if(!wave){var go=new GameObject("Onda_Guardian");wave=go.AddComponent<LineRenderer>();wave.loop=true;wave.positionCount=48;wave.useWorldSpace=true;wave.widthMultiplier=.35f;wave.sharedMaterial=Mat();wave.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
 wave.gameObject.SetActive(true);wave.transform.position=transform.position;}
void StopWave(){waveR=-1;if(wave)wave.gameObject.SetActive(false);}
void UpdateWave(){
 if(waveR<0 || !wave)return;
 waveR+=WaveSpeed*Time.deltaTime;if(waveR>WaveRadius){StopWave();return;}
 Vector3 c=wave.transform.position;float a=1f-waveR/WaveRadius;
 for(int i=0;i<48;i++){float ang=i*Mathf.PI*2f/48;wave.SetPosition(i,c+new Vector3(Mathf.Cos(ang)*waveR,.15f,Mathf.Sin(ang)*waveR));}
 var col=new Color(1f,.45f,.15f,.85f*a);wave.startColor=wave.endColor=col;
 var th=Combo?Combo.Target:null;if(waveHit || !th || !th.IsAlive || !Brain || !Brain.Target)return;
 Vector3 d=Brain.Target.position-c;float dy=Brain.Target.position.y-c.y;d.y=0;
 var body=Motor?Motor.TargetBody:null;bool grounded=!body || body.isGrounded;
 if(grounded && Mathf.Abs(d.magnitude-waveR)<WaveWidth && Mathf.Abs(dy)<1.2f){waveHit=true;Deal(th,"Guardian.Wave",BaseDamage*WaveDamageScale,(d.sqrMagnitude>.01f?d.normalized:Vector3.forward)*SlamPush*.6f);}
}

// ---- avisos visuales provisionales (sin colisión)
static Material Mat(){
 if(markerMat)return markerMat;
 var s=Shader.Find("Sprites/Default");
 markerMat=s?new Material(s):new Material(GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>().sharedMaterial);
 markerMat.name="Aviso_Guardian (reserva)";return markerMat;
}
GameObject Marker(PrimitiveType type,Color color){
 var go=GameObject.CreatePrimitive(type);Destroy(go.GetComponent<Collider>());go.name="Aviso_"+type;
 var r=go.GetComponent<Renderer>();r.sharedMaterial=Mat();r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
 var block=new MaterialPropertyBlock();block.SetColor("_Color",color);block.SetColor("_BaseColor",color);r.SetPropertyBlock(block);
 return go;
}
GameObject Disc(float radius){var go=Marker(PrimitiveType.Cylinder,new Color(1f,.2f,.08f,.35f));go.transform.position=transform.position+Vector3.up*.06f;go.transform.localScale=new Vector3(.1f,.02f,.1f);return go;}
GameObject Lane(){return Marker(PrimitiveType.Cube,new Color(1f,.25f,.1f,.35f));}
void PlaceLane(float dist){if(!marker)return;float len=Mathf.Clamp(dist+2f,2f,ChargeMax+2f);marker.transform.rotation=Quaternion.LookRotation(dir);marker.transform.position=transform.position+dir*len*.5f+Vector3.up*.06f;marker.transform.localScale=new Vector3(1.6f,.02f,len);}
}
}
