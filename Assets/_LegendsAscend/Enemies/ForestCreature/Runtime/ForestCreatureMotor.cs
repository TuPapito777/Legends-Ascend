using UnityEngine;
using LegendsAscend.Combat;
namespace LegendsAscend.Enemies {
// Único motor de la criatura: el agente y el cerebro nunca escriben la raíz.
[DefaultExecutionOrder(20)]
public sealed class ForestCreatureMotor:MonoBehaviour {
public CharacterController Body;public CombatReaction Reaction;public ForestCreatureCombo Combo;public ForestBrainSettings Settings;public Transform Target;public CharacterController TargetBody;
public Vector3 DesiredVelocity;
// Multiplicador externo de velocidad (p. ej. maldición ígnea de los fragmentos). 1 = normal.
[System.NonSerialized] public float SpeedScale=1f;
// Aplica DesiredVelocity sin aceleración este cuadro (embestida del guardián); se consume en Update.
[System.NonSerialized] public bool SnapVelocity;
public CollisionFlags LastFlags {get;private set;}
public Vector3 Velocity {get;private set;}public bool Grounded=>Body && Body.isGrounded;
public ForestTraversalLink Traversal {get;private set;}public float TraversalProgress {get;private set;}
public int Jumps {get;private set;}public int WallRuns {get;private set;}public int Rejected {get;private set;}public int Aborted {get;private set;}
float vertical;Vector3 horizontal,previous;public float LandUntil {get;private set;}
void Awake(){if(Reaction)Reaction.ExternallyDriven=true;previous=transform.position;}
public bool TryTraverse(ForestTraversalLink link){
 if(!Grounded || Traversal || Reaction.Locked || Combo.IsAttacking || !link || Vector3.Distance(transform.position,link.Start)>.4f || !link.Validate(Body,Settings)){Rejected++;return false;}
 if(!ForestTraversalLink.Sweep(Body,transform.position,link.Start,transform)){Rejected++;return false;}
 Traversal=link;TraversalProgress=0;horizontal=Vector3.zero;vertical=0;if(link.Kind==ForestTraversalKind.Jump)Jumps++;else WallRuns++;return true;
}
// Sólo para un destino validado con suelo y espacio para la cápsula.
internal void BlinkTo(Vector3 destination){
 StopTraversal();DesiredVelocity=horizontal=Vector3.zero;vertical=-2;Velocity=Vector3.zero;
 Body.enabled=false;
 transform.position=previous=destination;
 Body.enabled=true;
 Body.Move(Vector3.down*(Body.skinWidth+.1f));
}
public void StopTraversal(){if(Traversal){Aborted++;Traversal=null;vertical=0;}}
void Update(){
 if(!Body || !Settings)return;float dt=Time.deltaTime;previous=transform.position;
 if(Reaction && Reaction.Locked){StopTraversal();horizontal=Vector3.zero;Reaction.StepMotion(dt);Velocity=dt>0?(transform.position-previous)/dt:Vector3.zero;return;}
 if(Traversal){
 var link=Traversal;float u=Mathf.Min(1,TraversalProgress+dt/link.Duration);Vector3 goal=link.Point(u);
 if(!ForestTraversalLink.Sweep(Body,transform.position,goal,transform) || (link.Kind==ForestTraversalKind.WallRun && u<.73f && !link.WallSupported(goal))){StopTraversal();}
 else {Body.Move(goal-transform.position);TraversalProgress=u;if(Vector3.Distance(transform.position,goal)>.16f)StopTraversal();else if(u>=1){Traversal=null;vertical=-2;LandUntil=Time.time+.2f;}}
 } else {
 Vector3 wanted=Combo && Combo.IsAttacking?Vector3.zero:DesiredVelocity*Mathf.Clamp(SpeedScale,0f,2f);
 horizontal=SnapVelocity?wanted:Vector3.MoveTowards(horizontal,wanted,Settings.Acceleration*dt);SnapVelocity=false;
 if(Combo && Combo.IsAttacking)horizontal=Vector3.zero;
 Vector3 delta=horizontal*dt;
 if(Target && TargetBody){Vector3 to=Vector3.ProjectOnPlane(Target.position-transform.position,Vector3.up);if(to.sqrMagnitude>.0001f){float room=Mathf.Max(0,to.magnitude-Body.radius-TargetBody.radius-.04f);float approach=Vector3.Dot(delta,to.normalized);if(approach>room)delta-=to.normalized*(approach-room);}}
 bool grounded=Body.isGrounded;vertical=grounded?-2:vertical-Settings.Gravity*dt;
 var flags=Body.Move(delta+Vector3.up*vertical*dt);LastFlags=flags;if((flags&CollisionFlags.Above)!=0)vertical=Mathf.Min(0,vertical);
 if(!grounded && Body.isGrounded)LandUntil=Time.time+.2f;
 }
 Velocity=dt>0?(transform.position-previous)/dt:Vector3.zero;
}
void OnDisable(){DesiredVelocity=Vector3.zero;StopTraversal();}
}
}