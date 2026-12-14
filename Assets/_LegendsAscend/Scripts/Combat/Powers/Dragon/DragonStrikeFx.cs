using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.SwordCharge;
using LegendsAscend.Vfx;
using LegendsAscend.Vfx.Ascension;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;

namespace LegendsAscend.Combat.Powers.Dragon
{
    // Lee el contacto del clip después de que el combo haya colocado la espada en la mano.
    [DefaultExecutionOrder(11720), DisallowMultipleComponent]
    public sealed class DragonStrikeFx : MonoBehaviour
    {
        DragonBasicCombo combo;
        SwordChargeVisual blade;
        SwordAttackAudio sound;
        ImpactFrameService frames;
        ParticleSystem flame, ink, stones, edge;
        Vector3 previousTip;
        bool tracking;
        Color tint;
        int observed, sounded;
        float budget;
        public int Cuts { get; private set; }
        public int Slams { get; private set; }

        void Start()
        {
            combo = GetComponent<DragonBasicCombo>();
            blade = GetComponent<SwordChargeVisual>();
            sound = GetComponent<SwordAttackAudio>();
            var fx = GetComponent<SwordComboVfx>();
            frames = fx && fx.ImpactFrames ? fx.ImpactFrames : FindAnyObjectByType<ImpactFrameService>();
        }

        void Prepare()
        {
            var body = GetComponent<AscensionBodyAura>();
            if (!body || !body.Profile) return;
            var p = body.Profile;
            tint = p.FlameTint;
            flame = AscensionBodyAura.CreatePlume(transform,null,"Dragón · Filo",p.FlameMaterial,40,.12f,0);
            ink = AscensionBodyAura.CreatePlume(transform,null,"Dragón · Tinta",p.SmokeMaterial,64,.1f,.7f);
            edge = AscensionBodyAura.CreatePlume(transform,null,"Dragón · Cresta",p.TongueMaterial,96,.09f,0);
            AscensionBodyAura.ConfigurePlumes(flame,edge,ink);
            stones = AscensionBodyAura.CreatePlume(transform,null,"Dragón · Piedras",p.DebrisMaterial,16,0,0);
            AscensionBodyAura.ConfigureDebris(stones,1.35f);
        }

        void LateUpdate()
        {
            if (!combo || !combo.IsAttacking || Time.deltaTime <= 0) return;
            int i = combo.CurrentAttack-1;
            float delta = combo.AttackTime - combo.Settings.Blows[i].Impact;
            if (observed != combo.AttackCount)
            {
                // Un fotograma largo puede cruzar contacto y encadenamiento en el mismo Update.
                if (i>0 && observed == combo.AttackCount-1 && observed != sounded) Cut(i-1,false);
                observed = combo.AttackCount;
                budget = 0;
                tracking = false;
                if (!flame) Prepare();
            }
            bool contact = delta >= 0 && sounded != observed;
            if (contact)
            {
                sounded = observed;
                Cut(i,i == combo.Settings.Blows.Length-1);
            }
            if (!blade || blade.VisualActive || !flame || !ink || !combo.Sword.Invocation.Weapon) return;
            if (!contact && (delta < -.115f || delta > .12f)) return;
            var w = combo.Sword.Invocation.Weapon.transform;
            Vector3 a = w.TransformPoint(blade.Hilt), b = w.TransformPoint(blade.Tip);
            if (tracking && edge)
            {
                float distance = Vector3.Distance(previousTip,b);
                int samples = distance < 2.6f ? Mathf.Min(12,Mathf.FloorToInt(distance/.064f)) : 0;
                for (int j=0;j<samples;j++)
                {
                    Vector3 p = Vector3.Lerp(previousTip,b,(j+.5f)/samples);
                    edge.Emit(new ParticleSystem.EmitParams {
                        position=p, velocity=(b-a)*.26f+Vector3.up*.27f, startSize=.21f,
                        startLifetime=.14f,startColor=tint,rotation=Random.Range(-35,35)
                    },1);
                }
            }
            tracking = true;
            previousTip = b;
            budget += Mathf.Min(.05f,Time.deltaTime)*116f + (contact ? 8 : 0);
            while (budget >= 1)
            {
                budget--;
                bool dark = Random.value < .38f;
                (dark ? ink : flame).Emit(new ParticleSystem.EmitParams {
                    position = Vector3.Lerp(a,b,Random.Range(.12f,1f)),
                    velocity = Vector3.up*Random.Range(.25f,1.2f) + Random.insideUnitSphere*.32f,
                    startLifetime = Random.Range(.13f,.235f), startSize = Random.Range(.16f,.31f),
                    startColor = dark ? Color.white : tint, rotation = Random.Range(-60f,60f)
                },1);
            }
        }

        void Cut(int i, bool slam)
        {
            Cuts++;
            if (sound) sound.DragonCut(i,slam);
            Vector3 fwd = transform.forward;
            Vector3 center = transform.position + Vector3.up*(slam ? .78f : 1.04f) + fwd*.16f;
            float roll = slam ? 87 : i==0 ? -32 : i==1 ? 38 : -12;
            var plane = transform.rotation*Quaternion.Euler(0,0,roll);
            float radius = slam ? 2.18f : i == 2 ? 1.98f : 1.72f;
            float sign = i == 1 ? -1 : 1;
            Vector3 tip = center + plane * new Vector3(sign*.82f,0,.82f);
            Crest(center,plane,radius,sign,slam);
            using (RefFx.Tint(new Color(1.2f,.12f,3.6f),new Color(.21f,.01f,1.1f),new Color(1.95f,1.52f,2.55f)))
            {
                RefFx.Slash(center,plane,.54f,radius,.23f,fwd*.38f,1.35f);
                RefFx.Slash(center,plane*Quaternion.Euler(0,0,sign*7),.48f,radius*.87f,.32f,fwd*.25f,.68f,.043f);
                RefFx.ForceWave(center,plane,.45f,radius*1.23f,.29f,fwd*.95f,.72f);
                RefFx.Sparks(tip,11,2,7,.29f,fwd*.45f+plane*Vector3.right*sign,.7f,.034f);
                RefFx.Ink(center+fwd*.9f,8,1.3f,4,.31f,Vector3.up*.4f);
                RefFx.Flare(tip,.78f,.13f);
                RefFx.Flash(center,3.6f,4,.17f);
                if (slam) Slam(transform.position + fwd*.98f);
            }
        }

        // Una cresta de llamas y tinta acompaña la curva del tajo en el mismo plano.
        void Crest(Vector3 center, Quaternion plane, float radius, float sign, bool slam)
        {
            if (!ink || !edge) return;
            int count = slam ? 32 : 24;
            for (int j=0; j<count; j++)
            {
                float u = j/(count-1f);
                float angle = Mathf.Lerp(-76,76,u)*Mathf.Deg2Rad*sign;
                Vector3 normal = plane*new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                Vector3 tangent = Vector3.Cross(plane*Vector3.up,normal)*sign;
                float size = Mathf.Sin(u*Mathf.PI);
                Vector3 point = center + normal*(radius*.72f);
                if (slam && point.y < transform.position.y+.08f) continue;
                Vector3 drift = normal*Random.Range(.9f,2.25f)+tangent*1.45f;
                ink.Emit(new ParticleSystem.EmitParams {
                    position=point+Random.insideUnitSphere*.09f, velocity=drift*.83f+Vector3.up*.41f,
                    startLifetime=Random.Range(.19f,.36f),startSize=.16f+size*.38f,
                    rotation=Random.Range(-85,85),startColor=Color.white
                },1);
                edge.Emit(new ParticleSystem.EmitParams {
                    position=point-normal*.09f, velocity=drift, startLifetime=.14f+size*.1f,
                    startSize=.13f+size*.34f,rotation=angle*Mathf.Rad2Deg,startColor=tint
                },1);
            }
        }

        void Slam(Vector3 ground)
        {
            Slams++;
            Vector3 up = Vector3.up;
            if (Physics.Raycast(ground+up*.65f,Vector3.down,out var hit,2f,~0,QueryTriggerInteraction.Ignore)
                && hit.normal.y>.5f && hit.collider.GetComponentInParent<IDamageable>() == null)
            {
                ground=hit.point;
                up=hit.normal;
            }
            ground+=up*.06f;
            if (frames) frames.Play(ground,.085f,1f);
            RefFx.Ring(ground,up,.25f,3.35f,.37f,false,1.25f,true);
            RefFx.Smoke(ground,9,1f,.64f,up*.4f,.76f);
            RefFx.Shake(.042f);
            RefFx.Flash(ground+up*.32f,8,5,.21f);
            var plane=Quaternion.FromToRotation(Vector3.up,up)*transform.rotation;
            for (int j=0;j<3;j++)
            {
                var rot=plane*Quaternion.Euler(0,120*j,0);
                RefFx.ForceWave(ground+up*.12f,rot,.35f,2.7f,.38f,rot*Vector3.forward*1.6f+up*.38f,.94f);
            }
            using (RefFx.Tint(new Color(1.7f,.16f,2.7f),new Color(.29f,.02f,.74f)))
            {
                RefFx.Flare(ground+up*.12f,1.75f,.17f,1.14f);
                RefFx.Ink(ground+up*.1f,16,1.7f,6,.48f,up*1.6f);
                RefFx.Sparks(ground,22,2,8,.45f,up*1.35f,.95f,.045f);
                for(int j=0;j<7;j++)
                {
                    Vector3 dir=plane*Quaternion.Euler(0,(j+Random.Range(-.24f,.24f))*360/7,0)*Vector3.forward;
                    Vector3 knee=ground+dir*.94f;
                    Vector3 end=knee+dir*Random.Range(.9f,1.7f)+Vector3.Cross(dir,up)*.35f;
                    RefFx.Beam(ground,knee,.22f,.105f,1.08f);
                    RefFx.Beam(knee,end,.26f,.052f,.88f,.024f);
                }
            }
            if (!stones) return;
            for (int j=0;j<14;j++)
            {
                var dir=plane*Quaternion.Euler(0,(j+Random.value)*360/14,0)*Vector3.forward;
                stones.Emit(new ParticleSystem.EmitParams {
                    position=ground+dir*Random.Range(.14f,.62f), velocity=dir*Random.Range(1.4f,3.4f)+up*Random.Range(2.45f,4.65f),
                    startLifetime=Random.Range(.7f,1f), startSize=Random.Range(.105f,.26f),
                    rotation3D=Random.insideUnitSphere*180, startColor=new Color(.38f,.31f,.28f)
                },1);
            }
        }

        void OnDisable()
        {
            if (edge) edge.Clear();
            if (flame) flame.Clear();
            if (ink) ink.Clear();
            if (stones) stones.Clear();
        }
    }
}
