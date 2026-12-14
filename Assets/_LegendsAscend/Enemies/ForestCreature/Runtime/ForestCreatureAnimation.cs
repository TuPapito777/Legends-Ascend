using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Experimental.Animations;
namespace LegendsAscend.Enemies {
[DefaultExecutionOrder(60)]
public sealed class ForestCreatureAnimation:MonoBehaviour {
public Animator Animator;public ForestCreatureMotor Motor;public ForestCreatureBrain Brain;public ForestCreatureCombo Combo;
[Tooltip("Reacciones a golpes: mientras su pose se ve, la base queda en Idle (el retroceso de la reacción mueve la cápsula y antes ponía Run debajo; al terminar la levantada los pies salían corriendo).")]
public LegendsAscend.Combat.CombatReaction Reaction;
string state;PlayableGraph graph;AnimatorControllerPlayable controller;AnimationPlayableOutput output;
public string CurrentState=>state;
// Run es el único ciclo disponible. Referencia visual provisional, no modifica velocidad física.
[Min(.1f)] public float RunReferenceSpeed=3f;
public float PlaybackSpeed {get;private set;}=1f;
public float NormalizedTime=>controller.IsValid()?controller.GetCurrentAnimatorStateInfo(0).normalizedTime:0;
void Awake(){
 if(!Animator || !Animator.runtimeAnimatorController){enabled=false;return;}
 if(!Reaction)Reaction=GetComponent<LegendsAscend.Combat.CombatReaction>();
 Animator.applyRootMotion=false;Animator.speed=1;
 graph=PlayableGraph.Create(name+"_ForestLocomotion");graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
 controller=AnimatorControllerPlayable.Create(graph,Animator.runtimeAnimatorController);
 output=AnimationPlayableOutput.Create(graph,"Forest locomotion",Animator);output.SetSourcePlayable(controller);output.SetSortingOrder(0);output.SetWeight(1);graph.Play();
}

void Update(){
 if(!graph.IsValid() || !Motor || !Brain)return;Animator.applyRootMotion=false;Animator.speed=1;
 // Base continua: los overlays ordenados mezclan sobre esta pose.
 output.SetWeight(1);
 string next="Idle";
 if(Motor.Traversal)next=Motor.Traversal.Kind==ForestTraversalKind.WallRun?"WallRun_Loop_L":(Motor.TraversalProgress<.16f?"JumpStart":"AirLoop");
 else if(!Motor.Grounded)next="AirLoop";
 else if(Reaction && Reaction.isActiveAndEnabled && (Reaction.Locked || Reaction.VisualWeight>.01f))next="Idle";   // 03-12: la velocidad es de la reacción, no de caminar
 else if(Time.time<Motor.LandUntil)next="JumpLand";
 else if(Vector3.ProjectOnPlane(Motor.Velocity,Vector3.up).magnitude>.15f)next=Brain.TurnAngle>110?"Turn180_L":"Run";
 int hash=Animator.StringToHash("Base Layer."+next);
 if(state!=next && controller.HasState(0,hash)){controller.CrossFadeInFixedTime(hash,.1f,0,0);state=next;}
 PlaybackSpeed=next=="Run"?Mathf.Clamp(Vector3.ProjectOnPlane(Motor.Velocity,Vector3.up).magnitude/Mathf.Max(.1f,RunReferenceSpeed),.05f,3f):1f;   // 3x: cubre la persecución a 8 m/s sin patinar
 controller.SetSpeed(PlaybackSpeed);
}
void OnDisable(){if(output.IsOutputValid())output.SetWeight(0);}
void OnDestroy(){if(graph.IsValid())graph.Destroy();}
}
}
