using UnityEngine;
using UnityEngine.AI;
namespace LegendsAscend.Enemies {
public enum ForestTraversalKind { Jump, WallRun }
public sealed class ForestTraversalLink:MonoBehaviour {
public ForestTraversalKind Kind;public Vector3 Start,End,Normal;public Collider Wall;
public float Duration=1,ArcHeight=1.4f,WallClearance=.35f;
public Vector3 Point(float u){
 u=Mathf.Clamp01(u);
 if(Kind==ForestTraversalKind.Jump)return Vector3.Lerp(Start,End,u)+Vector3.up*(4*ArcHeight*u*(1-u));
 Vector3 attached=Start;if(Wall){Vector3 probe=Start+Vector3.up*.3f;float gap=Vector3.Dot(probe-Wall.ClosestPoint(probe),Normal);attached+=Normal*(WallClearance-gap);}
 var top=new Vector3(attached.x,End.y+.18f,attached.z);
 if(u<.12f)return Vector3.Lerp(Start,attached,u/.12f);
 return u<.78f?Vector3.Lerp(attached,top,(u-.12f)/.66f):Vector3.Lerp(top,End,(u-.78f)/.22f);
}
public bool WallSupported(Vector3 point){
 if(Kind!=ForestTraversalKind.WallRun)return true;
 Vector3 probe=point+Vector3.up*.1f;if(Wall)probe.y=Mathf.Min(probe.y,Wall.bounds.max.y-.1f);
 RaycastHit h;return Wall && Physics.Raycast(probe,-Normal,out h,1.2f,~0,QueryTriggerInteraction.Ignore) && h.collider==Wall && Mathf.Abs(h.normal.y)<.15f && Vector3.Dot(h.normal,Normal)>.8f;
}
public static bool Sweep(CharacterController body,Vector3 from,Vector3 to,Transform owner){
 Vector3 delta=to-from;if(delta.sqrMagnitude<.000001f)return true;
 float radius=Mathf.Max(.05f,body.radius-.025f),half=Mathf.Max(0,body.height*.5f-radius);
 Vector3 center=from+body.center;
 foreach(var h in Physics.CapsuleCastAll(center+Vector3.up*half,center-Vector3.up*half,radius,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))
 if(!h.transform.IsChildOf(owner))return false;
 return true;
}
public bool DestinationClear(CharacterController body){
 float r=Mathf.Max(.05f,body.radius-.025f),half=Mathf.Max(0,body.height*.5f-r);Vector3 c=End+body.center;
 return !Physics.CheckCapsule(c+Vector3.up*half,c-Vector3.up*half,r,~0,QueryTriggerInteraction.Ignore);
}
public bool Validate(CharacterController body,ForestBrainSettings settings){
 if(!isActiveAndEnabled || Duration<=0 || !DestinationClear(body))return false;
 float horizontal=Vector3.ProjectOnPlane(End-Start,Vector3.up).magnitude;
 if(Kind==ForestTraversalKind.Jump && (horizontal>settings.MaxJumpDistance || Mathf.Abs(End.y-Start.y)>settings.MaxJumpHeight || ArcHeight<.2f))return false;
 if(Kind==ForestTraversalKind.WallRun && (End.y<=Start.y || End.y-Start.y>settings.MaxWallHeight || Mathf.Abs(Normal.y)>.15f))return false;
 NavMeshHit nh;if(!NavMesh.SamplePosition(Start,out nh,.4f,NavMesh.AllAreas) || !NavMesh.SamplePosition(End,out nh,.4f,NavMesh.AllAreas))return false;
 RaycastHit support;if(!Physics.Raycast(End+Vector3.up*.3f,Vector3.down,out support,.8f,~0,QueryTriggerInteraction.Ignore) || support.normal.y<.7f)return false;
 int count=Mathf.Max(24,Mathf.CeilToInt(Vector3.Distance(Start,End)/.12f));Vector3 previous=Start;
 for(int i=1;i<=count;i++){float u=(float)i/count;var p=Point(u);if(Kind==ForestTraversalKind.Jump && p.y-Start.y>settings.MaxJumpHeight)return false;if(!Sweep(body,previous,p,body.transform))return false;if(Kind==ForestTraversalKind.WallRun && u<.73f && !WallSupported(p))return false;previous=p;}return true;
}
}
}