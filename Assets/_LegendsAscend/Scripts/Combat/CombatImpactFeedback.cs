using System.Collections.Generic;
using LegendsAscend.Vfx;
using UnityEngine;
namespace LegendsAscend.Combat {
// Solo presenta informes aplicados y contactos físicos; nunca decide daño ni movimiento.
public sealed class CombatImpactFeedback:MonoBehaviour {
public Health Health;public CombatReaction Reaction;public CombatImpactPool Pool;
public int Applied {get;private set;}public int Critical {get;private set;}public int Grounds {get;private set;}
public int Walls {get;private set;}
List<VfxHandle> playerHitEffects;
static uint nextParticleGroup;
uint damageParticleGroup;
bool UsesWallWind => Reaction && Reaction.Motor;
void OnEnable(){if(Health)Health.Damaged+=Hit;if(Reaction){Reaction.GroundContact+=Ground;Reaction.WallContact+=Wall;}}
void OnDisable(){if(Health)Health.Damaged-=Hit;if(Reaction){Reaction.GroundContact-=Ground;Reaction.WallContact-=Wall;}}
void Wall(Vector3 point,Vector3 normal){
 if(Reaction && Reaction.SuppressImpactPresentation)return;
 if(!Pool)return;
 Walls++;
 if(!UsesWallWind){Pool.Wall(point,normal);return;}
 if(playerHitEffects!=null){
  foreach(var effect in playerHitEffects)if(effect.IsAlive)effect.Owner.Release(effect);
  playerHitEffects.Clear();
 }
 Pool.WallWind(point,normal,transform,damageParticleGroup);
}
void Hit(DamageReport report){
 if(LegendsAscend.Combat.Powers.Dragon.DragonBasicCombo.IsDragonHit(report.Request.AttackName))return;
 if(!report.Applied || !Pool)return;
 Applied++;
 if(report.Request.IsCritical)Critical++;
 bool player=UsesWallWind;
 if(player && damageParticleGroup==0)damageParticleGroup=++nextParticleGroup;
 var effect=Pool.Hit(report,transform,player?damageParticleGroup:0);
 if(!player || !effect.IsAlive)return;
 if(playerHitEffects==null)playerHitEffects=new List<VfxHandle>(4);
 playerHitEffects.RemoveAll(hit=>!hit.IsAlive);
 playerHitEffects.Add(effect);
}
void Ground(Vector3 point,Vector3 normal){if(!Pool || (Reaction && Reaction.SuppressImpactPresentation))return;Grounds++;Pool.Ground(point,normal);}
}
}
