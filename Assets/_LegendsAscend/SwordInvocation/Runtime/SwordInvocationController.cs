using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.InputSystem;
namespace LegendsAscend.Presentation.SwordInvocation
{
    [DefaultExecutionOrder(250)]
    public sealed class SwordInvocationController : MonoBehaviour
    {
        public Animator Animator;
        public ProtagonistaTestLocomotion Locomotion;
        public CharacterController Body;
        public SummonedWeapon Weapon;
        public SwordInvocationSettings Settings;
        public bool IsInvoking { get; private set; }
        public bool IsEquipped { get; private set; }
        public int InvocationCount { get; private set; }
        public event System.Action InvocationStarted;
        public int GrabCount { get; private set; }
        public int InterruptedCount { get; private set; }
        [System.NonSerialized] public bool AllowManualInput=true;
        public float InvocationTime => elapsed;
        // true while an invocation that started in motion is running (low, blade-down summon without the raised gesture)
        public bool IsMovingInvocation => IsInvoking && movingInvoke;
        // Kept for the complete sequence, including the lift after the quick grab.
        public bool StationaryLowInvocation { get; private set; }
        private Transform summonShoulder;
        private float summonArmLength;
        private bool movingInvoke;
        private float GrabAt => movingInvoke ? Settings.MovingGrabTime : Settings.GrabTime;
        private float AppearAt => movingInvoke ? Settings.MovingAppearanceTime : Settings.AppearanceTime;
        // Set by SwordThrowAbility (Z) while the same weapon is away from the hand: R is ignored and the armed idle
        // layer stays off. False by default, so behaviour without Z is unchanged.
        [System.NonSerialized] public bool ExternalLock;
        // 2 invoca la espada (poder) y 1 la guarda (combate), al pulsar (decisión del usuario 12-12-2026; antes R alternaba).
        // Cambiar de modo no toca los cooldowns: cada habilidad lleva el suyo y sigue corriendo en el otro modo.
        private InputAction invoke, combat;
        public Combat.Styles.CombatModeSwitch Modes { get; private set; }
        internal int ManualMode => !AllowManualInput || invoke == null ? 0 :
            combat.WasPressedThisFrame() ? 1 : invoke.WasPressedThisFrame() ? 2 : 0;
        internal bool CanDraw => CanInvoke;
        internal bool SkillPressed
        {
            get
            {
                var kb=Keyboard.current;
                return kb!=null && (kb.zKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame ||
                    kb.cKey.wasPressedThisFrame || kb.vKey.wasPressedThisFrame);
            }
        }
        private int layer=-1;
        private float elapsed,weight;
        private void Awake()
        {
            if(!Animator||!Locomotion||!Body||!Weapon||!Settings||!Settings.InvocationClip)
            { Debug.LogError("Sword invocation references incomplete",this);enabled=false;return; }
            layer=Animator.GetLayerIndex(Settings.Layer);
            if(layer<0) { Debug.LogError("Sword invocation Animator layer missing",this);enabled=false;return; }
            Modes = gameObject.AddComponent<Combat.Styles.CombatModeSwitch>();
            Modes.Invocation = this;
            invoke=new InputAction("Invoke Sword",InputActionType.Button,Settings.Binding);
            invoke.AddBinding("<Keyboard>/numpad2");
            combat=new InputAction("Combat Mode",InputActionType.Button,string.IsNullOrEmpty(Settings.BindingCombate)?"<Keyboard>/1":Settings.BindingCombate);
            combat.AddBinding("<Keyboard>/numpad1");
            var rig=Animator.GetComponentsInChildren<Transform>(true);
            Transform elbow=null, hand=null;
            foreach(var bone in rig)
            {
                if(bone.name=="Right_UpperArm")summonShoulder=bone;
                else if(bone.name=="Right_LowerArm")elbow=bone;
                else if(bone.name=="Right_Hand")hand=bone;
            }
            if(summonShoulder&&elbow&&hand)
                summonArmLength=Vector3.Distance(summonShoulder.position,elbow.position)+Vector3.Distance(elbow.position,hand.position);
            Animator.applyRootMotion=false;Animator.SetLayerWeight(layer,0);Weapon.HideVisual();
        }
        private void OnEnable() { invoke?.Enable(); combat?.Enable(); }
        private void OnDisable()
        {
            invoke?.Disable(); combat?.Disable();
            if (Modes) Modes.Clear();
            if(Animator&&layer>=0)Animator.SetLayerWeight(layer,0);
            IsInvoking=false;IsEquipped=false;if(Weapon)Weapon.HideVisual();weight=0;
        }
        private void OnDestroy() { invoke?.Dispose(); combat?.Dispose(); }
        private bool StableIdle => Body.isGrounded && !Locomotion.IsAirborne && !Locomotion.IsWallRunning &&
            !Locomotion.IsVaulting && !Locomotion.IsTurning && !Locomotion.IsRolling &&
            !Locomotion.HasMoveInput && Locomotion.HorizontalVelocity.sqrMagnitude<0.01f &&
            Animator.GetCurrentAnimatorStateInfo(0).IsName("Idle") && !Animator.IsInTransition(0);
        private bool Disrupted => Locomotion.IsWallRunning || Locomotion.IsVaulting || Locomotion.IsRolling || Locomotion.IsMantling;
        private bool Moving => Locomotion.HasMoveInput || Locomotion.IsAirborne || Locomotion.HorizontalVelocity.sqrMagnitude>0.25f;
        private bool CanInvoke => Settings.AllowWhileMoving ? !Disrupted : StableIdle;
        private void Update()
        {
            if(invoke==null||layer<0)return;
            if(IsInvoking)
            {
                if(!CanInvoke)
                {
                    IsInvoking=false;InterruptedCount++;
                    if(!IsEquipped)Weapon.Hide();
                }
                else
                {
                    elapsed+=Time.deltaTime;
                    if(!IsEquipped&&elapsed>=GrabAt)
                    { Weapon.AttachToHand();IsEquipped=true;GrabCount++; }
                    if(movingInvoke&&IsEquipped) IsInvoking=false;   // low summon: done as soon as it is in the hand
                    else if(elapsed>=Settings.InvocationClip.length||(Settings.AllowWhileMoving&&IsEquipped&&Moving&&elapsed>=Settings.GrabTime+Settings.BlendTime))
                    {
                        IsInvoking=false;
                        Animator.CrossFadeInFixedTime(Settings.IdleState,Settings.BlendTime,layer,0);
                    }
                }
            }
            float wanted=!ExternalLock&&((IsInvoking&&!movingInvoke)||(IsEquipped&&StableIdle))?1:0;
            weight=Mathf.MoveTowards(weight,wanted,Time.deltaTime/Mathf.Max(0.01f,Settings.BlendTime));
            Animator.SetLayerWeight(layer,Mathf.SmoothStep(0,1,weight));
            if(!ExternalLock&&!IsInvoking&&IsEquipped&&StableIdle&&!Animator.IsInTransition(layer)&&!Animator.GetCurrentAnimatorStateInfo(layer).IsName(Settings.IdleState))
                Animator.CrossFadeInFixedTime(Settings.IdleState,Settings.BlendTime,layer,0);
        }
        // Petición de otra acción (R pulsada mientras la Z de puño bloqueaba la invocación, guardada en búfer): mismo
        // camino que la tecla R.
        public bool RequestInvoke()
        {
            if(invoke==null||layer<0||ExternalLock||IsInvoking||IsEquipped||!CanInvoke)return false;
            Begin();return true;
        }
        internal void GrabNow()
        {
            if (!IsInvoking) return;
            if (!IsEquipped) { Weapon.AttachToHand(); IsEquipped=true; GrabCount++; }
            IsInvoking=false;
            elapsed=GrabAt;
            Animator.CrossFadeInFixedTime(Settings.IdleState,Settings.BlendTime,layer,0);
        }

        internal void DismissNow()
        {
            if (IsInvoking) InterruptedCount++;
            IsInvoking = IsEquipped = false;
            Weapon.Hide();
        }

        public bool RequestDismiss()
        {
            if(ExternalLock||IsInvoking)return false;
            if(IsEquipped){IsEquipped=false;Weapon.Hide();}
            return true;
        }
        private void Begin()
        {
            Weapon.Hide();elapsed=0;IsInvoking=true;IsEquipped=false;InvocationCount++;
            movingInvoke=Settings.AllowWhileMoving&&(Moving||Settings.LowInvocationWhenIdle);
            StationaryLowInvocation=movingInvoke&&!Moving&&summonShoulder&&summonArmLength>0.001f;
            if(!movingInvoke)Animator.Play(Settings.SummonState,layer,0);
            InvocationStarted?.Invoke();
        }
        public bool TryGetLowGrip(out Vector3 position,out Quaternion rotation)
        {
            Transform r=Body.transform;
            Vector3 blade=r.TransformDirection(Settings.MovingBladeDir).normalized;
            if(blade.sqrMagnitude<0.001f)blade=-r.up;
            Vector3 flat=Vector3.ProjectOnPlane(r.right,blade);
            if(flat.sqrMagnitude<0.001f)flat=Vector3.ProjectOnPlane(r.forward,blade);
            rotation=Quaternion.LookRotation(flat.normalized,blade);
            position=summonShoulder?summonShoulder.position+r.TransformDirection(Settings.LowGripOffset)*summonArmLength:Vector3.zero;
            return StationaryLowInvocation&&summonShoulder;
        }
        private void LateUpdate()
        {
            if(!IsInvoking||IsEquipped||elapsed<AppearAt)return;
            float blend=Mathf.InverseLerp(AppearAt,GrabAt,elapsed);
            Weapon.FloatNearGrip(movingInvoke?Vector3.zero:Settings.FloatOffset*(1-Mathf.SmoothStep(0,1,blend)),Mathf.Clamp01(blend*3));
            if(TryGetLowGrip(out Vector3 lowGrip,out Quaternion lowRotation))
            { Weapon.transform.SetPositionAndRotation(lowGrip,lowRotation); return; }
            if(movingInvoke)
            {   // blade down/back like the run carry pose, so the grab does not flip it
                Transform r=Body.transform;
                Vector3 blade=(r.right*Settings.MovingBladeDir.x+r.up*Settings.MovingBladeDir.y+r.forward*Settings.MovingBladeDir.z).normalized;
                Vector3 fwd=Vector3.ProjectOnPlane(r.right,blade);
                if(fwd.sqrMagnitude>1e-6f)Weapon.transform.rotation=Quaternion.LookRotation(fwd.normalized,blade);
            }
        }
    }
}
