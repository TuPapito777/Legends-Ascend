using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Animations;
using UnityEngine.Experimental.Animations;
using UnityEngine.Playables;
using LegendsAscend.Testing;
using LegendsAscend.Combat;

namespace LegendsAscend.Personajes
{
    [DefaultExecutionOrder(-75)]
    public sealed class ZoeMagic : MonoBehaviour, IDamageProtection
    {
        public enum Spell { None, Basic, Twin, Nova }
        public Spell Current { get; private set; }
        public float Clock { get; private set; }
        public float Charge { get; private set; }
        public bool Holding { get; private set; }
        public int Casts { get; private set; }
        public int Hits { get; private set; }
        public float XRemaining => Mathf.Max(0, readyX - Time.time);
        public float CRemaining => Mathf.Max(0, readyC - Time.time);
        public float xCooldown = 8, cCooldown = 13;
        public float basicDamage = 19;
        [Tooltip("Daño base provisional de las esferas"), Min(1)] public float xDamage = 82;
        public float twinRadius = 3.2f;
        [Tooltip("Daño base provisional de Nova"), Min(1)] public float cDamage = 158;
        [Tooltip("Radio en metros de la carga y la explosión, provisional"), Min(.1f)] public float novaRadius = 10;
        public bool BlocksDamage => this && isActiveAndEnabled && Current==Spell.Nova;
        readonly System.Collections.Generic.HashSet<Enemies.EnemyElectrocution> stunned = new();
        Vector3 NovaCenter => transform.position+Vector3.up*.08f;
        public const float ProjectileRange=45f;
        const float HoldAt = 40f/30f;
        readonly float[] fire = {0,12f/30f,54f/30f,40f/30f};
        readonly AnimationClip[] clips = new AnimationClip[4];
        readonly AnimationClipPlayable[] motions = new AnimationClipPlayable[4];
        PlayableGraph graph;
        AnimationPlayableOutput output;
        ProtagonistaTestLocomotion motor;
        CombatReaction reaction;
        PersonajeJugable owner;
        Transform left, right;
        Camera view;
        ZoeMagicFx fx;
        InputAction basic, twin, nova;
        Vector2? previousMove;
        bool previousJump, fired, queued, unlocked;
        float readyX, readyC, heldTime;
        Vector3 aim;
        readonly RaycastHit[] rays = new RaycastHit[64];
        Collider[] overlaps = new Collider[128];
        readonly System.Collections.Generic.HashSet<IDamageable> struck = new System.Collections.Generic.HashSet<IDamageable>();
        struct Bolt
        {
            public Spell spell;
            public uint id;
            public Vector3 position, direction;
            public float remaining, damage;
        }
        readonly Bolt[] bolts = new Bolt[6];

        Presentation.MagicAudio sounds;
        void Awake()
        {
            sounds=Presentation.MagicAudio.For(this);
            owner = GetComponent<PersonajeJugable>();
            motor = GetComponent<ProtagonistaTestLocomotion>();
            reaction = GetComponent<CombatReaction>();
            basic = new InputAction("Magia de Zoe", InputActionType.Button, "<Mouse>/leftButton");
            twin = new InputAction("Esferas de Zoe", InputActionType.Button, "<Keyboard>/x");
            nova = new InputAction("Nova de Zoe", InputActionType.Button, "<Keyboard>/c");
        }

        void Start()
        {
            foreach (var t in owner.Animator.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Left_Hand") left=t;
                if (t.name == "Right_Hand") right=t;
            }
            for(int i=1;i<4;i++)
            {
                var path="ZoeMagic/Zoe_"+(Spell)i+"_G";
                clips[i]=System.Array.Find(Resources.LoadAll<AnimationClip>(path), c=>!c.name.StartsWith("__"));
                if(!clips[i] || !left || !right) { Debug.LogError("Zoe: faltan manos o clip "+path); enabled=false; return; }
            }
            graph=PlayableGraph.Create("Magia de Zoe");
            output=AnimationPlayableOutput.Create(graph,"Hechizo",owner.Animator);
            output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
            output.SetSortingOrder(80);
            for(int i=1;i<4;i++)
            {
                motions[i]=AnimationClipPlayable.Create(graph,clips[i]);
                motions[i].SetApplyFootIK(false);
                motions[i].SetSpeed(0);
            }
            output.SetSourcePlayable(motions[1]);
            output.SetWeight(0);
            graph.Play();
            fx=gameObject.AddComponent<ZoeMagicFx>();
        }

        void OnEnable() { basic.Enable(); twin.Enable(); nova.Enable(); }
        void OnDisable()
        {
            basic.Disable(); twin.Disable(); nova.Disable();
            StopCast();
            System.Array.Clear(bolts,0,bolts.Length);
            if(fx) fx.Clear();
        }
        void OnDestroy()
        {
            if(graph.IsValid()) graph.Destroy();
            basic?.Dispose(); twin?.Dispose(); nova?.Dispose();
        }

        public bool CanTransform => Current==Spell.None || fired;
        public void CancelForFlight(){ if(CanTransform)StopCast(); }
        void Begin(Spell spell)
        {
            var pool=GetComponent<Progression.HeroResources>();
            if(pool && !pool.Spend(spell==Spell.Basic?4:spell==Spell.Twin?22:36))return;
            if(spell==Spell.Basic) sounds.Gesture(false);
            if(spell==Spell.Twin) sounds.Charge(false);
            if(spell==Spell.Nova) sounds.BeginNova(fire[(int)spell]);
            Current=spell; Clock=heldTime=Charge=0; fired=queued=Holding=unlocked=false;
            previousMove=motor.ExternalMoveInput; previousJump=motor.enableJump;
            motor.ExternalMoveInput=Vector2.zero;
            motor.enableJump=false;
            output.SetSourcePlayable(motions[(int)spell]);
            motions[(int)spell].SetTime(0);
            if(spell==Spell.Nova)
            {
                readyC=Time.time+cCooldown;
                owner.Health.EvadeProtection=this;
                fx.NovaRadius=novaRadius;
            }
        }
        void StopCast()
        {
            if(Current==Spell.None) return;
            if(Current==Spell.Twin) sounds.CancelCharge();
            if(Current==Spell.Nova)
            {
                if(owner && owner.Health && ReferenceEquals(owner.Health.EvadeProtection,this))
                    owner.Health.EvadeProtection=null;
                ReleaseNova();
                if(!fired)sounds.EndNova(false);
            }
            motor.ExternalMoveInput=previousMove;
            motor.enableJump=previousJump;
            if(graph.IsValid()) output.SetWeight(0);
            Current=Spell.None; Clock=Charge=0; Holding=queued=false;
            if(fx) fx.StopCharge();
        }

        void Update()
        {
            float dt=Time.deltaTime;
            if(!fx || dt<=0) return;
            if(!view) view=Camera.main;
            if(!view || !owner.Controlado || !owner.Health.IsAlive) {StopCast();return;}
            MoveBolts(dt);
            if(motor.Flight && motor.Flight.Flying)return;
            if(!motor.enabled || motor.IsAirborne || motor.IsRolling || motor.IsTurning ||
                motor.LandingLocked || (reaction && reaction.Locked)) {StopCast();return;}
            if(CambioPersonaje.Volando || CambioPersonaje.RuedaAbierta || UI.RuedaMapas.Abierta || Demo.DemoPauseMenu.IsPaused)
                return;

            if(Current==Spell.Basic && basic.WasPressedThisFrame() &&
                Combat.BasicChainWindow.Open(Clock,clips[(int)Current].length)) queued=true;
            bool repeat=false;
            if(Current!=Spell.None && Clock>=clips[(int)Current].length)
            {
                repeat=queued; StopCast();
            }
            if(Current==Spell.None)
            {
                if(motor.ExternalMoveInput.HasValue) return;
                if(twin.WasPressedThisFrame() && XRemaining<=0) Begin(Spell.Twin);
                else if(nova.WasPressedThisFrame() && CRemaining<=0) Begin(Spell.Nova);
                else if(repeat || basic.WasPressedThisFrame()) Begin(Spell.Basic);
                else return;
            }
            if(Current==Spell.None)return;
            if(Current==Spell.Nova && !fired) StunNova();
            int i=(int)Current;
            if(!fired)
            {
                var ray=view.ViewportPointToRay(ProtagonistaOrbitCamera.AimViewport(view));
                aim=ray.GetPoint(ProjectileRange);
                if(Cast(ray.origin,ray.direction,0,ProjectileRange,out var target)) aim=target.point;
                Vector3 face=Vector3.ProjectOnPlane(aim-transform.position,Vector3.up);
                if(face.sqrMagnitude>.01f) transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(face),dt*860);
            }
            float step=dt;
            if(Current==Spell.Twin)
            {
                if(!twin.IsPressed()) unlocked=true;
                Holding=!unlocked && Clock+dt>=HoldAt;
                if(Holding)
                {
                    step=Mathf.Max(0,HoldAt-Clock);
                    heldTime+=dt-step;
                    Charge=Mathf.Clamp01(heldTime/1.4f);
                }
            }
            if(Current==Spell.Twin && unlocked && Clock<=HoldAt && Clock+step>HoldAt)
                sounds.Release(fire[i]-HoldAt);
            Clock=Mathf.Min(Clock+step,clips[i].length);
            motions[i].SetTime(Clock);
            float fade=Mathf.Min(Clock/.085f,(clips[i].length-Clock)/.12f);
            output.SetWeight(Mathf.SmoothStep(0,1,fade));
        }

        void LateUpdate()
        {
            if(Current==Spell.None || !fx || Time.deltaTime<=0 || !view) return;
            int index=(int)Current;
            if(!fired && Clock>=fire[index])
            {
                fired=true; Casts++;
                if(Current==Spell.Basic) sounds.Shot(false);
                if(Current==Spell.Twin) sounds.Blast(false);
                if(Current==Spell.Nova) sounds.EndNova(true);
                fx.StopCharge();
                if(Current==Spell.Nova)
                {
                    // Restaurar la reacción física antes del único golpe que los lanza.
                    ReleaseNova();
                    Impact((uint)Casts,Current,NovaCenter,cDamage*FireBoost,novaRadius,null);
                }
                else
                {
                    Vector3 start=Current==Spell.Basic?right.position:(left.position+right.position)*.5f;
                    var dir=(aim-start).normalized;
                    int slot=System.Array.FindIndex(bolts,b=>b.spell==Spell.None);
                    if(slot>=0)
                    {
                        bolts[slot]=new Bolt{id=(uint)Casts,spell=Current,position=start,direction=dir,remaining=ProjectileRange,
                            damage=Current==Spell.Basic?basicDamage:xDamage*FireBoost*Mathf.Lerp(1,1.4f,Charge)};
                        fx.Shoot(slot,Current,start,dir);
                        if(Current==Spell.Twin) readyX=Time.time+xCooldown;
                    }
                }
            }
            if(!fired) fx.Charging(Current,Clock/fire[index],Charge,left.position,right.position,view.transform.forward);
        }

        bool Cast(Vector3 origin,Vector3 direction,float radius,float length,out RaycastHit nearest)
        {
            int n=radius==0?Physics.RaycastNonAlloc(origin,direction,rays,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore):
                Physics.SphereCastNonAlloc(origin,radius,direction,rays,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            nearest=default;float min=float.PositiveInfinity;
            for(int i=0;i<n;i++)
            {
                var hit=rays[i];
                if(hit.distance>=min || hit.collider.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<PersonajeJugable>())continue;
                nearest=hit;min=hit.distance;
            }
            return min<float.PositiveInfinity;
        }

        float FireBoost=>gameObject.scene.name=="Asteria_Mundo" && Save.SaveService.Current.Story.GetFlag("hist.fire.cores") ? 1.12f : 1f;
        void MoveBolts(float dt)
        {
            for(int i=0;i<bolts.Length;i++)
            {
                var b=bolts[i];if(b.spell==Spell.None)continue;
                bool big=b.spell==Spell.Twin;
                float step=Mathf.Min(b.remaining,(big?19f:28f)*dt);
                bool contact=Cast(b.position,b.direction,big?.38f:.12f,step,out var hit);
                var end=b.position+b.direction*(contact?hit.distance:step);
                var story=Story.HistoriaDirector.Instance;
                if(!big && story && story.Brother && story.Brother.Clash(b.position,end))
                {
                    fx.EndShot(i);b.spell=Spell.None;bolts[i]=b;continue;
                }
                b.position=end;
                b.remaining-=step;
                fx.Move(i,b.position);
                if(contact || b.remaining<=0)
                {
                    fx.EndShot(i);
                    Impact(b.id,b.spell,b.position,b.damage,big?twinRadius:.48f,contact?hit.collider:null);
                    b.spell=Spell.None;
                }
                bolts[i]=b;
            }
        }

        int Overlap(Vector3 point,float radius)
        {
            int count;
            while((count=Physics.OverlapSphereNonAlloc(point,radius,overlaps,~0,QueryTriggerInteraction.Collide))==overlaps.Length)
                System.Array.Resize(ref overlaps,overlaps.Length*2);
            return count;
        }

        bool Obstructed(Vector3 point,Collider col)
        {
            Vector3 line=col.bounds.center-point;
            return line.sqrMagnitude>.01f && Cast(point,line.normalized,0,line.magnitude,out var hit)
                && hit.collider.GetComponentInParent<IDamageable>()==null;
        }

        void StunNova()
        {
            // También captura a los enemigos que entran después del primer fotograma.
            var center=NovaCenter;
            int count=Overlap(center,novaRadius);
            for(int i=0;i<count;i++)
            {
                var col=overlaps[i];
                var cc=col?col.GetComponentInParent<Enemies.EnemyElectrocution>():null;
                if(!cc || cc.Active || stunned.Contains(cc) || !cc.Health || !cc.Health.IsAlive ||
                    cc.GetComponentInParent<PersonajeJugable>() || Obstructed(center+Vector3.up*.8f,col))continue;
                if(!cc.Begin(this,transform,fire[(int)Spell.Nova]+.25f))continue;
                stunned.Add(cc);
                if(cc.Brain && cc.Brain.Rock)cc.Brain.Rock.Cancel();
            }
        }

        void ReleaseNova()
        {
            foreach(var cc in stunned)if(cc)cc.End(this);
            stunned.Clear();
        }

        void Impact(uint id,Spell spell,Vector3 point,float damage,float radius,Collider direct)
        {
            fx.Burst(spell,point,radius);
            struck.Clear();
            int count=Overlap(point,radius);
            for(int i=-1;i<count;i++)
            {
                var col=i<0?direct:overlaps[i];
                if(!col || col.GetComponentInParent<PersonajeJugable>())continue;
                var victim=col.GetComponentInParent<IDamageable>();
                if(victim==null || !victim.IsAlive || !victim.DamageRoot || struck.Contains(victim))continue;
                var contact=col.ClosestPoint(point);
                if(col!=direct && Obstructed(spell==Spell.Nova?point+Vector3.up*.8f:point,col))continue;
                struck.Add(victim);
                // Give the physical receiver control of the same capsule before launch.
                if(victim.DamageRoot.TryGetComponent<Enemies.EnemyElectrocution>(out var cc) && cc.Active &&
                    cc.Owner!=this && spell!=Spell.Nova &&
                    !(spell==Spell.Basic && victim.DamageRoot.TryGetComponent<Story.ShadowBrother>(out _)))cc.End(cc.Owner);
                var request=new DamageRequest(gameObject,id,"Zoe."+spell,damage,contact);
                if(victim.TakeDamage(request).Applied)Hits++;
            }
        }
    }
}
