using UnityEngine;
using LegendsAscend.Vfx.Locomotion;
using LegendsAscend.SwordThrow;
namespace LegendsAscend.Vfx.AuraDark
{
    // Observer; no input, no combat writes. F5 reaches this through AuraController telemetry.
    [DefaultExecutionOrder(12400), DisallowMultipleComponent]
    public sealed class DarkAuraStateRelay : MonoBehaviour
    {
        public DarkAuraVfx Vfx;
        public AuraController Auras;
        public SwordThrowAbility Ability;
        public LegendsAscend.Combat.Health Health;
        public LegendsAscend.Vfx.VfxQualityProfile Profile;
        [Range(0,1)] public float HighCharge = .7f;
        float ignition;
        bool wasPowered, wasHigh;
        void OnEnable(){if(Ability)Ability.DragonDashStarted+=Dragon;}
        void OnDisable(){if(Ability)Ability.DragonDashStarted-=Dragon;if(Vfx){Vfx.ChargeLevel=0;Vfx.SetActive(false);}ignition=0;wasPowered=wasHigh=false;}
        void Dragon(Vector3 origin,Vector3 direction){if(!Vfx)return;ignition=.14f;}
        void LateUpdate(){
            if(!Vfx)return;
            if(Profile)Vfx.Quality=Profile.Auras?Profile.Particles:0;
            if(Health && !Health.IsAlive){Vfx.ChargeLevel=0;Vfx.SetActive(false);ignition=0;wasPowered=wasHigh=false;return;}
            float attack=Auras?Auras.ReadAuraLevel(AuraType.Attack):0;
            float charge=Auras?Auras.ReadAuraLevel(AuraType.Charge):0;
            bool high=charge>=HighCharge && charge>0;
            ignition=Mathf.Max(0,ignition-Time.deltaTime);
            Vfx.ChargeLevel=charge;
            float strength=Mathf.Max(Mathf.Max(attack*.45f,high?Mathf.Lerp(.6f,1,Mathf.InverseLerp(HighCharge,1,charge)):0),Mathf.SmoothStep(0,.75f,ignition/.14f));
            bool powered=strength>0;
            if((powered&&!wasPowered)||(high&&!wasHigh))Vfx.Burst();
            Vfx.SetActive(powered,strength);wasPowered=powered;wasHigh=high;
        }
    }
}
