using UnityEngine;
using LegendsAscend.SwordThrow;
using LegendsAscend.Testing;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Vfx.Locomotion;
namespace LegendsAscend.Vfx.Cine
{
    public interface ICineAuraTelemetry { float ReadAuraLevel(AuraType type); }
    [DefaultExecutionOrder(11400)]
    public sealed class CineVfxObserver : MonoBehaviour
    {
        public SwordThrowAbility Ability; public ProtagonistaTestLocomotion Locomotion;
        public SwordComboAttack Combo; public SwordInvocationController Invocation;
        public SwordComboVfx ComboPresentation; public CinematicHitVfx Hits; public CinePowerVfx Power;
        public AuraController Aura;
        ICineAuraTelemetry auraTelemetry;
        SwordThrowAbility subscribed; int attack; bool air,pending; float fall,cue;
        void OnEnable()
        {
            auraTelemetry=(object)Aura as ICineAuraTelemetry;
            if(Aura && auraTelemetry==null)Debug.LogWarning("Cine: apply PATCHES.md AuraController telemetry adapter for attack veins and charge orbs.",this);
            attack=Combo?Combo.AttackCount:0; air=Locomotion && Locomotion.IsAirborne; fall=0; pending=false;
            subscribed=Ability; if(!subscribed)return;
            subscribed.SwordReleased+=Release; subscribed.SwordStuck+=Stuck; subscribed.FinalImpact+=Final; subscribed.Aborted+=Clear;
        }
        void OnDisable()
        {
            if(subscribed) { subscribed.SwordReleased-=Release; subscribed.SwordStuck-=Stuck; subscribed.FinalImpact-=Final; subscribed.Aborted-=Clear; }
            subscribed=null; Clear();
        }
        Color Energy => Hits && Hits.Profile?Hits.Profile.Energy:Color.white;
        void Release(Vector3 p,Vector3 d) { if(Hits)Hits.PlayThinSlash(p-d*2,p+d*(Hits.Profile?Hits.Profile.SlashLength:24),Energy); }
        void Stuck(Vector3 p,Vector3 n,bool enemy) { if(enemy && Hits)Hits.PlayLightHit(p,n,.7f,Energy); }
        void Final(Vector3 p,int count) { if(Ability && Ability.Settings && Ability.Settings.TeleportInsteadOfDragon) return; /* 02-12-2026: Z con teletransporte usa RefZTeleportFx; sin esquirlas oscuras apiladas */ if(Hits) { Hits.PlayHeavyHit(p,Vector3.up,1.5f,Energy); } }
        public void SetAttackAura(float level) { if(Power)Power.AttackLevel=Mathf.Clamp01(level); }
        public void SetCharge(float level) { if(Power)Power.ChargeLevel=Mathf.Clamp01(level); }
        void LateUpdate()
        {
            if(auraTelemetry!=null && Power) { Power.AttackLevel=Aura && Aura.isActiveAndEnabled?auraTelemetry.ReadAuraLevel(AuraType.Attack):0;
                Power.ChargeLevel=Aura && Aura.isActiveAndEnabled?auraTelemetry.ReadAuraLevel(AuraType.Charge):0; }
            if(Power)Power.DragonActive=Ability && Ability.isActiveAndEnabled && Ability.State==SwordThrowAbility.ZState.DragonDash;
            if(Combo && Combo.isActiveAndEnabled && Combo.IsAttacking && !Combo.IsEnding) {
                if(attack!=Combo.AttackCount) { attack=Combo.AttackCount; pending=Combo.CurrentAttack==3;
                    cue=Time.time+(ComboPresentation && ComboPresentation.ImpactTimes!=null && ComboPresentation.ImpactTimes.Length>2?ComboPresentation.ImpactTimes[2]:.18f); }
                if(pending && Time.time>=cue) { pending=false; Vector3 p=Invocation && Invocation.Weapon && Invocation.Weapon.GripSocket?Invocation.Weapon.GripSocket.position:transform.position+Vector3.up;
                    if(Hits && !(ComboPresentation && ComboPresentation.LightsOnly))Hits.PlayThinSlash(p-transform.right*.28f,p+transform.right*.6f,Energy); }
            } else pending=false;
            if(Locomotion && Locomotion.isActiveAndEnabled) { bool now=Locomotion.IsAirborne;
                if(now)fall=Mathf.Max(fall,-Locomotion.VerticalVelocity);
                if(air && !now) { if(Hits && Hits.Profile && fall>=Hits.Profile.HardLandingSpeed)Hits.PlayLanding(transform.position,Vector3.up); fall=0; } air=now; }
        }
        void Clear() { if(Hits)Hits.Clear(); pending=false; fall=0; if(Power) { Power.AttackLevel=Power.ChargeLevel=0; Power.DragonActive=false; } }
    }
}
