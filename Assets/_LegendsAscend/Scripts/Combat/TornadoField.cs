using UnityEngine;
using LegendsAscend.Presentation;

namespace LegendsAscend.Combat
{
    public sealed class TornadoField : MonoBehaviour
    {
        GameObject owner;
        Health source;
        SwordSkillSettings settings;
        ReusableCombatVfx vfx;
        float remaining, nextTick;
        uint id;
        System.Func<uint> nextSequence;
        readonly SkillTargetQuery query=new SkillTargetQuery();
        public void SetSequenceAllocator(System.Func<uint> allocator){nextSequence=allocator;}
        public void Configure(GameObject caster, SwordSkillSettings data, ReusableCombatVfx effects, uint sequence)
        {
            owner = caster; source = owner.GetComponent<Health>(); settings = data; vfx = effects;
            remaining = data.TornadoSeconds; id = sequence;
            vfx.Play(vfx.Library.Tornado, transform.position, Quaternion.identity, 0.8f, remaining);
            vfx.Play(vfx.Library.Explosion, transform.position, Quaternion.identity, 0.55f, 1);
            var ribbons=new LineRenderer[2];
            for(int ribbon=0;ribbon<2;ribbon++)
            {
                var funnel=new GameObject("Ascending suction ribbon "+ribbon).AddComponent<LineRenderer>();funnel.transform.SetParent(transform,false);ribbons[ribbon]=funnel;funnel.sharedMaterial=vfx.Library.EnergyMaterial;
                funnel.useWorldSpace=false;funnel.positionCount=72;funnel.startWidth=.045f;funnel.endWidth=.14f;funnel.startColor=new Color(.5f,.2f,1,.25f);funnel.endColor=new Color(.9f,.5f,1,.55f);funnel.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                for(int i=0;i<72;i++){float phase=i/71f,angle=phase*Mathf.PI*8+ribbon*Mathf.PI,radius=Mathf.Lerp(.25f,1.65f,phase);funnel.SetPosition(i,new Vector3(Mathf.Cos(angle)*radius,phase*3.5f,Mathf.Sin(angle)*radius));}
            }
        }
        void Update()
        {
            if (settings == null) return;
            if (source == null || owner == null || !source.IsAlive || (remaining -= Time.deltaTime) <= 0) { Destroy(gameObject); return; }
            transform.Rotate(Vector3.up, 180 * Time.deltaTime);
            nextTick -= Time.deltaTime; bool tick = nextTick <= 0;
            if (tick) nextTick += Mathf.Max(0.1f, settings.TickSeconds);
            query.Around(transform.position+Vector3.up,settings.TornadoRadius,owner);
            for(int i=0;i<query.Count;i++)
            {
                var health=query[i];if (!query.Visible(transform.position + Vector3.up, health, owner)) continue;
                var enemy = health.GetComponent<IAttractable>();
                if (enemy != null) enemy.Attract(transform.position, settings.PullSpeed, settings.LiftHeight, 0.15f, Time.deltaTime);
                if (tick) SkillTargets.Hit(health, owner, nextSequence!=null?nextSequence():++id, "Dragon tornado", settings.TickDamage);
            }
        }
    }
}
