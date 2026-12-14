using System;
using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SwordThrow;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.SwordFlash
{
    // Ability C "Destello Tricorte". C with the sword equipped: an extreme run (the existing locomotion and its run
    // animation, x SpeedMultiplier) that keeps going forward and is steered with WASD + mouse (camera-relative), for
    // at most MaxDuration. Touching a live IDamageable (swept every frame along the motion, so nothing is tunnelled;
    // walls/props never trigger it) stops the run, faces the enemy and plays the existing three-hit combo in its
    // external mode (faster, auto-chained, short blends). Each hit deals damage once per receiver at its impact time.
    // Timeout: the speed eases back to normal and control is unchanged. No auto-targeting, no new animation.
    [DefaultExecutionOrder(-60)]   // before the locomotion reads its input this frame
    [DisallowMultipleComponent]
    public sealed class SwordFlashAbility : MonoBehaviour
    {
        public enum Phase { Ready, Dashing, Easing, Combo, Thunder }
        public enum CMode { Legacy, Thunder }

        [Tooltip("Thunder (02-12-2026): Juicio del Trueno, revamp from the 'efectos' reference. Legacy: the previous dash + cuts + slam.")]
        public CMode Mode = CMode.Thunder;

        public SwordFlashSettings Settings;
        public SwordFlashSequence Sequence;
        public ProtagonistaTestLocomotion Locomotion;
        public CharacterController Body;
        public SwordComboAttack Combo;
        public SwordInvocationController Invocation;
        [Tooltip("Disabled while C runs so Z cannot interrupt it (optional).")]
        public SwordThrowAbility ThrowAbility;
        [Tooltip("Orbit camera: follows tighter during the extreme run so the player stays framed (0 = untouched).")]
        public ProtagonistaOrbitCamera OrbitCamera;
        [Min(0f)] public float DashCameraSharpness = 28f;
        public string Binding = "<Keyboard>/c";

        [Header("Extreme run (provisional)")]
        [Range(1f, 6f)] public float SpeedMultiplier = 3f;
        [Min(.5f)] public float MaxDuration = 2f;
        [Tooltip("C can start while wall running / mantling, and wall run / vault stay available during the extreme run.")]
        public bool AllowClimbing = true;
        [Tooltip("Turn rate while dashing (deg/s): precise steering at high speed.")]
        [Min(90f)] public float TurnSpeed = 1100f;
        [Tooltip("Seconds to ease back to normal speed when the time runs out.")]
        [Min(0f)] public float EaseOutTime = .35f;
        [Min(0f)] public float Cooldown = 2f;   // 25-11: 2 s provisional (scenes that serialized 1 keep it until changed)
        [Tooltip("Seconds a C press is remembered when it cannot start yet (provisional combat buffer).")]
        [Min(0f)] public float InputBuffer = .15f;
        [Tooltip("A C press during a normal combo swing is kept until the combo's cancel window opens, at most this long (s, provisional).")]
        [Min(0f)] public float ComboBufferMax = .6f;
        [Tooltip("Steering assist: if the enemy that enabled C is within this angle (deg) of the steered direction, the run goes straight to it (0 = off, provisional).")]
        [Range(0f, 90f)] public float SteerAssistAngle = 40f;

        [Header("Enemy contact")]
        [Tooltip("Extra reach (m) of the contact sweep beyond the character capsule.")]
        [Min(0f)] public float ContactReach = .45f;
        public LayerMask ContactMask = ~0;

        [Header("Tri-cut (the existing combo, faster)")]
        [Tooltip("Playback speed of the three clips during C only (the normal combo keeps 1).")]
        [Range(1f, 4f)] public float ComboSpeed = 2.2f;
        [Tooltip("Each hit chains at RecoveryStart x this (lower = the next blow starts earlier).")]
        [Range(.3f, 1f)] public float ChainFraction = .8f;
        [Min(0f)] public float ComboBlendIn = .03f, ComboBlendOut = .14f;
        [Tooltip("Clip time (s, before speed) of the impact of each hit.")]
        public float[] ImpactTimes = { .23f, .18f, .45f };
        public float[] Damage = { 18f, 22f, 40f };
        [Min(.1f)] public float HitRadius = 1.6f;
        [Min(0f)] public float HitForward = .9f;
        [Tooltip("Turn rate toward the target during the tri-cut (deg/s).")]
        [Min(0f)] public float FaceTargetSpeed = 1440f;

        // ---- telemetry / presentation events (never change rules) ----
        public Phase State { get; private set; } = Phase.Ready;
        public float CooldownRemaining { get; private set; }
        public int Activations { get; private set; }
        public int Contacts { get; private set; }
        public int Timeouts { get; private set; }
        public int AssistFrames { get; private set; }
        public int RefusedNoEnemy { get; private set; }   // C pressed with no enemy in range (nothing happens)
        public int HitsLanded { get; private set; }
        public float DashTime { get; private set; }
        public IDamageable Target { get; private set; }
        public int CurrentHit { get; private set; }          // 1..3 during the tri-cut
        public event Action DashStarted;
        public event Action<bool> DashEnded;                 // true = reached an enemy
        public event Action<int, Vector3, Vector3, int> HitImpact;   // hit 1..3, point, forward, receivers hit
        public event Action ComboFinished;

        InputAction cKey, move;
        float savedTurn, savedBoost = 1f, savedCamSharp = -1f, easeT, comboTime; bool savedWallRun, savedVault, throwWasOn, settingsSaved; Vector3 lastPos;
        readonly bool[] impactDone = new bool[3];
        readonly HashSet<IDamageable> struck = new HashSet<IDamageable>();
        RaycastHit[] sweep = new RaycastHit[16];
        Collider[] overlap = new Collider[24];
        uint swing = 7000;
        int seenAttack; bool finalDamageDone;
        int loopsLeft, loopIndex; bool lungeWas, lungeOff;
        // Phantom cuts: after the first basic blow the player vanishes while the cuts play, then reappears for the final.
        public bool PhantomActive { get; private set; }
        public float PhantomTime { get; private set; }
        public event Action PhantomStarted, PhantomEnded;
        bool phantomMidHit; readonly List<Renderer> phantomHidden = new List<Renderer>();

        void Awake()
        {
            if (!Locomotion || !Body || !Combo || !Invocation) { Debug.LogError("SwordFlashAbility: missing references", this); enabled = false; return; }
            cKey = new InputAction("Sword Flash C", InputActionType.Button, Binding);
            move = new InputAction("Sword Flash Steer", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        }

        void OnEnable() { cKey?.Enable(); move?.Enable(); }
        void OnDisable() { cKey?.Disable(); move?.Disable(); Abort(); }
        void OnDestroy() { cKey?.Dispose(); move?.Dispose(); if (thCamProxy) Destroy(thCamProxy.gameObject); }

        float cBufferedUntil = -1f, cPressedAt = -10f;
        IDamageable dashTarget;   // the enemy that enabled C (steering assist only)
        bool inRangeStart;   // C began with an enemy inside InPlaceRadius        // the normal combo is in its late recovery (swing over) or blending back: C may take over at once
        bool ComboFadingOut => Combo.IsAttacking && Combo.InAbilityCancelWindow;
        bool CanStart => CooldownRemaining <= 0f && !Invocation.ExternalLock && Invocation.IsEquipped && Invocation.Weapon && Invocation.Weapon.IsHeld && !Invocation.IsInvoking &&
                         (Locomotion.isActiveAndEnabled || ComboFadingOut) && (!Combo.IsAttacking || ComboFadingOut) && !Locomotion.IsTurning &&
                         ((AllowClimbing && (Locomotion.IsWallRunning || Locomotion.IsMantling)) ||                     // climbing: allowed
                          (!Locomotion.IsWallRunning && !Locomotion.IsVaulting && !Locomotion.IsRolling && !Locomotion.IsMantling)) &&
                         !(ThrowAbility && ThrowAbility.State != SwordThrowAbility.ZState.Equipped);

        void Update()
        {
            float dt = Time.deltaTime;
            if (CooldownRemaining > 0f) CooldownRemaining = Mathf.Max(0f, CooldownRemaining - dt);
            switch (State)
            {
                case Phase.Ready:
                    // buffered: a press while the normal combo / a roll / the cooldown is finishing is not lost
                    if (!Invocation.IsEquipped && !Invocation.IsInvoking) { cBufferedUntil = -1f; break; }
                    if (cKey.WasPressedThisFrame()) { cBufferedUntil = Time.time + InputBuffer; cPressedAt = Time.time; }
                    // still swinging a normal blow: keep the press until its cancel window opens (bounded)
                    if (cBufferedUntil >= 0f && Combo.IsAttacking && !Combo.IsExternal && !ComboFadingOut && Time.time - cPressedAt <= ComboBufferMax)
                        cBufferedUntil = Mathf.Max(cBufferedUntil, Time.time + dt);
                    // 02-12 (auditoría Codex): C pulsada durante el giro de 180° espera a que termine (antes arrancaba con la orientación a medias)
                    if (cBufferedUntil >= 0f && Locomotion.IsTurning && Time.time - cPressedAt <= ComboBufferMax)
                        cBufferedUntil = Mathf.Max(cBufferedUntil, Time.time + dt);
                    if (cBufferedUntil >= Time.time && CanStart && TryStart()) cBufferedUntil = -1f;
                    else if (cBufferedUntil >= 0f && cBufferedUntil < Time.time) { if (CanStart) RefusedNoEnemy++; cBufferedUntil = -1f; }   // expired (telemetry)
                    break;
                case Phase.Dashing: TickDash(dt); break;
                case Phase.Easing: TickEase(dt); break;
                case Phase.Combo: TickCombo(dt); break;
                case Phase.Thunder:   // steps run in LateUpdate
                    if (moveLocked) Locomotion.ExternalMoveInput = Vector2.zero;
                    // Codex 03-12: something stopped the combo after C's LateUpdate (its Stop hands the locomotion back):
                    // never let the locomotion move a disabled CharacterController (this runs before its Update)
                    if (thBodyOff && Locomotion.enabled) Locomotion.enabled = false;
                    break;
            }
        }

        // ------------------------------------------------------------------ extreme run
        // C needs an enemy: inside InPlaceRadius -> the ability at once; inside DashRange (visible) -> dash to it first;
        // none -> nothing happens (no cooldown, no state change).
        bool TryStart()
        {
            if (Mode == CMode.Thunder && Settings) return TryStartThunder();
            IDamageable near = Settings && Settings.InPlace ? NearestInRadius(Settings.InPlaceRadius, false) : null;
            IDamageable far = near == null ? NearestInRadius(Settings ? Settings.DashRange : 10f, true) : null;
            if (near == null && far == null) return false;
            if(!LegendsAscend.Progression.HeroResources.Ren(this,9))return false;
            dashTarget = near ?? far;
            StartDash();   // the dash is steered by the player (WASD / facing), never toward the enemy
            if (near != null) { inRangeStart = true; Contact(near, near.DamageRoot.position); inRangeStart = false; }
            return true;
        }

        void StartDash()
        {
            if (ComboFadingOut) Combo.CancelForAbility();   // otherwise BeginExternal would refuse at the contact
            Activations++; State = Phase.Dashing; DashTime = 0f; Target = null;
            savedTurn = Locomotion.turnSpeed; savedBoost = Locomotion.BoostMultiplier; lastPos = transform.position;
            savedWallRun = Locomotion.enableWallRun; savedVault = Locomotion.enableWallVault; settingsSaved = true;
            Locomotion.turnSpeed = TurnSpeed; Locomotion.BoostMultiplier = DashSpeed;   // own multiplier: X (SpeedMultiplier) is never overwritten
            if (OrbitCamera && DashCameraSharpness > 0f) { savedCamSharp = OrbitCamera.followSharpness; OrbitCamera.followSharpness = DashCameraSharpness; }
            if (!AllowClimbing) { Locomotion.enableWallRun = false; Locomotion.enableWallVault = false; }   // otherwise the player keeps climbing during C
            if (ThrowAbility) { throwWasOn = ThrowAbility.enabled; ThrowAbility.enabled = false; }
            Invocation.ExternalLock = true;   // R cannot dismiss the sword mid-ability
            SteerInput();
            LegendsAscend.World.LightFlashService.Flash(gameObject.scene, transform.position + Vector3.up, new Color(.36f, .68f, 1), 32, 10, .26f);
            DashStarted?.Invoke();
        }

        IDamageable NearestInRadius(float radius, bool visibleOnly)
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * .9f, radius, overlap, ContactMask, QueryTriggerInteraction.Collide);
            if (n == overlap.Length) { overlap = Physics.OverlapSphere(transform.position + Vector3.up * .9f, radius, ContactMask, QueryTriggerInteraction.Collide); n = overlap.Length; }
            IDamageable best = null; float bd = float.MaxValue;
            for (int k = 0; k < n; k++) { var d = Receiver(overlap[k]); if (d == null || !d.IsAlive) continue;
                if (visibleOnly && Occluded(d.DamageRoot.position + Vector3.up * .9f, d.DamageRoot)) continue;   // never dash at an enemy behind a wall
                float dist = (d.DamageRoot.position - transform.position).sqrMagnitude; if (dist < bd) { bd = dist; best = d; } }
            return best;
        }

        // Electrocute every enemy around the player for the whole in-place sequence (CC reaction mode).
        void HoldAllInRadius(float radius)
        {
            if (!Sequence) return;
            int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * .9f, radius, overlap, ContactMask, QueryTriggerInteraction.Collide);
            for (int k = 0; k < n; k++) { var d = Receiver(overlap[k]); if (d != null && d.IsAlive) Sequence.Hold(d.DamageRoot); }
        }

        // camera-relative input for the locomotion: the player's WASD, or "keep going where I face" without it.
        // Steering assist (25-11, provisional): when the enemy that enabled C lies within SteerAssistAngle of that
        // direction, the run bends onto it so a near miss still connects. Outside the cone the player's direction wins.
        void SteerInput()
        {
            Transform cam = Locomotion.cameraTransform ? Locomotion.cameraTransform : (Camera.main ? Camera.main.transform : null);
            Vector3 cf = cam ? Vector3.ProjectOnPlane(cam.forward, Vector3.up) : Vector3.forward;
            if (cf.sqrMagnitude < 1e-4f) cf = Vector3.forward;
            cf.Normalize();
            Vector3 cr = Vector3.Cross(Vector3.up, cf);
            Vector2 m = move.ReadValue<Vector2>();
            Vector3 want = m.sqrMagnitude > .01f ? (cf * m.y + cr * m.x).normalized
                                                 : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (SteerAssistAngle > 0f && dashTarget != null && dashTarget.IsAlive && dashTarget.DamageRoot)
            {
                Vector3 to = Vector3.ProjectOnPlane(dashTarget.DamageRoot.position - transform.position, Vector3.up);
                if (to.sqrMagnitude > 1e-4f && Vector3.Angle(want, to) <= SteerAssistAngle) { want = to.normalized; AssistFrames++; }
            }
            if (!cam) { Locomotion.ExternalMoveInput = new Vector2(want.x, want.z).normalized; return; }
            Locomotion.ExternalMoveInput = new Vector2(Vector3.Dot(want, cr), Vector3.Dot(want, cf)).normalized;
        }

        void TickDash(float dt)
        {
            DashTime += dt;
            if (!Invocation.IsEquipped || !Locomotion.isActiveAndEnabled) { Abort(); return; }
            if (FindContact(out var target, out Vector3 point)) { Contact(target, point); return; }
            if (DashTime >= MaxDuration) { Timeouts++; State = Phase.Easing; easeT = 0f; DashEnded?.Invoke(false); return; }
            SteerInput();
        }

        void TickEase(float dt)
        {   // time out: the speed eases back to normal (the player keeps steering with the normal input)
            Locomotion.ExternalMoveInput = null;
            easeT += dt;
            float k = EaseOutTime > 0f ? Mathf.Clamp01(easeT / EaseOutTime) : 1f;
            Locomotion.BoostMultiplier = Mathf.Lerp(DashSpeed, 1f, Mathf.SmoothStep(0f, 1f, k));
            if (k >= 1f) { RestoreLocomotion(); Finish(); }
        }

        // Sweep of the character capsule along this frame's motion (+ reach) and a current overlap: only live
        // IDamageable receivers count; level geometry never triggers the tri-cut.
        bool FindContact(out IDamageable target, out Vector3 point)
        {
            target = null; point = Vector3.zero;
            Vector3 c = transform.TransformPoint(Body.center);
            float half = Mathf.Max(0f, Body.height * .5f - Body.radius);
            Vector3 p1 = c + Vector3.up * half, p2 = c - Vector3.up * half;
            Vector3 vel = Locomotion.HorizontalVelocity;
            float dist = vel.magnitude * Time.deltaTime * 1.5f + ContactReach;
            Vector3 dir = vel.sqrMagnitude > .01f ? vel.normalized : transform.forward;
            if (Sweep(p1, p2, dir, dist, out target, out point)) return true;
            int m = Physics.OverlapCapsuleNonAlloc(p1, p2, Body.radius + ContactReach * .5f, overlap, ContactMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < m; i++) { var d = Receiver(overlap[i]); if (d != null) { target = d; point = overlap[i].ClosestPoint(c); return true; } }
            return false;
        }

        // Capsule sweep that only accepts a receiver in front of the nearest solid obstacle (no contact through walls).
        bool Sweep(Vector3 p1, Vector3 p2, Vector3 dir, float dist, out IDamageable target, out Vector3 point)
        {
            target = null; point = Vector3.zero;
            int n = Physics.CapsuleCastNonAlloc(p1, p2, Body.radius, dir, sweep, dist, ContactMask, QueryTriggerInteraction.Collide);
            if (n == sweep.Length) { sweep = Physics.CapsuleCastAll(p1, p2, Body.radius, dir, dist, ContactMask, QueryTriggerInteraction.Collide); n = sweep.Length; }
            float wall = float.MaxValue, best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var col = sweep[i].collider; if (!col || col.transform.IsChildOf(transform) || col.isTrigger) continue;
                // floors / slopes under the feet are not walls (they used to hide an enemy right in front on uneven ground)
                if (col.GetComponentInParent<IDamageable>() == null && sweep[i].distance > 0f && sweep[i].normal.y < .6f) wall = Mathf.Min(wall, sweep[i].distance);
            }
            for (int i = 0; i < n; i++)
            {
                var d = Receiver(sweep[i].collider); if (d == null) continue;
                float at = sweep[i].distance;
                if (at > wall || at >= best) continue;
                best = at; target = d; point = at > 0f ? sweep[i].point : d.DamageRoot.position;
            }
            return target != null;
        }

        void LateUpdate()
        {
            if (State == Phase.Dashing)
            {   // after the locomotion moved (and possibly turned): sweep the REAL displacement of this frame
                Vector3 now = transform.position, delta = now - lastPos;
                if (delta.sqrMagnitude > 1e-6f)
                {
                    Vector3 c = lastPos + transform.rotation * Body.center;
                    float half = Mathf.Max(0f, Body.height * .5f - Body.radius);
                    if (Sweep(c + Vector3.up * half, c - Vector3.up * half, delta.normalized, delta.magnitude + ContactReach * .5f, out var t, out var p)) { lastPos = now; Contact(t, p); return; }
                }
                lastPos = now;
            }
            else if (State == Phase.Combo) TickImpacts();
            else if (State == Phase.Thunder) TickThunderLate(Time.deltaTime);
            if (thCamReleasing && State != Phase.Thunder) ReleaseThunderCamera(Time.deltaTime, false);
        }

        IDamageable Receiver(Collider col)
        {
            if (!col || col.transform.IsChildOf(transform)) return null;
            var d = col.GetComponentInParent<IDamageable>();
            return d != null && d.IsAlive && d.DamageRoot && !d.DamageRoot.IsChildOf(transform) ? d : null;
        }

        void Contact(IDamageable target, Vector3 point)
        {
            Contacts++; Target = target;
            Combo.ContactReaction = target.DamageRoot.GetComponent<CombatReaction>();
            RestoreLocomotion();
            Face(target.DamageRoot.position, 0f);
            DashEnded?.Invoke(true);
            for (int i = 0; i < 3; i++) impactDone[i] = false;
            finalDamageDone = false; seenAttack = 0; CurrentHit = 0; comboTime = 0f;
            // enemy already in range: the opening blow is fast (no wind-up wait before the vanish)
            float speed = Settings ? (inRangeStart ? Settings.InPlaceComboSpeed : Settings.ComboSpeed) : ComboSpeed;
            if (!Combo.BeginExternal(speed, Settings ? Settings.BlendIn : ComboBlendIn, Settings ? Settings.BlendOut : ComboBlendOut, Settings ? Settings.ChainFraction : ChainFraction)) { Finish(); return; }
            State = Phase.Combo;
            loopIndex = 0; loopsLeft = Settings ? Mathf.Max(0, Settings.ComboLoops - 1) : 0;
            if (Settings && Settings.InPlace) { HoldAllInRadius(Settings.InPlaceRadius); lungeWas = Combo.ApplyLunge; Combo.ApplyLunge = false; lungeOff = true; }   // attack in the same spot (reference)
        }

        // ------------------------------------------------------------------ tri-cut
        // dash speed: the C settings asset overrides the component value when set (> 0)
        bool moveLocked;
        float DashSpeed => Settings && Settings.DashSpeedMultiplier > 0f ? Settings.DashSpeedMultiplier : SpeedMultiplier;

        void TickCombo(float dt)
        {
            comboTime += dt;
            // the player stays in place for the whole attack (cuts, invisible phase, final): WASD does not move him
            if (Settings && Settings.LockMovementDuringCuts) { Locomotion.ExternalMoveInput = Vector2.zero; moveLocked = true; }
            if (comboTime > 4f) Combo.AbortExternal();   // safety: never stay locked in the tri-cut
            if (Target != null && Target.IsAlive && Target.DamageRoot) Face(Target.DamageRoot.position, FaceTargetSpeed);
        }

        // After the combo's Update this frame: impacts by clip time; a hit the combo already chained past (low FPS)
        // still lands before the next one. Ends when the combo sequence is over.
        void StartPhantom()
        {
            Combo.AbortExternal(); PhantomActive = true; PhantomTime = 0f; phantomMidHit = false; loopsLeft = 0;
            phantomHidden.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(false))   // body + sword only; the VFX (particles / lines / trails) stay visible
                if (r.enabled && !(r is ParticleSystemRenderer) && !(r is LineRenderer) && !(r is TrailRenderer)) { r.enabled = false; phantomHidden.Add(r); }
            PhantomStarted?.Invoke();
        }

        void EndPhantom()
        {
            if (!PhantomActive) return;
            foreach (var r in phantomHidden) if (r) r.enabled = true;
            phantomHidden.Clear(); PhantomActive = false;
            for (int k = 0; k < 3; k++) impactDone[k] = true;
            PhantomEnded?.Invoke();
        }

        void TickImpacts()
        {
            if (PhantomActive)
            {
                PhantomTime += Time.deltaTime;
                if (!phantomMidHit && PhantomTime >= Settings.PhantomDuration * .5f) { phantomMidHit = true; Impact(1); }   // keeps the blow count
                if (PhantomTime >= Settings.PhantomDuration) EndPhantom();
                return;
            }
            bool running = Combo.IsAttacking && Combo.IsExternal;
            int hit = running ? Combo.CurrentAttack : 4;
            for (int k = 0; k < 3 && k < hit - 1; k++) if (!impactDone[k]) Impact(k);   // skipped by a chain in one frame
            if (running && Sequence && Sequence.isActiveAndEnabled && hit == 3 && Combo.AttackTime >= (Settings ? Mathf.Max(ImpactTimes[2], Settings.ComboExitTime) : .52f)) { Combo.AbortExternal(); running = false; }
            if (running)
            {
                if (hit != seenAttack) { seenAttack = hit; CurrentHit = hit; }
                int i = Mathf.Clamp(hit - 1, 0, 2);
                if (!impactDone[i] && Combo.AttackTime >= (ImpactTimes != null && i < ImpactTimes.Length ? ImpactTimes[i] : .2f))
                {
                    Impact(i);
                    if (i == 0 && Settings && Settings.Phantom && Sequence && Sequence.isActiveAndEnabled) StartPhantom();   // vanish on the first blow
                }
                return;
            }
            for (int k = 0; k < 3; k++) if (!impactDone[k]) Impact(k);   // ended early: never lose a blow
            if (loopsLeft > 0 && Combo.BeginExternal(Settings.ComboSpeed, Settings.BlendIn, Settings.BlendOut, Settings.ChainFraction))
            {   // the next round of the same fast tri-cut, seamless (visual only: no extra damage)
                loopsLeft--; loopIndex++; for (int k = 0; k < 3; k++) impactDone[k] = false; seenAttack = 0; CurrentHit = 0; comboTime = 0f;
                return;
            }
            if (Sequence && Sequence.TickFinal()) return;
            ComboFinished?.Invoke(); Finish();
        }

        void Impact(int i)
        {
            impactDone[i] = true; struck.Clear(); swing++;
            int landed = Sequence && Sequence.isActiveAndEnabled && i == 2 ? 0 : loopIndex > 0 ? 1 : ApplyHit(i);
            Vector3 c = transform.position + Vector3.up * .9f + transform.forward * HitForward;
            HitImpact?.Invoke(i + 1, Target != null && Target.DamageRoot ? Vector3.Lerp(c, Target.DamageRoot.position + Vector3.up * .9f, .5f) : c, transform.forward, landed);
        }

        public void FinalStrike() { if (State == Phase.Thunder) { ThunderSlamNow(); return; } if (State != Phase.Combo || finalDamageDone) return; finalDamageDone = true; struck.Clear(); swing++; ApplyHit(2); }
        int ApplyHit(int i)
        {
            Vector3 c = transform.position + Vector3.up * .9f + transform.forward * HitForward;
            int n = Physics.OverlapSphereNonAlloc(c, HitRadius, overlap, ContactMask, QueryTriggerInteraction.Collide);
            if (n == overlap.Length) { overlap = Physics.OverlapSphere(c, HitRadius, ContactMask, QueryTriggerInteraction.Collide); n = overlap.Length; }
            int landed = 0;
            float amount = Damage != null && i < Damage.Length ? Damage[i] : 20f;
            for (int k = 0; k < n; k++)
            {
                var d = Receiver(overlap[k]);
                if (d == null || struck.Contains(d) || Occluded(overlap[k].ClosestPoint(c), d.DamageRoot)) continue;
                if (Sequence) { if (i == 2) Sequence.ReleaseVictims(); else Sequence.Hold(d.DamageRoot); }
                struck.Add(d);   // one blow = one hit per receiver
                if (d.TakeDamage(new DamageRequest(gameObject, swing, "SwordFlash.Cut" + (i + 1), amount, overlap[k].ClosestPoint(c), i == 2)).Applied) { landed++; HitsLanded++; }
            }
            // the reached enemy is always considered (its collider may sit just outside the sphere after the lunge)
            if (Target != null && Target.IsAlive && !struck.Contains(Target) && Target.DamageRoot &&
                Vector3.Distance(Target.DamageRoot.position, transform.position) <= HitRadius + HitForward + .6f &&
                !Occluded(Target.DamageRoot.position + Vector3.up * .9f, Target.DamageRoot))
            {
                if (Sequence) { if (i == 2) Sequence.ReleaseVictims(); else Sequence.Hold(Target.DamageRoot); }
                struck.Add(Target);
                if (Target.TakeDamage(new DamageRequest(gameObject, swing, "SwordFlash.Cut" + (i + 1), amount, Target.DamageRoot.position + Vector3.up * .9f, i == 2)).Applied) { landed++; HitsLanded++; }
            }
            return landed;
        }

        readonly RaycastHit[] los = new RaycastHit[12];
        // a solid that is neither the player nor the receiver between the chest and the hit point blocks the blow
        bool Occluded(Vector3 to, Transform receiver)
        {
            Vector3 from = transform.position + Vector3.up * .9f, d = to - from; float len = d.magnitude;
            if (len < 1e-3f) return false;
            int n = Physics.RaycastNonAlloc(from, d / len, los, len, ContactMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = los[i].collider ? los[i].collider.transform : null;
                if (!t || t.IsChildOf(transform) || t.IsChildOf(receiver) || (Invocation.Weapon && t.IsChildOf(Invocation.Weapon.transform))) continue;
                return true;
            }
            return false;
        }

        void Face(Vector3 point, float degPerSec)
        {
            Vector3 d = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
            if (d.sqrMagnitude < 1e-4f) return;
            var q = Quaternion.LookRotation(d.normalized, Vector3.up);
            transform.rotation = degPerSec <= 0f ? q : Quaternion.RotateTowards(transform.rotation, q, degPerSec * Time.deltaTime);
        }

        // ------------------------------------------------------------------ Juicio del Trueno (03-12-2026)
        // Reference 'efectos' 24.2-29.3 s. C with an enemy visible within ThunderRange:
        //  0 juggle - the player streaks next to it and launches it with the first blow of the existing combo (external
        //             mode + ExternalNoMotion: this ability places the body). The enemy stays electrocuted and is held in
        //             the air (EnemyElectrocution.Suspend, flight pose). Every following blow is a blink to another point
        //             around it (same combo clips, body tilted toward the target, hovering with it); the combo restarts
        //             after its third blow until ThunderAirCuts are done.
        //  1 dive   - a hidden streak through the enemy to a point above it, then the existing ground slam
        //             (SwordFlashSequence final clip) carries the player down while the enemy falls.
        //  2 storm  - the slam electrocutes everything within ThunderRadius under a storm orb: two electric ticks.
        //  3 final  - the explosion releases the CC; short recovery, control back.
        // Each blow deals damage once per receiver. All values are provisional (SwordFlashSettings).
        public event Action<Vector3> ThunderStarted;                    // centre (ground under the target), before the first blink
        public event Action<Vector3, Vector3, bool> ThunderBlink;       // from chest, to chest, pass (hidden streak through the enemy)
        public event Action<int, Vector3, Vector3, int> ThunderStrike;  // blow (0 = launcher, ThunderAirCuts + 1 = pass), point, direction, receivers hit
        public event Action<Vector3> ThunderLaunched;                   // enemy chest when it is launched
        public event Action<Vector3, Vector3> ThunderDive;              // dive start, landing (roots)
        public event Action<Vector3, int> ThunderSlam;                  // centre, receivers hit: the storm forms above it
        public event Action<int, int> ThunderTick;                      // tick 1..2, receivers hit
        public event Action<Vector3, int> ThunderImpact;                // centre, receivers hit: final explosion
        public event Action ThunderEnded;

        public int ThunderStage { get; private set; }                   // 0 juggle, 1 dive, 2 storm, 3 final
        public float ThunderTime { get; private set; }
        public Vector3 ThunderCenter { get; private set; }
        public Vector3 ThunderOrb => ThunderCenter + Vector3.up * (Settings ? Settings.ThunderOrbHeight : 5f);
        public float ThunderRadius => Settings ? Settings.ThunderRadius : 4f;
        public float ThunderCageDuration => Settings ? Settings.ThunderCage : 1f;
        public IReadOnlyList<Transform> ThunderVictims => thVictimRoots;
        public int ThunderImpacts { get; private set; }
        public int ThunderBlow { get; private set; }                    // current blow of this C (0 = launcher)
        public int ThunderPassBlow => Settings ? Mathf.Max(1, Settings.ThunderAirCuts) + 1 : 2;
        public int ThunderBlinks { get; private set; }
        public int ThunderStrikes { get; private set; }
        public bool ThunderBodyHidden => thHidden.Count > 0;
        public float ThunderJuggleHeight { get; private set; }          // target height above where it was launched
        public float ThunderMaxJuggleHeight { get; private set; }
        public Transform ThunderTarget => thTarget;
        public Vector3 ThunderTargetChest => thTarget ? thTarget.position + Vector3.up * .9f : thLastChest;
        public Vector3 ThunderChest => transform.position + transform.rotation * (Vector3.up * .95f);

        readonly List<Transform> thVictimRoots = new List<Transform>();
        readonly List<EnemyElectrocution> thHeld = new List<EnemyElectrocution>();
        readonly List<Renderer> thHidden = new List<Renderer>();
        static readonly float[] AirTries = { 0f, 50f, -50f, 100f, -100f, 180f };
        Transform thTarget, thCamProxy, thCamWas;
        EnemyElectrocution thElec;
        Vector3 thStartPos, thLastChest, thAnchor, thOffset, thOffsetGoal, thHeroOffset, thDiveFrom, thLanding, thCamVel;
        int thTicks, thAttackSeen;
        bool thActive, thBodyOff, thLocoWas, thLocoPending, thBlowHit, thLaunched, thAirborne, thSlamDone, thImpactDone, thDiveSeq;
        float thShowAt, thStageAt, thLaunchT, thPassAt, thCamApplied, thCamLift, thCamPitch; bool thCamReleasing;

        static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);
        float ImpactAt(int i) => ImpactTimes != null && i >= 0 && i < ImpactTimes.Length ? ImpactTimes[i] : .2f;
        bool Juggling => thLaunched && thElec && thElec.Active && thElec.Owner == (UnityEngine.Object)this && thElec.Suspended;

        bool TryStartThunder()
        {
            var target = NearestInRadius(Settings.ThunderRange, true);
            if (target == null) return false;
            if (ComboFadingOut) Combo.CancelForAbility();
            if (Combo.IsAttacking) return false;   // BeginExternal would refuse: the press stays buffered
            if(!LegendsAscend.Progression.HeroResources.Ren(this,9))return false;
            bool locoWas = Locomotion.enabled;
            // the existing combo plays the blows; this ability places the body (no lunge, no gravity while in the air)
            if (!Combo.BeginExternal(Settings.ThunderLaunchSpeed, Settings.BlendIn, Settings.BlendOut, 1f)) return false;
            Combo.ExternalNoMotion = true;
            Activations++; State = Phase.Thunder; Target = target; thActive = true;
            ThunderTime = 0f; ThunderStage = 0; ThunderBlow = 0; ThunderBlinks = 0; ThunderStrikes = 0;
            ThunderJuggleHeight = 0f; ThunderMaxJuggleHeight = 0f;
            thTicks = 0; thAttackSeen = 1; thBlowHit = false; thPassAt = -1f;
            thLaunched = thAirborne = thSlamDone = thImpactDone = thDiveSeq = false; thTuck = 0f;
            thVictimRoots.Clear();
            thTarget = target.DamageRoot; thElec = thTarget.GetComponent<EnemyElectrocution>();
            thAnchor = thTarget.position; thOffset = thOffsetGoal = Vector3.zero; thLastChest = ThunderTargetChest;
            ThunderCenter = GroundUnder(thTarget.position);
            thStartPos = transform.position; thLocoWas = locoWas; thLocoPending = false;   // on here (CanStart; a fading combo handed it back on cancel)
            if (ThrowAbility) { throwWasOn = ThrowAbility.enabled; ThrowAbility.enabled = false; }
            Invocation.ExternalLock = true;
            Locomotion.ExternalMoveInput = Vector2.zero; moveLocked = true;
            if (Sequence) Sequence.StartSequence();
            Body.enabled = false; thBodyOff = true;   // the body is placed by C until the slam lands
            HoldArea(thTarget.position);
            if (OrbitCamera && OrbitCamera.followTarget == transform)
            {   // the camera frames the fight through a smoothed focus point (restored in EndThunder)
                if (!thCamProxy) thCamProxy = new GameObject("C camera focus") { hideFlags = HideFlags.HideInHierarchy }.transform;
                thCamProxy.position = transform.position; thCamVel = Vector3.zero;
                thCamWas = transform; OrbitCamera.followTarget = thCamProxy;
            }
            LegendsAscend.World.LightFlashService.Flash(gameObject.scene, ThunderCenter + Vector3.up, new Color(.36f, .68f, 1), 32, 10, .26f);
            ThunderStarted?.Invoke(ThunderCenter);
            // arrival: a streak to the floor next to the target, on the side the player came from
            Vector3 back = Flat(transform.position - thTarget.position);
            if (back.sqrMagnitude < .04f) back = -Flat(transform.forward);
            Vector3 arrive = FreeLanding(GroundUnder(thTarget.position + back.normalized * Settings.ThunderBlinkRadius), thStartPos);
            Blink(arrive, false);
            Face(thLastChest, 0f);
            return true;
        }

        bool FreeAt(Vector3 p)
        {
            float r = Body.radius, h = Mathf.Max(r * 2f, Body.height);
            Vector3 a = p + Vector3.up * (r + .3f), b = p + Vector3.up * Mathf.Max(r + .3f, h - r);
            int n = Physics.OverlapCapsuleNonAlloc(a, b, r, overlap, ContactMask, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < n; k++)
            {
                var t = overlap[k] ? overlap[k].transform : null;
                if (!t || t.IsChildOf(transform) || (Invocation.Weapon && t.IsChildOf(Invocation.Weapon.transform))) continue;
                return false;
            }
            return true;
        }

        // the capsule must fit where the player reappears (walls, rocks, the enemy itself): pull back toward the start
        Vector3 FreeLanding(Vector3 wanted, Vector3 start)
        {
            for (int i = 0; i <= 10; i++) { Vector3 p = Vector3.Lerp(wanted, start, i / 10f); if (FreeAt(p)) return p; }
            return start;
        }

        Vector3 GroundUnder(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 2f, Vector3.down, los, 8f, ContactMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; Vector3 hit = new Vector3(p.x, transform.position.y, p.z);
            for (int i = 0; i < n; i++)
            {
                var c = los[i].collider; if (!c || c.transform.IsChildOf(transform) || c.GetComponentInParent<IDamageable>() != null) continue;
                if (los[i].distance < best) { best = los[i].distance; hit = los[i].point; }
            }
            return hit;
        }

        // the body leaves as a streak (presentation copies the pose first) and reappears at root after ThunderBlinkTravel
        void Blink(Vector3 root, bool pass)
        {
            Vector3 from = ThunderChest;
            ThunderBlinks++;
            ThunderBlink?.Invoke(from, root + Vector3.up * .95f, pass);
            HideBody(true);
            transform.position = root;
            thShowAt = ThunderTime + Settings.ThunderBlinkTravel;
        }

        // airborne: the chest hovers at heroChest, the body tilted toward the target (at most tilt degrees)
        void PlaceHero(Vector3 heroChest, float tilt, bool snap)
        {
            Vector3 to = thLastChest - heroChest, flat = Flat(to);
            if (flat.sqrMagnitude > 1e-4f)
            {
                float pitch = Mathf.Clamp(-Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg, -tilt, tilt);
                var q = Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f);
                transform.rotation = snap ? q : Quaternion.RotateTowards(transform.rotation, q, 1080f * Time.deltaTime);
            }
            transform.position = heroChest - transform.rotation * (Vector3.up * .95f);
        }

        // after the combo's Update this frame (CurrentAttack / AttackTime are current)
        void TickThunderLate(float dt)
        {
            ThunderTime += dt;
            if (ThunderTime > 9f) { Abort(); return; }   // safety: never stay locked in C
            if (ThunderStage <= 1 && !Invocation.IsEquipped) { Abort(); return; }   // sword lost: C ends, no more blows (Codex 03-12)
            bool alive = Target != null && Target.IsAlive && thTarget && thTarget.gameObject.activeInHierarchy;
            if (alive) thLastChest = ThunderTargetChest;
            switch (ThunderStage)
            {
                case 0: TickJuggle(dt, alive); break;
                case 1: TickDive(); break;
                case 2: TickStorm(); break;
                default:
                    if (ThunderTime - thStageAt >= Settings.ThunderRecover) { ComboFinished?.Invoke(); Finish(); return; }
                    break;
            }
            if (State != Phase.Thunder) return;
            if (thHidden.Count > 0 && ThunderTime >= thShowAt) HideBody(false);
            // the slam overlay gave the locomotion back disabled (it was off under it): on the floor again, hand it back
            if (thLocoPending && thSlamDone && !(Sequence && Sequence.Finishing)) RestoreThunderLocomotion();
            if (thBodyOff && Locomotion.enabled) Locomotion.enabled = false;
            TickAirPose(dt);
            TickThunderCamera(dt);
        }

        void TickJuggle(float dt, bool alive)
        {
            int atk = Combo.IsExternal ? Combo.CurrentAttack : 0;
            // Codex 03-12: the combo stopped on its own (disabled, sword lost) -> C ends; it never stops itself mid-juggle
            if (atk == 0 && thPassAt < 0f) { Abort(); return; }
            if (!alive) { if (thPassAt < 0f) thPassAt = ThunderTime; }   // target gone: straight to the dive (the slam still storms the area)
            else if (atk != thAttackSeen && thPassAt < 0f)
            {   // the combo chained: a new appearance. A long frame may have chained past an impact: resolve it first, in order
                if (!thBlowHit) ResolveBlow();
                for (int a = thAttackSeen + 1; a < atk && thPassAt < 0f; a++) { NextBlow(a); ResolveBlow(); }
                if (thPassAt < 0f) NextBlow(atk);
            }
            MoveJuggled(dt, alive);
            if (thAirborne) PlaceHero(thLastChest + thHeroOffset, Settings.ThunderAirTilt, false);   // hovers with the target
            else if (alive) Face(thLastChest, FaceTargetSpeed);
            if (thPassAt < 0f && atk > 0 && !thBlowHit && Combo.AttackTime >= ImpactAt(atk - 1)) ResolveBlow();
            // after its third blow the combo starts again (no idle in between) until every air cut is done
            if (thPassAt < 0f && atk == 3 && thBlowHit && ThunderBlow < ThunderPassBlow - 1 && Combo.AttackTime >= ImpactAt(2) + .06f)
            {
                Combo.AbortExternal(); Locomotion.enabled = false;   // the abort hands it back; the body is still placed by C
                if (Combo.BeginExternal(Settings.ThunderAirSpeed, Settings.BlendIn, Settings.BlendOut, 1f)) { Combo.ExternalNoMotion = true; NextBlow(1); }
                else { thLocoPending = true; thPassAt = ThunderTime; }
            }
            if (thPassAt >= 0f && ThunderTime >= thPassAt) StartDive(alive);
        }

        // the impact of the current blow (once): damage, the launch on the first one, the pass after the last one
        void ResolveBlow()
        {
            thBlowHit = true; Strike(ThunderBlow);
            if (ThunderBlow == 0) Launch();
            if (ThunderBlow >= ThunderPassBlow - 1) thPassAt = ThunderTime + Settings.ThunderPassDelay;
        }

        void NextBlow(int atk)
        {
            thAttackSeen = atk; ThunderBlow++; thBlowHit = false;
            Combo.ExternalSpeed = Settings.ThunderAirSpeed;
            AirBlink(ThunderBlow);
        }

        // a free point around the target: camera-relative angle (readable on screen), capsule free, no wall in between
        void AirBlink(int blow)
        {
            float[] angs = Settings.ThunderCutAngles, hs = Settings.ThunderCutHeights;
            int k = Mathf.Max(0, blow - 1);
            float ang = angs != null && angs.Length > 0 ? angs[k % angs.Length] : 45f * blow;
            float h = hs != null && hs.Length > 0 ? hs[k % hs.Length] : .4f;
            Transform cam = OrbitCamera ? OrbitCamera.transform : (Camera.main ? Camera.main.transform : null);
            Vector3 right = Flat(cam ? cam.right : transform.right), fwd = Flat(cam ? cam.forward : transform.forward);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            right.Normalize(); fwd.Normalize();
            Vector3 chest = thLastChest;
            for (int t = 0; t < AirTries.Length; t++)
            {
                float a = (ang + AirTries[t]) * Mathf.Deg2Rad;
                Vector3 heroChest = chest + (right * Mathf.Cos(a) + fwd * Mathf.Sin(a)) * Settings.ThunderBlinkRadius + Vector3.up * h;
                float floor = GroundUnder(heroChest).y + .95f;   // never below the floor
                if (heroChest.y < floor) heroChest.y = floor;
                if (!FreeAt(heroChest - Vector3.up * .95f) || (thTarget && OccludedFrom(chest, heroChest, thTarget))) continue;
                thHeroOffset = heroChest - chest; thAirborne = true;
                Blink(heroChest - Vector3.up * .95f, false);
                PlaceHero(heroChest, Settings.ThunderAirTilt, true);
                return;
            }
            // walls all around: this blow is struck from where the player already is
        }

        // Adapts the ground combo clips to the air (presentation only, after the animation pass): while hovering, the
        // legs tuck (thigh forward, knee bent, the other leg less), blended in on the first air blink and out during the
        // dive. Root motion stays off; nothing here touches physics.
        Transform thLegL, thLegR, thKneeL, thKneeR; bool thLegsLooked; float thTuck;
        void TickAirPose(float dt)
        {
            thTuck = Mathf.MoveTowards(thTuck, ThunderStage == 0 && thAirborne ? 1f : 0f, dt / .12f);
            if (thTuck <= 0f || !Settings) return;
            if (!thLegsLooked)
            {
                thLegsLooked = true;
                var a = Combo.Animator;
                if (a && a.isHuman)
                {
                    thLegL = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg); thKneeL = a.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                    thLegR = a.GetBoneTransform(HumanBodyBones.RightUpperLeg); thKneeR = a.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                }
            }
            float w = Mathf.SmoothStep(0f, 1f, thTuck), o = Settings.ThunderTuckOther;
            Vector3 axis = transform.right;
            Bend(thLegL, axis, -Settings.ThunderTuckThigh * w); Bend(thKneeL, axis, Settings.ThunderTuckKnee * w);
            Bend(thLegR, axis, -Settings.ThunderTuckThigh * o * w); Bend(thKneeR, axis, Settings.ThunderTuckKnee * o * w);
        }
        static void Bend(Transform bone, Vector3 axis, float deg) { if (bone) bone.rotation = Quaternion.AngleAxis(deg, axis) * bone.rotation; }

        // the launched target: rises with an ease-out, then hovers; every air blow pushes it a little (bounded)
        void MoveJuggled(float dt, bool alive)
        {
            if (!alive || !Juggling) return;
            thLaunchT += dt;
            float k = Mathf.Clamp01(thLaunchT / Settings.ThunderLaunchTime);
            float lift = Settings.ThunderLaunchHeight * (1f - (1f - k) * (1f - k) * (1f - k));
            float bob = k >= 1f ? Mathf.Sin((thLaunchT - Settings.ThunderLaunchTime) * 4f) * .06f : 0f;
            thOffset = Vector3.Lerp(thOffset, thOffsetGoal, 1f - Mathf.Exp(-dt * 3f / Mathf.Max(.02f, Settings.ThunderNudgeTime)));
            Vector3 want = thAnchor + Vector3.up * (lift + bob) + thOffset;
            var body = thElec.Body;
            if (body && body.enabled) body.Move(want - thTarget.position);   // same CharacterController: walls / ceilings stop it
            else thTarget.position = want;
            // it turns to face the player, so the flight pose falls away from each blow
            Vector3 f = Flat(transform.position - thTarget.position);
            if (f.sqrMagnitude > 1e-3f) thTarget.rotation = Quaternion.RotateTowards(thTarget.rotation, Quaternion.LookRotation(f.normalized, Vector3.up), 720f * dt);
            ThunderJuggleHeight = thTarget.position.y - thAnchor.y;
            ThunderMaxJuggleHeight = Mathf.Max(ThunderMaxJuggleHeight, ThunderJuggleHeight);
            thLastChest = ThunderTargetChest;
        }

        void Launch()
        {
            // a receiver C cannot hold (no CC component, or held by another source): the blows go on around it, unlifted
            if (!(thElec && thElec.Active && thElec.Owner == (UnityEngine.Object)this)) return;
            thLaunched = true; thLaunchT = 0f; thAnchor = thTarget.position; thOffset = thOffsetGoal = Vector3.zero;
            thElec.Suspend(true);
            ThunderLaunched?.Invoke(thLastChest);
        }

        // one blow: the target plus anything right in front of the blade
        void Strike(int blow)
        {
            ThunderStrikes++;
            Vector3 me = ThunderChest, chest = thLastChest, dir = chest - me;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : transform.forward;
            float[] dmg = Settings.ThunderCutDamage;
            float amount = dmg != null && dmg.Length > 0 ? dmg[Mathf.Min(blow, dmg.Length - 1)] : 4f;
            string kind = "SwordFlash.ThunderCut" + (blow + 1);
            Vector3 c = Vector3.Lerp(me, chest, .6f);
            struck.Clear(); swing++;
            int landed = 0;
            if (Target != null && Target.IsAlive && thTarget && !OccludedFrom(me, chest, thTarget))
            {
                struck.Add(Target);
                if (Target.TakeDamage(new DamageRequest(gameObject, swing, kind, amount, chest, false)).Applied) { landed++; HitsLanded++; }
            }
            int n = Physics.OverlapSphereNonAlloc(c, HitRadius * .75f, overlap, ContactMask, QueryTriggerInteraction.Collide);
            for (int k = 0; k < n; k++)
            {
                var d = Receiver(overlap[k]); if (d == null || struck.Contains(d)) continue;
                Vector3 p = overlap[k].ClosestPoint(c);
                if (OccludedFrom(me, p, d.DamageRoot)) continue;
                struck.Add(d);
                if (d.TakeDamage(new DamageRequest(gameObject, swing, kind, amount, p, false)).Applied) { landed++; HitsLanded++; }
            }
            if (Juggling)
            {
                Vector3 push = Flat(dir);
                thOffsetGoal += (push.sqrMagnitude > 1e-4f ? push.normalized : Vector3.zero) * Settings.ThunderNudge + Vector3.up * Settings.ThunderPop;
                Vector3 hz = Flat(thOffsetGoal); if (hz.magnitude > 1.6f) hz = hz.normalized * 1.6f;   // never drifts far from where it was launched
                thOffsetGoal = hz + Vector3.up * Mathf.Min(thOffsetGoal.y, 1.2f);
                thElec.AirJolt();
            }
            ThunderStrike?.Invoke(blow, c, dir, landed);
        }

        // pass-through blow, then the slam from above while the target falls with the player
        void StartDive(bool alive)
        {
            ThunderStage = 1; thStageAt = ThunderTime; thPassAt = -1f;
            Vector3 chest = thLastChest, through = Flat(chest - ThunderChest);
            if (through.sqrMagnitude < 1e-3f) through = Flat(transform.forward);
            through = through.sqrMagnitude > 1e-4f ? through.normalized : Vector3.forward;
            if (Combo.IsExternal) Combo.AbortExternal();
            Locomotion.enabled = false; thLocoPending = true;   // the abort hands it back; the body is still placed by C
            Vector3 top = chest + through * .8f + Vector3.up * Settings.ThunderDiveHeight - Vector3.up * .95f;
            if (!FreeAt(top)) top = transform.position;   // low ceiling: dive from where the player is
            Blink(top, true);
            transform.rotation = Quaternion.LookRotation(-through, Vector3.up);
            if (alive) Strike(ThunderPassBlow);
            ThunderBlow = ThunderPassBlow;
            if (Juggling) thElec.Suspend(false);   // EnemyElectrocution drops it fast and keeps the flight pose to the floor
            ThunderCenter = GroundUnder(alive && thTarget ? thTarget.position : chest);
            thLanding = FreeLanding(GroundUnder(ThunderCenter + through * Settings.ThunderSlamOffset), thStartPos);
            thDiveFrom = transform.position;
            thDiveSeq = Sequence && Sequence.isActiveAndEnabled && Sequence.TickFinal();
            ThunderDive?.Invoke(thDiveFrom, thLanding);
        }

        void TickDive()
        {
            float f = thDiveSeq && Sequence && Sequence.Finishing && Sequence.Settings.FinalImpact > Sequence.Settings.FinalStart
                ? (Sequence.FinalTime - Sequence.Settings.FinalStart) / (Sequence.Settings.FinalImpact - Sequence.Settings.FinalStart)
                : (ThunderTime - thStageAt) / .25f;
            f = Mathf.Clamp01(f);
            float g = Mathf.Clamp01((f - .3f) / .7f); g *= g;   // hovers while the slam winds up, then plunges
            transform.position = Vector3.Lerp(thDiveFrom, thLanding, g);
            Face(ThunderCenter, FaceTargetSpeed);
            if (f >= 1f) ThunderSlamNow();   // the slam clip reports its impact itself (FinalStrike); this is the fallback
        }

        void ThunderSlamNow()
        {
            if (thSlamDone || State != Phase.Thunder) return;
            thSlamDone = true; ThunderStage = 2; thStageAt = ThunderTime;
            transform.position = thLanding; Face(ThunderCenter, 0f);
            if (thBodyOff) { Body.enabled = true; thBodyOff = false; }
            HideBody(false);
            int landed = ApplyArea(Settings.ThunderSlamDamage, "SwordFlash.ThunderSlam", false);
            if (!Settings.ThunderAreaHold) ReleaseHeld();   // 03-12: no CC under the storm, the target is let go on the slam
            HoldArea(ThunderCenter);   // victims for the presentation (and the CC when ThunderAreaHold)
            ThunderSlam?.Invoke(ThunderCenter, landed);
        }

        void TickStorm()
        {
            float cage = (ThunderTime - thStageAt) / Mathf.Max(.05f, Settings.ThunderCage);
            HoldArea(ThunderCenter);   // enemies that walk in are caught too
            if (thTicks == 0 && cage >= Settings.ThunderTicks.x) { thTicks = 1; ThunderTick?.Invoke(1, ApplyArea(Settings.ThunderTickDamage, "SwordFlash.Thunder1", false)); }
            if (thTicks == 1 && cage >= Settings.ThunderTicks.y) { thTicks = 2; ThunderTick?.Invoke(2, ApplyArea(Settings.ThunderTickDamage, "SwordFlash.Thunder2", false)); }
            if (cage >= 1f) ThunderImpactNow();
        }

        void ThunderImpactNow()
        {
            if (thImpactDone || State != Phase.Thunder) return;
            thImpactDone = true; ThunderImpacts++;
            ReleaseHeld();   // released first: the final blow plays the receivers' own hit reaction
            int landed = ApplyArea(Settings.ThunderFinalDamage, "SwordFlash.Thunder3", true);
            ThunderStage = 3; thStageAt = ThunderTime;
            ThunderImpact?.Invoke(ThunderCenter, landed);
        }

        // every live receiver inside ThunderRadius of the centre, with a free line from the storm above it
        int ApplyArea(float amount, string kind, bool final)
        {
            struck.Clear(); swing++;
            float r = ThunderRadius + (final ? .5f : 0f);
            Vector3 c = ThunderCenter + Vector3.up * .9f, from = ThunderCenter + Vector3.up * 2.5f;
            int n = Physics.OverlapSphereNonAlloc(c, r, overlap, ContactMask, QueryTriggerInteraction.Collide);
            if (n == overlap.Length) { overlap = Physics.OverlapSphere(c, r, ContactMask, QueryTriggerInteraction.Collide); n = overlap.Length; }
            int landed = 0;
            for (int k = 0; k < n; k++)
            {
                var d = Receiver(overlap[k]);
                if (d == null || struck.Contains(d)) continue;
                Vector3 p = overlap[k].ClosestPoint(c);
                if (OccludedFrom(from, p, d.DamageRoot)) continue;
                struck.Add(d);
                if (d.TakeDamage(new DamageRequest(gameObject, swing, kind, amount, p, final)).Applied) { landed++; HitsLanded++; }
            }
            return landed;
        }

        bool OccludedFrom(Vector3 from, Vector3 to, Transform receiver)
        {
            Vector3 d = to - from; float len = d.magnitude; if (len < 1e-3f) return false;
            int n = Physics.RaycastNonAlloc(from, d / len, los, len, ContactMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = los[i].collider ? los[i].collider.transform : null;
                if (!t || t.IsChildOf(transform) || t.IsChildOf(receiver) || (Invocation.Weapon && t.IsChildOf(Invocation.Weapon.transform))) continue;
                if (t.GetComponentInParent<IDamageable>() != null) continue;   // other enemies do not shield each other
                return true;
            }
            return false;
        }

        // electrocution owned by C itself (not the slam overlay, whose impact releases its own victims)
        void HoldArea(Vector3 center)
        {
            Vector3 c = center + Vector3.up * .9f;
            int n = Physics.OverlapSphereNonAlloc(c, ThunderRadius, overlap, ContactMask, QueryTriggerInteraction.Collide);
            if (n == overlap.Length) { overlap = Physics.OverlapSphere(c, ThunderRadius, ContactMask, QueryTriggerInteraction.Collide); n = overlap.Length; }
            for (int k = 0; k < n; k++)
            {
                var d = Receiver(overlap[k]); if (d == null || !d.IsAlive) continue;
                var cc = d.DamageRoot.GetComponent<EnemyElectrocution>();
                bool hold = Settings.ThunderAreaHold || (d.DamageRoot == thTarget && ThunderStage < 2);   // 03-12: only the juggled target, until the slam
                if (hold && cc && !thHeld.Contains(cc) && cc.Begin(this, transform)) { thHeld.Add(cc); cc.Quiet = !Settings.ThunderShowCC; }
                if (!thVictimRoots.Contains(d.DamageRoot)) thVictimRoots.Add(d.DamageRoot);
            }
            for (int k = thVictimRoots.Count - 1; k >= 0; k--) if (!thVictimRoots[k] || !thVictimRoots[k].gameObject.activeInHierarchy) thVictimRoots.RemoveAt(k);
        }

        void ReleaseHeld()
        {
            foreach (var cc in thHeld) if (cc) { cc.Suspend(false); cc.End(this); }
            thHeld.Clear(); thVictimRoots.Clear();
        }

        void HideBody(bool hide)
        {
            if (hide)
            {
                if (thHidden.Count > 0) return;
                foreach (var r in GetComponentsInChildren<Renderer>(false))   // body + sword; particles/lines/trails stay
                    if (r.enabled && !(r is ParticleSystemRenderer) && !(r is LineRenderer) && !(r is TrailRenderer)) { r.enabled = false; thHidden.Add(r); }
            }
            else { foreach (var r in thHidden) if (r) r.enabled = true; thHidden.Clear(); }
        }

        // the camera focus: between the player and the juggled target, then the storm, then back to the player
        void TickThunderCamera(float dt)
        {
            if (!OrbitCamera || !Settings) return;
            thCamReleasing = false;
            if (thCamProxy && OrbitCamera.followTarget == thCamProxy)
            {
                // QA C03 Run01: the player hovering above the target left the top of the frame -> focus between the chests
                Vector3 goal = ThunderStage == 0 ? (thTarget ? Vector3.Lerp(transform.position, thTarget.position, .5f) + Vector3.up * .35f : transform.position)
                             : ThunderStage == 1 ? Vector3.Lerp(transform.position, ThunderCenter, .5f) + Vector3.up * .3f
                             : ThunderStage == 2 ? Vector3.Lerp(transform.position, ThunderCenter, .6f)
                             : transform.position;
                float smooth = ThunderStage == 3 ? Settings.ThunderCameraSmooth * 1.6f : Settings.ThunderCameraSmooth;
                thCamProxy.position = Vector3.SmoothDamp(thCamProxy.position, goal, ref thCamVel, smooth, Mathf.Infinity, dt);
            }
            float want = ThunderStage == 0 ? Settings.ThunderCameraJuggle : ThunderStage == 1 ? Settings.ThunderCameraJuggle * 1.2f
                       : ThunderStage == 2 ? Settings.ThunderCameraPullback : 0f;
            float next = Mathf.MoveTowards(thCamApplied, want, dt * (ThunderStage == 3 ? 3.5f : 9f));
            OrbitCamera.extraDistance += next - thCamApplied; thCamApplied = next;
            // the storm sphere above the target stays in frame
            float lift = ThunderStage == 2 ? Mathf.Max(0f, Settings.ThunderOrbHeight - 2.2f) : 0f;   // Run02: the orb stayed above the frame
            float nextLift = Mathf.MoveTowards(thCamLift, lift, dt * (ThunderStage == 3 ? 4f : 7f));
            OrbitCamera.followOffset.y += nextLift - thCamLift; thCamLift = nextLift;
            // 03-12 (user: "the ability is well made but the camera does not show it"): high angle over the juggle and
            // the storm, as in the reference, so the blinks around the enemy and the dome read from above
            float pitchWant = ThunderStage == 0 ? Settings.ThunderCameraPitch : ThunderStage == 1 ? Settings.ThunderCameraPitch * .8f
                            : ThunderStage == 2 ? Settings.ThunderStormPitch : Settings.ThunderCameraPitch * .4f;
            float nextPitch = Mathf.MoveTowards(thCamPitch, pitchWant, dt * (ThunderStage == 3 ? 25f : 60f));
            OrbitCamera.PitchOffset += nextPitch - thCamPitch; thCamPitch = nextPitch;
        }

        // after the C the framing eases back instead of popping (instant when this component is disabled)
        void ReleaseThunderCamera(float dt, bool instant)
        {
            if (!OrbitCamera) { thCamApplied = thCamLift = thCamPitch = 0f; thCamReleasing = false; return; }
            float a = instant ? 0f : Mathf.MoveTowards(thCamApplied, 0f, dt * 7f);
            float l = instant ? 0f : Mathf.MoveTowards(thCamLift, 0f, dt * 4f);
            float p = instant ? 0f : Mathf.MoveTowards(thCamPitch, 0f, dt * 40f);
            OrbitCamera.extraDistance += a - thCamApplied; thCamApplied = a;
            OrbitCamera.followOffset.y += l - thCamLift; thCamLift = l;
            OrbitCamera.PitchOffset += p - thCamPitch; thCamPitch = p;
            thCamReleasing = a != 0f || l != 0f || p != 0f;
        }

        void RestoreThunderLocomotion()
        {
            thLocoPending = false;
            if (!thLocoWas || Locomotion.enabled || !Body.enabled) return;
            Locomotion.ResetAfterExternalAction(false);
            Locomotion.enabled = true;
        }

        // called from Finish: everything the thunder took is given back (also on abort)
        void EndThunder()
        {
            if (!thActive) return;
            thActive = false;
            if (Combo.IsExternal) { Combo.AbortExternal(); thLocoPending = true; }
            ReleaseHeld();
            if (thBodyOff) { Body.enabled = true; thBodyOff = false; thLocoPending = true; }
            Vector3 f = Flat(transform.forward);
            transform.rotation = Quaternion.LookRotation(f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward, Vector3.up);   // upright again
            HideBody(false);
            if (OrbitCamera)
            {
                if (thCamProxy && OrbitCamera.followTarget == thCamProxy) OrbitCamera.followTarget = thCamWas ? thCamWas : transform;
                ReleaseThunderCamera(0f, !isActiveAndEnabled);
            }
            thCamWas = null; thTarget = null; thElec = null; ThunderStage = 0;
            ThunderEnded?.Invoke();
        }

        // ------------------------------------------------------------------ common
        void RestoreLocomotion()
        {
            if (!settingsSaved) return;
            Locomotion.ExternalMoveInput = null;
            Locomotion.turnSpeed = savedTurn; Locomotion.BoostMultiplier = savedBoost;
            if (OrbitCamera && savedCamSharp >= 0f) { OrbitCamera.followSharpness = savedCamSharp; savedCamSharp = -1f; }
            Locomotion.enableWallRun = savedWallRun; Locomotion.enableWallVault = savedVault;
            settingsSaved = false;
        }

        void Finish()
        {
            if (lungeOff) { Combo.ApplyLunge = lungeWas; lungeOff = false; }
            EndThunder();
            // always give the movement back (RestoreLocomotion already ran at the contact, so it would not clear it)
            if (moveLocked) { Locomotion.ExternalMoveInput = null; moveLocked = false; }
            EndPhantom();
            if (Sequence) Sequence.Cancel();
            if (thLocoPending) RestoreThunderLocomotion();   // after the slam overlay restored its own (disabled) value
            RestoreLocomotion();
            if (ThrowAbility && throwWasOn) ThrowAbility.enabled = true;
            throwWasOn = false;
            if (Invocation) Invocation.ExternalLock = false;
            State = Phase.Ready; Target = null; dashTarget = null; CurrentHit = 0;
            CooldownRemaining = Cooldown;
        }

        /// <summary>Safety: everything back to normal (component disabled, sword lost...).</summary>
        internal void ExitForCombat()
        {
            cBufferedUntil = -1f;
            bool airborneStrike = thActive && thBodyOff;
            if (airborneStrike)
            {
                Vector3 forward = Flat(transform.forward);
                var upright = Quaternion.LookRotation(forward.sqrMagnitude > .001f ? forward : Vector3.forward);
                var at = LegendsAscend.Player.CharacterPlacement.ExitOnFloor(Body,transform.position,
                    thStartPos,upright,ContactMask,Invocation.Weapon.transform);
                transform.SetPositionAndRotation(at,upright);
            }
            Abort();
            if (airborneStrike && Body.enabled) Body.Move(Vector3.down * .06f);
            if (thCamReleasing) ReleaseThunderCamera(0f,true);
        }

        public void Abort()
        {
            if (State == Phase.Ready && !settingsSaved) return;
            bool dashing = State == Phase.Dashing || State == Phase.Easing;
            if (State == Phase.Combo && Combo && Combo.IsExternal) Combo.AbortExternal();
            Finish();
            if (dashing) DashEnded?.Invoke(false);
        }
    }
}
