using UnityEngine;
using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using LegendsAscend.Personajes;
using LegendsAscend.Vfx.Ascension;
using LegendsAscend.Vfx.ReferenceEfectos;

namespace LegendsAscend.Story
{
    // Jefe de Fuego. Tras fijar la trayectoria no corrige el disparo ni el dash.
    public sealed partial class ShadowBrother : MonoBehaviour, IDamageGuard
    {
        public enum Action { Watch, Aim, Volley, Mark, Dash, Exposed, Evade, Leaving, Interrupted, Arrival, Blink, Counter }
        public Action State { get; private set; }
        public Health Life {get;private set;}
        public int Shots {get;private set;}
        public int Rushes {get;private set;}
        public int Dodges {get;private set;}
        public int Clashes {get;private set;}
        public bool Angry=>Life.CurrentHealth<=Life.MaximumHealth*.45f;
        public float speed=8, boltSpeed=24, rushRange=21, boltDamage=18, rushDamage=29;
        Health ren,zoe,target;
        Vector3 home,aim,from,to;
        CharacterController motor;
        Transform visual,hand;
        Animator anim;
        EnemyElectrocution stun;
        CombatReaction reaction;
        bool Controlled => stun.Active || reaction.Locked;
        float modelScale;
        public float Height=>motor.height;
        public Transform Head {get;private set;}
        AscensionBodyAura aura;
        AudioSource sound;
        AudioClip strike,pulse,boom;
        float age,fxAt,canEvade,shotAt,turn;
        int step,repeats,casts,taken;
        uint serial=13000;
        bool hitRen,hitZoe;
        struct Orb { public Vector3 p,v;public float ttl;public uint id; }
        readonly Orb[] orbs=new Orb[8];
        static RefFx.TintScope Dark()=>RefFx.Tint(new Color(.86f,.9f,1.05f),new Color(.023f,.02f,.036f),new Color(1.32f,1.32f,1.35f));
        static Vector3 Flat(Vector3 v){v.y=0;return v;}
        static bool Live(Health h)=>h && h.isActiveAndEnabled && h.IsAlive;
        static Vector3 Heart(Health h)=>h.transform.position+Vector3.up*.68f;

        public static ShadowBrother Create(Vector3 home,Health r,Health z,bool entrance=false)
        {
            var go=new GameObject("Hermano de Ren");
            go.SetActive(false);go.transform.position=home;
            var boss=go.AddComponent<ShadowBrother>();
            boss.home=home;boss.ren=r;boss.zoe=z;
            boss.motor=go.AddComponent<CharacterController>();
            var hero=r.GetComponent<CharacterController>();
            boss.modelScale=Mathf.Clamp(hero.height*hero.transform.lossyScale.y*1.045f,1.04f,1.5f);
            boss.motor.stepOffset=.24f;
            boss.motor.radius=.29f;boss.motor.height=boss.modelScale;boss.motor.center=Vector3.up*(boss.Height*.5f);
            boss.Life=go.AddComponent<Health>();boss.Life.InitializeMaximum(1380);
            var m=Instantiate(Resources.Load<GameObject>("ActoFuego/Hermano"),go.transform,false);
            m.transform.localScale=Vector3.one*boss.modelScale;
            boss.visual=m.transform;
            var legacy=m.GetComponentInChildren<Animation>(true);
            legacy.enabled=false;
            boss.anim=legacy.gameObject.AddComponent<Animator>();
            boss.anim.applyRootMotion=false;
            boss.anim.runtimeAnimatorController=Resources.Load<RuntimeAnimatorController>("ActoFuego/HermanoCombate");
            var hit=boss.reaction=go.AddComponent<CombatReaction>();
            hit.Body=boss.motor;hit.Health=boss.Life;hit.Animator=boss.anim;
            hit.Settings=Resources.Load<CombatReactionSettings>("ActoFuego/HermanoReacciones");
            hit.UseGenericBoneMapping=true;hit.InterruptedActions=System.Array.Empty<MonoBehaviour>();
            hit.PosePivot=m.transform;
            hit.LaunchOnSkillV=true;
            var cc=boss.stun=go.AddComponent<EnemyElectrocution>();
            cc.IndependentBrain=true;cc.Health=boss.Life;cc.Reaction=hit;cc.Animator=boss.anim;
            cc.Loop=Resources.Load<AnimationClip>("ActoFuego/HermanoCC");
            boss.hand=System.Array.Find(m.GetComponentInChildren<SkinnedMeshRenderer>(true).bones,b=>b.name=="Right_Hand");
            boss.Head=System.Array.Find(m.GetComponentInChildren<SkinnedMeshRenderer>(true).bones,b=>b.name=="Head");
            boss.aura=m.GetComponent<AscensionBodyAura>();
            boss.sound=go.AddComponent<AudioSource>();
            boss.sound.spatialBlend=.74f;boss.sound.minDistance=6;boss.sound.maxDistance=48;boss.sound.dopplerLevel=0;
            boss.strike=Resources.Load<AudioClip>("AudioEspada/Impulso");
            boss.pulse=Resources.Load<AudioClip>("AudioMagia/Descarga");
            boss.boom=Resources.Load<AudioClip>("AudioEspada/Estallido");
            var bar=go.AddComponent<UI.EnemyHealthBar>();bar.Target=boss.Life;bar.Size=new Vector2(1.18f,.065f);bar.enabled=!entrance;
            if(entrance)go.transform.position=home+Vector3.forward*4.2f;
            go.SetActive(true);
            boss.Life.Damaged+=boss.RememberImpact;
            boss.Life.ConfigureGuard(boss);boss.aura.SpellStrength=entrance ? .58f : .86f;
            boss.target=boss.Closest();boss.SeeTarget();
            if(entrance){boss.Shift(Action.Arrival);boss.Play("ElfIdle");}
            else {boss.Shift(Action.Watch);boss.Eruption(home);}
            return boss;
        }
        public void Arrive()
        {
            var p=transform.position+Vector3.up*.38f;
            Eruption(p);aura.SpellStrength=1;
            using(Dark())
            {
                RefFx.Smoke(p,34,1.65f,1.7f,Vector3.up*1.3f,1.9f);
                RefFx.Sparks(p,72,3,14,.94f,Vector3.up*2,1.45f,.055f);
                RefFx.Ring(p,Vector3.up,.28f,8,.72f,true,1.6f,false);
                RefFx.Bolt(p+Vector3.up*11,p,.37f,.32f,.48f,4);
                RefFx.Flash(p,12,8,.35f);
            }
        }
        public void WalkIn(float progress)
        {
            if(progress<=0){Play("PasoHermano",.76f);return;}
            var point=home+Vector3.forward*(4.2f*(1-progress));
            Move(point-transform.position);
            if(progress>=1){SeeTarget();Play("ElfIdle");}
        }
        public void BeginFight()
        {
            GetComponent<UI.EnemyHealthBar>().enabled=true;
            Shift(Action.Watch);
        }
        Health Closest()
        {
            if(!Live(ren))return Live(zoe)?zoe:null;
            if(!Live(zoe))return ren;
            return (ren.transform.position-transform.position).sqrMagnitude<=(zoe.transform.position-transform.position).sqrMagnitude?ren:zoe;
        }
        void SeeTarget()
        {
            if(!target)return;
            var v=Flat(target.transform.position-transform.position);
            if(v.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(v);
        }
        void Play(string key,float speed=1)
        {
            anim.SetFloat("Rate",speed);
            anim.CrossFadeInFixedTime(key,.085f,0,0);
        }
        void Shift(Action next)
        {
            State=next;age=0;
            switch(next)
            {
                case Action.Watch:
                    target=Closest();Play(step==0?"ElfIdle":"ElfFastRun",1.18f);turn=step%2==0?1:-1;break;
                case Action.Aim:
                    Play("ElfSwordA3",.46f);aura.SpellStrength=1;break;
                case Action.Volley: casts=0;shotAt=0;break;
                case Action.Counter:
                case Action.Mark:
                    SeeTarget();from=transform.position;
                    to=from+transform.forward*Mathf.Min(rushRange,Flat(target.transform.position-from).magnitude+4);
                    using(Dark())RefFx.Beam(from+Vector3.up*.15f,to+Vector3.up*.15f,MarkDuration,.5f,1.45f);
                    Play("ElfSwordA1",.43f);break;
                case Action.Dash:
                    Rushes++;serial++;hitZoe=hitRen=false;
                    Play("ElfSwordA2",1.45f);sound.PlayOneShot(strike,.82f);
                    using(Dark())RefFx.Bolt(from+Vector3.up,to+Vector3.up,.35f,.42f,.22f,2);
                    break;
                case Action.Exposed: Play("ElfIdle");aura.SpellStrength=.47f;break;
                case Action.Evade: Play("ElfFastRun",1.7f);aura.SpellStrength=1;break;
                case Action.Interrupted:
                    Play("ElfIdle");aura.SpellStrength=.78f;break;
                case Action.Leaving:
                    reaction.enabled=false;stun.enabled=false;
                    motor.enabled=false;Play("ElfIdle");aura.SpellStrength=1;sound.PlayOneShot(pulse,.6f);
                    System.Array.Clear(orbs,0,orbs.Length);break;
            }
        }
        float nextBasicStep, nextDeflection;
        internal static bool SkillHit(string attack) =>
            attack is "Fist.Z" or "Fist.X" or "Fist.C" or "SwordThrow" or "SwordThrow.Final" or
                "SkillV.Cut" or "SkillV.Final" or "Zoe.Twin" or "Zoe.Nova" or "Ascension.Burst" or "Dragon tornado" ||
            (attack!=null && attack.StartsWith("SwordFlash.",System.StringComparison.Ordinal));

        void Sidestep()
        {
            from=transform.position;
            to=home+Vector3.ClampMagnitude(Flat(from+transform.right*turn*4.6f-home),22);
            Dodges++;
            using(Dark())RefFx.Bolt(from+Vector3.up,to+Vector3.up,.24f,.21f);
            Shift(Action.Evade);
        }

        public bool TryGuard(DamageRequest request)
        {
            if(State==Action.Arrival || State==Action.Blink)return true;
            // Un básico no rompe el control de una habilidad ni reinicia la ofensiva del jefe.
            if(!SkillHit(request.AttackName))
            {
                if(!Controlled && request.Source && (State==Action.Watch || State==Action.Exposed) && Time.time>=nextBasicStep)
                {
                    nextBasicStep=Time.time+2.1f;
                    Sidestep();
                }
                else if(!Controlled && request.Source && Time.time>=nextDeflection)
                {
                    nextDeflection=Time.time+.22f;
                    using(Dark())RefFx.Sparks(request.Point,7,1,3,.18f,Vector3.up,.5f);
                }
                return true;
            }
            // Area damage is already confirmed inside the blast. Only evade direct attacks.
            if(Controlled || request.AttackName=="SkillV.Final" || request.AttackName=="SkillV.Cut" ||
               request.AttackName=="Zoe.Twin" || request.AttackName=="Zoe.Nova" ||
               State!=Action.Watch || !request.Source || Time.time<canEvade || ++taken%3!=0)return false;
            canEvade=Time.time+3.7f;
            Sidestep();return true;
        }
        float fallSpeed;
        void Move(Vector3 d)
        {
            if(!motor.enabled)return;
            fallSpeed=motor.isGrounded ? 2f : Mathf.Min(42f,fallSpeed+32f*Time.deltaTime);
            motor.Move(Flat(d)+Vector3.down*(Time.deltaTime*fallSpeed));
        }
        public void Leave()
        {
            if(State!=Action.Leaving)Shift(Action.Leaving);
        }
        void Update()
        {
            float dt=Time.deltaTime;
            if(dt<=0)return;
            age+=dt;
            if(State==Action.Leaving)
            {
                float k=Mathf.SmoothStep(0,1,age/1.32f);
                visual.localScale=Vector3.one*(modelScale*(1-k));
                visual.localPosition=Vector3.up*(modelScale*.8f*k);
                aura.SpellStrength=k<.84f ? 1-k*.65f : 0;
                if(Time.time>=fxAt){fxAt=Time.time+.09f;using(Dark())RefFx.Converge(transform.position+Vector3.up*1.4f,3,7,.28f);}
                return;
            }
            if(!Life.IsAlive){Leave();return;}
            for(int i=0;i<orbs.Length;i++)if(orbs[i].ttl>0)Fly(i,dt);
            if(State==Action.Blink){FinishBlink();return;}
            if(Controlled)
            {
                if(TryEscape(dt))return;
                if(State!=Action.Interrupted)Shift(Action.Interrupted);
                return;
            }
            pendingImpact=false;
            if(State==Action.Interrupted)
            {
                step=Mathf.Max(1,step);repeats=0;aura.SpellStrength=.86f;
                Shift(Action.Watch);
            }
            if(!Live(target))target=Closest();
            // isGrounded refleja el Move anterior, incluso después de ser recolocado en el aire.
            // También comprueba el suelo en pausas de la IA, sin competir con los agarres o lanzamientos.
            if(!target){Move(Vector3.zero);return;}
            if(State!=Action.Dash && State!=Action.Evade && (State!=Action.Watch || step==0))
                Move(Vector3.zero);
            switch(State)
            {
                case Action.Watch:
                    target=Closest();SeeTarget();
                    // Presentación breve, sin invulnerabilidad. No se aleja durante la primera frase.
                    if(step==0)
                    {
                        if(age>=1.45f){step++;Shift(Action.Aim);}
                        break;
                    }
                    float dist=Flat(target.transform.position-transform.position).magnitude;
                    Vector3 walk=transform.right*turn*.6f+transform.forward*Mathf.Clamp((dist-7)*.35f,-.7f,1);
                    if(Flat(transform.position-home).magnitude>24)walk=Flat(home-transform.position).normalized;
                    Move(walk*speed*dt);
                    if(age>(Angry?.64f:1.08f))
                    {
                        step++;repeats=0;
                        Shift(dist>17 || (dist>6 && step%2==1) || step%3==0?Action.Aim:Action.Mark);
                    }
                    break;
                case Action.Aim:
                    SeeTarget();
                    aim=Heart(target);
                    if(Time.time>=fxAt)
                    {
                        fxAt=Time.time+.085f;
                        using(Dark()){RefFx.Converge(hand.position,2.4f,8,.22f);RefFx.Glow(hand.position,.52f,1.42f,.2f,1.45f);}
                    }
                    if(age>(Angry?.48f:.74f))Shift(Action.Volley);
                    break;
                case Action.Volley:
                    if(age>=shotAt)
                    {
                        Shoot();casts++;shotAt=age+.235f;
                        if(casts>=(Angry?4:3))Shift(Action.Exposed);
                    }
                    break;
                case Action.Counter:
                case Action.Mark:
                    if(age>MarkDuration)Shift(Action.Dash);
                    break;
                case Action.Dash:
                case Action.Evade:
                    bool rush=State==Action.Dash;
                    float t=Mathf.Clamp01(age/(rush?.24f:.18f));
                    var prev=transform.position;
                    Move(Vector3.Lerp(from,to,Mathf.SmoothStep(0,1,t))-prev);
                    using(Dark())RefFx.Smoke(prev+Vector3.up*.86f,2,1.1f,.31f,Vector3.up,.58f);
                    if(rush){Sweep(ren,prev,ref hitRen);Sweep(zoe,prev,ref hitZoe);}
                    if(t>=1)
                    {
                        if(rush)Eruption(transform.position);
                        Shift(!rush?Action.Watch:Angry && repeats++==0?Action.Mark:Action.Exposed);
                    }
                    break;
                case Action.Exposed:
                    if(age>(Angry?1.03f:1.46f)){aura.SpellStrength=.86f;Shift(Action.Watch);}
                    break;
            }
        }
        void Sweep(Health h,Vector3 last,ref bool hit)
        {
            if(hit || !Live(h) || DistanceSq(last+Vector3.up*.7f,transform.position+Vector3.up*.7f,Heart(h))>2.56f)return;
            hit=true;h.TakeDamage(new DamageRequest(gameObject,serial,"Sombra.Ruptura",rushDamage,Heart(h)));
        }
        static float DistanceSq(Vector3 a,Vector3 b,Vector3 p)
        {
            var delta=b-a;
            return (p-a-delta*Mathf.Clamp01(Vector3.Dot(p-a,delta)/Mathf.Max(.0001f,delta.sqrMagnitude))).sqrMagnitude;
        }
        void Shoot()
        {
            int slot=-1;
            for(int i=0;i<orbs.Length;i++)if(orbs[i].ttl<=0){slot=i;break;}
            if(slot<0)return;
            SeeTarget();
            var p=transform.position+Vector3.up*(Height*.66f)+transform.right*.46f*(casts%2==0?1:-1);
            if(casts>0)aim=Heart(target);
            var dir=(aim-p).normalized;
            orbs[slot]=new Orb{p=p,v=dir*(Angry?boltSpeed*1.18f:boltSpeed),ttl=2.2f,id=++serial};
            Shots++;sound.PlayOneShot(pulse,.48f);Play(casts%2==0?"ElfSwordA1":"ElfSwordA2",1.55f);
        }
        void Fly(int i,float dt)
        {
            var b=orbs[i];var last=b.p;b.p+=b.v*dt;b.ttl-=dt;
            using(Dark())
            {
                RefFx.Beam(last,b.p,.105f,.26f,1);
                RefFx.Glow(b.p,.66f,.3f,.1f,1.35f);
                RefFx.Smoke(b.p,1,.45f,.24f,-b.v*.18f,.36f);
            }
            var victim=Live(ren)&&DistanceSq(last,b.p,Heart(ren))<.74f?ren:
                       Live(zoe)&&DistanceSq(last,b.p,Heart(zoe))<.74f?zoe:null;
            if(victim)
            {
                b.ttl=0;victim.TakeDamage(new DamageRequest(gameObject,b.id,"Sombra.Eclipse",boltDamage,Heart(victim)));
                Eruption(b.p);
            }
            else if(Physics.Linecast(last,b.p,out var hit,~0,QueryTriggerInteraction.Ignore) &&
                    !hit.transform.IsChildOf(transform) && !hit.collider.GetComponentInParent<PersonajeJugable>())
            {b.ttl=0;Eruption(hit.point);}
            orbs[i]=b;
        }
        public bool Clash(Vector3 start,Vector3 end)
        {
            for(int i=0;i<orbs.Length;i++)
            {
                var b=orbs[i];if(b.ttl<=0 || DistanceSq(start+b.v*Time.deltaTime,end,b.p)>1.12f)continue;
                Clashes++;Eruption(b.p);
                if(Live(zoe))b.v=(Heart(zoe)-b.p).normalized*boltSpeed;
                orbs[i]=b;return true;
            }
            return false;
        }
        void Eruption(Vector3 p)
        {
            sound.PlayOneShot(boom,.52f);
            using(Dark())
            {
                RefFx.Sparks(p,25,3,12,.47f,Vector3.up,.86f,.06f);
                RefFx.Flash(p,4,7,.17f);RefFx.Ring(p,Vector3.up,.36f,4,.34f,true,1,false);
                RefFx.Smoke(p,10,1.2f,.58f,Vector3.up,1);
                RefFx.Shake(.038f);
            }
        }
    }
}
