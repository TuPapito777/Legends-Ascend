using System;
using UnityEngine;

namespace LegendsAscend.Story
{
    // Solo presentación. El portador conserva su controlador, pasos y desplazamiento.
    [DefaultExecutionOrder(580)]
    public sealed class RescueCarryPose : MonoBehaviour
    {
        struct Limb
        {
            public Transform top, mid, end;
            public Limb(Transform[] bones,string side,bool arm)
            {
                top=Find(bones,side+(arm?"_UpperArm":"_UpperLeg"));
                mid=Find(bones,side+(arm?"_LowerArm":"_LowerLeg"));
                end=Find(bones,side+(arm?"_Hand":"_Foot"));
            }
            public bool Valid=>top && mid && end;
            public void Reach(Vector3 goal,Vector3 pole,float k)
            {
                if(!Valid)return;
                float a=Vector3.Distance(top.position,mid.position),b=Vector3.Distance(mid.position,end.position);
                if(a<.001f || b<.001f)return;
                Vector3 delta=goal-top.position;
                float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
                Vector3 dir=delta.normalized;
                float x=(a*a+d*d-b*b)/(2*d);
                Vector3 elbow=dir*x+Vector3.ProjectOnPlane(pole,dir).normalized*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
                Aim(top,mid,elbow,k);
                Aim(mid,end,goal-mid.position,k);
            }
        }
        static Transform Find(Transform[] bones,string id)=>Array.Find(bones,b=>b.name==id);
        static void Aim(Transform bone,Transform child,Vector3 direction,float k=1)
        {
            if(!bone || !child || direction.sqrMagnitude<.000001f)return;
            var rotation=Quaternion.FromToRotation(child.position-bone.position,direction);
            bone.rotation=Quaternion.Slerp(Quaternion.identity,rotation,k)*bone.rotation;
        }
        Transform carrier,hips,spine,neck,head;
        Limb left,right;
        float elapsed;
        Vector3 initial;
        Quaternion facing;
        public bool Supported=>carrier && hips && left.Valid && right.Valid && elapsed>.48f;
        public void Attach(Transform owner)
        {
            var rig=owner.GetComponentInChildren<Animator>();
            carrier=owner;
            initial=transform.localPosition;facing=transform.localRotation;elapsed=0;
            if(initial.sqrMagnitude>9){initial=new Vector3(0,.23f,.33f);facing=Quaternion.identity;}
            var bones=rig?rig.GetComponentsInChildren<Transform>(true):owner.GetComponentsInChildren<Transform>(true);
            left=new Limb(bones,"Left",true);right=new Limb(bones,"Right",true);
            var own=GetComponentsInChildren<Transform>(true);
            hips=Find(own,"Hips");spine=Find(own,"Spine");neck=Find(own,"Neck");head=Find(own,"Head");
            if(!hips || !spine || !left.Valid || !right.Valid){enabled=false;return;}
            // Descanso de perfil. Rodillas flexionadas y brazos sueltos sobre el vientre.
            transform.localRotation=Quaternion.LookRotation(new Vector3(.44f,.87f,.21f),new Vector3(-.89f,.45f,0));
            Vector3 Axis(Vector3 v)=>owner.TransformDirection(v);
            Aim(hips,spine,Axis(new Vector3(-.87f,.49f,0)));
            if(neck && head)Aim(neck,head,Axis(new Vector3(-.94f,.26f,.08f)));
            foreach(var side in new[]{"Left","Right"})
            {
                var leg=new Limb(own,side,false);
                var arm=new Limb(own,side,true);
                float sign=side=="Left"?1:-1;
                if(leg.Valid)
                {
                    Aim(leg.top,leg.mid,Axis(new Vector3(1,.17f,.08f*sign)));
                    Aim(leg.mid,leg.end,Axis(new Vector3(.43f,-.83f,.16f)));
                }
                if(arm.Valid)
                {
                    Aim(arm.top,arm.mid,Axis(new Vector3(.92f,-.36f,.34f*sign)));
                    Aim(arm.mid,arm.end,Axis(new Vector3(1f,.13f,-.42f*sign)));
                    var finger=Find(own,side+"_MiddleProximal");
                    Aim(arm.end,finger,Axis(new Vector3(.9f,-.3f,-.2f*sign)));
                }
            }
            facingGoal=transform.localRotation;
            enabled=true;
        }
        Quaternion facingGoal;
        void LateUpdate()
        {
            if(!carrier || transform.parent!=carrier || !hips || !left.Valid || !right.Valid){enabled=false;return;}
            elapsed+=Time.deltaTime;
            float k=Mathf.SmoothStep(0,1,elapsed/.48f);
            Vector3 rightAxis=carrier.right,up=carrier.up,forward=carrier.forward;
            var shoulders=(left.top.position+right.top.position)*.5f;
            float scale=Vector3.Distance(left.top.position,left.mid.position)+Vector3.Distance(left.mid.position,left.end.position);
            var anchor=shoulders+(forward*.82f+rightAxis*.11f-up*(.35f+.027f*Mathf.Sin(elapsed*4.6f)))*scale;
            transform.localRotation=Quaternion.Slerp(facing,facingGoal,k);
            transform.position=Vector3.Lerp(carrier.TransformPoint(initial),anchor+(transform.position-hips.position),k);
            left.Reach(anchor+(-rightAxis*.57f+up*.05f+forward*.005f)*scale,-rightAxis-up*1.5f,k);
            right.Reach(anchor+(rightAxis*.48f-up*.15f+forward*.015f)*scale,rightAxis-up*1.5f,k);
        }
    }
}
