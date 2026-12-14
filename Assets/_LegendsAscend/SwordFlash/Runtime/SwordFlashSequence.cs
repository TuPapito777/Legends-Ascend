using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Experimental.Animations;
using LegendsAscend.Enemies;
namespace LegendsAscend.SwordFlash {
[DefaultExecutionOrder(11000)]
public sealed class SwordFlashSequence : MonoBehaviour {
 public enum ReactionMode { Basic, Electrocuted }
 public ReactionMode Reaction;
 public SwordFlashAbility Ability;
 public SwordFlashSettings Settings;
 public bool Finishing {get;private set;}
 public float FinalTime {get;private set;}
 public event System.Action FinalImpact;
 readonly List<EnemyElectrocution> victims=new List<EnemyElectrocution>();
 PlayableGraph graph; AnimationClipPlayable clip; AnimationPlayableOutput output;
 bool begun, hit, motorWas, comboWas, poserWas;
 MonoBehaviour poser;
 Transform[] bones; Vector3[] previousPos, entryPos; Quaternion[] previousRot, entryRot; Transform hips; Vector3 hipAnchor; int seen; float blendAge;
 void Awake(){
  if(!Ability||!Settings||!Settings.FinalClip){enabled=false;return;}
  graph=PlayableGraph.Create("C final overlay");clip=AnimationClipPlayable.Create(graph,Settings.FinalClip);
  clip.SetSpeed(0);clip.SetApplyFootIK(false);
  output=AnimationPlayableOutput.Create(graph,"C final",Ability.Combo.Animator); output.SetSourcePlayable(clip);
  output.SetSortingOrder(15); output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);output.SetWeight(0);
  bones=Ability.Combo.Animator.GetComponentsInChildren<Transform>(); previousPos=new Vector3[bones.Length];entryPos=new Vector3[bones.Length];previousRot=new Quaternion[bones.Length];entryRot=new Quaternion[bones.Length];
  for(int i=0;i<bones.Length;i++){previousPos[i]=bones[i].localPosition;previousRot[i]=bones[i].localRotation;if(bones[i].name=="Hips")hips=bones[i];}
  poser=Ability.ThrowAbility ? Ability.ThrowAbility.ArmPoser : null;
 }
 void OnEnable(){if(Ability)Ability.DashStarted+=StartSequence;}
 public void StartSequence(){begun=false;hit=false;hitStop=0f;ReleaseVictims();}
 public void Hold(Transform target,bool force=false){
  if((!force&&Reaction!=ReactionMode.Electrocuted)||!target)return;
  var cc=target.GetComponent<EnemyElectrocution>();
  if(cc&&!victims.Contains(cc)&&cc.Begin(this,transform))victims.Add(cc);
 }
 public bool TickFinal(){
  if(!enabled||!Settings.FinalClip)return false;
  if(!begun){
   KillFade();   // a new final never starts on top of the previous fade
   begun=true;Finishing=true;if(hips)hipAnchor=Ability.transform.InverseTransformPoint(hips.position);FinalTime=Settings.FinalStart;hit=false;
   motorWas=Ability.Locomotion.enabled; Ability.Locomotion.enabled=false;
   comboWas=Ability.Combo.enabled;Ability.Combo.enabled=false;
   poserWas=poser&&poser.enabled;if(poser)poser.enabled=false;
   clip.SetTime(FinalTime);graph.Play();
  }
  return Finishing;
 }
 float hitStop;
 // exit of the final strike: the clip keeps playing (follow-through) while its weight melts into the idle under it
 bool fading; float fadeT, fadeFrom, fadeW;
 void Fade(){
  fadeT+=Time.deltaTime;
  FinalTime+=Time.deltaTime*Mathf.Max(.1f,Settings.FinalSpeed)*Mathf.Max(.1f,Settings.FinalFollowPace);
  clip.SetTime(Mathf.Min(FinalTime,Settings.FinalClip.length));
  fadeW=fadeFrom*(1f-Mathf.SmoothStep(0,1,fadeT/Mathf.Max(.05f,Settings.FinalBlendOut)));
  if(output.IsOutputValid())output.SetWeight(fadeW);
  if(fadeT>=Settings.FinalBlendOut)KillFade();
 }
 void KillFade(){
  if(!fading)return;fading=false;fadeW=0;
  if(output.IsOutputValid())output.SetWeight(0);if(graph.IsValid())graph.Stop();
 }
 void Update(){
  if(fading){Fade();return;}
  if(!Finishing)return;
  // hit-stop: the pose freezes an instant on the final impact (weight of the blow), then continues
  if(hitStop>0f){hitStop-=Time.deltaTime;return;}
  // anticipation a bit slower, follow-through a bit faster: the blow reads as wind-up -> strike
  float pace=!hit?Settings.FinalWindupPace:Settings.FinalFollowPace;
  FinalTime+=Time.deltaTime*Mathf.Max(.1f,Settings.FinalSpeed)*Mathf.Max(.1f,pace);
  clip.SetTime(Mathf.Min(FinalTime,Settings.FinalClip.length));
  float enter=(FinalTime-Settings.FinalStart)/Mathf.Max(.01f,Settings.FinalBlend*Settings.FinalSpeed);
  // full weight up to FinalEnd: the exit is a separate real-time fade (see Fade) instead of a cut
  output.SetWeight(Mathf.SmoothStep(0,1,Mathf.Clamp01(enter)));
  if(!hit&&FinalTime>=Settings.FinalImpact){hit=true;hitStop=Settings.FinalHitStop;ReleaseVictims();Ability.FinalStrike();FinalImpact?.Invoke();}
  if(FinalTime>=Settings.FinalEnd)StopFinal(true);
 }
 public void ReleaseVictims(){foreach(var cc in victims)if(cc)cc.End(this);victims.Clear();}
 // a fade already running is kept: the ability calls Cancel when it finishes, right after the strike ends
 public void Cancel(){StopFinal(false);ReleaseVictims();begun=false;}
 void StopFinal(bool fade){
  if(!Finishing)return;Finishing=false;
  if(fade && output.IsOutputValid() && graph.IsValid()){fading=true;fadeT=0;fadeFrom=fadeW=output.GetWeight();}   // the gameplay ends now, the pose melts out
  else{if(output.IsOutputValid())output.SetWeight(0);if(graph.IsValid())graph.Stop();}
  if(Ability){Ability.Locomotion.enabled=motorWas;Ability.Combo.enabled=comboWas;}
  if(poser)poser.enabled=poserWas;
 }
 void OnDisable(){if(Ability)Ability.DashStarted-=StartSequence;Cancel();KillFade();}
 void LateUpdate(){
  if(bones==null)return;
  int attack=Ability.Combo.IsExternal?Ability.Combo.CurrentAttack:0;
  if(attack>0&&seen!=attack){
   System.Array.Copy(previousPos,entryPos,bones.Length);System.Array.Copy(previousRot,entryRot,bones.Length);blendAge=0;
  }
  seen=attack;blendAge+=Time.deltaTime;
  float w=Mathf.SmoothStep(0,1,Mathf.Clamp01(blendAge/Mathf.Max(.001f,Settings.BlendIn)));
  for(int i=0;i<bones.Length;i++){
   var b=bones[i];if(!b||b==Ability.Combo.Animator.transform||b.IsChildOf(Ability.Invocation.Weapon.transform))continue;
   if(attack>0&&w<1){b.localPosition=Vector3.Lerp(entryPos[i],b.localPosition,w);b.localRotation=Quaternion.Slerp(entryRot[i],b.localRotation,w);}
   previousPos[i]=b.localPosition;previousRot[i]=b.localRotation;
  }
  // the clip's horizontal hip drift is cancelled (in place); during the fade by the remaining weight, relative to the
  // root (the player may already move again)
  if((Finishing||fading)&&hips){
   Vector3 anchor=Ability.transform.TransformPoint(hipAnchor);
   hips.position-=Vector3.ProjectOnPlane(hips.position-anchor,Vector3.up)*(Finishing?1f:fadeW);
  }
 }
 void OnDestroy(){if(graph.IsValid())graph.Destroy();}
}
}