using UnityEngine;
using UnityEngine.Rendering;
namespace LegendsAscend.Vfx.Locomotion {
// Single adapter point for phase 1 VfxService. Fixed capacity channels drop overflow.
[DisallowMultipleComponent] public sealed class LocoVfxSpawner : MonoBehaviour {
 public LocoVfxProfile profile;
 ParticleSystem[] channels; ParticleSystem.Particle[] particleBuffer; Transform root;
 void Awake()=>Warm();
 public void Warm() {
  if(channels!=null||!profile)return;
  root=new GameObject("Loco VFX pool").transform;root.gameObject.hideFlags=HideFlags.DontSave;
  channels=new ParticleSystem[(int)LocoEffect.Count];Material[] mats={profile.dust,profile.rock,profile.air,profile.trail,profile.energy,profile.damage};
  for(int i=0;i<channels.Length;i++) {
   var go=new GameObject(((LocoEffect)i).ToString());go.transform.SetParent(root,false);
   var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
   var m=ps.main;m.playOnAwake=false;m.loop=true;m.simulationSpace=ParticleSystemSimulationSpace.World;m.maxParticles=Mathf.Clamp(profile.particlesPerChannel,16,512);m.startSpeed=0;m.startLifetime=.5f;
   if(i==(int)LocoEffect.Rock)m.gravityModifier=.8f;
   var e=ps.emission;e.enabled=false;var s=ps.shape;s.enabled=false;
   var c=ps.colorOverLifetime;c.enabled=true;var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});c.color=g;
   var z=ps.sizeOverLifetime;z.enabled=true;z.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.4f,1,1));
   var r=ps.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=mats[i];r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.renderMode=(i==(int)LocoEffect.Trail||i==(int)LocoEffect.Air)?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;r.lengthScale=i==(int)LocoEffect.Air?5:3;r.velocityScale=.16f;r.maxParticleSize=.5f;
   channels[i]=ps;ps.Play();
  }
 }
 public void Emit(LocoEffect effect,Vector3 point,Vector3 normal,Vector3 velocity,Color color,float intensity=1,int count=6,float size=.18f,float lifetime=.45f,uint group=0) {
  if(!isActiveAndEnabled||!profile||channels==null||(int)effect<0||effect>=LocoEffect.Count||intensity<=0)return;
  if((effect==LocoEffect.Dust&&!profile.dustEnabled)||(effect==LocoEffect.Rock&&!profile.fragmentsEnabled)||(effect==LocoEffect.Trail&&!profile.trailsEnabled))return;
  var ps=channels[(int)effect];if(!ps)return;int n=Mathf.Clamp(Mathf.RoundToInt(count*intensity*profile.quality),1,32);
  for(int i=0;i<n;i++){var ep=new ParticleSystem.EmitParams();ep.position=point+Random.insideUnitSphere*.045f;ep.velocity=velocity+normal*Random.Range(.15f,.65f)+Vector3.ProjectOnPlane(Random.insideUnitSphere,normal)*(effect==LocoEffect.Damage?3.5f:.65f);ep.startColor=color;ep.startLifetime=Mathf.Max(.05f,lifetime*Random.Range(.8f,1.2f));ep.startSize=size*Random.Range(.65f,1.25f);ep.rotation3D=Random.insideUnitSphere*180;if(group!=0)ep.randomSeed=group;ps.Emit(ep,1);}
 }
 public void ClearGroup(LocoEffect effect,uint group) {
  if(group==0 || channels==null || (int)effect<0 || effect>=LocoEffect.Count)return;
  var ps=channels[(int)effect];
  if(!ps || ps.particleCount==0)return;
  int capacity=ps.main.maxParticles;
  if(particleBuffer==null || particleBuffer.Length<capacity)particleBuffer=new ParticleSystem.Particle[capacity];
  int count=ps.GetParticles(particleBuffer), kept=0;
  for(int i=0;i<count;i++)
   if(particleBuffer[i].randomSeed!=group)particleBuffer[kept++]=particleBuffer[i];
  if(kept<count)ps.SetParticles(particleBuffer,kept);
 }
 public void Wave(Vector3 point,Vector3 normal,float intensity) {
  Vector3 a=Vector3.Cross(normal,Mathf.Abs(normal.y)>.9f?Vector3.right:Vector3.up).normalized,b=Vector3.Cross(normal,a);
  for(int i=0;i<12;i++){float t=i*Mathf.PI/6;var d=a*Mathf.Cos(t)+b*Mathf.Sin(t);Emit(LocoEffect.Air,point+d*.12f,normal,d*(1+intensity),new Color(.7f,.67f,.65f,.28f),1,1,.14f+intensity*.1f,.22f);}
 }
 void OnDisable(){if(channels!=null)for(int i=0;i<channels.Length;i++)if(channels[i])channels[i].Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
 void OnEnable(){if(channels!=null)for(int i=0;i<channels.Length;i++)if(channels[i])channels[i].Play();}
 void OnDestroy(){if(root)Destroy(root.gameObject);}
}}

