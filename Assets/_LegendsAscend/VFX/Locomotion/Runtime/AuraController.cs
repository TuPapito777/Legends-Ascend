using System;
using UnityEngine;
namespace LegendsAscend.Vfx.Locomotion {
public enum AuraType { Attack, Speed, Defense, Charge, DamageTaken }
[DisallowMultipleComponent] public sealed class AuraController : MonoBehaviour, LegendsAscend.Vfx.Cine.ICineAuraTelemetry {
 public float ReadAuraLevel(AuraType type){int i=(int)type;var s=Get(type);if(!isActiveAndEnabled||!effectsEnabled||slots==null||i<0||i>=slots.Length||s==null||!s.enabled||!slots[i].active)return 0;return Mathf.Clamp01(slots[i].intensity*s.intensity);}
 [Serializable] public sealed class Settings {
  public AuraType type;public GameObject prefab;public Color color=Color.white;
  [Range(0,3)]public float intensity=1;[Min(.05f)]public float duration=1,size=1,speed=1;
  [Range(0,96)]public int amount=40;public bool enabled=true,trails=true;
 }
 public bool DarkAuraOwnsAttack; // DarkAuraStateRelay reads the unchanged slot telemetry.
 public Settings[] settings;
 [HideInInspector] public int generationVersion;
 public LocoVfxSpawner spawner;public Transform body,swordSocket,swordVisual;
 [Min(.1f)]public float characterHeight=1.8f;
 [Range(.25f,2)]public float quality=1;public bool effectsEnabled=true;
 sealed class Slot {
  public Transform root;public ParticleSystem[] particles;public Color[] colors;public float[] speeds,lifetimes;
  public Renderer shell;public bool active;public float intensity;public bool wasActive;
 }
 Renderer[] swordGlows;
 Slot[] slots;float nextSword,damageTime;MaterialPropertyBlock block;
 static readonly int Opacity=Shader.PropertyToID("_Opacity");
 void Awake(){
  block=new MaterialPropertyBlock();
  if(!DarkAuraOwnsAttack&&swordVisual&&spawner&&spawner.profile&&spawner.profile.swordGlow){
   var meshes=swordVisual.GetComponentsInChildren<MeshFilter>(true);swordGlows=new Renderer[meshes.Length];
   for(int i=0;i<meshes.Length;i++){
    if(!meshes[i].sharedMesh)continue;
    var glow=new GameObject("Attack sword glow");glow.transform.SetParent(meshes[i].transform,false);glow.transform.localScale=Vector3.one*1.008f;
    glow.AddComponent<MeshFilter>().sharedMesh=meshes[i].sharedMesh;
    var r=glow.AddComponent<MeshRenderer>();r.sharedMaterial=spawner.profile.swordGlow;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;swordGlows[i]=r;
   }
  }
  slots=new Slot[5];
  for(int i=0;i<slots.Length;i++){
   var s=Get((AuraType)i);var slot=new Slot();slots[i]=slot;if(s==null||!s.prefab||((i==0||i==3)&&DarkAuraOwnsAttack))continue;
   var go=Instantiate(s.prefab,transform,false);slot.root=go.transform;
   slot.particles=go.GetComponentsInChildren<ParticleSystem>(true);
   int n=slot.particles.Length;slot.colors=new Color[n];slot.speeds=new float[n];slot.lifetimes=new float[n];
   for(int j=0;j<n;j++){var ps=slot.particles[j];ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);var m=ps.main;slot.colors[j]=m.startColor.color;slot.speeds[j]=m.startSpeed.constant;slot.lifetimes[j]=m.startLifetime.constant;}
   var shell=go.transform.Find("DefenseShell");if(shell){slot.shell=shell.GetComponent<Renderer>();slot.shell.enabled=false;}
  }
 }
 Settings Get(AuraType type){if(settings!=null)for(int i=0;i<settings.Length;i++)if(settings[i]!=null&&settings[i].type==type)return settings[i];return null;}
 public void SetAura(AuraType type,bool active,float intensity=1){int i=(int)type;if(slots==null||i<0||i>=slots.Length)return;slots[i].active=active;slots[i].intensity=Mathf.Clamp(intensity,0,3);}
 public void SetCharge(float level){level=Mathf.Clamp01(level);SetAura(AuraType.Charge,level>0,level);}
 public void PlayDamage(float strength)=>PlayDamage(strength,body?body.position:transform.position+Vector3.up*characterHeight*.5f);
 public void PlayDamage(float strength,Vector3 point){
  var s=Get(AuraType.DamageTaken);if(!effectsEnabled||!spawner||s==null||!s.enabled||strength<=0)return;
  float f=Mathf.Clamp(strength*s.intensity,.1f,2);damageTime=.18f;SetAura(AuraType.DamageTaken,true,f);
  spawner.Emit(LocoEffect.Damage,point,Vector3.up,Vector3.zero,new Color(1,.035f,.015f,.95f),f,2,.85f*s.size,.16f);
  spawner.Emit(LocoEffect.Damage,point,Vector3.up,Vector3.zero,new Color(1,.16f,.04f,1),f,20,.085f*s.size,.32f);
 }
 void LateUpdate(){
  if(slots==null)return;
  if(damageTime>0){damageTime-=Time.deltaTime;if(damageTime<=0)SetAura(AuraType.DamageTaken,false);}
  for(int i=0;i<slots.Length;i++){
   var slot=slots[i];var s=Get((AuraType)i);if(s==null||slot.particles==null)continue;
   float level=Mathf.Clamp01(slot.intensity);bool active=effectsEnabled&&s.enabled&&slot.active&&slot.intensity*s.intensity>0;
   // World-upright metre envelope: follows Hips position, never inherits bone rotation/scale.
   float scale=characterHeight/1.8f*Mathf.Max(.05f,s.size);
   Vector3 parentScale=transform.lossyScale;
   slot.root.position=body?body.position:transform.position+Vector3.up*characterHeight*.5f;
   slot.root.rotation=Quaternion.identity;
   slot.root.localScale=new Vector3(scale/Mathf.Max(.001f,Mathf.Abs(parentScale.x)),scale/Mathf.Max(.001f,Mathf.Abs(parentScale.y)),scale/Mathf.Max(.001f,Mathf.Abs(parentScale.z)));
   if(slot.shell){slot.shell.enabled=active;block.SetFloat(Opacity,Mathf.Clamp01(slot.intensity*s.intensity)*(.85f+.15f*Mathf.Sin(Time.time*2)));slot.shell.SetPropertyBlock(block);}
   for(int j=0;j<slot.particles.Length;j++){
    var ps=slot.particles[j];if(!ps)continue;var main=ps.main;
    Color c=slot.colors[j]*s.color;c.a*=Mathf.Clamp01(slot.intensity*s.intensity);
    // Low charge remains visible; density, core and brightness grow with level.
    if(i==3)c.a=slot.colors[j].a*s.color.a*Mathf.Lerp(.35f,1,level)*Mathf.Clamp01(s.intensity);
    main.startColor=c;main.startSpeed=slot.speeds[j]*s.speed;main.startLifetime=slot.lifetimes[j]*s.duration/Mathf.Max(.1f,s.speed);
    if(i==3&&ps.name=="Pulse")main.startSize=Mathf.Lerp(.16f,.48f,level)*(1+.15f*Mathf.Sin(Time.time*11));
    var emission=ps.emission;emission.enabled=active;
    emission.rateOverTime=Mathf.Clamp(s.amount*quality*(i==3?Mathf.Lerp(.3f,1.6f,level):slot.intensity),0,96)*(ps.name=="Pulse"?.25f:1);
    var trails=ps.trails;trails.enabled=i==1&&s.trails;trails.ratio=.65f;trails.lifetime=.22f;trails.widthOverTrail=.4f;
    if(active&&!slot.wasActive){ps.Play(false);ps.Emit(i==3?4:6);}else if(!active&&ps.isEmitting)ps.Stop(false,ParticleSystemStopBehavior.StopEmitting);
   }
   slot.wasActive=active;
  }
  if(swordGlows!=null){var a=Get(AuraType.Attack);bool on=effectsEnabled&&slots[0].active&&slots[0].intensity>0&&a!=null&&a.enabled&&a.intensity>0;block.SetFloat(Opacity,on?Mathf.Clamp01(slots[0].intensity*a.intensity):0);foreach(var r in swordGlows)if(r){r.enabled=on;r.SetPropertyBlock(block);}}
  nextSword-=Time.deltaTime;var attack=slots[0];var settingsAttack=Get(AuraType.Attack);
  if(!DarkAuraOwnsAttack&&effectsEnabled&&attack.active&&settingsAttack!=null&&settingsAttack.enabled&&spawner&&swordSocket&&swordSocket.gameObject.activeInHierarchy&&nextSword<=0){
   spawner.Emit(LocoEffect.Energy,swordSocket.position,Vector3.up,Vector3.up*.1f,new Color(.85f,.22f,1,.95f),attack.intensity*settingsAttack.intensity,5,.16f,.28f);nextSword=.045f;
  }
 }
 void OnDisable(){if(swordGlows!=null)foreach(var r in swordGlows)if(r)r.enabled=false;damageTime=0;if(slots!=null)foreach(var slot in slots){slot.active=slot.wasActive=false;if(slot.shell)slot.shell.enabled=false;if(slot.particles!=null)foreach(var ps in slot.particles)if(ps)ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);}}
 void OnDestroy(){if(swordGlows!=null)foreach(var r in swordGlows)if(r)Destroy(r.gameObject);if(slots!=null)foreach(var slot in slots)if(slot.root)Destroy(slot.root.gameObject);}
}}


