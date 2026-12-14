using System;
using UnityEngine;
namespace LegendsAscend.Vfx
{
    // Generation prevents a stale handle releasing a later rental of the same slot.
    public readonly struct VfxHandle
    {
        internal readonly VfxService Owner; internal readonly int Slot, Generation;
        internal VfxHandle(VfxService owner,int slot,int generation) { Owner=owner; Slot=slot; Generation=generation; }
        public bool IsAlive => Owner && Owner.IsAlive(this);
    }
    [DefaultExecutionOrder(-500), DisallowMultipleComponent]
    public sealed class VfxService : MonoBehaviour
    {
        [Serializable] public struct Entry { public GameObject Prefab; [Min(1)] public int Capacity; }
        public Entry[] Entries=Array.Empty<Entry>();
        public VfxQualityProfile Quality;
        public static VfxService Instance { get; private set; }
        sealed class Slot
        {
            public GameObject Prefab, Object; public Transform Transform; public ParticleSystem[] Particles;
            public Renderer[] Renderers; public TrailRenderer[] Trails;
            public float[] Size, Speed, Rate, Distance, Burst, Simulation, TrailLife; public bool[] TrailEnabled; public ParticleSystem.MinMaxCurve[][] Counts; public int Generation;
            public bool Active, Stopping, HasParent; public Transform Follow; public Vector3 Offset; public Quaternion Rotation; public float Until, FadeAt, Strength; public VfxCategory Category;
            public MaterialPropertyBlock Block=new MaterialPropertyBlock();
        }
        Slot[] slots=Array.Empty<Slot>();
        static readonly int Tint=Shader.PropertyToID("_Tint"), Base=Shader.PropertyToID("_BaseColor"), ColorId=Shader.PropertyToID("_Color"), Energy=Shader.PropertyToID("_Energy"), Power=Shader.PropertyToID("_Intensity"), Boost=Shader.PropertyToID("_Boost");
        void Awake()
        {
            if(Instance && Instance!=this) { enabled=false; return; } Instance=this;
            int total=0; foreach(var e in Entries)if(e.Prefab)total+=Mathf.Clamp(e.Capacity,1,128);
            slots=new Slot[total]; int n=0;
            // Inactive parent prevents playOnAwake from firing during prewarm.
            var warm=new GameObject("VFX prewarm"); warm.SetActive(false); warm.transform.SetParent(transform,false);
            foreach(var e in Entries)if(e.Prefab)for(int k=0;k<Mathf.Clamp(e.Capacity,1,128);k++)
            {
                var go=Instantiate(e.Prefab,warm.transform); go.SetActive(false); go.transform.SetParent(transform,false);
                var s=new Slot { Prefab=e.Prefab,Object=go,Transform=go.transform,Particles=go.GetComponentsInChildren<ParticleSystem>(true),Renderers=go.GetComponentsInChildren<Renderer>(true),Trails=go.GetComponentsInChildren<TrailRenderer>(true) };
                int c=s.Particles.Length; s.Size=new float[c]; s.Speed=new float[c]; s.Rate=new float[c]; s.Distance=new float[c]; s.Burst=new float[c]; s.Simulation=new float[c];
                for(int i=0;i<c;i++) { var p=s.Particles[i]; var m=p.main; m.playOnAwake=false; m.stopAction=ParticleSystemStopAction.None; s.Size[i]=m.startSizeMultiplier; s.Speed[i]=m.startSpeedMultiplier; s.Simulation[i]=m.simulationSpeed; var em=p.emission; s.Rate[i]=em.rateOverTimeMultiplier; s.Distance[i]=em.rateOverDistanceMultiplier; s.Burst[i]=em.burstCount; }
                s.Counts=new ParticleSystem.MinMaxCurve[c][];
                s.TrailLife=new float[c]; s.TrailEnabled=new bool[c];
                for(int i=0;i<c;i++) { var tr=s.Particles[i].trails; s.TrailLife[i]=tr.lifetimeMultiplier; s.TrailEnabled[i]=tr.enabled; var em=s.Particles[i].emission; s.Counts[i]=new ParticleSystem.MinMaxCurve[em.burstCount]; for(int b=0;b<em.burstCount;b++)s.Counts[i][b]=em.GetBurst(b).count; }
                slots[n++]=s;
            }
            Destroy(warm);
        }
        public VfxHandle Play(VfxEffect effect,Vector3 pos,Quaternion rot,Transform parent=null,float scale=1,float strength=1,float duration=-1, Color? colorOverride=null)
        {
            if(!isActiveAndEnabled || !effect || !effect.Enabled || !effect.Prefab || (Quality && !Quality.Allows(effect.Category)))return default;
            for(int k=0;k<slots.Length;k++)
            {
                var s=slots[k]; if(s.Active || s.Prefab!=effect.Prefab)continue;
                s.Active=true; s.Stopping=false; s.Category=effect.Category; s.Generation++; s.Until=Time.time+Mathf.Max(.01f,duration>0?duration:effect.Duration); s.FadeAt=Time.time+(s.Until-Time.time)*.65f;
                // Follow a borrowed parent without giving it ownership of pooled objects.
                s.Follow=parent; s.HasParent=parent; s.Offset=parent?parent.InverseTransformPoint(pos):Vector3.zero; s.Rotation=parent?Quaternion.Inverse(parent.rotation)*rot:rot;
                s.Transform.SetPositionAndRotation(pos,rot); s.Transform.localScale=Vector3.one*Mathf.Max(.001f,scale*effect.Size);
                s.Strength=Mathf.Max(0,effect.Emission*strength)*(.55f+.25f*(int)effect.Intensity);
                s.Block.Clear(); s.Block.SetFloat(Power,s.Strength); s.Block.SetFloat(Boost,s.Strength);
                if(effect.OverrideColor || colorOverride.HasValue) { var color=colorOverride??effect.Color; s.Block.SetColor(Tint,color); s.Block.SetColor(Base,color); s.Block.SetColor(ColorId,color); s.Block.SetColor(Energy,color); if(colorOverride.HasValue){s.Block.SetColor("_Core",color);s.Block.SetColor("_CoreColor",color);} }
                foreach(var r in s.Renderers)if(r)r.SetPropertyBlock(s.Block);
                float q=Mathf.Max(0,effect.Quantity)*(Quality?Quality.Particles:1);
                for(int i=0;i<s.Particles.Length;i++)
                {
                    var p=s.Particles[i]; p.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                    var m=p.main; m.startSizeMultiplier=s.Size[i]; m.startSpeedMultiplier=s.Speed[i]*Mathf.Max(.01f,effect.Speed); m.simulationSpeed=s.Simulation[i];
                    var trails=p.trails; float tq=Quality?Quality.Trails:1; trails.enabled=s.TrailEnabled[i] && tq>0; trails.lifetimeMultiplier=s.TrailLife[i]*tq;
                    var em=p.emission; em.rateOverTimeMultiplier=s.Rate[i]*q; em.rateOverDistanceMultiplier=s.Distance[i]*q;
                    for(int b=0;b<(int)s.Burst[i];b++) { var burst=em.GetBurst(b); var count=s.Counts[i][b]; count.constantMin*=q; count.constantMax*=q; count.curveMultiplier*=q; burst.count=count; em.SetBurst(b,burst); }
                }
                s.Object.SetActive(true);
                foreach(var t in s.Trails)if(t) { t.Clear(); t.time=effect.TrailLength*(Quality?Quality.Trails:1); t.emitting=t.time>0; }
                // Each system is started once; never recursively restart subemitters.
                foreach(var p in s.Particles)p.Play(false);
                return new VfxHandle(this,k,s.Generation);
            }
            return default; // Exhaustion drops presentation; never Instantiate during combat.
        }
        internal bool IsAlive(VfxHandle h) => h.Owner==this && h.Slot>=0 && h.Slot<slots.Length && slots[h.Slot].Active && slots[h.Slot].Generation==h.Generation;
        public void Stop(VfxHandle h,float tail=.2f)
        {
            if(!IsAlive(h))return; var s=slots[h.Slot]; s.Stopping=true; s.Until=Time.time+Mathf.Max(.01f,tail); s.FadeAt=Time.time;
            foreach(var p in s.Particles)p.Stop(false,ParticleSystemStopBehavior.StopEmitting);
            foreach(var t in s.Trails)if(t)t.emitting=false;
        }
        public void Release(VfxHandle h) { if(IsAlive(h))Return(slots[h.Slot]); }
        void Return(Slot s)
        {
            foreach(var p in s.Particles)if(p)p.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach(var t in s.Trails)if(t) { t.emitting=false; t.Clear(); }
            if(s.Object) { s.Object.SetActive(false); s.Transform.SetParent(transform,false); } s.Active=false; s.Follow=null; s.HasParent=false;
        }
        void Update()
        {
            for(int i=0;i<slots.Length;i++) { var s=slots[i]; if(!s.Active)continue;
                if(!s.Object || (s.HasParent && !s.Follow) || Time.time>=s.Until || (Quality && !Quality.Allows(s.Category))) { Return(s); continue; }
                if(s.Follow)s.Transform.SetPositionAndRotation(s.Follow.TransformPoint(s.Offset),s.Follow.rotation*s.Rotation);
                if(Time.time>=s.FadeAt) { if(!s.Stopping) { s.Stopping=true; foreach(var p in s.Particles)p.Stop(false,ParticleSystemStopBehavior.StopEmitting); }
                    float fade=Mathf.Clamp01((s.Until-Time.time)/Mathf.Max(.001f,s.Until-s.FadeAt)); s.Block.SetFloat(Power,s.Strength*fade); s.Block.SetFloat(Boost,s.Strength*fade); foreach(var r in s.Renderers)if(r)r.SetPropertyBlock(s.Block); }
            }
        }
        void OnDisable() { foreach(var s in slots)if(s.Active)Return(s); }
        void OnDestroy() { if(Instance==this)Instance=null; foreach(var s in slots)if(s.Object)Destroy(s.Object); }
    }
}
