using LegendsAscend.Combat;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;

namespace LegendsAscend.Story
{
    public sealed partial class ShadowBrother
    {
        [Header("Escape de control · provisional")]
        [Min(.1f)] public float chainGap=1.15f, rapidLimit=1.15f, sustainedLimit=2.65f;
        [Min(1)] public float escapeCooldown=8f;
        [Min(.3f)] public float counterWarning=.62f;
        const float BlinkSeconds=.18f;
        float MarkDuration=>State==Action.Counter?counterWarning:Angry?.51f:.67f;
        public int Escapes {get;private set;}
        float controlledFor,lastControl=-100f,lastContact=-100f,escapeReady;
        int contacts,observedStuns;
        bool pendingImpact;
        Health aggressor;
        Vector3 destination;

        void RememberImpact(DamageReport report)
        {
            var hit=report.Request;
            if(!report.Applied || !hit.Source || State==Action.Arrival || State==Action.Leaving)return;
            if(ren && hit.Source.transform.IsChildOf(ren.transform))aggressor=ren;
            else if(zoe && hit.Source.transform.IsChildOf(zoe.transform))aggressor=zoe;
            else return;
            // Hits inside a hold (including all V cuts) are part of the same control.
            if(!stun.Active && hit.AttackName!="SkillV.Cut" && hit.AttackName!="SkillV.Final")
                pendingImpact=true;
        }

        bool TryEscape(float dt)
        {
            float now=Time.time;
            bool newHold=stun.Active && observedStuns!=stun.Starts;
            observedStuns=stun.Starts;
            if(now-lastControl>chainGap){controlledFor=0;contacts=0;}
            if(newHold && stun.EnergySource)
            {
                var owner=stun.EnergySource.GetComponentInParent<Health>();
                if(owner && (owner==ren || owner==zoe))aggressor=owner;
            }
            // A new hit must actually lock the receiver. Avoid double counting pellets or
            // the first hit and hold of the same attack arriving one frame apart.
            if(contacts==0 || ((newHold || pendingImpact) && now-lastContact>=.18f))
            {
                contacts++;lastContact=now;
            }
            pendingImpact=false;
            controlledFor+=dt;lastControl=now;
            if(now<escapeReady || contacts<2 || now-lastContact<.16f ||
               controlledFor<(contacts>=3?rapidLimit:sustainedLimit))return false;
            // The sword's aerial choreography owns both bodies until it lands.
            if(stun.Suspended || (stun.Active && stun.Owner is SwordFlash.SwordFlashAbility))return false;
            var attacker=Live(aggressor)?aggressor:Closest();
            if(!attacker)return false;
            if(!FindExit(attacker,out destination)){escapeReady=now+.25f;return false;}

            target=attacker;
            if(stun.Owner is SkillV.SkillVTargets field)field.ReleaseEscaped(stun);
            // Both components release their poses and movement on disable.
            stun.enabled=false;reaction.enabled=false;
            Escapes++;contacts=0;controlledFor=0;lastControl=-100f;
            escapeReady=now+escapeCooldown;
            canEvade=now+2f;
            Shift(Action.Blink);
            var p=transform.position+Vector3.up*(Height*.55f);
            using(Dark())
            {
                RefFx.Converge(p,2.3f,16,.19f);
                RefFx.Smoke(p,9,1.1f,.43f,Vector3.up,.7f);
                RefFx.Bolt(p,destination+Vector3.up*.6f,.25f,.18f,.18f,2);
                RefFx.Ring(destination,Vector3.up,1.9f,.25f,.22f,true,1.35f,false);
            }
            sound.PlayOneShot(pulse,.58f);
            GetComponent<UI.EnemyHealthBar>().enabled=false;
            visual.gameObject.SetActive(false);
            motor.enabled=false;
            return true;
        }

        bool FindExit(Health attacker,out Vector3 point)
        {
            point=default;
            var hero=attacker.transform.position;
            var axis=Flat(transform.position-hero);
            if(axis.sqrMagnitude<.25f)axis=Flat(attacker.transform.forward);
            axis.Normalize();
            float side=Escapes%2==0?1:-1;
            // Only probe when the break is ready. Never blink into a wall, another
            // character, the edge of the arena or the field that just captured us.
            for(int i=0;i<8;i++)
            {
                float angle=(i%2==0?side:-side)*(39f+36f*(i/2));
                var p=hero+Quaternion.AngleAxis(angle,Vector3.up)*axis*8.2f;
                if(Flat(p-home).sqrMagnitude>24*24 || Flat(p-transform.position).sqrMagnitude<16)continue;
                p.y=home.y+2;
                if(!Physics.Raycast(p,Vector3.down,out var floor,3.25f,~0,QueryTriggerInteraction.Ignore) ||
                   floor.normal.y<.9f || floor.collider.GetComponentInParent<Health>())continue;
                p=floor.point+Vector3.up*(motor.skinWidth+.015f);
                float r=motor.radius+.04f;
                if(Physics.CheckCapsule(p+Vector3.up*r,p+Vector3.up*(Height-r),r,~0,QueryTriggerInteraction.Ignore))continue;
                if(Physics.Linecast(p+Vector3.up*.6f,Heart(attacker),out var obstruction,~0,QueryTriggerInteraction.Ignore)
                   && !obstruction.transform.IsChildOf(attacker.transform))continue;
                point=p;return true;
            }
            return false;
        }

        void FinishBlink()
        {
            if(age<BlinkSeconds)return;
            transform.position=destination;
            motor.enabled=true;
            visual.gameObject.SetActive(true);
            reaction.enabled=true;stun.enabled=true;
            GetComponent<UI.EnemyHealthBar>().enabled=true;
            aura.SpellStrength=1;
            if(!Live(target))target=Closest();
            if(!target){Shift(Action.Exposed);return;}
            step=Mathf.Max(1,step);repeats=1; // Single counter even in phase two.
            Shift(Action.Counter);
        }
    }
}
