using System;
using UnityEngine;
using LegendsAscend.Presentation;

namespace LegendsAscend.Combat
{
    public sealed class DragonProjectile : MonoBehaviour
    {
        GameObject owner, particles;
        Health source;
        SwordSkillSettings settings;
        Vector3 direction;
        float travelled, fadeTime;
        Action<Vector3> terminated;
        bool ended;
        readonly RaycastHit[] hits=new RaycastHit[64];
        DragonSpiritPresentation spirit;
        public float Travelled=>travelled;
        public bool Flying=>!ended&&settings!=null;
        public void Configure(GameObject caster, SwordSkillSettings data, ReusableCombatVfx effects, Vector3 aim, Action<Vector3> callback)
        {
            owner = caster; source = owner.GetComponent<Health>(); settings = data; direction = aim.normalized; terminated = callback;
            travelled=0;ended=false;fadeTime=0;spirit=GetComponent<DragonSpiritPresentation>();if(spirit!=null)spirit.Begin();
            particles = effects.Play(effects.Library.Projectile, transform.position, Quaternion.LookRotation(direction), .3f, data.ProjectileRange/data.ProjectileSpeed+.3f, transform);
        }
        void Update()
        {
            if(settings==null)return;
            if(ended){fadeTime+=Time.deltaTime;if(spirit!=null)spirit.Fade(1-fadeTime/.18f);if(fadeTime>=.18f)gameObject.SetActive(false);return;}
            if (source == null || !source.IsAlive) { End(false); return; }
            float step = Mathf.Min(settings.ProjectileRange - travelled, settings.ProjectileSpeed * Time.deltaTime);
            float distance = step; bool impact = false;
            int count=Physics.SphereCastNonAlloc(transform.position,.3f,direction,hits,step,~0,QueryTriggerInteraction.Ignore);
            var buffer=hits;if(count==hits.Length){buffer=Physics.SphereCastAll(transform.position,.3f,direction,step,~0,QueryTriggerInteraction.Ignore);count=buffer.Length;}
            for(int i=0;i<count;i++)
            {
                var hit=buffer[i];
                if (hit.transform.IsChildOf(owner.transform) || hit.transform.IsChildOf(transform)) continue;
                if (hit.distance <= distance) { distance = hit.distance; impact = true; }
            }
            transform.position += direction * distance; travelled += distance;
            if (particles != null) particles.transform.SetPositionAndRotation(transform.position, transform.rotation);
            if (impact || travelled >= settings.ProjectileRange - 0.001f) End(true);
        }
        void End(bool spawn)
        {
            if (ended) return; ended = true;fadeTime=0;
            if (particles != null){particles.transform.SetParent(null,true);foreach(var ps in particles.GetComponentsInChildren<ParticleSystem>())ps.Stop(false,ParticleSystemStopBehavior.StopEmitting);}
            if (spawn) terminated?.Invoke(transform.position);
            terminated=null;
        }
        void OnDisable(){terminated=null;settings=null;}
    }
}
