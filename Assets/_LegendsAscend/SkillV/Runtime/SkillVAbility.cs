using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using LegendsAscend.Testing;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Vfx.Ascension;

namespace LegendsAscend.SkillV
{
    // Skill V: power slash. Plays the retargeted "Great Sword Slash" clip with a remapped speed (natural step ->
    // progressively slower sword raise = charging -> very fast strike), hides the player's VISUALS at the end of the
    // strike (the player object, CharacterController and systems stay active), runs the purple slash sequence
    // (SkillVVfx), then a final cut, reappears and gives control back.
    // Presentation only: no damage, reactions, mana or definitive cooldown (first implementation).
    // Animation overlay follows SwordThrowAbility: the clip is sampled over the Animator in LateUpdate and the pelvis'
    // horizontal drift is cancelled in world space; the step's forward travel is applied to the CharacterController.
    [DefaultExecutionOrder(12550), DisallowMultipleComponent]
    public sealed class SkillVAbility : MonoBehaviour
    {
        public enum Phase { Ready, Forward, Raise, Strike, Slashing, Finale, Recover }

        public SkillVSettings Settings;
        public Animator Animator;
        public CharacterController Body;
        public ProtagonistaTestLocomotion Locomotion;
        public SwordInvocationController Invocation;
        public AscensionTransformation Transformation;   // muted while the player is invisible
        [Tooltip("Components disabled for the duration of the skill (other abilities / poses that would fight it).")]
        public Behaviour[] DisableDuringSkill = new Behaviour[0];
        [Tooltip("Seconds a V press is remembered when it cannot start yet (provisional combat buffer).")]
        [Min(0f)] public float InputBuffer = .15f;
        float vBufferedUntil = -1f;

        public Phase State { get; private set; } = Phase.Ready;
        public bool IsActive => State != Phase.Ready;
        public bool PlayerHidden { get; private set; }
        public float PhaseTime { get; private set; }
        public float ClipFrame => clipTime * 30f + 1f;
        // 0..1 while the sword is raised (power accumulation); the forward step contributes a small lead-in.
        public float ChargeProgress { get; private set; }
        public float CooldownRemaining { get; private set; }
        public event Action Started, Vanished, FinalSlash, FinalImpact, Reappeared, Finished;
        float vertical; bool impactFired, controlReturned;
        LegendsAscend.SwordThrow.SwordThrowAbility zAbility; LegendsAscend.SwordFlash.SwordFlashAbility cAbility; LegendsAscend.Presentation.SwordCombo.SwordComboAttack combo;

        InputAction action;
        float clipTime, weight, prevTravelFrame, finaleClock;
        bool finalFired, reappeared, attachedSword, lockedLoco;
        bool[] disabledState = new bool[0];
        readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        Transform[] bones; Vector3[] cachePos, writtenPos; Quaternion[] cacheRot, writtenRot; Transform hips; bool wrote;

        void Awake()
        {
            zAbility = GetComponent<LegendsAscend.SwordThrow.SwordThrowAbility>();
            cAbility = GetComponent<LegendsAscend.SwordFlash.SwordFlashAbility>();
            combo = GetComponent<LegendsAscend.Presentation.SwordCombo.SwordComboAttack>();
            // V's effect on enemies (CC -> cut hits -> launching critical) lives in its own component; added with its
            // provisional defaults when the scene does not have it yet (no scene edit needed)
            if (!GetComponent<SkillVTargets>()) gameObject.AddComponent<SkillVTargets>().Ability = this;
        }

        void OnEnable()
        {
            if (Settings && !string.IsNullOrEmpty(Settings.Binding))
            { action = new InputAction("Skill V", InputActionType.Button, Settings.Binding); action.Enable(); }
        }

        void OnDisable()
        {
            if (action != null) { action.Disable(); action.Dispose(); action = null; }
            if (IsActive) Abort();
        }

        bool CanStart =>
            State == Phase.Ready && CooldownRemaining <= 0f && Settings && Settings.Clip && Animator && Body &&
            Invocation && Invocation.IsEquipped && Invocation.Weapon &&   // 25-11, user: V only with the sword equipped (not with fists)
            (!Locomotion || Locomotion.enabled || ComboCancellable) && Grounded && OthersIdle;

        // the combo paused the locomotion during its swing; in its late recovery V may take over (it cancels the combo)
        bool ComboCancellable => combo && combo.isActiveAndEnabled && combo.IsAttacking && combo.InAbilityCancelWindow;

        // Never start on top of another action (they would fight the full-body clip / lighting / camera).
        bool OthersIdle =>
            (!zAbility || !zAbility.isActiveAndEnabled || zAbility.State == LegendsAscend.SwordThrow.SwordThrowAbility.ZState.Equipped) &&
            (!cAbility || !cAbility.isActiveAndEnabled || cAbility.State == LegendsAscend.SwordFlash.SwordFlashAbility.Phase.Ready) &&
            (!combo || !combo.isActiveAndEnabled || combo.AllowsAbility) &&
            (!Invocation || !Invocation.IsInvoking) &&
            (!Transformation || Transformation.State != AscensionState.Transforming);

        // CharacterController.isGrounded flickers while idle (no Move that frame): confirm with a short ray.
        bool Grounded => Body.isGrounded || Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, 0.35f, ~0, QueryTriggerInteraction.Ignore);

        [ContextMenu("Play skill V")]
        public bool TryStart()
        {
            if (!CanStart) return false;
            if(!LegendsAscend.Progression.HeroResources.Ren(this,14))return false;
            if (combo && combo.IsAttacking) combo.CancelForAbility();   // gives the locomotion back before V locks it
            CollectBones();
            clipTime = 0f; weight = Settings.BlendIn <= 0f ? 1f : 0f; prevTravelFrame = 1f; finaleClock = 0f;
            finalFired = reappeared = impactFired = controlReturned = false; PhaseTime = 0f; ChargeProgress = 0f; vertical = 0f;
            // Lock movement and anything that would fight the full-body clip.
            if (Locomotion && Locomotion.enabled) { Locomotion.enabled = false; lockedLoco = true; }
            disabledState = new bool[DisableDuringSkill.Length];
            for (int i = 0; i < DisableDuringSkill.Length; i++)
            {
                var b = DisableDuringSkill[i]; if (!b) continue;
                disabledState[i] = b.enabled; b.enabled = false;
            }
            if (Invocation)
            {
                Invocation.ExternalLock = true;
                var w = Invocation.Weapon;
                attachedSword = w && !w.IsHeld;
                if (attachedSword) w.AttachToHand();   // two-handed great-sword strike needs the sword
            }
            State = Phase.Forward;
            Started?.Invoke();
            return true;
        }

        void Update()
        {
            if (CooldownRemaining > 0f) CooldownRemaining -= Time.deltaTime;
            // buffered press (provisional 0,15 s): a V pressed just before the combo / C / Z frees it is not lost
            if (action != null && action.WasPressedThisFrame() && !IsActive && Invocation && Invocation.IsEquipped) vBufferedUntil = Time.time + InputBuffer;
            if (vBufferedUntil >= Time.time && TryStart()) vBufferedUntil = -1f;   // ignored while active (no re-trigger)
            if (!IsActive) return;
            float dt = Time.deltaTime; var s = Settings;
            PhaseTime += dt;
            ApplyGravity(dt);
            switch (State)
            {
                case Phase.Forward:
                case Phase.Raise:
                case Phase.Strike:
                {
                    float f = ClipFrame;
                    float speed;
                    if (f < s.RaiseStartFrame) { speed = s.ForwardSpeed; SetState(Phase.Forward); }
                    else if (f < s.StrikeStartFrame)
                    {
                        float u = Mathf.InverseLerp(s.RaiseStartFrame, s.StrikeStartFrame, f);
                        speed = Mathf.Lerp(s.RaiseSpeedStart, s.RaiseSpeedEnd, Mathf.SmoothStep(0, 1, u));
                        SetState(Phase.Raise);
                    }
                    else { speed = s.StrikeSpeed; SetState(Phase.Strike); }
                    clipTime = Mathf.Min(clipTime + dt * speed, s.Clip.length);
                    weight = Mathf.MoveTowards(weight, 1f, s.BlendIn > 0 ? dt / s.BlendIn : 1f);
                    f = ClipFrame;
                    ChargeProgress = f < s.RaiseStartFrame ? 0.12f * Mathf.InverseLerp(1, s.RaiseStartFrame, f)
                                   : Mathf.Lerp(0.12f, 1f, Mathf.InverseLerp(s.RaiseStartFrame, s.StrikeStartFrame, f));
                    ApplyTravel(Mathf.Min(f, s.VanishFrame));
                    if (f >= s.VanishFrame) { HidePlayer(true); SetState(Phase.Slashing); Vanished?.Invoke(); }
                    break;
                }
                case Phase.Slashing:
                    if (PhaseTime >= s.SlashDuration + s.FinalSlashDelay) { SetState(Phase.Finale); finaleClock = 0f; }
                    break;
                case Phase.Finale:
                    finaleClock += dt;
                    if (!finalFired) { finalFired = true; FinalSlash?.Invoke(); }
                    // Strict order: the final cut is drawn -> impact frame -> the player reappears once it ends.
                    float drawn = s.SlashDrawSeconds * s.FinalSlashScale;
                    if (!impactFired && finaleClock >= drawn)
                    {
                        impactFired = true;
                        LegendsAscend.World.LightFlashService.Flash(gameObject.scene, transform.position + Vector3.up, new Color(.7f, .26f, 1), 5, 6, .27f);
                        FinalImpact?.Invoke();
                    }
                    if (!reappeared && finaleClock >= drawn + s.ImpactFrameSeconds)
                    {
                        reappeared = true; HidePlayer(false); ReleaseControl(); Reappeared?.Invoke();   // control back right away
                        clipTime = Mathf.Max(clipTime, (s.VanishFrame - 1f) / 30f);
                        SetState(Phase.Recover);
                    }
                    break;
                case Phase.Recover:
                {
                    clipTime = Mathf.Min(clipTime + dt, s.Clip.length);
                    // The player already has control: any movement/attack blends the end pose out at once.
                    bool playerActs = PlayerActs();
                    float outTime = playerActs ? s.InterruptBlendOut : s.BlendOut;
                    if (playerActs || clipTime >= s.Clip.length - 1e-3f) weight = Mathf.MoveTowards(weight, 0f, outTime > 0 ? dt / outTime : 1f);
                    if (PhaseTime >= s.RecoverSeconds && weight <= 0f) Finish();
                    break;
                }
                    break;
            }
        }

        void SetState(Phase p) { if (State == p) return; State = p; PhaseTime = 0f; }

        void ApplyTravel(float frame)
        {
            if (!Body || !Body.enabled) return;
            var curve = Settings.ForwardTravel;
            float d = curve.Evaluate(frame) - curve.Evaluate(prevTravelFrame);
            prevTravelFrame = frame;
            var fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Body.Move(fwd * d);
        }

        // Locomotion is locked during the skill: keep the body under gravity (e.g. the step leaves a ledge).
        void ApplyGravity(float dt)
        {
            if (controlReturned || !Body || !Body.enabled) return;   // locomotion owns the body again
            vertical = Body.isGrounded && vertical <= 0f ? -2f : vertical - 25f * dt;
            Body.Move(Vector3.up * vertical * dt);
        }

        void HidePlayer(bool hide)
        {
            if (hide == PlayerHidden) return;
            if (hide)
            {
                hiddenRenderers.Clear();
                foreach (var r in GetComponentsInChildren<Renderer>(false))
                    if (r.enabled) { r.enabled = false; hiddenRenderers.Add(r); }
                if (Transformation) Transformation.Suppressed = true;
            }
            else
            {
                foreach (var r in hiddenRenderers) if (r) r.enabled = true;
                hiddenRenderers.Clear();
                if (Transformation) Transformation.Suppressed = false;
            }
            PlayerHidden = hide;
        }

        bool PlayerActs()
        {
            if (Body && new Vector2(Body.velocity.x, Body.velocity.z).sqrMagnitude > 0.04f) return true;
            if (combo && combo.isActiveAndEnabled && combo.IsAttacking) return true;
            if (zAbility && zAbility.isActiveAndEnabled && zAbility.State != LegendsAscend.SwordThrow.SwordThrowAbility.ZState.Equipped) return true;
            if (cAbility && cAbility.isActiveAndEnabled && cAbility.State != LegendsAscend.SwordFlash.SwordFlashAbility.Phase.Ready) return true;
            return Locomotion && Locomotion.enabled && !Body.isGrounded;
        }

        void Finish()
        {
            Release();
            CooldownRemaining = Settings ? Settings.Cooldown : 0f;
            Finished?.Invoke();
        }

        internal void ExitForCombat()
        {
            vBufferedUntil = -1f;
            if (!IsActive) return;
            // El último Move de avance es horizontal y puede borrar el contacto con el suelo.
            // Confirmarlo con la cápsula antes de devolver el control y leer el siguiente golpe.
            if (!controlReturned && Body && Body.enabled && !Body.isGrounded && Grounded)
                Body.Move(Vector3.down * .06f);
            Abort();
        }

        public void Abort() { Release(); CooldownRemaining = Settings ? Settings.Cooldown : 0f; Finished?.Invoke(); }

        // Gives movement and the other abilities back (at the reappearance); the visual recovery can still run.
        void ReleaseControl()
        {
            if (controlReturned) return;
            controlReturned = true;
            HidePlayer(false);
            for (int i = 0; i < DisableDuringSkill.Length && i < disabledState.Length; i++)
                if (DisableDuringSkill[i] && disabledState[i]) DisableDuringSkill[i].enabled = true;
            if (Invocation) Invocation.ExternalLock = false;
            if (lockedLoco && Locomotion)
            {
                Locomotion.ResetAfterExternalAction(false, 0f, Body && !Body.isGrounded);
                Locomotion.enabled = true;
            }
            lockedLoco = false;
        }

        void Release()
        {
            UndoConstantBones();   // also when aborted (no further LateUpdate of ours)
            ReleaseControl();
            if (attachedSword && Invocation && Invocation.Weapon && !Invocation.IsEquipped && !Invocation.IsInvoking) Invocation.Weapon.Hide();
            attachedSword = false;
            weight = 0f; State = Phase.Ready; PhaseTime = 0f; ChargeProgress = 0f;
        }

        // ------------------------------------------------------------------ animation overlay
        void CollectBones()
        {
            if (bones != null) return;
            var list = new List<Transform>();
            var weapon = Invocation && Invocation.Weapon ? Invocation.Weapon.transform : null;
            foreach (var t in Animator.GetComponentsInChildren<Transform>(true))
            {
                if (t == Animator.transform || (weapon && t.IsChildOf(weapon))) continue;
                list.Add(t);
                if (t.name == "Hips" && !hips) hips = t;
            }
            bones = list.ToArray(); cachePos = new Vector3[bones.Length]; cacheRot = new Quaternion[bones.Length];
            writtenPos = new Vector3[bones.Length]; writtenRot = new Quaternion[bones.Length];
        }

        // Bones the Animator does not rewrite (constant curves) would keep the clip's pose: put them back.
        void UndoConstantBones()
        {
            if (!wrote || bones == null) return;
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i]; if (!b) continue;
                if (b.localRotation == writtenRot[i]) b.localRotation = cacheRot[i];
                if (b.localPosition == writtenPos[i]) b.localPosition = cachePos[i];
            }
            wrote = false;
        }

        void LateUpdate()
        {
            UndoConstantBones();
            if (!IsActive || weight <= 0f || !Settings || !Settings.Clip || bones == null) return;
            for (int i = 0; i < bones.Length; i++) { cachePos[i] = bones[i].localPosition; cacheRot[i] = bones[i].localRotation; }
            Vector3 hipsBefore = hips ? hips.position : Vector3.zero;
            var root = Animator.transform;
            Vector3 rp = root.localPosition; Quaternion rr = root.localRotation; Vector3 rs = root.localScale;
            Settings.Clip.SampleAnimation(Animator.gameObject, clipTime);
            root.localPosition = rp; root.localRotation = rr; root.localScale = rs;
            float w = Mathf.SmoothStep(0f, 1f, weight);
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                b.localPosition = Vector3.Lerp(cachePos[i], b.localPosition, w);
                b.localRotation = Quaternion.Slerp(cacheRot[i], b.localRotation, w);
            }
            if (hips) { var drift = Vector3.ProjectOnPlane(hips.position - hipsBefore, transform.up); hips.position -= drift; }
            for (int i = 0; i < bones.Length; i++) { writtenPos[i] = bones[i].localPosition; writtenRot[i] = bones[i].localRotation; }
            wrote = true;
        }
    }
}
