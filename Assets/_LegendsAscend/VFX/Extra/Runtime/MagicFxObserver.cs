using UnityEngine;
using LegendsAscend.Testing;
using LegendsAscend.SwordThrow;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Presentation.SwordCombo;
namespace LegendsAscend.Vfx.Extra
{
    [DefaultExecutionOrder(11300), DisallowMultipleComponent]
    public sealed class MagicFxObserver : MonoBehaviour
    {
        public SwordInvocationController Invocation; public SwordThrowAbility Ability; public SwordComboAttack Combo;
        public ProtagonistaTestLocomotion Locomotion; public VfxService Service;
        public ExtraVfxProfile Profile; public CameraFxController CameraFx;
        public SwordComboVfx ComboPresentation;
        public bool CinematicOwnsHits;
        public bool DedicatedInvocationVfx;
        SwordThrowAbility subscribed;
        int invocation,grab,attack; bool invoking,visible,air; float fall,cueAt; int swing; bool pending;
        readonly VfxHandle[] leases=new VfxHandle[32]; int cursor;
        Vector3 Hand => Invocation && Invocation.Weapon && Invocation.Weapon.GripSocket?Invocation.Weapon.GripSocket.position:transform.position+Vector3.up;
        void OnEnable()
        {
            invocation=Invocation?Invocation.InvocationCount:0; grab=Invocation?Invocation.GrabCount:0;
            invoking=Invocation && Invocation.IsInvoking; visible=Invocation && Invocation.Weapon && Invocation.Weapon.IsVisible;
            attack=Combo?Combo.AttackCount:0; air=Locomotion && Locomotion.IsAirborne; fall=0; pending=false;
            subscribed=Ability;
            if(!subscribed)return;
            subscribed.DragonDashStarted+=Dragon; subscribed.DragonDashEnded+=Arrived;
            subscribed.FinalImpact+=Final; subscribed.SwordStuck+=Stuck; subscribed.SwordRecalled+=Recall;
            subscribed.SwordReleased+=Release; subscribed.Aborted+=Clear;
        }
        void OnDisable()
        {
            if(subscribed) { subscribed.DragonDashStarted-=Dragon; subscribed.DragonDashEnded-=Arrived;
                subscribed.FinalImpact-=Final; subscribed.SwordStuck-=Stuck; subscribed.SwordRecalled-=Recall;
                subscribed.SwordReleased-=Release; subscribed.Aborted-=Clear; }
            subscribed=null; Clear();
        }
        void Play(VfxEffect effect,Vector3 point,Vector3 normal,float scale=1)
        {
            if(!Service || !Profile)return;
            // Keep ownership of every lease so disable/abort removes only our presentation.
            int slot=-1; for(int n=0;n<leases.Length;n++) { int i=(cursor+n)%leases.Length; if(!leases[i].IsAlive) { slot=i; break; } }
            if(slot<0)return;
            bool ground=effect==Profile.InvocationCircle || effect==Profile.Landing || effect==Profile.DarkSmoke || effect==Profile.FinalExplosion;
            leases[slot]=Service.Play(effect,point,ground?Quaternion.identity:Quaternion.LookRotation(normal.sqrMagnitude>.001f?normal:Vector3.up),null,scale);
            cursor=(slot+1)%leases.Length;
        }
        bool AbilityCamera => !Service || !Service.Quality || Service.Quality.Abilities;
        void Dragon(Vector3 p,Vector3 d) { if(!Profile)return; Play(Profile.DragonPortal,p+Vector3.up*.5f,d); if(CameraFx && AbilityCamera) { CameraFx.Flight(true); } }
        void Arrived(Vector3 p,float distance) { if(CameraFx) { CameraFx.Flight(false); } }
        void Final(Vector3 p,int hits) { if(CinematicOwnsHits || !Profile || hits<=0)return; Play(Profile.FinalExplosion,p,Vector3.up); Play(Profile.DarkSmoke,p,Vector3.up); if(CameraFx && AbilityCamera)CameraFx.Impact(transform.forward); }
        void Stuck(Vector3 p,Vector3 n,bool enemy) { if(CinematicOwnsHits || !Profile || !enemy)return; Play(Profile.EnemyStuck,p,n); }
        void Recall(Vector3 p) { if(Profile)Play(Profile.Recall,p,Vector3.up,.65f); }
        void Release(Vector3 p,Vector3 d) { if(CameraFx && Profile && AbilityCamera)CameraFx.Punch(Profile.ReleaseFov); }
        void LateUpdate()
        {
            if(!Profile)return;
            if(!DedicatedInvocationVfx && Invocation && Invocation.isActiveAndEnabled)
            {
                bool nowVisible=Invocation.Weapon && Invocation.Weapon.IsVisible;
                if(Invocation.IsInvoking && (!invoking || invocation!=Invocation.InvocationCount))
                    Play(Invocation.IsMovingInvocation?Profile.GrabFlash:Profile.InvocationCircle,Invocation.IsMovingInvocation?Hand:transform.position+Vector3.up*.04f,Vector3.up);
                if(Invocation.IsInvoking && !visible && nowVisible)Play(Profile.HandEnergy,Hand,transform.forward);
                if(grab!=Invocation.GrabCount && Invocation.IsEquipped)Play(Profile.GrabFlash,Hand,transform.forward);
                invocation=Invocation.InvocationCount; grab=Invocation.GrabCount; invoking=Invocation.IsInvoking; visible=nowVisible;
            }
            if((!ComboPresentation || !ComboPresentation.isActiveAndEnabled) && Combo && Combo.isActiveAndEnabled && Combo.IsAttacking && !Combo.IsEnding)
            {
                if(attack!=Combo.AttackCount) { attack=Combo.AttackCount; swing=Mathf.Clamp(Combo.CurrentAttack-1,0,2); pending=true;
                    float cue=ComboPresentation && ComboPresentation.ImpactTimes!=null && swing<ComboPresentation.ImpactTimes.Length?ComboPresentation.ImpactTimes[swing]:.18f;
                    cueAt=Time.time+cue; }
                if(pending && Time.time>=cueAt) { pending=false; Play(Profile.Swing,Hand,transform.forward,.6f+.1f*swing); }
            } else pending=false;
            if(Locomotion && Locomotion.isActiveAndEnabled)
            {
                bool airborne=Locomotion.IsAirborne;
                if(airborne)fall=Mathf.Max(fall,-Locomotion.VerticalVelocity);
                if(air && !airborne) { if(!CinematicOwnsHits && fall>=Profile.HardLandingSpeed) { Play(Profile.Landing,transform.position,Vector3.up); } fall=0; }
                air=airborne;
            }
        }
        void Clear() { for(int i=0;i<leases.Length;i++) { if(Service)Service.Release(leases[i]); leases[i]=default; } pending=false; if(CameraFx)CameraFx.Clear(); }
    }
}
