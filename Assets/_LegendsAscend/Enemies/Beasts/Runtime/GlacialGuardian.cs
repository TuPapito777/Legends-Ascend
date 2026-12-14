using UnityEngine;
using UnityEngine.AI;
using LegendsAscend.Combat;
using LegendsAscend.Personajes;
using LegendsAscend.Vfx.ReferenceEfectos;

namespace LegendsAscend.Enemies.Beasts
{
    // Parámetros provisionales. Las tres ventanas vienen del clip, no de la distancia al blanco.
    public sealed class GlacialGuardian : MonoBehaviour
    {
        public float reach=25, speed=39, halfWidth=2.15f;
        public float radius=38, roarDelay=1.45f, roarInterval=11, boltDamage=34;
        const int Rays=20;
        readonly Vector3[] rays=new Vector3[Rays];
        readonly RaycastHit[] surface=new RaycastHit[12];
        readonly Wave[] waves={new Wave(),new Wave(),new Wave()};
        sealed class Wave
        {
            public Vector3 origin, direction;
            public float front, next;
            public uint id;
            public bool live;
            public readonly System.Collections.Generic.HashSet<Health> touched=new System.Collections.Generic.HashSet<Health>();
        }
        [Header("Evasión de control (provisional)")]
        [Min(.1f)] public float chainGap=1.15f, quickBreak=1.2f, doubleBreak=2.4f, longBreak=3.25f;
        [Min(1)] public float escapeCooldown=8;
        public int Escapes {get;private set;}
        EnemyElectrocution stun;
        float lastControl=-100,lastHit=-100,heldSeconds,nextEscape;
        int holds,seenStuns;
        bool hit;
        ForestCreatureBrain brain;
        ForestCreatureCombo combo;
        Transform chest, head;
        Material frostShard;
        float nextRoar, roarAt, nextPulse, nextTry;
        Vector3 center;
        uint serial=8800;
        bool roaring, discharged;
        public int Cuts {get;private set;}
        public int Storms {get;private set;}
        public bool Charging=>roaring&&!discharged;
        public event System.Action<bool> Roar;
        static RefFx.TintScope Frost()=>RefFx.Tint(new Color(.45f,1.3f,2),new Color(.07f,.26f,1.4f),Color.white);

        void Awake()
        {
            frostShard=Resources.Load<Material>("Bestias/Espina");
            brain=GetComponent<ForestCreatureBrain>();
            combo=brain.Combo;
            stun=GetComponent<EnemyElectrocution>();
            combo.WaveContact=true;
            combo.Cut+=Cast;
            combo.Swing+=Face;
            chest=combo.Animator.transform.Find("Armature/Hips/Spine/Chest/UpperChest");
            if(chest)head=chest.Find("Neck/Head");
            nextRoar=Time.time+5.5f;
            nextTry=Time.time+.85f;
        }
        void OnEnable(){brain.Health.Damaged+=RememberHit;}
        void RememberHit(DamageReport report)
        {
            var request=report.Request;
            if(!report.Applied || !request.Source || !request.Source.GetComponentInParent<PersonajeJugable>())return;
            // Los cortes de una misma V y la explosión de Nova son parte de la captura inicial.
            if(!stun.Active && request.AttackName!="SkillV.Cut" && request.AttackName!="SkillV.Final"
                && request.AttackName!="Zoe.Nova")hit=true;
        }

        void OnDestroy()
        {
            if(!combo)return;
            combo.Cut-=Cast;
            combo.Swing-=Face;
            combo.WaveContact=false;
        }
        void OnDisable()
        {
            if(brain && brain.Health)brain.Health.Damaged-=RememberHit;
            heldSeconds=0;holds=0;hit=false;
            StopRoar();
            foreach(var wave in waves)wave.live=false;
        }
        void Face(int index)
        {
            if(!combo.Target)return;
            Vector3 d=Vector3.ProjectOnPlane(combo.Target.transform.position-transform.position,Vector3.up);
            if(d.sqrMagnitude>.001f)transform.rotation=Quaternion.LookRotation(d);
        }
        void Update()
        {
            if(!brain.Health.IsAlive){StopRoar();return;}
            for(int i=0;i<3;i++)if(waves[i].live)Advance(waves[i],i);
            if((stun && stun.Active) || brain.Reaction.Locked)
            {
                StopRoar();
                if(stun && Time.deltaTime>0)TryEscape();
                return;
            }
            hit=false;
            if(!combo.isActiveAndEnabled){StopRoar();return;}
            if(roaring){TickStorm();return;}
            if(combo.IsAttacking || !combo.Target || !combo.Target.IsAlive || !combo.Target.isActiveAndEnabled ||
               !brain.Motor.Grounded || brain.Motor.Traversal || (brain.Rock && brain.Rock.Busy))return;
            float d=(combo.Target.transform.position-transform.position).sqrMagnitude;
            if(Time.time>=nextRoar && d<=radius*radius && brain.Engaged)
            {
                Face(0);
                center=transform.position;
                roarAt=Time.time;
                combo.ExternalAttack=roaring=true;
                discharged=false;
                Roar?.Invoke(false);
                using(Frost())for(int i=0;i<Rays;i++)
                {
                    rays[i]=Quaternion.AngleAxis(i*360f/Rays,Vector3.up)*transform.forward;
                    RefFx.Beam(center+Vector3.up*.14f,Ground(center+rays[i]*radius)+Vector3.up*.14f,roarDelay,.26f,1.15f);
                }
            }
            else if(Time.time>=nextTry && d<combo.Settings.Range*combo.Settings.Range && brain.Engaged)
            {
                nextTry=Time.time+.16f;
                combo.TryBegin();
            }
        }
        void TryEscape()
        {
            float now=Time.time;
            if(now-lastControl>chainGap){holds=0;heldSeconds=0;}
            bool started=stun.Active && seenStuns!=stun.Starts;
            seenStuns=stun.Starts;
            if(holds==0 || ((started || hit) && now-lastHit>.18f)){holds++;lastHit=now;}
            hit=false;
            heldSeconds+=Time.deltaTime;
            lastControl=now;
            float limit=holds>=3?quickBreak:holds==2?doubleBreak:longBreak;
            if(heldSeconds<limit || now<nextEscape || now-lastHit<.16f || !brain.Target ||
                stun.Suspended || stun.Owner is SwordFlash.SwordFlashAbility)return;
            if(!FindEscape(out var destination)){nextEscape=now+.25f;return;}

            if(stun.Owner is SkillV.SkillVTargets field)field.ReleaseEscaped(stun);
            else if(stun.Active)stun.End(stun.Owner);
            var reaction=brain.Reaction;
            if(reaction.enabled && reaction.Locked){reaction.enabled=false;reaction.enabled=true;}
            combo.Cancel();
            var origin=transform.position;
            brain.Motor.BlinkTo(destination);
            if(brain.Agent && brain.Agent.enabled && brain.Agent.isOnNavMesh)brain.Agent.ResetPath();
            brain.AlertAt(brain.Target.position);
            Face(0);
            Escapes++;holds=0;heldSeconds=0;lastControl=-100;
            nextEscape=now+escapeCooldown;
            nextRoar=now+.4f;nextTry=nextRoar+.4f;
            using(Frost())
            {
                var offset=Vector3.up*1.3f;
                RefFx.Converge(origin+offset,2.5f,14,.2f);
                RefFx.Bolt(origin+offset,transform.position+offset,.26f,.22f,.18f,2);
                RefFx.Ring(transform.position+Vector3.up*.12f,Vector3.up,1,3,.42f,true,1.25f,false);
            }
        }

        bool FindEscape(out Vector3 destination)
        {
            destination=default;
            var body=brain.Motor.Body;
            if(!body || !body.enabled)return false;
            var hero=brain.Target.position;
            var delta=Vector3.ProjectOnPlane(transform.position-hero,Vector3.up);
            if(delta.sqrMagnitude<.01f)delta=Vector3.forward;
            var extents=body.bounds.extents;
            float r=extents.x+.05f;
            float range=stun.Owner is SkillV.SkillVTargets zone?Mathf.Max(9,zone.Radius+r+1):9;
            for(int i=0;i<8;i++)
            {
                float a=(i%2==0?1:-1)*(Escapes%2==0?1:-1)*(46+31*(i/2));
                var point=hero+Quaternion.AngleAxis(a,Vector3.up)*delta.normalized*range;
                if(!NavMesh.SamplePosition(point,out var nav,2.5f,NavMesh.AllAreas) ||
                    !Physics.Raycast(nav.position+Vector3.up,Vector3.down,out var floor,2,~0,QueryTriggerInteraction.Ignore) ||
                    floor.normal.y<.86f || floor.collider.GetComponentInParent<Health>())continue;
                point=floor.point+Vector3.up*(body.skinWidth+.08f);
                if((point-transform.position).sqrMagnitude<16 ||
                    Physics.CheckCapsule(point+Vector3.up*r,point+Vector3.up*(2*extents.y-r),r,~0,QueryTriggerInteraction.Ignore))continue;
                if(Physics.Linecast(point+Vector3.up,hero+Vector3.up,out var wall,~0,QueryTriggerInteraction.Ignore)
                    && !wall.transform.IsChildOf(brain.Target))continue;
                destination=point;return true;
            }
            return false;
        }

        void LateUpdate()
        {
            if(!roaring || !chest)return;
            float k=Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.time-roarAt)/.38f))*
                    (1-Mathf.SmoothStep(0,1,(Time.time-roarAt-roarDelay)/.48f));
            chest.rotation=Quaternion.AngleAxis(-19*k,transform.right)*chest.rotation;
            if(head)head.rotation=Quaternion.AngleAxis(-21*k,transform.right)*head.rotation;
        }
        void StopRoar()
        {
            if(!roaring)return;
            roaring=false;
            if(combo)combo.ExternalAttack=false;
            nextRoar=Time.time+roarInterval;
            nextTry=Time.time+.7f;
        }
        void TickStorm()
        {
            float age=Time.time-roarAt;
            using(Frost())
            {
                if(age<roarDelay && Time.time>=nextPulse)
                {
                    nextPulse=Time.time+.19f;
                    var p=center+Vector3.up*2;
                    RefFx.Converge(p,5,9,.36f);
                    RefFx.Bolt(p+Vector3.up*7,p,.18f,.08f,.28f,1);
                    RefFx.Ring(center+Vector3.up*.18f,Vector3.up,1,7,.45f,true,1,false);
                }
                if(age>=roarDelay && !discharged)
                {
                    discharged=true;Storms++;serial++;
                    Roar?.Invoke(true);
                    RefFx.Flash(center+Vector3.up*2,9,19,.34f);
                    RefFx.Shake(.07f);
                    foreach(var dir in rays)
                    {
                        var end=Ground(center+dir*radius)+Vector3.up*.75f;
                        RefFx.Bolt(center+Vector3.up*1.6f,end,.43f,.32f,.25f,1);
                        RefFx.Beam(center+Vector3.up,end,.25f,.68f,1.6f);
                        RefFx.Bolt(end+Vector3.up*12,end,.36f,.18f,.25f,0);
                    }
                    TestHeroes(null,0,0);
                }
            }
            if(age>roarDelay+.5f)StopRoar();
        }
        void Cast(int i)
        {
            var wave=waves[i];
            wave.live=true;wave.origin=transform.position;wave.direction=transform.forward;
            wave.touched.Clear();wave.front=wave.next=0;wave.id=++serial;Cuts++;
            using(Frost())
            {
                var p=transform.position+transform.forward*1.1f+Vector3.up*1.36f;
                RefFx.Slash(p,transform.rotation*Quaternion.Euler(0,0,i==0?42:i==1?-45:87),.5f,3.2f,.29f,transform.forward*2,1.4f);
                RefFx.Flash(p,4,7,.2f);
            }
        }
        void Advance(Wave w,int i)
        {
            float last=w.front;
            w.front=Mathf.Min(reach,last+Time.deltaTime*speed);
            Vector3 side=Vector3.Cross(Vector3.up,w.direction);
            while(w.next<=w.front)
            {
                Vector3 p=Ground(w.origin+w.direction*w.next);
                for(int j=-1;j<=1;j++)
                    IceCrystals.Spawn(p+side*(j*halfWidth*.68f), (Vector3.up+w.direction*.32f+side*j*.33f).normalized,
                        (j==0?2.26f:1.48f)*(i==2?1.26f:1),.49f,frostShard,.055f,.42f,.29f);
                using(Frost())RefFx.Smoke(p+Vector3.up*.25f,3,1,.7f,Vector3.up,.85f);
                w.next+=1.38f;
            }
            TestHeroes(w,last,combo.Settings.Damage[i]);
            if(w.front>=reach)w.live=false;
        }
        void TestHeroes(Wave wave,float last,float damage)
        {
            var heroes=PersonajeJugable.Todos;
            for(int i=0;i<heroes.Count;i++)Test(heroes[i].Health,wave,last,damage);
            if(combo.Target && !combo.Target.GetComponent<PersonajeJugable>())Test(combo.Target,wave,last,damage);
        }
        void Test(Health h,Wave w,float last,float damage)
        {
            if(!h || !h.isActiveAndEnabled || !h.IsAlive)return;
            Vector3 d=h.transform.position-(w==null?center:w.origin);
            if(Mathf.Abs(d.y)>3.4f)return;
            d.y=0;
            if(w!=null)
            {
                float z=Vector3.Dot(w.direction,d);
                if(z<last-.42f || z>w.front+.42f || (d-z*w.direction).sqrMagnitude>halfWidth*halfWidth || !w.touched.Add(h))return;
            }
            else
            {
                if(d.sqrMagnitude>radius*radius)return;
                bool hit=false;
                foreach(var ray in rays)
                {
                    float z=Vector3.Dot(ray,d);
                    if(z>=0 && (d-ray*z).sqrMagnitude<1.65f*1.65f){hit=true;break;}
                }
                if(!hit)return;
            }
            var point=h.transform.position+Vector3.up;
            // Misma reacción de lanzamiento que el especial helado, sin repetir si lo evadió.
            var result=h.TakeDamage(new DamageRequest(gameObject,w==null?serial:w.id,
                w==null?"Minotauro.Tormenta":YetiFrostSpecial.AttackName,w==null?boltDamage:damage,point));
            if(result.Applied)using(Frost())RefFx.Flash(point,4,7,.22f);
        }
        Vector3 Ground(Vector3 p)
        {
            int n=Physics.RaycastNonAlloc(p+Vector3.up*4,Vector3.down,surface,9,~0,QueryTriggerInteraction.Ignore);
            float nearest=10;
            for(int i=0;i<n;i++)
            {
                var hit=surface[i];
                if(hit.distance>=nearest || hit.normal.y<.5f || hit.collider.GetComponentInParent<Health>())continue;
                nearest=hit.distance;p=hit.point;
            }
            return p;
        }
    }
}
