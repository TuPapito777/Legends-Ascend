using UnityEngine;
using LegendsAscend.Vfx;
using LegendsAscend.Vfx.Locomotion;
using LegendsAscend.SwordThrow.Vfx;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Vfx.ReferenceEfectos;
namespace LegendsAscend.Combat {
// Instancias y arrays se crean una vez; los impactos solo alquilan plazas existentes.
public sealed class CombatImpactPool:MonoBehaviour {
[UnityEngine.Tooltip("Apaga solo la luz propia de este efecto (la coordina AttackLightingPresenter). El resto del efecto no cambia.")] public bool SuppressAttackLight;
public CombatImpactSettings Settings;public VfxService Service;public LocoVfxSpawner Particles;public ImpactFrameService Frames;public ZCameraImpulse CameraImpulse;
sealed class Burst {public LineRenderer[] Bolts;public LineRenderer Wave;public Vector3[,] Shape;public float Until,Duration,WaveAge=-1;public Transform Follow;public Vector3 Offset,Point,Normal;public bool Active,Neutral;public Color Tint;public MaterialPropertyBlock Block=new MaterialPropertyBlock();}
sealed class Rock {public Transform Transform;public Vector3 Velocity;public float Until,Life=1,Size=.1f;public bool Active;}
Burst[] bursts;Rock[] rocks;Mesh mesh;Light lamp;float lightUntil,lightPeak;
Transform lightReceiver;
public int HitEvents {get;private set;}public int CriticalEvents {get;private set;}public int GroundEvents {get;private set;}public int Dropped {get;private set;}
public int Active {get;private set;}public int Peak {get;private set;}
void Awake(){
 if(!Settings || !Settings.BoltMaterial){enabled=false;return;}
 bursts=new Burst[Mathf.Clamp(Settings.Slots,1,12)];
 for(int s=0;s<bursts.Length;s++){
 var b=new Burst{Bolts=new LineRenderer[6],Shape=new Vector3[6,7]};bursts[s]=b;
 for(int i=0;i<6;i++)b.Bolts[i]=Line("Impact bolt",7,Settings.BoltMaterial);
 b.Wave=Line("Pressure wave",40,Settings.BoltMaterial);b.Wave.loop=true;
 }
 mesh=LegendsAscend.Vfx.Cine.CineGeometry.Rock();rocks=new Rock[Mathf.Clamp(Settings.Rocks,4,24)];
 for(int i=0;i<rocks.Length;i++){var go=new GameObject("Impact rock (reused)");go.transform.SetParent(transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=Settings.RockMaterial;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;go.SetActive(false);rocks[i]=new Rock{Transform=go.transform};}
 lamp=new GameObject("Impact light (reused)").AddComponent<Light>();lamp.transform.SetParent(transform,false);lamp.color=new Color(.55f,.1f,1);lamp.range=3;lamp.shadows=LightShadows.None;lamp.enabled=false;
}
LineRenderer Line(string n,int count,Material m){var go=new GameObject(n);go.transform.SetParent(transform,false);var r=go.AddComponent<LineRenderer>();r.sharedMaterial=m;r.positionCount=count;r.useWorldSpace=true;r.widthMultiplier=.025f;r.numCapVertices=2;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;return r;}
Burst Rent(){
 if(bursts==null)return null;
 foreach(var b in bursts)if(!b.Active){b.Active=true;b.Neutral=false;b.Tint=Settings.Violet;b.WaveAge=-1;b.Follow=null;return b;}Dropped++;return null;
}
void Flash(Vector3 p,bool critical,Transform receiver=null){if(!lamp)return;lamp.color=Settings.Violet;lightReceiver=receiver;lamp.transform.position=p;lightUntil=Time.time+(critical?.16f:.08f);lightPeak=critical?10:3;lamp.enabled=true;}
public VfxHandle Hit(DamageReport report,Transform victim,uint particleGroup=0){
 if(LegendsAscend.Combat.Powers.Dragon.DragonBasicCombo.IsDragonHit(report.Request.AttackName))return default;
 if(!isActiveAndEnabled || !report.Applied)return default;HitEvents++;bool critical=report.Request.IsCritical;if(critical)CriticalEvents++;
 bool basic=report.Request.AttackName!=null && report.Request.AttackName.StartsWith("Sword.Basic",System.StringComparison.Ordinal);
 using var palette = LegendsAscend.Combat.Basics.BasicSwordPresentation.Scope(basic);
 if(basic && report.Request.Source){var combo=report.Request.Source.GetComponent<SwordComboAttack>();
  if(combo && int.TryParse(report.Request.AttackName.Substring("Sword.Basic".Length),out int blow))combo.NotifyBasicImpact(blow);}
 if(basic){   // 03-12 combo feel: purple contact flare (RefFx library palette), sparks and a short light
  RefFx.Flare(report.Request.Point,critical?.9f:.6f,.12f,critical?1.2f:.85f);
  RefFx.Glow(report.Request.Point,.2f,critical?1.1f:.75f,.14f,.8f);
  RefFx.Sparks(report.Request.Point,critical?14:8,2.5f,6f,.2f,Vector3.up,.8f,.03f);
  RefFx.Flash(report.Request.Point,critical?3f:1.6f,3f,.1f);}
 if(basic && CameraImpulse)CameraImpulse.Kick(critical?.025f:.009f);
 var point=report.Request.Point;var b=Rent();
 if(b!=null){
 b.Neutral=basic;b.Tint=basic?LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray:Settings.Violet;
 b.Duration=critical?Settings.CriticalSeconds:Settings.NormalSeconds;b.Until=Time.time+b.Duration;b.Point=point;b.Follow=victim;b.Offset=victim.InverseTransformPoint(point);b.Normal=Vector3.up;
 int count=critical?6:3;
 for(int i=0;i<6;i++){b.Bolts[i].enabled=i<count;
 Vector3 axis=Random.onUnitSphere*(critical?.75f:.4f);
 for(int k=0;k<7;k++)b.Shape[i,k]=axis*((float)k/6-.5f)+Random.insideUnitSphere*.1f;}
 if(critical){b.WaveAge=0;b.Wave.enabled=true;}Draw(b,0);
 }
 var effect=Service?Service.Play(critical?Settings.Critical:Settings.Normal,point,Quaternion.identity,null,critical?1.1f:.65f,critical?1:.55f,colorOverride:basic?(Color?)LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray:null):default;
 if(Particles)Particles.Emit(LocoEffect.Damage,point,Vector3.up,Vector3.zero,basic?LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray:Settings.Violet,1,critical?12:4,critical?.18f:.1f,.25f,particleGroup);
 if(critical){if(Frames)Frames.Play(point,.055f,.65f);if(CameraImpulse)CameraImpulse.Kick(.025f);}
 Flash(point,critical,victim);if(lamp)lamp.color=basic?LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray:Settings.Violet;
 return effect;
}
public void Ground(Vector3 point,Vector3 normal){
 if(!isActiveAndEnabled)return;GroundEvents++;
 if(Service)Service.Play(Settings.Wave,point,Quaternion.FromToRotation(Vector3.up,normal),null,1,.65f,.4f);
 var b=Rent();if(b!=null){b.Duration=.4f;b.Until=Time.time+.4f;b.WaveAge=0;b.Point=point+normal*.025f;b.Normal=normal;foreach(var line in b.Bolts)line.enabled=false;b.Wave.enabled=true;Draw(b,0);}
 Vector3 a=Vector3.Cross(normal,Mathf.Abs(normal.y)>.9f?Vector3.right:Vector3.up).normalized,c=Vector3.Cross(normal,a);
 for(int i=0;i<16;i++){var d=a*Mathf.Cos(i*Mathf.PI/8)+c*Mathf.Sin(i*Mathf.PI/8);
 if(Particles){Particles.Emit(LocoEffect.Dust,point+normal*.025f,normal,d*2.8f,new Color(.55f,.5f,.47f,.55f),1,2,.22f,.65f);Particles.Emit(LocoEffect.Energy,point,normal,d*2+normal*.7f,Settings.Violet,1,1,.07f,.35f);}}
 if(rocks!=null)foreach(var r in rocks)if(!r.Active){r.Active=true;r.Life=Random.Range(.75f,1.05f);r.Until=Time.time+r.Life;r.Transform.position=point+normal*.08f;r.Size=Random.Range(.05f,.12f);r.Transform.localScale=Vector3.one*r.Size;r.Velocity=normal*Random.Range(2,4)+Vector3.ProjectOnPlane(Random.insideUnitSphere,normal)*3;r.Transform.gameObject.SetActive(true);}
 if(CameraImpulse)CameraImpulse.Kick(.02f);
}
public void Wall(Vector3 point,Vector3 normal){
 if(!isActiveAndEnabled)return;WallEvents++;
 Ground(point,normal);
 using(RefFx.Tint(new Color(1.2f,.16f,2.1f,1f),new Color(.3f,.025f,.65f,1f))){
  Vector3 p=point+normal*.045f;
  RefFx.Ring(p,normal,.12f,1.2f,.24f,true,1.1f,true);
  RefFx.Flare(p,.85f,.1f,1f);
  RefFx.Sparks(p,12,2f,5f,.2f,normal,.7f,.035f);
  RefFx.Smoke(p,5,.3f,.45f,normal*.6f,.3f);
  RefFx.ForceWave(p,Quaternion.FromToRotation(Vector3.forward,normal),.15f,.95f,.22f,normal*.12f,.65f);
 }
 if(Particles)for(int i=0;i<10;i++)Particles.Emit(LocoEffect.Energy,point,normal,(normal*1.5f+Random.insideUnitSphere*2.5f),Settings.Violet,1,1,.08f,.3f);
 Flash(point,true);
 if(Frames)Frames.Play(point,.05f,.6f);
 if(CameraImpulse)CameraImpulse.Kick(.035f);
}
public void WallWind(Vector3 point,Vector3 normal,Transform receiver,uint damageParticleGroup){
 if(!isActiveAndEnabled)return;
 WallEvents++;
 // El golpe puede haber dejado brillo en el cuerpo hasta el siguiente cuadro del choque.
 if(bursts!=null)foreach(var burst in bursts)
  if(burst.Active && burst.Follow==receiver)ReturnBurst(burst);
 if(lamp && lightReceiver==receiver){lightUntil=0f;lamp.enabled=false;}
 if(!Particles)return;
 Particles.ClearGroup(LocoEffect.Damage,damageParticleGroup);
 Vector3 side=Vector3.Cross(Vector3.up,normal).normalized;
 Vector3 up=Vector3.Cross(normal,side);
 Vector3 origin=point+normal*.09f;
 for(int i=0;i<10;i++){
  float angle=(i+Random.Range(-.25f,.25f))*Mathf.PI*.2f;
  Vector3 spread=side*Mathf.Cos(angle)+up*(Mathf.Sin(angle)*.7f);
  float gray=Random.Range(.78f,1f);
  Particles.Emit(LocoEffect.Air,origin+spread*.14f,normal,spread*Random.Range(2.4f,4.2f)+normal*.8f,
   new Color(gray,gray,gray,.7f),1,1,Random.Range(.075f,.115f),Random.Range(.15f,.23f));
 }
}
public int WallEvents {get;private set;}
void ReturnBurst(Burst burst){
 burst.Active=false;
 burst.Follow=null;
 foreach(var line in burst.Bolts)line.enabled=false;
 burst.Wave.enabled=false;
}
void Update(){
 if(bursts==null)return;Active=0;
 foreach(var b in bursts){if(!b.Active)continue;if(Time.time>=b.Until){ReturnBurst(b);continue;}Active++;
 float u=1-(b.Until-Time.time)/b.Duration;if(b.WaveAge>=0)b.WaveAge+=Time.deltaTime;Draw(b,u);
 }
 Peak=Mathf.Max(Peak,Active);
 if(rocks!=null)foreach(var r in rocks)if(r.Active){if(Time.time>=r.Until){r.Active=false;r.Transform.gameObject.SetActive(false);continue;}
 r.Velocity+=Physics.gravity*Time.deltaTime;Vector3 delta=r.Velocity*Time.deltaTime;RaycastHit h;
 if(delta.sqrMagnitude>0 && Physics.SphereCast(r.Transform.position,.025f,delta.normalized,out h,delta.magnitude,~0,QueryTriggerInteraction.Ignore)){r.Transform.position=h.point+h.normal*.035f;r.Velocity=Vector3.Reflect(r.Velocity,h.normal)*.25f;}
 else r.Transform.position+=delta;r.Transform.Rotate(80*Time.deltaTime,120*Time.deltaTime,30*Time.deltaTime);
 float left=(r.Until-Time.time)/Mathf.Max(.01f,r.Life);r.Transform.localScale=Vector3.one*(r.Size*Mathf.Clamp01(left/.4f));}   // se encogen el último 40 % en vez de desaparecer de golpe
 if(lamp){lamp.enabled=Time.time<lightUntil;lamp.intensity=SuppressAttackLight?0f:lightPeak*Mathf.Clamp01((lightUntil-Time.time)/.16f);}
}
void Draw(Burst b,float u){
var tint=b.Block;tint.Clear();if(b.Neutral){tint.SetColor("_Tint",b.Tint);tint.SetColor("_CoreColor",b.Tint);tint.SetColor("_Core",b.Tint);}foreach(var line in b.Bolts)line.SetPropertyBlock(tint);b.Wave.SetPropertyBlock(tint);
Vector3 point=b.Follow?b.Follow.TransformPoint(b.Offset):b.Point;
 foreach(var line in b.Bolts)if(line.enabled){int i=System.Array.IndexOf(b.Bolts,line);line.widthMultiplier=.035f*(1-u);line.startColor=line.endColor=b.Tint;for(int k=0;k<7;k++)line.SetPosition(k,point+b.Shape[i,k]);}
 if(b.WaveAge>=0){float radius=Mathf.Lerp(.12f,Settings.WaveRadius,Mathf.Clamp01(b.WaveAge/.35f));Vector3 a=Vector3.Cross(b.Normal,Mathf.Abs(b.Normal.y)>.9f?Vector3.right:Vector3.up).normalized,c=Vector3.Cross(b.Normal,a);
 b.Wave.widthMultiplier=.07f*(1-u);b.Wave.startColor=b.Wave.endColor=b.Tint;
 for(int k=0;k<40;k++)b.Wave.SetPosition(k,b.Point+(a*Mathf.Cos(k*Mathf.PI/20)+c*Mathf.Sin(k*Mathf.PI/20))*radius);}
}
void OnDisable(){if(bursts!=null)foreach(var b in bursts){b.Active=false;foreach(var l in b.Bolts)if(l)l.enabled=false;if(b.Wave)b.Wave.enabled=false;}if(rocks!=null)foreach(var r in rocks)if(r.Transform){r.Active=false;r.Transform.gameObject.SetActive(false);}if(lamp)lamp.enabled=false;Active=0;}
void OnDestroy(){if(mesh)Destroy(mesh);}
}
}
