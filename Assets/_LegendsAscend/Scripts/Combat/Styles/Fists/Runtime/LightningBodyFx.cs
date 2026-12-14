using System.Collections.Generic;
using LegendsAscend.Vfx.Ascension;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;

namespace LegendsAscend.FistCombo
{
    // Presentación compartida. No desactiva el Animator, la cápsula ni los efectos de otras habilidades.
    [DefaultExecutionOrder(11550), DisallowMultipleComponent]
    public sealed class LightningBodyFx : MonoBehaviour
    {
        Animator animator;
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Renderer> hidden = new List<Renderer>();
        static readonly Color[] hues = {
            new Color(1,.01f,.48f), new Color(1,.26f,.01f), new Color(1,.82f,.04f),
            new Color(.03f,1,.24f), new Color(.01f,.68f,1), new Color(.48f,.06f,1)
        };
        ParticleSystem flame, ink;
        Vector3 direction, tail;
        int hue;
        float next;
        bool dodge;
        public bool Vanished { get; private set; }
        public int Rushes { get; private set; }
        Vector3 Center => transform.position + Vector3.up * (dodge ? .82f : .98f);

        internal static LightningBodyFx For(Animator model)
        {
            var owner = model.GetComponentInParent<Presentation.SwordInvocation.SwordInvocationController>();
            var go = owner ? owner.gameObject : model.gameObject;
            if (!go.TryGetComponent<LightningBodyFx>(out var fx)) fx=go.AddComponent<LightningBodyFx>();
            fx.animator=model;
            return fx;
        }

        Color Hue(int offset) => hues[(hue+offset)%hues.Length];
        RefFx.TintScope Paint(int offset)
        {
            var c=Hue(offset);
            return RefFx.Tint(c*2.5f,c,Color.Lerp(Color.white,c,.48f)*1.7f);
        }

        void Prepare()
        {
            var body=GetComponent<AscensionBodyAura>();
            if (!body || !body.Profile) return;
            var p=body.Profile;
            flame=AscensionBodyAura.CreatePlume(transform,null,"Rayo · Llamas",p.FlameMaterial,80,.14f,0);
            ink=AscensionBodyAura.CreatePlume(transform,null,"Rayo · Tinta",p.SmokeMaterial,36,.1f,.7f);
            AscensionBodyAura.ConfigurePlumes(flame,null,ink);
            // El mismo shader de Ren en blanco para que cada partícula elija su matiz.
            var props=new MaterialPropertyBlock();
            props.SetColor("_CoreColor",Color.white*2f);
            props.SetColor("_MidColor",Color.white*1.3f);
            props.SetColor("_EdgeColor",Color.white*.38f);
            if (flame) flame.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(props);
        }

        internal void Begin(Vector3 dir, bool isDodge)
        {
            if (Vanished || !isActiveAndEnabled) return;
            if (!flame) Prepare();
            direction=dir;
            dodge=isDodge;
            tail=Center;
            hue=(hue+1)%hues.Length;
            animator.GetComponentsInChildren(true,renderers);
            foreach (var r in renderers)
            {
                if (!(r is SkinnedMeshRenderer || r is MeshRenderer) || r.forceRenderingOff) continue;
                hidden.Add(r);
                r.forceRenderingOff=true;
            }
            Vanished=true;
            Rushes++;
            next=0;
            using (Paint(0)) RefFx.Flash(tail,3.5f,3f,.12f);
            using (Paint(2)) RefFx.Flare(tail,1.25f,.11f);
        }

        void LateUpdate()
        {
            if (!Vanished || Time.time < next || Time.deltaTime <= 0) return;
            next=Time.time+.018f;
            Vector3 p=Center, side=Vector3.Cross(Vector3.up,direction);
            float k=dodge ? 1.25f : .88f;
            Vector3 tip=p+direction*(.72f*k);
            // Punta blanca, barra transversal y filamentos de color sobre la trayectoria real.
            using (Paint(2))
            {
                RefFx.Beam(p-direction*.74f,tip,.075f,.36f*k,1.25f);
                RefFx.Beam(p-side*.73f*k,p+side*.73f*k,.064f,.12f*k,1.12f);
                RefFx.Glow(p,.88f*k,.12f,.09f,.87f);
            }
            if ((tail-p).sqrMagnitude>.004f)
            {
                using (Paint(0)) RefFx.Beam(tail,p,.14f,.22f*k,1.12f);
                using (Paint(4)) RefFx.Bolt(tail+side*.17f,p,.125f,.095f*k,.13f,1,.04f,1.2f);
                using (Paint(1)) RefFx.Beam(tail-side*.22f,p,.11f,.065f*k,1.2f);
            }
            Plumes(p,-direction,4,.19f);
            tail=p;
            hue=(hue+1)%hues.Length;
        }

        internal void End(bool arrival)
        {
            if (!Vanished) return;
            foreach (var r in hidden) if (r) r.forceRenderingOff=false;
            hidden.Clear();
            Vanished=false;
            if (arrival)
            {
                using (Paint(0)) RefFx.Flare(Center,1.55f,.13f);
                Plumes(Center,Vector3.up,17,.46f);
            }
        }

        internal void Punch(Vector3 dir,bool final)
        {
            var p=Center+dir*.84f;
            float k=final ? 1.42f : 1f;
            Plumes(Center,Vector3.up,15,.51f);
            Plumes(p,dir,16,.24f);
            using (Paint(1))
            {
                RefFx.Slash(Center,transform.rotation*Quaternion.Euler(0,0,hue%2==0 ? 42 : -35),.24f,1.34f*k,.16f,dir*.48f,1.23f);
                RefFx.Flash(p,4*k,4,.14f);
            }
            using (Paint(3))
            {
                RefFx.Ring(p,dir,.17f,1.25f*k,.22f,false,1.12f);
                RefFx.Sparks(p,9,2,7,.29f,dir,.7f,.034f);
            }
            for (int j=0;j<3;j++)
                using (Paint(j*2)) RefFx.Bolt(p,p+dir*.76f+Random.onUnitSphere*k,.16f,.087f*k,.18f,1,.04f,1.08f);
        }

        void Plumes(Vector3 at,Vector3 dir,int count,float radius)
        {
            if (!flame || !ink) return;
            for (int j=0;j<count;j++)
            {
                bool dark=j%4==0;
                (dark ? ink : flame).Emit(new ParticleSystem.EmitParams {
                    position=at+Random.insideUnitSphere*radius, velocity=dir*Random.Range(.55f,2.4f)+Random.insideUnitSphere,
                    startColor=dark ? Color.white : Hue(j), rotation=Random.Range(-60,60),
                    startLifetime=Random.Range(.16f,.31f), startSize=Random.Range(.19f,.44f)
                },1);
            }
        }
        void OnDisable()
        {
            End(false);
            if (flame) flame.Clear();
            if (ink) ink.Clear();
        }
    }
}
