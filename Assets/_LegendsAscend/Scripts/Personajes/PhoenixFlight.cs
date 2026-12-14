using UnityEngine;
using UnityEngine.InputSystem;
using LegendsAscend.Testing;
using LegendsAscend.Combat;

namespace LegendsAscend.Personajes
{
    [DefaultExecutionOrder(-86)]
    public sealed class PhoenixFlight : MonoBehaviour
    {
        public float cruise=9, fast=18, turbo=33, fastDrain=3, turboDrain=20, regen=13;
        public float Energy {get;private set;}=100;
        public bool Flying {get;private set;}
        public bool Fast {get;private set;}
        public bool Boost {get;private set;}
        public float Speed => velocity.magnitude;
        public Vector3 Velocity => velocity;
        InputAction change, accelerate, thrust, axis, up, down;
        PersonajeJugable owner;
        ZoeMagic spells;
        ProtagonistaTestLocomotion motor;
        ProtagonistaOrbitCamera orbit;
        CombatReaction reaction;
        Renderer[] human;
        bool[] hidden;
        Transform bird;
        Transform[] bones;
        Vector3 velocity;
        float pitch;
        readonly Vector3[] train=new Vector3[9], inertia=new Vector3[9];
        Vector3 previousFlight;
        Vector3 takeoff;
        bool overVoid;
        float phase, bank, surge, lift, zoom, roll, rollVel, blend, burst, boostAt, pending;
        bool exhausted, release;
        Camera cam;
        ZoeMagicFx fx;
        InputAction[] actions;

        void Awake()
        {
            owner=GetComponent<PersonajeJugable>();
            motor=GetComponent<ProtagonistaTestLocomotion>();
            spells=GetComponent<ZoeMagic>();
            reaction=GetComponent<CombatReaction>();
            motor.Flight=this;
            Presentation.MagicAudio.For(this).Track(this);
            change=new InputAction("Fénix",InputActionType.Button,"<Keyboard>/z");
            accelerate=new InputAction("Vuelo rápido",InputActionType.Button,"<Keyboard>/x");
            thrust=new InputAction("Turbo",InputActionType.Button,"<Keyboard>/c");
            up=new InputAction("Elevar",InputActionType.Button,"<Keyboard>/space");
            down=new InputAction("Descender",InputActionType.Button,"<Keyboard>/leftShift");
            axis=new InputAction("Dirección");
            axis.AddCompositeBinding("2DVector").With("Up","<Keyboard>/w").With("Down","<Keyboard>/s").With("Left","<Keyboard>/a").With("Right","<Keyboard>/d");
            actions=new[]{change,accelerate,thrust,axis,up,down};
        }
        void OnEnable(){foreach(var a in actions)a.Enable();}
        void OnDisable()
        {
            foreach(var a in actions)a.Disable();
            if(Flying)Exit();
            if(orbit){orbit.PhoenixFraming=0;orbit.MagicDistance-=zoom;orbit.RollOffset-=roll;orbit.PitchOffset-=pitch;}
            pitch=zoom=roll=rollVel=blend=burst=pending=0;overVoid=false;
        }
        void OnDestroy(){foreach(var a in actions)a.Dispose();}
        void Start()
        {
            human=owner.Animator.GetComponentsInChildren<Renderer>(true);
            hidden=new bool[human.Length];
            var asset=Resources.Load<GameObject>("Rescue/Phoenix");
            if(!asset){Debug.LogError("Falta el fénix preparado");enabled=false;return;}
            bird=Instantiate(asset,transform,false).transform;
            bird.localScale=Vector3.one*1.83f;
            bones=bird.GetComponent<SkinnedMeshRenderer>().bones;
            bird.gameObject.SetActive(false);
        }
        void Enter()
        {
            takeoff=transform.position;
            overVoid=false;
            spells.CancelForFlight();
            motor.StopClimbing();
            motor.ResetAfterExternalAction(false);
            for(int i=0;i<human.Length;i++)if(human[i]){hidden[i]=human[i].forceRenderingOff;human[i].forceRenderingOff=true;}
            bird.gameObject.SetActive(true);
            Flying=true;Fast=Boost=false;release=thrust.IsPressed();lift=.38f;
            System.Array.Clear(train,0,9);System.Array.Clear(inertia,0,9);
            previousFlight=velocity=Vector3.up*3;phase=bank=surge=0;burst=.62f;
        }
        public void Exit()
        {
            if(!Flying)return;
            overVoid=gameObject.scene.name=="Estilos_Combate" && !Physics.Raycast(transform.position,Vector3.down,200,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            Flying=Boost=Fast=false;
            if(fx)fx.EndFlight();
            for(int i=0;i<human.Length;i++)if(human[i])human[i].forceRenderingOff=hidden[i];
            if(bird)bird.gameObject.SetActive(false);
            motor.AlignMoveDirToFacing();motor.ResetAfterExternalAction(false,Mathf.Clamp(velocity.y,-5,0),true);
            velocity=Vector3.zero;burst=.62f;
        }
        void Update()
        {
            if(!bird || !owner.Controlado)return;
            if(overVoid && !Flying && transform.position.y<takeoff.y-9){
                Progression.PlayerRespawn.Place(transform,takeoff,transform.eulerAngles.y);
                motor.ResetAfterExternalAction(false);overVoid=false;
            }
            if(!cam){cam=Camera.main;if(!cam)return;orbit=cam.GetComponent<ProtagonistaOrbitCamera>();}
            float dt=Time.deltaTime;
            if(!owner.Health.IsAlive || !motor.enabled || (reaction && reaction.Locked)){pending=0;Exit();return;}
            if(dt<=0 || CambioPersonaje.Volando || CambioPersonaje.RuedaAbierta || UI.RuedaMapas.Abierta || Demo.DemoPauseMenu.IsPaused)return;
            if(change.WasPressedThisFrame())pending=.35f;
            if(pending>0){
                pending-=dt;
                if(Flying){pending=0;Exit();return;}
                if(spells.CanTransform && (!motor.ExternalMoveInput.HasValue || spells.Current!=ZoeMagic.Spell.None)){pending=0;Enter();}
            }
            if(!Flying)return;
            if(!thrust.IsPressed())release=false;
            if(Energy>=15)exhausted=false;
            if(!exhausted && accelerate.WasPressedThisFrame())Fast=!Fast;
            bool was=Boost;
            Boost=!release && !exhausted && thrust.IsPressed();
            if(Boost&&!was){boostAt=Time.time;burst=.35f;}
            Energy=Mathf.Clamp(Energy+dt*(Boost?-turboDrain:Fast?-fastDrain:regen),0,100);
            if(Energy<=0){Fast=Boost=false;exhausted=release=true;}
            Vector2 input=axis.ReadValue<Vector2>();
            var look=cam.transform;
            Vector3 forward=Quaternion.AngleAxis(-pitch,look.right)*look.forward;
            Vector3 direction=forward*input.y+look.right*input.x+Vector3.up*((up.IsPressed()?1:0)-(down.IsPressed()?1:0));
            if(Boost && input.sqrMagnitude<.01f)direction+=forward;
            float max=Boost?turbo:Fast?fast:cruise;
            if(lift>0){direction.y=Mathf.Max(.43f,direction.y);lift-=dt;}
            var goal=Vector3.ClampMagnitude(direction,1)*max;
            velocity=Vector3.Lerp(velocity,goal,1-Mathf.Exp(-dt*(Boost?6:8)));
            var flat=Vector3.ProjectOnPlane(velocity,Vector3.up);
            if(flat.sqrMagnitude>.3f){
                float delta=Vector3.SignedAngle(transform.forward,flat,Vector3.up);
                bank=Mathf.Lerp(bank,Mathf.Clamp(-delta*1.5f,-48,48),1-Mathf.Exp(-dt*6));
                transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(flat),1-Mathf.Exp(-dt*6));
            }else bank=Mathf.Lerp(bank,0,dt*5);
        }
        void LateUpdate()
        {
            if(!cam||!bird)return;
            if(!fx)fx=GetComponent<ZoeMagicFx>();
            float dt=Time.deltaTime;
            blend=Mathf.Lerp(blend,Flying?1:0,1-Mathf.Exp(-dt*6));
            if(blend<.001f&&!Flying)blend=0;
            surge=Mathf.MoveTowards(surge,Boost?1:0,dt*3.2f);
            if(orbit){
                orbit.PhoenixFraming=blend;
                float desiredPitch=blend*Mathf.Clamp(25-orbit.pitch*.3f,8,31);
                orbit.PitchOffset+=desiredPitch-pitch;pitch=desiredPitch;
                float range=blend*(1.28f+Mathf.Min(1,Speed/fast)*.92f+surge*1.95f);
                float tilt=Mathf.SmoothDamp(roll,Flying?bank*.22f:0,ref rollVel,.16f);
                orbit.MagicDistance+=range-zoom;orbit.RollOffset+=tilt-roll;zoom=range;roll=tilt;
            }
            Vector3 core=transform.position+Vector3.up*.62f;
            burst=Mathf.Max(0,burst-dt);
            if(fx&&burst>0)fx.TransformPulse(core,burst/.62f);
            if(!Flying)return;
            phase+=dt*(Fast?12.2f:8.3f);
            bird.localPosition=Vector3.up*(.64f+.045f*Mathf.Sin(phase)*(1-surge));
            bird.localRotation=Quaternion.Euler(-Mathf.Clamp(Mathf.Atan2(velocity.y,Mathf.Max(2,Vector3.ProjectOnPlane(velocity,Vector3.up).magnitude))*Mathf.Rad2Deg,-50,50),0,bank);
            float strike=Boost?Mathf.Sin(Mathf.Clamp01((Time.time-boostAt)/.36f)*Mathf.PI*2)*39:0;
            for(int s=0;s<2;s++){
                float sign=s==0?1:-1;
                int b=s*3+1;
                bones[b].localRotation=Quaternion.Euler(0,0,sign*((7+Mathf.Sin(phase)*34)*(1-surge)+strike));
                bones[b+1].localRotation=Quaternion.Euler(0,sign*surge*5,sign*(Mathf.Sin(phase-.92f)*22-8)*(1-surge));
                if(fx)fx.WingStream(bones[b+2].TransformPoint(sign*.085f,0,0),velocity,surge,s);
            }
            if(bones.Length>=16 && dt>0){
                Vector3 accel=transform.InverseTransformDirection((velocity-previousFlight)/dt);
                previousFlight=velocity;
                for(int i=0;i<9;i++){
                    int seg=i%3,side=i/3-1;
                    float wave=phase*.61f-seg*.98f+Mathf.Abs(side)*.63f;
                    float flex=1-.65f*surge;
                    var aim=new Vector3(Mathf.Clamp(-accel.y*.18f,-11,11)+(4+seg*3)*Mathf.Sin(wave)*flex,
                        -bank*.19f+Mathf.Clamp(accel.x*.13f,-10,10)+side*(Mathf.Cos(wave*.82f)*3f-3f)*flex,
                        -bank*.12f+side*4*Mathf.Sin(wave));
                    if(seg>0)aim+=train[i-1]*.34f;
                    train[i]=Vector3.SmoothDamp(train[i],aim,ref inertia[i],.068f+seg*.017f,350,dt);
                    bones[i+7].localRotation=Quaternion.Euler(train[i]);
                }
            }
            if(fx)fx.FlightAura(bird,bones,dt,surge,Speed);
        }
    }
}
