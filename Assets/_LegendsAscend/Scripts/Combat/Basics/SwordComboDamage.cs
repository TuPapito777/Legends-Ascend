using System.Collections.Generic;
using UnityEngine;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.SwordCharge;
namespace LegendsAscend.Combat {
// Única autoridad de contactos del combo básico. C mantiene su propia autoridad y se excluye aquí.
[DefaultExecutionOrder(300)]
public sealed class SwordComboDamage:MonoBehaviour {
public event System.Action<int> BasicCut;
public event System.Action<Collider, Vector3, Vector3, uint, int> EnvironmentOverlap;
public SwordComboAttack Combo;public SwordChargeState Charge;public Health Health;public SwordContactSettings Settings;
int seen=-1;bool fired,critical;uint swing=20000;
readonly HashSet<IDamageable> struck=new HashSet<IDamageable>();
public int Hits {get;private set;}public int CriticalHits {get;private set;}
void Update(){
 if(!Settings || !Health || !Health.IsAlive || !Combo || !Combo.IsAttacking || Combo.IsExternal)return;
 int i=Mathf.Clamp(Combo.CurrentAttack-1,0,2);
 if(seen!=Combo.AttackCount){seen=Combo.AttackCount;fired=false;struck.Clear();swing++;critical=Charge && Charge.TryConsume();}
 if(fired || Combo.IsEnding || Combo.AttackTime<Settings.ImpactTimes[i])return;
 fired=true;
 BasicCut?.Invoke(i+1);
 Vector3 center=transform.position+Vector3.up*Settings.Height+transform.forward*Settings.Forward;
 LegendsAscend.World.LightFlashService.Flash(gameObject.scene, center, LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray, 1.8f, 3, .12f);
 foreach(var c in Physics.OverlapSphere(center,Settings.Radius,~0,QueryTriggerInteraction.Collide)){
 var d=c.GetComponentInParent<IDamageable>();
 if(d==null){
  EnvironmentOverlap?.Invoke(c, transform.position + Vector3.up * Settings.Height, transform.forward, swing, ~0);
  continue;
 }
 if(!d.IsAlive || !d.DamageRoot || d.DamageRoot.IsChildOf(transform) || !struck.Add(d))continue;
 Vector3 point=c.ClosestPoint(center); bool blocked=false;
 Vector3 origin=transform.position+Vector3.up*Settings.Height;
 foreach(var h in Physics.RaycastAll(origin,point-origin,Vector3.Distance(origin,point),~0,QueryTriggerInteraction.Ignore))
 if(!h.transform.IsChildOf(transform) && !h.transform.IsChildOf(d.DamageRoot)){blocked=true;break;}
 if(blocked)continue;
 if(d.TakeDamage(new DamageRequest(gameObject,swing,"Sword.Basic"+(i+1),Settings.Damage[i],point,critical)).Applied){Hits++;if(critical)CriticalHits++;Combo.ContactReaction=d.DamageRoot.GetComponent<CombatReaction>();}
 }
}
}
}
