using UnityEngine;
using LegendsAscend.Vfx.Ascension;
namespace LegendsAscend.SwordFlash {
[DefaultExecutionOrder(12700)]
public sealed class SwordFlashEnhancedVfx : MonoBehaviour {
 public SwordFlashAbility Ability; public SwordFlashSequence Sequence; public SwordFlashSettings Settings;
 public LegendsAscend.SkillV.SkillVVfx Sources; public SwordFlashVfx Original;
 MaterialPropertyBlock block;
 LineRenderer[] arcs; Material slash,smokeMaterial; ParticleSystem smoke; Light flash;
 const int ArcCount=40, StarCount=8;
 readonly float[] ages=new float[ArcCount]; int cursor;
 readonly float[] arcWidth=new float[ArcCount];   // width each cut was born with (thins out as it fades)
 LineRenderer[] stars; readonly float[] starAge=new float[StarCount]; int starCursor;
 ParticleSystem mist, glitter; Material mistMaterial, glitterMaterial; float domeClock; uint rnd=0x9E3779B9u;
 float R(){rnd^=rnd<<13;rnd^=rnd>>17;rnd^=rnd<<5;return (rnd&0xffffff)/16777216f;}
 Vector3 lastBlade,velocity; float tail,clock,pulse; bool active;
 AscensionContext context; AscensionVfxProfile profile; AscensionLayer[] layers; AscensionGroundLayer ground;
 void Awake(){
  block=new MaterialPropertyBlock();
  if(!Ability||!Sequence||!Settings||!Sources||!Sources.MaterialSource){enabled=false;return;}
  slash=new Material(Sources.SlashMaterial);slash.SetColor("_Halo",Settings.Halo);slash.SetColor("_Core",Settings.Core);
  slash.SetFloat("_Intensity",Settings.ArcIntensity);
  arcs=new LineRenderer[ArcCount];
  for(int i=0;i<ArcCount;i++){
   var l=new GameObject("C trayectoria "+i).AddComponent<LineRenderer>();l.transform.SetParent(transform,false);
   l.sharedMaterial=slash;l.positionCount=40;l.useWorldSpace=true;l.widthMultiplier=Settings.ArcWidth;
   l.textureMode=LineTextureMode.Stretch;l.enabled=false;arcs[i]=l;ages[i]=99;
   // crescent (reference 'c mejorada'): thick in the middle, sharp at both tips
   if(Settings.CrescentCuts)l.widthCurve=new AnimationCurve(new Keyframe(0,.04f),new Keyframe(.5f,1f),new Keyframe(1,.04f));
  }
  stars=new LineRenderer[StarCount];
  for(int i=0;i<StarCount;i++){var l=new GameObject("C estrella "+i).AddComponent<LineRenderer>();l.transform.SetParent(transform,false);
   l.sharedMaterial=slash;l.positionCount=2;l.useWorldSpace=true;l.textureMode=LineTextureMode.Stretch;l.enabled=false;stars[i]=l;starAge[i]=99;}
  // Luminous purple mist at the base of the dome (reference) and glitter when it dissolves.
  mistMaterial=new Material(Shader.Find("LegendsAscend/Ascension/Energy Particle"));mistMaterial.SetFloat("_Shape",1);mistMaterial.SetFloat("_EdgeGlow",0);mistMaterial.SetFloat("_Occlude",.05f);mistMaterial.SetFloat("_Intensity",1.6f);
  mist=MakeSystem("C niebla luminosa",mistMaterial,160);
  glitterMaterial=new Material(Shader.Find("LegendsAscend/Ascension/Energy Particle"));glitterMaterial.SetFloat("_Shape",2);glitterMaterial.SetFloat("_Intensity",4f);
  glitter=MakeSystem("C destellos finales",glitterMaterial,120);
  smokeMaterial=new Material(Shader.Find("LegendsAscend/Ascension/Energy Particle"));
  smokeMaterial.SetFloat("_Shape",1);smokeMaterial.SetFloat("_EdgeGlow",Settings.DarkFogEdgeGlow);smokeMaterial.SetFloat("_Occlude",.35f);smokeMaterial.SetFloat("_Intensity",1.2f);
  smoke=new GameObject("C humo reutilizado").AddComponent<ParticleSystem>();smoke.transform.SetParent(transform,false);
  var main=smoke.main;main.loop=false;main.playOnAwake=false;main.maxParticles=220;main.simulationSpace=ParticleSystemSimulationSpace.World;
  var emission=smoke.emission;emission.enabled=false;var shape=smoke.shape;shape.enabled=false;
  smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial=smokeMaterial;
  var fade=smoke.colorOverLifetime;fade.enabled=true;
  var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.12f),new GradientAlphaKey(0,1)});fade.color=gradient;
  flash=new GameObject("C luz de impacto").AddComponent<Light>();flash.transform.SetParent(transform,false);flash.type=LightType.Point;flash.color=new Color(.65f,.16f,1);flash.range=Settings.LightRange;flash.enabled=false;
  profile=Instantiate(Sources.Ability.Settings.EffectsProfile);profile.ExplosionShockwaveRadius=Settings.ShockwaveRadius;profile.ShockwaveRadius=1.2f;profile.ShockwaveTimes=new float[0];profile.FlashAt=-10;profile.ExplosionAt=-10;
  var root=new GameObject("C capas Ascension").transform;
  context=new AscensionContext{Profile=profile,Player=transform,Root=root,Body=Sources.Body,Camera=Sources.TargetCamera?Sources.TargetCamera:Camera.main};
  context.InitBody();context.UpdateAnchors();
  var m=Sources.MaterialSource;
  ground=new AscensionGroundLayer(m.GroundMaterial,m.RingMaterial,m.DomeMaterial,null);
  ground.DomesEnabled=false;
  layers=new AscensionLayer[]{new AscensionCameraLayer(),ground,new AscensionParticleLayer(m.StreakMaterial,m.MistMaterial,m.SparkMaterial),new AscensionLightingLayer(),new AscensionLightningLayer(m.BoltMaterial,m.DarkBoltMaterial),new AscensionImpactFrameLayer(m.ImpactFramePrefab)};
  foreach(var l in layers)l.Init(context);
 }
 ParticleSystem MakeSystem(string name,Material mat,int max){
  var ps=new GameObject(name).AddComponent<ParticleSystem>();ps.transform.SetParent(transform,false);ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
  var m=ps.main;m.loop=false;m.playOnAwake=false;m.maxParticles=max;m.simulationSpace=ParticleSystemSimulationSpace.World;
  var e=ps.emission;e.enabled=false;var sh=ps.shape;sh.enabled=false;ps.GetComponent<ParticleSystemRenderer>().sharedMaterial=mat;
  var c=ps.colorOverLifetime;c.enabled=true;var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.2f),new GradientAlphaKey(0,1)});c.color=g;
  return ps;}
 // Centre of the fight: between the player and the enemies he is hitting, at chest height.
 Vector3 DomeCenter(){var c=transform.position+Vector3.up*.9f;var t=Ability.Target;if(t!=null&&t.DamageRoot)c=Vector3.Lerp(c,t.DamageRoot.position+Vector3.up*.9f,.5f);return c;}
 // One curved blade arc on a random great circle of the dome around the fight (reference 'c mejorada').
 void SpawnDomeArc(){
  int slot=cursor++%arcs.Length;var l=arcs[slot];ages[slot]=0;l.enabled=true;
  Vector3 n=Random.onUnitSphere;Vector3 x=Vector3.Cross(n,Vector3.up);if(x.sqrMagnitude<.01f)x=Vector3.right;x.Normalize();Vector3 y=Vector3.Cross(n,x);
  float r=Settings.DomeRadius*Mathf.Lerp(.8f,1.12f,R()),a0=R()*6.283f,span=Mathf.Lerp(Settings.DomeArcSpan.x,Settings.DomeArcSpan.y,R());
  var c=DomeCenter();for(int j=0;j<40;j++){float a=a0+span*j/39f;l.SetPosition(j,c+r*(x*Mathf.Cos(a)+y*Mathf.Sin(a)));}
  l.widthMultiplier=arcWidth[slot]=Settings.DomeArcWidth*Mathf.Lerp(.6f,1.5f,R());
 }
 // White-hot star flash on the enemy (cross of two short cuts).
 void Star(Vector3 p){
  for(int k=0;k<2;k++){int i=starCursor++%stars.Length;var l=stars[i];starAge[i]=0;l.enabled=true;
   var cam=Camera.main?Camera.main.transform:transform;Vector3 d=(k==0?cam.right:cam.up)*Settings.StarSize*(k==0?1f:.6f);
   l.SetPosition(0,p-d);l.SetPosition(1,p+d);l.widthMultiplier=Settings.StarSize*.22f;}
 }
 void OnEnable(){if(block==null)block=new MaterialPropertyBlock();if(Ability){Ability.PhantomStarted+=Vanish;Ability.PhantomEnded+=Glitter;Ability.HitImpact+=Hit;Ability.ComboFinished+=End;}if(Sequence)Sequence.FinalImpact+=Final;}
 void End(){tail=Settings.Tail;}
 float vanishAt=-1,finalAt=-1,starClock,dollyBack;
 void Vanish(){active=true;tail=Settings.Tail;vanishAt=clock;pulse=1.5f;for(int k=0;k<5;k++)SpawnDomeArc();
  if(Original&&Original.CameraImpulse)Original.CameraImpulse.Kick(Settings.FinalKick);}
 void Glitter(){var c=DomeCenter();for(int i=0;i<Settings.GlitterCount;i++){var d=Random.onUnitSphere;
  glitter.Emit(new ParticleSystem.EmitParams{position=c+d*Settings.DomeRadius*Mathf.Lerp(.6f,1.05f,R()),velocity=d*.4f+Vector3.down*.2f,startColor=new Color(.85f,.55f,1f,1),startSize=.06f,startLifetime=Mathf.Lerp(.3f,.7f,R())},1);}}
 void Hit(int hit,Vector3 point,Vector3 forward,int landed){
  active=true;tail=Settings.Tail;for(int k=0;k<3;k++)SpawnDomeArc();Puff(transform.position,forward);Puff(point,forward);Star(point+Random.insideUnitSphere*.25f);
  if(landed>0){pulse=1;flash.transform.position=point;if(Original&&Original.CameraImpulse)Original.CameraImpulse.Kick(Settings.CameraKick);}
 }
 void Final(){
  if(Ability&&Ability.State==SwordFlashAbility.Phase.Thunder)return;   // the revamped C has its own impact (RefThunderFx)
  active=true;tail=Settings.Tail;pulse=2;context.UpdateAnchors();ground.Trigger(true);
  Vector3 p=transform.position+transform.forward;Puff(p,Vector3.up);
  // finisher: dark impact frame + a burst of crescent cuts around the fight + stars and glitter (reference ending)
  finalAt=clock;for(int k=0;k<Settings.FinalCuts;k++)SpawnDomeArc();
  Star(p+Vector3.up*.9f);Star(DomeCenter()+Random.insideUnitSphere*.4f);Glitter();
  if(Original&&Original.CameraImpulse)Original.CameraImpulse.Kick(Settings.FinalKick);
  if(Original&&Original.ImpactFrames)Original.ImpactFrames.Play(p,.045f,.4f);
 }
 void Puff(Vector3 p,Vector3 direction){
  for(int i=0;i<10;i++){
   float a=i*Mathf.PI*.2f;Vector3 radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
   var e=new ParticleSystem.EmitParams{position=p+radial*.65f+Vector3.up*.25f,velocity=radial*.7f+direction*.4f+Vector3.up*.3f,
    startColor=new Color(.35f,.025f,.65f,Settings.SmokeOpacity),startSize=Settings.SmokeSize,startLifetime=Settings.SmokeLife};
   smoke.Emit(e,1);
  }
 }
 void SpawnArc(Vector3 point,Vector3 forward,int hit){
  int slot=cursor++%arcs.Length;var l=arcs[slot];ages[slot]=0;l.enabled=true;arcWidth[slot]=l.widthMultiplier;
  Vector3 center=Vector3.Lerp(transform.position+Vector3.up,point,.4f);
  Vector3 blade=Ability.Invocation.Weapon.transform.position;
  Vector3 radial=blade-center;if(radial.sqrMagnitude<.05f)radial=transform.right;
  Vector3 normal=Vector3.Cross(radial,velocity);
  if(normal.sqrMagnitude<.001f)normal=transform.forward;
  normal.Normalize();Vector3 x=radial.normalized,y=Vector3.Cross(normal,x).normalized;
  for(int j=0;j<40;j++){float a=Mathf.Lerp(-2.4f,.8f,j/39f);l.SetPosition(j,center+Settings.ArcRadius*(x*Mathf.Cos(a)+y*Mathf.Sin(a)));}
 }
 void LateUpdate(){
  if(arcs==null)return;
  var weapon=Ability.Invocation.Weapon;
  if(weapon){Vector3 p=weapon.transform.TransformPoint(Vector3.up*.6f);velocity=Vector3.Lerp(velocity,(p-lastBlade)/Mathf.Max(.001f,Time.deltaTime),.7f);lastBlade=p;}
  float dt=Time.deltaTime;
  for(int i=0;i<arcs.Length;i++){ages[i]+=dt;float k=ages[i]/Mathf.Max(.01f,Settings.DomeArcLife);arcs[i].enabled=k<1;
   // cut: the blade sweeps the arc with a sharp ease-out (fast start, brakes at the end), then the trace stays
   // bright an instant and fades while it thins out (reads as a slash, not a ring that pops in)
   if(k<1){float s=Mathf.Clamp01(k/Mathf.Max(.01f,Settings.ArcSweepFraction));float head=1f-(1f-s)*(1f-s)*(1f-s);
    float after=Mathf.Clamp01((k-Settings.ArcSweepFraction)/Mathf.Max(.01f,1f-Settings.ArcSweepFraction));
    if(arcWidth[i]>0f)arcs[i].widthMultiplier=arcWidth[i]*(1f-Settings.ArcTaper*after*after);
    var b=block;b.Clear();b.SetFloat("_Fade",1f-after*after);b.SetFloat("_Head",head);arcs[i].SetPropertyBlock(b);}}
  for(int i=0;i<stars.Length;i++){starAge[i]+=dt;float k=starAge[i]/Mathf.Max(.01f,Settings.StarLife);stars[i].enabled=k<1;
   if(k<1){block.Clear();block.SetFloat("_Fade",1-k);block.SetFloat("_Head",1);block.SetFloat("_Intensity",Settings.ArcIntensity*2.5f);stars[i].SetPropertyBlock(block);}}
  if(!active){AscensionCameraLayer.ReturnAll(layers,dt);return;}   // the camera keeps easing home after the effect
  bool combo=Ability.PhantomActive;
  if(combo){starClock+=dt*Settings.StarsPerSecond;var tg=Ability.Target;
   while(starClock>=1){starClock-=1;if(tg!=null&&tg.DamageRoot)Star(tg.DamageRoot.position+Vector3.up*Mathf.Lerp(.5f,1.3f,R())+Random.insideUnitSphere*.3f);pulse=Mathf.Max(pulse,.8f);}}
  if(combo){domeClock+=dt*Settings.DomeArcsPerSecond;while(domeClock>=1){domeClock-=1;SpawnDomeArc();}
   int fogN=Mathf.RoundToInt(Settings.DarkFogRate*dt+R());var fc=DomeCenter();
   for(int i=0;i<fogN;i++){float a=R()*6.283f;var d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
    smoke.Emit(new ParticleSystem.EmitParams{position=new Vector3(fc.x,transform.position.y+.12f,fc.z)+d*Settings.DomeRadius*Mathf.Lerp(.2f,1.3f,R()),velocity=d*.3f+Vector3.up*.03f,
     startColor=new Color(.55f,.12f,1f,Settings.DarkFogOpacity),startSize=Settings.DarkFogSize*Mathf.Lerp(.7f,1.3f,R()),startLifetime=Mathf.Lerp(.8f,1.4f,R()),rotation=R()*360f},1);}
   int m=Mathf.RoundToInt(Settings.GlowMistRate*dt+R());var c=DomeCenter();
   for(int i=0;i<m;i++){float a=R()*6.283f,rr=Settings.DomeRadius*Mathf.Sqrt(R())*1.1f;
    mist.Emit(new ParticleSystem.EmitParams{position=new Vector3(c.x+Mathf.Cos(a)*rr,transform.position.y+.15f,c.z+Mathf.Sin(a)*rr),velocity=new Vector3(Mathf.Cos(a),.2f,Mathf.Sin(a))*.35f,
     startColor=new Color(.7f,.25f,1f,Settings.GlowMistOpacity),startSize=Settings.SmokeSize*1.6f,startLifetime=.9f},1);}
  }
  float prev=clock;clock+=dt;tail-=dt;pulse=Mathf.MoveTowards(pulse,0,dt*12);
  if(Ability.PhantomActive){flash.enabled=true;flash.transform.position=DomeCenter();flash.range=Settings.AreaLightRange;
   flash.intensity=Settings.AreaLight*(.85f+.5f*pulse+.15f*Mathf.Sin(clock*40f));}
  else{flash.enabled=pulse>.01f;flash.range=Settings.LightRange;flash.intensity=Settings.ImpactLight*pulse;}
  context.UpdateAnchors();
  float keep=Ability.State==SwordFlashAbility.Phase.Combo?1:Mathf.Clamp01(tail/Mathf.Max(.01f,Settings.Tail));
  // Camera: sudden pull-back when he vanishes, eased back when he reappears for the final strike.
  float since=vanishAt<0?-1:clock-vanishAt, snap=since<0?0:1-Mathf.Pow(1-Mathf.Clamp01(since/Settings.PhantomDollySnap),3);
  if(!Ability.PhantomActive&&since>=0){dollyBack=Mathf.MoveTowards(dollyBack,0,dt/Mathf.Max(.05f,Settings.PhantomDollyReturn));}else dollyBack=snap;
  var f=new AscensionFrame{Dolly=Settings.PhantomDolly*dollyBack,Shake=Ability.PhantomActive?.25f+pulse*.3f:0f,DarkImpact=(since>=0&&since<Settings.VanishImpactSeconds)||(finalAt>=0&&clock>=finalAt&&clock-finalAt<Settings.FinalImpactFrame)?1:0,Time=clock,Darkness=(Ability.PhantomActive?Settings.PhantomDarkness:Settings.Darkness)*keep,Exposure=profile.ClimaxExposure*(Ability.PhantomActive?Settings.PhantomDarkness:Settings.Darkness)*keep,LightPower=pulse*.35f,Lightning=pulse*.3f,Bloom=.3f*pulse,GroundGlow=(Ability.PhantomActive?Settings.GroundGlow:0f)+pulse*.15f,Streams=Ability.PhantomActive?Settings.RisingEnergy:0f};
  foreach(var l in layers)l.Apply(f,prev,dt);
  if(keep<=0)Clear(true);
 }
 void Clear(bool keepCamera=false){active=false;pulse=0;if(flash)flash.enabled=false;if(smoke)smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
  if(layers!=null)foreach(var l in layers)if(!keepCamera||!(l is AscensionCameraLayer))l.Clear();if(arcs!=null)foreach(var a in arcs)if(a)a.enabled=false;if(stars!=null)foreach(var a in stars)if(a)a.enabled=false;
  if(mist)mist.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);domeClock=0;}
 void OnDisable(){if(Ability){Ability.PhantomStarted-=Vanish;Ability.PhantomEnded-=Glitter;Ability.HitImpact-=Hit;Ability.ComboFinished-=End;}if(Sequence)Sequence.FinalImpact-=Final;Clear();}
 void OnDestroy(){if(layers!=null)foreach(var l in layers)l.Dispose();if(context!=null&&context.Root)Destroy(context.Root.gameObject);
  if(arcs!=null)foreach(var a in arcs)if(a)Destroy(a.gameObject);if(smoke)Destroy(smoke.gameObject);if(flash)Destroy(flash.gameObject);
  if(profile)Destroy(profile);if(slash)Destroy(slash);if(smokeMaterial)Destroy(smokeMaterial);
  if(stars!=null)foreach(var a in stars)if(a)Destroy(a.gameObject);if(mist)Destroy(mist.gameObject);if(glitter)Destroy(glitter.gameObject);
  if(mistMaterial)Destroy(mistMaterial);if(glitterMaterial)Destroy(glitterMaterial);}
}
}
