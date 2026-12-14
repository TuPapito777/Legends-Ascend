using UnityEngine;
namespace LegendsAscend.Vfx
{
    [DisallowMultipleComponent]
    public sealed class ImpactFrameService : MonoBehaviour
    {
        public VfxService Service; public VfxEffect Effect;
        [Min(.1f)] public float Cooldown=.35f;
        float next; VfxHandle active;
        int lastFrame=-1;
        public int PlayerImpacts { get; private set; }
        void OnEnable() => Combat.Health.AnyDamaged += OnDamage;
        void OnDamage(Combat.DamageReport hit)
        {
            var source=hit.Request.Source;
            if(!source || source.scene!=gameObject.scene || !hit.Applied || lastFrame==Time.frameCount)return;
            var hero=source.GetComponentInParent<Personajes.PersonajeJugable>();
            if(hero ? !hero.Controlado : !source.GetComponentInParent<Testing.ProtagonistaTestLocomotion>())return;
            if(!Service || !Effect)return;
            bool slam=hit.Request.AttackName==Combat.Powers.Dragon.DragonBasicCombo.Finisher;
            bool heavy=hit.Request.IsCritical || hit.Request.Amount>=45f;
            var handle=Service.Play(Effect,hit.Request.Point,Quaternion.identity,null,1,
                slam?1f:heavy?.92f:.58f,slam?.085f:heavy?.065f:.042f);
            if(!handle.IsAlive)return;
            active=handle;
            PlayerImpacts++;
            lastFrame=Time.frameCount;
            next=Time.unscaledTime+Cooldown;
        }
        public bool Play(Vector3 point,float duration=.055f,float intensity=.5f)
        {
            if(!isActiveAndEnabled || !Service || !Effect || Time.unscaledTime<next)return false;
            active=Service.Play(Effect,point,Quaternion.identity,null,1,Mathf.Clamp01(intensity),Mathf.Clamp(duration,.02f,.09f));
            if(!active.IsAlive)return false; lastFrame=Time.frameCount; next=Time.unscaledTime+Cooldown; return true;
        }
        void OnDisable() { Combat.Health.AnyDamaged -= OnDamage; if(Service)Service.Release(active); }
    }
}
