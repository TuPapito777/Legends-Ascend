using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
namespace LegendsAscend.Enemies {
/// <summary>
/// Coordinación de grupo de las criaturas que persiguen al mismo objetivo (26-11-2026, valores provisionales):
/// cola de turnos de ataque (el que más tiempo lleva esperando ataca primero; respeta MaxAttackersPerTarget),
/// pausa breve entre un ataque y el siguiente, y puestos repartidos alrededor del objetivo (rodear / flanquear)
/// recortados contra la NavMesh, para que en pasillos estrechos se pongan en fila en lugar de atravesar muros.
/// Solo decide intenciones: el movimiento lo sigue aplicando ForestCreatureMotor.
/// </summary>
public static class ForestPack {
 static readonly List<ForestCreatureBrain> members=new List<ForestCreatureBrain>();
 static readonly Dictionary<Transform,float> gapUntil=new Dictionary<Transform,float>();
 static readonly Dictionary<Transform,float> layoutAt=new Dictionary<Transform,float>();
 static readonly List<ForestCreatureBrain> scratch=new List<ForestCreatureBrain>();
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics(){members.Clear();gapUntil.Clear();layoutAt.Clear();}
 internal static void Add(ForestCreatureBrain b){if(b && !members.Contains(b))members.Add(b);}
 internal static void Remove(ForestCreatureBrain b){members.Remove(b);}
 public static IReadOnlyList<ForestCreatureBrain> Members=>members;
 // la lista concreta: foreach sobre List<T> usa su enumerador struct (sobre IReadOnlyList asignaba uno por llamada)
 internal static List<ForestCreatureBrain> All=>members;
 static bool Active(ForestCreatureBrain m,Transform target)=>m && m.isActiveAndEnabled && target && m.Target==target && m.Health && m.Health.IsAlive;
 /// <summary>Criaturas vivas que persiguen a <paramref name="target"/>.</summary>
 public static int Count(Transform target){int n=0;foreach(var m in members)if(Active(m,target))n++;return n;}
 public static void AttackEnded(Transform target,float seconds){if(target)gapUntil[target]=Time.time+Mathf.Max(0,seconds);}
 public static bool GapOver(Transform target)=>!target || !gapUntil.TryGetValue(target,out var u) || Time.time>=u;
 /// <summary>Le toca atacar: hay turno libre y nadie de la cola lleva más tiempo esperando que él.</summary>
 public static bool IsNext(ForestCreatureBrain b){
  if(!b || !b.Combo || !b.Combo.Settings)return true;
  int free=b.Combo.Settings.MaxAttackersPerTarget-ForestCreatureCombo.AttackersOn(b.Combo.Target,b.Combo);
  if(free<=0)return false;
  int ahead=0;
  foreach(var m in members){
   if(m==b || !Active(m,b.Target) || !m.Queued || !m.Ready || m.QueuedAt<=0)continue;
   float km=Key(m),kb=Key(b);
   if(km<kb || (Mathf.Approximately(km,kb) && members.IndexOf(m)<members.IndexOf(b)))ahead++;
  }
  return ahead<free;
 }
 // Orden de la cola: quien lleva más tiempo esperando; el que está en la espalda del objetivo se adelanta (ForestSquad).
 static float Key(ForestCreatureBrain m)=>m.QueuedAt-(m.Settings && m.Settings.SquadTactics && ForestSquad.InBlindSpot(m)?m.Settings.BlindSpotPriority:0f);
 /// <summary>Reparte ángulos alrededor del objetivo conservando el orden actual (sin cruzarse), cada 0,4 s.</summary>
 static void Layout(Transform target,float radius){
  if(layoutAt.TryGetValue(target,out var at) && Time.time<at)return;
  layoutAt[target]=Time.time+.4f;
  scratch.Clear();Vector3 sum=Vector3.zero;
  foreach(var m in members)if(Active(m,target) && Vector3.Distance(m.transform.position,target.position)<radius+8f){scratch.Add(m);var d=m.transform.position-target.position;d.y=0;if(d.sqrMagnitude>.0001f)sum+=d.normalized;}
  int n=scratch.Count;if(n==0)return;
  float mean=sum.sqrMagnitude>.0001f?Mathf.Atan2(sum.z,sum.x)*Mathf.Rad2Deg:0f;
  scratch.Sort((a,b)=>Rel(a,target,mean).CompareTo(Rel(b,target,mean)));
  float spacing=Mathf.Min(360f/n,70f);
  for(int i=0;i<n;i++)scratch[i].SlotAngle=mean+(i-(n-1)*.5f)*spacing;
 }
 static float Rel(ForestCreatureBrain m,Transform target,float mean){var d=m.transform.position-target.position;return Mathf.DeltaAngle(mean,Mathf.Atan2(d.z,d.x)*Mathf.Rad2Deg);}
 /// <summary>Puesto de espera de <paramref name="b"/> a <paramref name="radius"/> m del objetivo, dentro de la NavMesh.</summary>
 public static Vector3 SlotPoint(ForestCreatureBrain b,float radius){
  var target=b.Target;Layout(target,radius);
  Vector3 center=target.position;
  if(NavMesh.SamplePosition(center,out var c,1.5f,NavMesh.AllAreas))center=c.position;
  float ang=float.IsNaN(b.SlotAngle)?Mathf.Atan2(b.transform.position.z-center.z,b.transform.position.x-center.x)*Mathf.Rad2Deg:b.SlotAngle;
  Vector3 dir=new Vector3(Mathf.Cos(ang*Mathf.Deg2Rad),0,Mathf.Sin(ang*Mathf.Deg2Rad));
  Vector3 p=center+dir*radius;
  if(NavMesh.Raycast(center,p,out var hit,NavMesh.AllAreas)){
   // muro en esa dirección: si hay poco sitio (pasillo), esperar en fila por su lado
   if(hit.distance<radius*.6f){var own=b.transform.position-center;own.y=0;if(own.sqrMagnitude>.01f){p=center+own.normalized*radius;if(NavMesh.Raycast(center,p,out hit,NavMesh.AllAreas))p=hit.position-own.normalized*.35f;}else p=hit.position;}
   else p=hit.position-dir*.35f;
  }
  return p;
 }
 /// <summary>Empuje para no apelotonarse con otras criaturas (suma normalizada, 0 si no hay nadie cerca).</summary>
 public static Vector3 Separation(ForestCreatureBrain b,float distance){
  Vector3 push=Vector3.zero;
  foreach(var m in members){
   if(!m || m==b || !m.isActiveAndEnabled)continue;
   Vector3 d=b.transform.position-m.transform.position;d.y=0;float len=d.magnitude;
   if(len<distance && len>.001f)push+=d/len*(1f-len/distance);
  }
  return Vector3.ClampMagnitude(push,1f);
 }
}
}
