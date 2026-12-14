using System;
using UnityEngine;
using LegendsAscend.Input;
using LegendsAscend.Player;

namespace LegendsAscend.Combat
{
    [DefaultExecutionOrder(150), DisallowMultipleComponent]
    public sealed class CombatController : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private PlayerMotor motor;
        [SerializeField] private DashController dash;
        [SerializeField] private Health health;
        [SerializeField] private CombatHitDetector hitDetector;
        [SerializeField] private CombatStyleDefinition fistsStyle;
        [SerializeField] private CombatStyleDefinition swordStyle;
        [SerializeField, Min(0)] private float inputBufferSeconds = 0.15f;
        [SerializeField] private MonoBehaviour[] feedbackReceivers = Array.Empty<MonoBehaviour>();
        [Header("Optional gameplay profile (defaults keep the original prototype rules)")]
        [Tooltip("Sword is equipped from the start and Tab never switches to fists (fist assets stay as backup).")]
        [SerializeField] private bool swordOnly;
        [Tooltip("Right mouse heavy attack. Disable when the right button drives the camera.")]
        [SerializeField] private bool allowHeavy = true;
        [Tooltip("Light attacks may start and hit while airborne (never during a dash).")]
        [SerializeField] private bool allowAirAttacks;
        [Tooltip("A dash cancels a light attack in any phase instead of only late in recovery.")]
        [SerializeField] private bool dashCancelsLightAnytime;
        [Tooltip("Optional aim provider: when it reports a locked camera, attacks face its horizontal forward.")]
        [SerializeField] private ThirdPersonCamera aimCamera;
        private readonly AttackTimeline timeline = new AttackTimeline();
        private AttackContext context;
        private uint nextSwing;
        private bool attacking, swordEquipped;
        private float clock, pendingExpires;
        private int pendingInput; // 0 none, 1 light, 2 heavy.
        public bool IsAttacking => attacking;
        public int ComboIndex => attacking ? context.ComboIndex : 0;
        public AttackPhase Phase => attacking ? timeline.Phase : AttackPhase.Finished;
        public string StyleName => CurrentStyle != null ? CurrentStyle.DisplayName : "Unconfigured";
        public float AttackElapsed => attacking ? timeline.Elapsed : 0;
        public bool SwordEquipped => swordEquipped;
        public bool IsHeavyAttack => attacking && context.IsHeavy;
        public bool SkillBusy { get; private set; }
        public void SetSkillBusy(bool value) { SkillBusy = value; }
        private CombatStyleDefinition CurrentStyle => swordEquipped ? swordStyle : fistsStyle;
        private bool DashActive => motor.DashingThisFrame || dash.IsDashing;
        private bool CanStart => !DashActive && (allowAirAttacks || (motor.Grounded && motor.VerticalVelocity <= 0));
        public bool SwordOnly => swordOnly;
        public bool AllowAirAttacks => allowAirAttacks;

        public void Configure(PlayerInputReader reader, PlayerMotor movement, DashController dashSource, Health life,
            CombatHitDetector detector, CombatStyleDefinition fists, CombatStyleDefinition sword, MonoBehaviour[] observers)
        {
            input = reader; motor = movement; dash = dashSource; health = life;
            hitDetector = detector; fistsStyle = fists; swordStyle = sword; feedbackReceivers = observers;
        }
        private void Start()
        {
            if (input == null || motor == null || dash == null || health == null || hitDetector == null ||
                fistsStyle == null || swordStyle == null || !fistsStyle.IsValid || !swordStyle.IsValid)
            {
                Debug.LogError("Configure CombatController references and two styles with exactly three light attacks and one heavy.", this);
                enabled = false;
                return;
            }
            if (swordOnly) swordEquipped = true;
            Notify(receiver => receiver.OnStyleChanged(CurrentStyle));
        }
        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            clock += dt;
            if (!motor.isActiveAndEnabled || !input.isActiveAndEnabled || !input.Captured || !health.IsAlive)
            {
                Finish(true); pendingInput = 0; return;
            }
            bool heavyPressed = allowHeavy && input.HeavyAttackPressed;
            if (SkillBusy)
            {
                int request = heavyPressed ? 2 : input.LightAttackPressed ? 1 : 0;
                if (request != 0) { pendingInput = request; pendingExpires = clock + Mathf.Max(0, inputBufferSeconds); }
                return;
            }
            if (input.SwitchStylePressed && !attacking && !swordOnly)
            {
                swordEquipped = !swordEquipped;
                pendingInput = 0;
                Notify(receiver => receiver.OnStyleChanged(CurrentStyle));
            }
            if (attacking && !context.IsHeavy && DashActive && (dashCancelsLightAnytime || timeline.CanCancelForDash)) Finish(true);
            if (attacking)
            {
                if (input.LightAttackPressed && !DashActive) timeline.TryQueueLight(inputBufferSeconds);
                AttackPhase before = timeline.Phase;
                bool sampleWindow = timeline.Advance(dt);
                if (sampleWindow)
                {
                    if (before == AttackPhase.Windup) Notify(receiver => receiver.OnAttackPhaseChanged(context, AttackPhase.Active));
                    if (CanStart) hitDetector.Sample(ReportImpact);
                }
                if (timeline.Phase != before && timeline.Phase != AttackPhase.Active)
                    Notify(receiver => receiver.OnAttackPhaseChanged(context, timeline.Phase));
                if (timeline.Finished)
                {
                    bool follow = timeline.QueuedFollowup && !context.IsHeavy && context.ComboIndex < 3;
                    int next = context.ComboIndex + 1;
                    Finish(false);
                    if (follow && CanStart) Begin(false, next);
                }
                return;
            }
            int requested = heavyPressed ? 2 : input.LightAttackPressed ? 1 : 0;
            if (requested != 0)
            {
                if (CanStart) { pendingInput = 0; Begin(requested == 2, 1); }
                else if (DashActive)
                {
                    pendingInput = requested;
                    pendingExpires = clock + Mathf.Max(0, inputBufferSeconds);
                }
            }
            else if (pendingInput != 0)
            {
                if (clock > pendingExpires) pendingInput = 0;
                else if (CanStart)
                {
                    int buffered = pendingInput; pendingInput = 0; Begin(buffered == 2, 1);
                }
            }
        }
        private void Begin(bool heavy, int index)
        {
            CombatStyleDefinition style = CurrentStyle;
            if (style == null || !style.IsValid) return;
            AttackDefinition definition = heavy ? style.HeavyAttack : style.LightAttacks[index - 1];
            // Locked camera = explicit aim: the swing (and its hit volume) faces the crosshair.
            if (aimCamera != null && aimCamera.IsLocked) motor.FaceInstant(aimCamera.transform.forward);
            context = new AttackContext(gameObject, ++nextSwing, style.DisplayName, heavy ? 0 : index, definition.Capture());
            timeline.Start(context.Spec.Timing, !heavy && index < 3);
            attacking = true;
            hitDetector.BeginSwing(context);
            Notify(receiver => receiver.OnAttackStarted(context));
            Notify(receiver => receiver.OnAttackPhaseChanged(context, timeline.Phase));
        }
        private void Finish(bool cancelled)
        {
            if (!attacking) return;
            attacking = false;
            hitDetector.EndSwing();
            Notify(receiver => receiver.OnAttackFinished(context, cancelled));
        }
        private void ReportImpact(DamageReport report) { Notify(receiver => receiver.OnImpact(context, report)); }
        private void Notify(Action<ICombatFeedback> callback)
        {
            if (feedbackReceivers == null) return;
            foreach (MonoBehaviour observer in feedbackReceivers)
            {
                if (observer == null || !observer.isActiveAndEnabled || !(observer is ICombatFeedback receiver)) continue;
                try { callback(receiver); }
                catch (Exception exception) { Debug.LogException(exception, observer); }
            }
        }
        private void OnDisable() { Finish(true); pendingInput = 0; }
    }
}

