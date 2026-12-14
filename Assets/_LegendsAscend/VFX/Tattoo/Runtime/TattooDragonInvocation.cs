using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Vfx.Locomotion;

namespace LegendsAscend.Vfx.Tattoo
{
    [DefaultExecutionOrder(12000), DisallowMultipleComponent]
    public sealed class TattooDragonInvocation : MonoBehaviour
    {
        public SwordInvocationController source;
        public TattooGlow glow;
        public Transform chest,upperArm,lowerArm,hand,dragon;
        public Animator dragonAnimator;
        public AnimationClip flightClip;
        public Renderer[] dragonParts;
        public TrailRenderer trail;
        public LocoVfxSpawner spawner;
        [Min(.01f)] public float spiralRadius=.065f,fadeSeconds=.6f,movingTravelSeconds=.25f;
        public Vector3 chestOffset=new Vector3(.08f,.04f,.12f),modelEuler;
        [Min(.1f)] public float bladeLength=.8f;
        public bool maskFloatingSword=true;
        MaterialPropertyBlock block;
        PlayableGraph graph;
        AnimationClipPlayable flight;
        int appearId,lastInvocation=-1,lastInterrupted;
        bool active,moving,delivered,masked;
        float afterGrab,nextSpark;
        Transform maskedVisual;
        Vector3 savedScale;
        void Awake()
        {
            block=new MaterialPropertyBlock();appearId=Shader.PropertyToID("_Appear");
            if(dragonAnimator&&flightClip)
            {
                dragonAnimator.applyRootMotion=false;
                graph=PlayableGraph.Create("TattooDragonFlight"); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                flight=AnimationClipPlayable.Create(graph,flightClip);flight.SetApplyFootIK(false);
                AnimationPlayableOutput.Create(graph,"Tattoo flight",dragonAnimator).SetSourcePlayable(flight);graph.Play();
            }
            Clear();
        }
        void LateUpdate()
        {
            // FloatNearGrip already rewrote the scale this frame; never restore last frame over it.
            if(masked&&source&&source.IsInvoking&&!source.IsEquipped)masked=false;
            else RestoreScale();
            if(!source||!source.Settings||!source.isActiveAndEnabled||!chest||!upperArm||!lowerArm||!hand||!dragon) { Clear();return; }
            if(source.IsInvoking&&lastInvocation!=source.InvocationCount)
            {
                Clear();lastInvocation=source.InvocationCount;lastInterrupted=source.InterruptedCount;active=true;moving=source.IsMovingInvocation;delivered=false;afterGrab=0;nextSpark=0;
            }
            if(!active)return;
            // Moving invocation ends in the same Update as AttachToHand: equipped is the completion signal.
            if((!source.IsInvoking&&!source.IsEquipped)||source.InterruptedCount!=lastInterrupted) {Clear();return;}
            float grab=moving?source.Settings.MovingGrabTime:source.Settings.GrabTime;
            float appearance=moving?source.Settings.MovingAppearanceTime:source.Settings.AppearanceTime;
            float t=source.InvocationTime;
            if(!delivered&&source.IsEquipped)
            {
                delivered=true;afterGrab=0;
                Emit(hand.position,Vector3.up,Vector3.up*.15f,18,.045f,.25f,1);
            }
            if(delivered)
            {
                afterGrab+=Time.deltaTime;float dissolve=1-Mathf.Clamp01(afterGrab/.22f);
                Pose(1,t+afterGrab,true);Appear(dissolve);
                glow?.Set(.35f*(1-Mathf.Clamp01(afterGrab/Mathf.Max(.01f,fadeSeconds))),1);
                if(afterGrab>=fadeSeconds)Clear();return;
            }
            float start=moving?Mathf.Max(0,grab-movingTravelSeconds):appearance*.25f;
            float u=Mathf.InverseLerp(start,Mathf.Max(start+.01f,grab),t);
            glow?.Set(moving?.8f:Mathf.Lerp(.12f,1.15f,Mathf.Clamp01(t/Mathf.Max(.01f,appearance))),Mathf.Clamp01(t/Mathf.Max(.01f,appearance)));
            if(t>=start)
            {
                if(!dragon.gameObject.activeSelf){dragon.gameObject.SetActive(true);if(trail){trail.Clear();trail.emitting=true;}}
                Pose(u,t,false);Appear(Mathf.Clamp01((t-start)/.09f));
            }
            nextSpark-=Time.deltaTime;
            if(nextSpark<=0){nextSpark=.045f;
                if(t>=grab-.16f&&source.Weapon&&source.Weapon.Visual)
                {
                    // Converging motes trace the existing blade; no second sword or screen flash.
                    Transform weapon=source.Weapon.Visual;
                    Vector3 target=hand.position+weapon.up*(bladeLength*Mathf.Clamp01((t-(grab-.16f))/.16f));
                    Emit(dragon.position,Vector3.zero,(target-dragon.position)/.12f,3,.025f,.12f,.8f);
                }
                else Emit(t>=start?dragon.position:Anchor(0),transform.forward,transform.forward*.3f,2,.025f,.24f,.7f);
            }
            // Only scale presentation after the invocation and all arm posing LateUpdates. No IsHeld/IsEquipped writes.
            if(maskFloatingSword&&source.Weapon&&source.Weapon.Visual&&t>=appearance)
            {
                maskedVisual=source.Weapon.Visual;savedScale=maskedVisual.localScale;masked=true;
                float reveal=Mathf.SmoothStep(0,1,Mathf.InverseLerp(Mathf.Max(appearance,grab-.16f),grab,t));
                maskedVisual.localScale=savedScale*reveal;
            }
        }
        Vector3 Anchor(int index)
        {
            switch(index){case 0:return chest.position+transform.TransformDirection(chestOffset);case 1:return upperArm.position;case 2:return lowerArm.position;default:return hand.position;}
        }
        Vector3 Curve(float u)
        {
            float f=Mathf.Clamp01(u)*3;int seg=Mathf.Min(2,(int)f);float v=f-seg;
            Vector3 a=Anchor(Mathf.Max(0,seg-1)),b=Anchor(seg),c=Anchor(seg+1),d=Anchor(Mathf.Min(3,seg+2));
            return .5f*((2*b)+(-a+c)*v+(2*a-5*b+4*c-d)*v*v+(-a+3*b-3*c+d)*v*v*v);
        }
        void Pose(float u,float clock,bool coil)
        {
            Vector3 center=Curve(u),tangent=(Curve(Mathf.Min(1,u+.015f))-Curve(Mathf.Max(0,u-.015f))).normalized;
            if(tangent.sqrMagnitude<.01f)tangent=hand.forward;
            Vector3 side=Vector3.Cross(tangent,transform.forward).normalized;if(side.sqrMagnitude<.01f)side=transform.right;
            Vector3 other=Vector3.Cross(tangent,side);float angle=clock*(moving?35:13)+u*12;
            float radius=spiralRadius*(coil?1:Mathf.Sin(Mathf.PI*Mathf.Clamp01(u)));
            dragon.SetPositionAndRotation(center+(side*Mathf.Cos(angle)+other*Mathf.Sin(angle))*radius,Quaternion.LookRotation(tangent,other)*Quaternion.Euler(modelEuler));
            // Keep the generated metre envelope independent of root scale.
            if(graph.IsValid()){flight.SetTime((clock*1.8f)%Mathf.Max(.01f,flightClip.length));graph.Evaluate(0);}
        }
        void Emit(Vector3 pos,Vector3 normal,Vector3 velocity,int count,float size,float life,float intensity)
        {if(spawner)spawner.Emit(LocoEffect.Energy,pos,normal,velocity,new Color(.75f,.16f,1,.9f),intensity,count,size,life);}
        void Appear(float value)
        {
            if(dragonParts==null)return;
            foreach(var part in dragonParts)if(part){part.GetPropertyBlock(block);block.SetFloat(appearId,value);part.SetPropertyBlock(block);}
            if(trail)trail.emitting=value>.01f;
        }
        void RestoreScale(){if(masked&&maskedVisual)maskedVisual.localScale=source&&source.Weapon&&source.Weapon.IsHeld?Vector3.one:savedScale;masked=false;}
        void Clear()
        {
            RestoreScale();active=false;glow?.Set(0,0);
            if(dragon)dragon.gameObject.SetActive(false);
            if(trail){trail.emitting=false;trail.Clear();}
        }
        void OnDisable(){Clear();}
        void OnDestroy(){if(graph.IsValid())graph.Destroy();}
    }
}
