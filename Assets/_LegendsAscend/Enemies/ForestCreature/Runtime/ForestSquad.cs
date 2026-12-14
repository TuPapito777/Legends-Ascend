using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using LegendsAscend.Combat;
namespace LegendsAscend.Enemies {
/// <summary>
/// Tácticas de escuadra sobre ForestPack (28-11-2026, valores provisionales en ForestBrainSettings):
///  · Roles por objetivo, repartidos cada 0,4 s entre las criaturas que ya combaten:
///    Flanker (se coloca en la espalda del objetivo y llega por detrás; si está en su ángulo ciego tiene prioridad de turno),
///    Interceptor (cuando el objetivo huye, corre hacia donde va a estar), Thrower (desde lejos lanza rocas telegrafiadas).
///  · Grito: la primera criatura que descubre al objetivo avisa a las demás en ShoutRadius.
///  · Emboscada coordinada: cuando una criatura emboscada salta, saltan con ella las emboscadas cercanas.
///  · Presión: con el objetivo malherido o huyendo el grupo espera menos entre ataques.
/// Solo decide intenciones; el movimiento lo aplica ForestCreatureMotor y los ataques ForestCreatureCombo.
/// </summary>
public static class ForestSquad {
 public enum Role { None, Flanker, Interceptor, Thrower }
 sealed class TargetState { public float nextAt, pressure=1f, throwAt; public Vector3 velocity, lastPos; public float lastSample; public Health health; }
 static readonly Dictionary<Transform,TargetState> states=new Dictionary<Transform,TargetState>();
 static readonly List<ForestCreatureBrain> engaged=new List<ForestCreatureBrain>();
 static readonly RaycastHit[] hits=new RaycastHit[16];
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics(){states.Clear();engaged.Clear();}

 static readonly List<Transform> dead=new List<Transform>();
 static TargetState State(Transform t){if(!states.TryGetValue(t,out var s)){s=new TargetState{lastPos=t.position,lastSample=Time.time,health=t.GetComponent<Health>()};states[t]=s;}return s;}

 /// <summary>Velocidad horizontal estimada del objetivo (m/s), muestreada por la escuadra.</summary>
 public static Vector3 TargetVelocity(Transform t)=>t?State(t).velocity:Vector3.zero;
 /// <summary>Multiplicador de agresividad del grupo sobre este objetivo (1 = normal).</summary>
 public static float Pressure(Transform t)=>t?State(t).pressure:1f;

 /// <summary>Recalcula roles y presión de este objetivo como mucho cada 0,4 s (lo llama cualquier cerebro).</summary>
 public static void Tick(Transform target,ForestBrainSettings cfg){
  if(!target || !cfg)return;
  var s=State(target);
  float dt=Time.time-s.lastSample;
  if(dt>=.15f){Vector3 v=(target.position-s.lastPos)/dt;v.y=0;s.velocity=Vector3.Lerp(s.velocity,Vector3.ClampMagnitude(v,14f),.5f);s.lastPos=target.position;s.lastSample=Time.time;}
  if(Time.time<s.nextAt)return;
  s.nextAt=Time.time+.4f;
  if(states.Count>2){dead.Clear();foreach(var k in states.Keys)if(!k)dead.Add(k);foreach(var k in dead)states.Remove(k);}   // objetivos destruidos
  engaged.Clear();
  foreach(var m in ForestPack.All){
   if(!m || !m.isActiveAndEnabled || m.Target!=target || !m.Health || !m.Health.IsAlive)continue;
   m.Role=m.Settings && m.Settings.PreferThrower && cfg.Throws?Role.Thrower:Role.None;   // hondero: lanzador fijo
   if(m.Engaged && !m.Special)engaged.Add(m);
  }
  float hp=s.health && s.health.MaximumHealth>0?s.health.CurrentHealth/s.health.MaximumHealth:1f;
  bool fleeing=s.velocity.magnitude>cfg.InterceptSpeed;
  s.pressure=(hp<.35f?cfg.LowHealthPressure:1f)*(fleeing?1.1f:1f);
  if(!cfg.SquadTactics || engaged.Count<2)return;
  Vector3 fwd=Facing(target);
  // flanqueador: el que mejor puede llegar a la espalda (sin el que está atacando)
  ForestCreatureBrain flank=null;float best=float.NegativeInfinity;
  foreach(var m in engaged){
   if((m.Combo && m.Combo.IsAttacking) || m.Role!=Role.None)continue;
   Vector3 d=m.transform.position-target.position;d.y=0;float dist=d.magnitude;if(dist<.01f)continue;
   float score=-Vector3.Dot(d/dist,fwd)-dist*.03f;
   if(score>best){best=score;flank=m;}
  }
  if(flank)flank.Role=Role.Flanker;
  // interceptor: el más cercano al punto hacia el que huye el objetivo
  if(fleeing){
   Vector3 ahead=target.position+s.velocity*cfg.InterceptLead;ForestCreatureBrain pick=null;float near=float.PositiveInfinity;
   foreach(var m in engaged){if(m.Role!=Role.None || (m.Combo && m.Combo.IsAttacking))continue;float d=(m.transform.position-ahead).sqrMagnitude;if(d<near){near=d;pick=m;}}
   if(pick)pick.Role=Role.Interceptor;
  }
  // lanzador: con 3 o más, el más alejado que no tenga rol
  if(engaged.Count>=3 && cfg.Throws){
   ForestCreatureBrain far=null;float fd=-1;
   foreach(var m in engaged){if(m.Role!=Role.None || (m.Combo && m.Combo.IsAttacking))continue;float d=(m.transform.position-target.position).sqrMagnitude;if(d>fd){fd=d;far=m;}}
   if(far)far.Role=Role.Thrower;
  }
 }

 /// <summary>Hacia dónde mira o se mueve el objetivo (horizontal, normalizado).</summary>
 public static Vector3 Facing(Transform target){
  var v=TargetVelocity(target);if(v.sqrMagnitude>1.5f)return v.normalized;
  var f=target.forward;f.y=0;return f.sqrMagnitude>.001f?f.normalized:Vector3.forward;
 }
 /// <summary>La criatura está en el ángulo ciego (espalda) del objetivo.</summary>
 public static bool InBlindSpot(ForestCreatureBrain b){
  if(!b || !b.Target)return false;var d=b.transform.position-b.Target.position;d.y=0;
  return d.sqrMagnitude>.01f && Vector3.Angle(Facing(b.Target),d)>110f;
 }
 /// <summary>Punto de la espalda del objetivo a <paramref name="radius"/> m, recortado contra la NavMesh.</summary>
 public static Vector3 BehindPoint(Transform target,float radius){
  Vector3 c=target.position;if(NavMesh.SamplePosition(c,out var hc,1.5f,NavMesh.AllAreas))c=hc.position;
  Vector3 p=c-Facing(target)*radius;
  if(NavMesh.Raycast(c,p,out var hit,NavMesh.AllAreas))p=hit.position+Facing(target)*.35f;
  return p;
 }
 /// <summary>Hay un obstáculo (no criatura, no los extremos) entre a y b.</summary>
 public static bool Occluded(Vector3 a,Vector3 b,Transform ignoreA,Transform ignoreB){
  Vector3 d=b-a;float len=d.magnitude;if(len<.01f)return false;
  int n=Physics.RaycastNonAlloc(a,d/len,hits,len,~0,QueryTriggerInteraction.Ignore);
  for(int i=0;i<n;i++){var t=hits[i].transform;
   if((ignoreA && t.IsChildOf(ignoreA)) || (ignoreB && t.IsChildOf(ignoreB)) || hits[i].collider.GetComponentInParent<ForestCreatureBrain>())continue;
   return true;}
  return false;
 }
 /// <summary>Grito de alerta: las criaturas del mismo objetivo cercanas que aún no le conocen lo localizan.</summary>
 public static int Shout(ForestCreatureBrain from,Vector3 at,float radius){
  if(!from || !from.Target || radius<=0)return 0;int n=0;
  foreach(var m in ForestPack.All){
   if(!m || m==from || !m.isActiveAndEnabled || m.Target!=from.Target || m.Engaged || m.Lurking)continue;
   if((m.transform.position-from.transform.position).sqrMagnitude>radius*radius)continue;
   m.AlertAt(at);n++;
  }
  if(n>0)ForestAlertMark.Show(from.transform,"!",new Color(1f,.85f,.2f));
  return n;
 }
 /// <summary>Aviso de la misión (fragmento cogido, aullido de campeón): todas las criaturas de <paramref name="target"/> en el radio localizan <paramref name="at"/>.</summary>
 public static int AlertAll(Transform target,Vector3 at,float radius){
  int n=0;if(!target)return 0;
  foreach(var m in ForestPack.All){
   if(!m || !m.isActiveAndEnabled || m.Target!=target || !m.Health || !m.Health.IsAlive)continue;
   if((m.transform.position-at).sqrMagnitude>radius*radius)continue;
   if(m.Lurking)m.Pounce();else m.AlertAt(at);n++;
  }
  return n;
 }
 /// <summary>Una emboscada salta: las emboscadas cercanas del mismo objetivo saltan a la vez (cerco).</summary>
 public static void SpringTrap(ForestCreatureBrain from,float radius){
  foreach(var m in ForestPack.All)
   if(m && m!=from && m.isActiveAndEnabled && m.Lurking && m.Target==from.Target && (m.transform.position-from.transform.position).sqrMagnitude<radius*radius)m.Pounce();
 }
 /// <summary>
 /// Moral (28-11-2026, provisional): al caer una criatura, las cercanas del mismo objetivo pueden vacilar.
 /// Cae un alfa/campeón/jefe → sus escoltas en 15 m retroceden 2,2 s. Queda una sola → se repliega y pide ayuda
 /// (grito ampliado). Si no, 30 % de vacilar 0,8 s. Ventanas cortas para el jugador; nunca durante un ataque.
 /// </summary>
 public static void MemberDied(ForestCreatureBrain dead){
  if(!dead || !dead.Target || !dead.Settings || !dead.Settings.SquadTactics)return;
  var reward=dead.GetComponentInParent<LegendsAscend.Progression.KillReward>();
  bool leader=reward && reward.Rank!=LegendsAscend.Progression.EnemyRank.Common;
  int left=0;
  foreach(var m in ForestPack.All)if(m && m!=dead && m.isActiveAndEnabled && m.Target==dead.Target && m.Engaged)left++;
  float radius=leader?15f:8f;
  foreach(var m in ForestPack.All){
   if(!m || m==dead || !m.isActiveAndEnabled || m.Target!=dead.Target || !m.Engaged)continue;
   if((m.transform.position-dead.transform.position).sqrMagnitude>radius*radius)continue;
   if(leader)m.Falter(2.2f,"?!");
   else if(left<=1){m.Falter(1.8f,"!?");Shout(m,dead.Target.position,dead.Settings.ShoutRadius*1.5f);}
   else if(Random.value<.3f)m.Falter(.8f);
  }
 }
 /// <summary>Turno compartido de lanzamiento: evita que todas las rocas lleguen a la vez.</summary>
 public static bool ThrowAllowed(Transform target)=>target && Time.time>=State(target).throwAt;
 public static void Thrown(Transform target,float gap){if(target)State(target).throwAt=Time.time+gap;}
}
}
