using UnityEngine;
using LegendsAscend.Testing;
namespace LegendsAscend.Vfx.Locomotion {
[DefaultExecutionOrder(10000),DisallowMultipleComponent] public sealed class LocomotionVfx : MonoBehaviour {
 public ProtagonistaTestLocomotion source;public LocoVfxSpawner spawner;public SurfaceVfxResolver surfaces;public AuraController auras;
 public Transform leftFoot,rightFoot,hips;public bool SpeedBuffActive;[Range(0,2)]public float SpeedBuffIntensity=1;
 [System.NonSerialized] public bool SpeedBuffLegOrbs=true;   // an ability may turn off the energy orbs at the feet (default unchanged)
 struct Foot {public float previousY,cooldown;public bool contact;}
 Foot left,right;bool initialized,air,wall,vault,mantle,turn,grab,lastBuff;Vector3 lastVelocity,lastWallNormal=Vector3.right;float impact,nextContinuous,nextBurst,lastBuffIntensity=-1;
 readonly RaycastHit[] hits=new RaycastHit[12];
 void OnEnable(){initialized=false;lastBuffIntensity=-1;}
 void OnDisable(){if(auras&&lastBuff)auras.SetAura(AuraType.Speed,false);}
 bool Probe(Vector3 origin,Vector3 direction,float distance,out RaycastHit hit) {
  hit=default;if(!spawner||!spawner.profile)return false;
  int n=Physics.RaycastNonAlloc(origin,direction,hits,distance,spawner.profile.surfaceMask,QueryTriggerInteraction.Ignore);float best=float.MaxValue;
  for(int i=0;i<n;i++)if(hits[i].collider&&!hits[i].collider.transform.IsChildOf(source.transform)&&hits[i].distance<best){best=hits[i].distance;hit=hits[i];}return best<float.MaxValue;
 }
 // 07-12-2026: en el agua no se levanta polvo (las ondas/salpicaduras las pone AsteriaWaterRipples)
 static bool Underwater(Vector3 point)=>LegendsAscend.World.Water.AsteriaWaterSurface.Sample(point,out var level)&&level>point.y+.02f;
 void Dust(RaycastHit hit,float strength,bool fragments=false) {
  if(Underwater(hit.point))return;
  var p=spawner.profile;var s=surfaces?surfaces.Resolve(hit.collider):LocoSurface.Neutral;Color c=surfaces?surfaces.ColorFor(s,p):p.neutralDust;
  spawner.Emit(LocoEffect.Dust,hit.point+hit.normal*.025f,hit.normal,-source.HorizontalVelocity*.07f,c,strength,9,.28f,.6f);
  if(fragments&&s!=LocoSurface.Neutral)spawner.Emit(LocoEffect.Rock,hit.point+hit.normal*.03f,hit.normal,hit.normal*.8f,c,strength,3,.045f,.3f);
 }
 void Step(Transform bone,ref Foot state,float dt,float speed) {
  if(!bone)return;var p=spawner.profile;float rise=(bone.position.y-state.previousY)/dt;state.previousY=bone.position.y;state.cooldown-=dt;
  if(!Probe(bone.position+Vector3.up*.25f,Vector3.down,.65f,out var hit)){state.contact=false;return;}
  float height=bone.position.y-hit.point.y;
  if(state.contact&&height>Mathf.Max(p.footReleaseHeight,p.footContactHeight+.01f))state.contact=false;
  if(!state.contact&&height<=p.footContactHeight&&rise<=p.footMaxRiseSpeed){state.contact=true;if(state.cooldown<=0&&speed>=p.minimumStepSpeed){float run=RunLevel(speed);Dust(hit,Mathf.Clamp01(speed/p.referenceSpeed)*.55f*(1+run*p.runDustIntensity));if(run>0&&p.runGlowIntensity>0)spawner.Emit(LocoEffect.Energy,hit.point+hit.normal*.04f,hit.normal,-source.HorizontalVelocity*.08f,new Color(.65f,.12f,1,.65f),run*p.runGlowIntensity,5,.055f,.16f);state.cooldown=p.footCooldown;}}
 }
 void LateUpdate() {
  if(!source||!spawner||!spawner.profile)return;var p=spawner.profile;float dt=Time.deltaTime;if(dt<=0)return;Vector3 velocity=source.HorizontalVelocity;float speed=velocity.magnitude;
  if(!initialized){air=source.IsAirborne;wall=source.IsWallRunning;vault=source.IsVaulting;mantle=source.IsMantling;turn=source.IsTurning;grab=source.WallGrabActive;lastVelocity=velocity;impact=0;left.previousY=leftFoot?leftFoot.position.y:0;right.previousY=rightFoot?rightFoot.position.y:0;left.contact=right.contact=true;nextContinuous=nextBurst=0;initialized=true;}
  bool ground=Probe(transform.position+Vector3.up*.35f,Vector3.down,p.rayDistance,out var gh);
  if(!air&&source.IsAirborne&&source.VerticalVelocity>0&&ground){Dust(gh,.65f);spawner.Wave(gh.point,gh.normal,.45f);}
  if(source.IsAirborne)impact=Mathf.Max(impact,-source.VerticalVelocity);
  if(air&&!source.IsAirborne){if(ground){float f=Mathf.Clamp(impact/p.referenceImpact,.2f,1.5f);Dust(gh,f,true);LandingDust(gh,f);spawner.Wave(gh.point,gh.normal,f);}impact=0;}
  if(!source.IsAirborne&&!source.IsRolling&&!source.IsVaulting&&!source.IsMantling){Step(leftFoot,ref left,dt,speed);Step(rightFoot,ref right,dt,speed);}
  else{left.previousY=leftFoot?leftFoot.position.y:0;right.previousY=rightFoot?rightFoot.position.y:0;left.contact=right.contact=false;}
  nextBurst-=dt;nextContinuous-=dt;float accel=(speed-lastVelocity.magnitude)/dt;
  if(ground&&!source.IsAirborne&&nextBurst<=0&&(accel>p.accelerationThreshold||(velocity-lastVelocity).magnitude/dt>p.velocityChangeThreshold)){Dust(gh,.45f);spawner.Wave(gh.point,gh.normal,.25f);nextBurst=p.burstCooldown;}
  if(!turn&&source.IsTurning&&ground)Dust(gh,.8f,true);
  if((!vault&&source.IsVaulting)||(!mantle&&source.IsMantling)){if(ground)Dust(gh,.35f);}
  if(!wall&&source.IsWallRunning)spawner.Wave((hips?hips:transform).position,source.WallRunNormal,.25f);
  if(wall&&!source.IsWallRunning)spawner.Wave((hips?hips:transform).position,lastWallNormal,.5f);
  if(nextContinuous<=0){nextContinuous=Mathf.Max(.02f,p.continuousInterval);
   float run=RunLevel(speed);
   if(run>0&&ground&&!source.IsAirborne&&!source.IsRolling&&!source.IsVaulting&&!source.IsMantling&&!source.IsWallRunning){
    Vector3 back=-velocity*.14f,side=Vector3.Cross(Vector3.up,velocity.normalized);Vector3 origin=(hips?hips:transform).position+Vector3.down*.12f;
    Color wind=new Color(.66f,.61f,.75f,.35f*run);
    for(int i=-1;i<=1;i+=2)spawner.Emit(LocoEffect.Air,origin+side*(i*.16f),Vector3.up,back+side*(i*.18f),wind,run*p.runAirIntensity,p.runAirCount,.055f,.2f);
    Dust(gh,run*p.runDustIntensity*.32f);
    if(p.runGlowIntensity>0)spawner.Emit(LocoEffect.Trail,origin-Vector3.up*.3f,Vector3.up,back,new Color(.65f,.12f,1,.3f),run*p.runGlowIntensity,2,.028f,.14f);
   }
   if(ground&&!source.IsAirborne&&(source.IsBraking||source.IsRolling||source.IsTurning))Dust(gh,Mathf.Clamp(speed/p.referenceSpeed,.15f,.75f));
   if(source.IsWallRunning){lastWallNormal=source.WallRunNormal;WallFoot(leftFoot);WallFoot(rightFoot);spawner.Emit(LocoEffect.Trail,(hips?hips:transform).position,lastWallNormal,-source.WallRunHeadingDir,new Color(.65f,.6f,.58f,.12f),.35f,2,.07f,.18f);if(source.WallGrabActive&&!grab&&Probe(source.WallGrabPoint+lastWallNormal*.2f,-lastWallNormal,.65f,out var hh))Dust(hh,.3f,true);}
   bool falling=source.IsAirborne&&source.VerticalVelocity < -p.fallSpeed;
   if(speed>p.trailSpeed||falling||SpeedBuffActive){Vector3 v=falling?Vector3.up*2:-velocity*.18f;Color c=SpeedBuffActive?p.energyColor:new Color(.7f,.68f,.65f,.1f);spawner.Emit(LocoEffect.Trail,(hips?hips:transform).position,Vector3.up,v,c,SpeedBuffActive?SpeedBuffIntensity:.25f,SpeedBuffActive?6:2,SpeedBuffActive?.10f:.045f,SpeedBuffActive?.32f:.18f);if(SpeedBuffActive&&SpeedBuffLegOrbs){Leg(leftFoot);Leg(rightFoot);}}
  }
  if(auras&&(lastBuff!=SpeedBuffActive||lastBuffIntensity!=SpeedBuffIntensity)){auras.SetAura(AuraType.Speed,SpeedBuffActive,SpeedBuffIntensity);lastBuff=SpeedBuffActive;lastBuffIntensity=SpeedBuffIntensity;}
  lastVelocity=velocity;air=source.IsAirborne;wall=source.IsWallRunning;vault=source.IsVaulting;mantle=source.IsMantling;turn=source.IsTurning;grab=source.WallGrabActive;
 }
 void LandingDust(RaycastHit hit,float strength){
  if(Underwater(hit.point))return;
  var p=spawner.profile;var surface=surfaces?surfaces.Resolve(hit.collider):LocoSurface.Neutral;var color=surfaces?surfaces.ColorFor(surface,p):p.neutralDust;
  Vector3 a=Vector3.Cross(hit.normal,Mathf.Abs(hit.normal.y)>.9f?Vector3.right:Vector3.up).normalized,b=Vector3.Cross(hit.normal,a);
  for(int i=0;i<12;i++){float angle=i*Mathf.PI/6;Vector3 d=a*Mathf.Cos(angle)+b*Mathf.Sin(angle);
   spawner.Emit(LocoEffect.Dust,hit.point+hit.normal*.07f+d*.16f,hit.normal,d*(.7f+strength),color,1,2,.28f+strength*.2f,.55f+strength*.15f);
  }
 }
 void Leg(Transform b){if(b)spawner.Emit(LocoEffect.Energy,b.position,Vector3.up,-source.HorizontalVelocity*.12f,spawner.profile.energyColor,SpeedBuffIntensity,5,.18f,.32f);}
 float RunLevel(float speed){var p=spawner.profile;return Mathf.InverseLerp(p.runStartSpeed,Mathf.Max(p.runStartSpeed+.01f,p.runFullSpeed),speed);}
 void WallFoot(Transform b){if(b&&Probe(b.position+lastWallNormal*.25f,-lastWallNormal,.9f,out var h))Dust(h,.45f,true);}
}}

