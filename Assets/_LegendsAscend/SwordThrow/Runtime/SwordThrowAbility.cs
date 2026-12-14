using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Testing;
using LegendsAscend.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.SwordThrow
{
    // Ability Z. Tap with the sword in hand: throw THE SAME weapon (no copy). Tap again while it is anchored to an
    // enemy: shadow teleport (02-12-2026, TeleportInsteadOfDragon; off = the old dragon dash) + two-handed final
    // attack. Hold Z while it is away: recall without moving. Missed or invalid target: automatic return.
    // Root movement: CharacterController.Move for attack gravity; the dragon arc and the teleport set the position
    // directly with the capsule disabled (documented exception: hidden player, swept arc / capsule-checked arrival);
    // the existing locomotion is paused the same way SwordComboAttack does it and always given back.
    // Clips are layered over the Animator in LateUpdate (upper body for throw/recall, full body for the final
    // attack); the user's Animator Controller is never modified and Hips XZ never comes from the clips.
    // After SwordInvocationController (250), SwordComboAttack (260) and SwordArmPoser (10000): the overlay is the last
    // writer of the pose in LateUpdate.
    [DefaultExecutionOrder(10100)]
    [DisallowMultipleComponent]
    public sealed class SwordThrowAbility : MonoBehaviour
    {
        public enum ZState { Equipped, Throwing, InFlight, Anchored, Returning, Recalling, DragonDash, FinalAttack, Teleport }
        enum Press { None, Consumed, Pending }

        public SwordThrowSettings Settings;
        public Animator Animator;
        public CharacterController Body;
        public ProtagonistaTestLocomotion Locomotion;
        public SwordInvocationController Invocation;
        public SwordComboAttack Combo;
        public SwordArmPoser ArmPoser;
        public ProtagonistaOrbitCamera OrbitCamera;
        public Camera AimCamera;
        public DragonDashVisual Dragon;

        // ---- QA telemetry (read-only) ----
        public ZState State { get; private set; } = ZState.Equipped;
        public float CooldownRemaining { get; private set; }
        public int ThrowCount { get; private set; }
        public int AnchorCount { get; private set; }
        public int AutoReturnCount { get; private set; }
        public int BlockedCount { get; private set; }
        public int SurfaceStickCount { get; private set; }
        public int RecallCount { get; private set; }
        public int DashCount { get; private set; }
        public int FinalAttackCount { get; private set; }
        public int FinalHitCount { get; private set; }
        public int TargetLostCount { get; private set; }
        public int RestoreCount { get; private set; }
        public float LastDashDistance { get; private set; }
        public string LastHit => flight.LastHit;

        // ---- Presentation events (VFX/audio only; raised where the action already happens, never change rules) ----
        public event System.Action ThrowStarted;                              // throw animation begins (charge)
        public event System.Action<Vector3, Vector3> SwordReleased;           // position, direction (leaves the hand)
        public event System.Action<Vector3, Vector3, bool> SwordStuck;        // point, surface normal, true = enemy
        public event System.Action<Vector3> SwordAutoReturned;                // world position it vanished from
        public event System.Action<Vector3> SwordRecalled;                    // world position it vanished from (hold Z)
        public event System.Action<Vector3, Vector3> DragonDashStarted;       // start position, horizontal direction
        public event System.Action<Vector3, float> DragonDashEnded;           // arrival position, travelled metres
        public event System.Action<Vector3, Vector3> TeleportDeparted;        // from (feet), planned arrival (feet)
        public event System.Action<Vector3> TeleportArrived;                  // arrival (feet)
        public event System.Action FinalSwordGrabbed;                         // sword back in the hands (final attack)
        public event System.Action<Vector3, int> FinalImpact;                 // blow centre, receivers hit
        public event System.Action Aborted;                                   // RestoreAll interrupted a cycle
        public Transform SwordTransform => Invocation && Invocation.Weapon ? Invocation.Weapon.transform : null;
        public Transform GripTransform => Invocation && Invocation.Weapon ? Invocation.Weapon.GripSocket : null;
        public Vector3 SwordDirection => flight.Direction;
        /// <summary>Seconds of the final attack clip (0 outside FinalAttack); with Settings.GrabTime/ImpactTime/RecoveryStart.</summary>
        public float FinalAttackTime => State == ZState.FinalAttack ? ovTime : 0f;
        public bool PlayerHidden => hidden;
        public bool SwordAway => State == ZState.InFlight || State == ZState.Anchored || State == ZState.Returning;
        public IDamageable AnchoredTarget => flight.Target;
        public Vector3 SwordPosition => Invocation && Invocation.Weapon ? Invocation.Weapon.transform.position : Vector3.zero;
        public float OverlayWeight => ovActive ? ovWeight : 0f;

        readonly ThrownSwordFlight flight = new ThrownSwordFlight();
        // grown on saturation (rare) so the nearest hit / every receiver is never dropped
        Collider[] overlap = new Collider[24];
        RaycastHit[] aimHits = new RaycastHit[32];
        RaycastHit[] losHits = new RaycastHit[16];
        readonly RaycastHit[] groundHits = new RaycastHit[16];
        float hitStop;
        // ---- wall final attack: the wall is the floor ----
        bool wallMode, uprighting; Vector3 wallPoint, wallNormal; Quaternion uprightFrom, uprightTo; Vector3 uprightFromPos, uprightToPos; float uprightT;
        /// <summary>true while the final attack is performed on a wall (character rotated, wall = floor).</summary>
        public bool FinalOnWall => wallMode;
        public int SafePlacementFallbackCount { get; private set; }
        Vector3 wallSafeArrival;
        Quaternion wallSafeRotation;
        int PlacementMask
        {
            get
            {
                int mask = 0;
                for (int layer = 0; layer < 32; layer++)
                    if (!Physics.GetIgnoreLayerCollision(gameObject.layer, layer)) mask |= 1 << layer;
                return mask;
            }
        }
        /// <summary>Surface normal of the last final blow (world up on the ground, the wall normal on a wall).</summary>
        public Vector3 LastImpactNormal { get; private set; } = Vector3.up;
        readonly HashSet<IDamageable> struck = new HashSet<IDamageable>();
        InputAction zAction, move;
        Press press;
        float throwBuffer, waitBuffer;
        int bufferedFinisher = -1;
        float holdTime, stateTime, outTime, vertical, savedSharpness, dashTravel;
        bool comboWasOn, poserWasOn, poserOff;
        bool lockedLocomotion, hidden, grabbed, impactDone, pendingReattach, dashStuck;
        uint swingId;
        Health ownHealth;
        readonly List<Renderer> hiddenRenderers = new List<Renderer>();

        // ---- overlay ----
        Transform[] bones; bool[] upper; Transform hips;
        Vector3[] cachePos, writtenPos; Quaternion[] cacheRot, writtenRot; bool wrote;
        AnimationClip ovClip; float ovTime, ovSpeed = 1f, ovEnd = -1f, ovWeight, ovIn, ovOut; bool ovActive, ovUpper, ovFading;

        void Awake()
        {
            if (!Settings || !Animator || !Body || !Locomotion || !Invocation || !Invocation.Weapon || !Settings.ThrowClip || !Settings.FinalAttackClip)
            { Debug.LogError("SwordThrowAbility: incomplete references", this); enabled = false; return; }
            if (!AimCamera) AimCamera = Camera.main;
            ownHealth = GetComponent<Health>();
            Animator.applyRootMotion = false;
            zAction = new InputAction("Sword Throw Z", InputActionType.Button, Settings.Binding);
            move = new InputAction("Z Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            CollectBones();
            if (Dragon)
            {   // warm-up during load: Awake, flight graph and Animator init are paid here instead of on the first dash
                Dragon.gameObject.SetActive(true);
                Dragon.gameObject.SetActive(false);
            }
        }

        void OnEnable()
        {
            zAction?.Enable(); move?.Enable(); press = Press.None;
            throwBuffer = 0f; bufferedFinisher = -1;
            if (pendingReattach && Invocation && Invocation.IsEquipped && Invocation.Weapon) Invocation.Weapon.AttachToHand();
            pendingReattach = false;
        }

        void OnDisable()
        {
            zAction?.Disable(); move?.Disable();
            RestoreAll(false);
        }

        void OnDestroy() { zAction?.Dispose(); move?.Dispose(); }

        // ------------------------------------------------------------------ update
        void Update()
        {
            if (zAction == null) return;
            float dt = Time.deltaTime;
            UndoConstantBones();
            if (CooldownRemaining > 0f) CooldownRemaining = Mathf.Max(0f, CooldownRemaining - dt);
            if (State != ZState.Equipped)
            {
                stateTime += dt;
                bool lostSword = !Invocation.isActiveAndEnabled || (!Invocation.IsEquipped && State != ZState.Throwing);
                bool dead = ownHealth && !ownHealth.IsAlive;
                if (lostSword || dead || stateTime > Settings.StateTimeout) { RestoreAll(true); TickOverlay(dt); return; }
            }
            if (State == ZState.Equipped && !Invocation.IsEquipped && !Invocation.IsInvoking)
            {
                throwBuffer = 0f; bufferedFinisher = -1; press = Press.None;
            }
            else ReadInput(dt);
            switch (State)
            {
                case ZState.Throwing: TickThrowing(); break;
                case ZState.InFlight: TickFlight(dt); break;
                case ZState.Anchored: TickAnchored(dt); break;
                case ZState.Returning: if (stateTime >= Settings.AutoReturnDelay) { AutoReturnCount++; SwordAutoReturned?.Invoke(SwordPosition); ReturnToHand(); FinishCycle(); } break;
                case ZState.Recalling: if (stateTime >= Settings.RecallDuration) FinishCycle(); break;
                case ZState.DragonDash: TickDash(dt); break;
                case ZState.Teleport: TickTeleport(); break;
                case ZState.FinalAttack: TickFinal(dt); break;
            }
            TickOverlay(dt);
            TickSpin(dt);
        }

        // 360 deg camera roll on its OWN view axis from the take-off (barrel roll): the camera keeps its position and
        // keeps aiming at the dragon/player; only the horizon turns. Follows the flight progress from take-off to arrival.
        // A full turn ends at 0 deg, so there is no jump when it finishes.
        void TickSpin(float dt)
        {
            if (spinT < 0f || !OrbitCamera) return;
            spinT += dt;
            float k;
            // the turn follows the flight itself (arc progress): it lasts the whole journey at any distance
            // instead of finishing after a fixed time and leaving the rest of a long flight static
            if (State == ZState.DragonDash) { k = Mathf.Clamp01(arcS); spinTail = k; spinTailT = 0f; }
            // arrived on this very frame (EndDash ran before TickSpin): the turn is complete, no tail
            else if (arcS >= 1f && spinTail > 0.9f) k = 1f;
            else
            {
                // flight ended early (blocked, target lost): finish the remaining turn briefly, no jump
                spinTailT += dt;
                k = Mathf.Lerp(spinTail, 1f, Mathf.SmoothStep(0f, 1f, spinTailT / Mathf.Max(0.05f, Settings.DashCameraSpinFinishTime)));
            }
            OrbitCamera.RollOffset = Settings.DashCameraSpin * Mathf.SmoothStep(0f, 1f, k);
            if (k >= 1f) { OrbitCamera.RollOffset = 0f; spinT = -1f; }
        }

        // One press = one action. The press that throws is consumed; with the sword away a press becomes a tap
        // (release before HoldThreshold) or a hold (threshold reached while pressed), never both.
        float tapAfterTurn;
        const float TapAfterTurnBuffer = 0.8f;   // provisional: covers one Turn_180 (~0.7 s)

        void ReadInput(float dt)
        {
            if (zAction.WasPressedThisFrame())
            {
                if (State == ZState.Equipped && CanThrow) { BeginThrow(); press = Press.Consumed; }
                else if (State == ZState.Equipped)
                {
                    throwBuffer = Mathf.Max(0.01f, Settings.ThrowBufferTime);
                    bufferedFinisher = Combo && Combo.CurrentAttack == 3 && !Combo.IsExternal && !Combo.AllowsAbility
                        ? Combo.AttackCount : -1;
                    waitBuffer = 0f;
                    press = Press.Consumed;
                }
                else if (SwordAway) { press = Press.Pending; holdTime = 0f; }
                else press = Press.Consumed;
            }
            if (throwBuffer > 0f)
            {
                bool finisherReplaced = bufferedFinisher >= 0 &&
                    (!Combo || Combo.IsExternal || Combo.CurrentAttack != 3 || Combo.AttackCount != bufferedFinisher);
                if (State != ZState.Equipped || finisherReplaced) { throwBuffer = 0f; bufferedFinisher = -1; }
                else if (CanThrow) { throwBuffer = 0f; BeginThrow(); }
                // The swing can pause during hitstop. Keep this press until its recovery window opens.
                else if (bufferedFinisher < 0 || Combo.AllowsAbility)
                {
                    bufferedFinisher = -1;
                    if (!Invocation.IsInvoking || Invocation.IsEquipped) throwBuffer -= dt;
                    else if ((waitBuffer += dt) > 3f) throwBuffer = 0f;
                }
            }
            if (press == Press.Pending && zAction.IsPressed())
            {
                holdTime += dt;
                if (holdTime >= Settings.HoldThreshold) { press = Press.Consumed; if (SwordAway) BeginRecall(); }
            }
            if (zAction.WasReleasedThisFrame())
            {
                if (press == Press.Pending && State == ZState.Anchored && flight.HasAnchor && Locomotion.enabled)
                {
                    if (!Locomotion.IsTurning) { if (Settings.TeleportInsteadOfDragon) BeginTeleport(); else BeginDash(); }
                    else tapAfterTurn = TapAfterTurnBuffer;   // 02-12 (auditoría Codex): the tap waits for the 180° turn instead of being lost
                }
                press = Press.None;
            }
            if (tapAfterTurn > 0f)
            {
                tapAfterTurn -= dt;
                if (State != ZState.Anchored || !flight.HasAnchor || !Locomotion.enabled) tapAfterTurn = 0f;
                else if (!Locomotion.IsTurning) { tapAfterTurn = 0f; if (Settings.TeleportInsteadOfDragon) BeginTeleport(); else BeginDash(); }
            }
        }

        bool CanThrow => CooldownRemaining <= 0f && !Invocation.ExternalLock && Invocation.IsEquipped && Invocation.Weapon.IsHeld &&
                         !(Combo && !Combo.AllowsAbility) && !Locomotion.IsWallRunning && !Locomotion.IsVaulting &&
                         !Locomotion.IsRolling && !Locomotion.IsMantling;

        // ------------------------------------------------------------------ throw
        void BeginThrow()
        {
            if(!LegendsAscend.Progression.HeroResources.Ren(this,5))return;
            if (Combo && Combo.IsAttacking) Combo.CancelForAbility();   // late recovery of the combo: Z takes over now
            SetState(ZState.Throwing); ThrowCount++; swingId++;
            Invocation.ExternalLock = true;
            comboWasOn = Combo && Combo.enabled; if (comboWasOn) Combo.enabled = false;
            StartOverlay(Settings.ThrowClip, 0f, Settings.ThrowPlaybackSpeed, true, Settings.ThrowEndTime, Settings.BlendIn);
            ThrowStarted?.Invoke();
        }

        void TickThrowing()
        {
            if (!Locomotion.HasMoveInput) FaceHorizontal(AimDirection(Invocation.Weapon.transform.position), 900f);
            if (ovTime < Settings.ReleaseTime) return;
            var weapon = Invocation.Weapon;
            Vector3 origin = weapon.transform.position;
            weapon.Detach(null);                          // same instance leaves the hand: IsHeld=false
            flight.Launch(weapon.transform, transform, Settings, origin, AimDirection(origin));
            SetState(ZState.InFlight); outTime = 0f;
            LegendsAscend.World.LightFlashService.Flash(gameObject.scene, origin, new Color(.28f, .76f, 1), 4, 5, .18f);
            SwordReleased?.Invoke(origin, flight.Direction);
        }

        Vector3 AimDirection(Vector3 origin)
        {
            var cam = AimCamera ? AimCamera : Camera.main;
            if (!cam) return transform.forward;
            Ray ray = cam.ViewportPointToRay(LegendsAscend.Testing.ProtagonistaOrbitCamera.AimViewport(cam));
            float far = Settings.MaxDistance + Vector3.Distance(cam.transform.position, origin);
            Vector3 point = ray.GetPoint(far);
            int count = Physics.RaycastNonAlloc(ray, aimHits, far, Settings.HitMask, QueryTriggerInteraction.Ignore);
            if (count == aimHits.Length) { aimHits = Physics.RaycastAll(ray, far, Settings.HitMask, QueryTriggerInteraction.Ignore); count = aimHits.Length; }
            float best = far;
            for (int k = 0; k < count; k++)
            {
                var h = aimHits[k];
                if (!h.collider || h.collider.transform.IsChildOf(transform) || h.distance >= best) continue;
                if (Vector3.Dot(h.point - origin, ray.direction) < 0.5f) continue;   // ignore what lies between camera and hand
                best = h.distance; point = h.point;
            }
            Vector3 d = point - origin;
            return Vector3.Dot(d, ray.direction) > 0.1f ? d.normalized : ray.direction;
        }

        void TickFlight(float dt)
        {
            outTime += dt;
            var r = flight.Tick(dt);
            if (r == ThrownSwordFlight.Result.Anchored)
            {
                AnchorCount++;
                SwordStuck?.Invoke(SwordPosition, -flight.Direction, true);
                var t = flight.Target;
                t.TakeDamage(new DamageRequest(gameObject, swingId, "SwordThrow", Settings.ThrowDamage, SwordPosition));
                if (flight.TargetValid) { SetState(ZState.Anchored); return; }
                TargetLostCount++; BeginAutoReturn(); return;                    // the throw itself killed it
            }
            if (r == ThrownSwordFlight.Result.Stuck) { SurfaceStickCount++; SetState(ZState.Anchored); SwordStuck?.Invoke(SwordPosition, flight.SurfaceNormal, false); return; }
            if (r == ThrownSwordFlight.Result.Blocked) { BlockedCount++; BeginAutoReturn(); return; }
            if (r == ThrownSwordFlight.Result.Expired || outTime >= Settings.MaxOutTime) BeginAutoReturn();
        }

        void TickAnchored(float dt)
        {
            outTime += dt;
            if (!flight.FollowAnchor()) { TargetLostCount++; flight.ClearTarget(); BeginAutoReturn(); return; }
            if (outTime >= Settings.MaxOutTime) { flight.ClearTarget(); BeginAutoReturn(); }
        }

        void BeginAutoReturn() { flight.ClearTarget(); SetState(ZState.Returning); }

        // ------------------------------------------------------------------ recall (hold)
        void BeginRecall()
        {
            RecallCount++;
            flight.ClearTarget();
            SwordRecalled?.Invoke(SwordPosition);
            ReturnToHand();
            SetState(ZState.Recalling);
            var clip = Settings.RecallClip ? Settings.RecallClip : Settings.ThrowClip;
            float start = Settings.RecallClip ? 0f : Settings.RecallClipStart;
            StartOverlay(clip, start, 1f, true, start + Settings.RecallDuration * 0.6f, Settings.BlendIn);
        }

        // ------------------------------------------------------------------ dragon dash
        void BeginDash()
        {
            SetState(ZState.DragonDash); DashCount++; dashTravel = 0f; dashStuck = false;
            LockLocomotion();
            HidePlayer(true);
            // smooth flight: the hidden player follows an arc (no ground hugging/stair steps); the capsule is off meanwhile
            arcStart = transform.position; arcS = 0f; arcEnd = ArcEnd(); ChooseArcLift(); arcLength = ArcLength();
            // the spin is tied to the flight progress (TickSpin); a short hop gets no spin at all
            spinT = OrbitCamera && Settings.DashCameraSpin != 0f && arcLength >= Settings.DashCameraSpinMinDistance ? 0f : -1f;
            spinTail = 0f; spinTailT = 0f;
            if (OrbitCamera && spinT < 0f) OrbitCamera.RollOffset = 0f;
            Body.enabled = false; bodyOff = true;
            if (OrbitCamera && Settings.DashCameraSharpness > 0f)
            {
                savedSharpness = OrbitCamera.followSharpness; OrbitCamera.followSharpness = Settings.DashCameraSharpness;
                // the lag is horizontal only: the height keeps up so a rising dragon never leaves the frame
                if (Settings.DashCameraArrivalSharpness > 0f) OrbitCamera.followSharpnessVertical = Settings.DashCameraArrivalSharpness;
            }
            if (Dragon)
            {
                Dragon.transform.localScale = Vector3.one * Settings.DragonScale;
                PlaceDragon(DashDirection());
                Dragon.gameObject.SetActive(true);
            }
            DragonDashStarted?.Invoke(transform.position, DashDirection());
        }

        // Destination of the dash. Enemy: in front of it at StopDistance, at its feet level. Surface (wall/floor): a
        // stand-off point along the surface normal with the sword at chest height (may end in the air; gravity follows).
        bool DashGoal(out Vector3 point, out float feetY, out float stop)
        {
            if (flight.TargetValid)
            {
                var root = flight.Target.DamageRoot;
                point = root.position; feetY = TargetFeetY(root); stop = Settings.StopDistance; return true;
            }
            if (flight.Target == null && flight.SurfaceValid)
            {
                Vector3 sword = SwordPosition;
                point = sword + flight.SurfaceNormal * Settings.SurfaceStandOff;
                feetY = point.y - Settings.SurfaceChestHeight; stop = 0f; return true;
            }
            point = transform.position; feetY = transform.position.y; stop = 0f; return false;
        }

        Vector3 DashDirection()
        {
            Vector3 to = DashGoal(out var p, out _, out _) ? p - transform.position : transform.forward;
            Vector3 h = Vector3.ProjectOnPlane(to, Vector3.up);
            if (h.sqrMagnitude < 1e-4f) h = Vector3.ProjectOnPlane(SwordPosition - transform.position, Vector3.up);
            return h.sqrMagnitude > 1e-4f ? h.normalized : transform.forward;
        }

        // ---- arc flight ----
        Vector3 arcStart, arcEnd; float arcLift, arcS, arcLength, spinT = -1f, spinTail, spinTailT; bool bodyOff;
        readonly RaycastHit[] arcHits = new RaycastHit[16];

        Vector3 ArcPoint(float t)
        {   // cubic Bezier: take-off -> raised middle -> arrival (lift above the straight line)
            Vector3 d = arcEnd - arcStart;
            Vector3 p1 = arcStart + d * 0.33f + Vector3.up * arcLift, p2 = arcStart + d * 0.66f + Vector3.up * arcLift;
            float u = 1f - t;
            return u * u * u * arcStart + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * arcEnd;
        }

        float ArcLength() { float L = 0f; Vector3 a = ArcPoint(0f); for (int i = 1; i <= 12; i++) { Vector3 b = ArcPoint(i / 12f); L += Vector3.Distance(a, b); a = b; } return Mathf.Max(0.01f, L); }

        Vector3 ArcEnd()
        {
            DashGoal(out var goal, out float feet, out float stop);
            Vector3 h = Vector3.ProjectOnPlane(goal - arcStart, Vector3.up);
            Vector3 xz = h.magnitude > stop ? arcStart + h - h.normalized * stop : arcStart;
            return new Vector3(xz.x, feet, xz.z);
        }

        // a collider the flight may ignore: the player, the sword, the target being reached
        bool IgnoreForFlight(Collider c)
        {
            if (!c || c.isTrigger) return true;
            var t = c.transform;
            if (t.IsChildOf(transform) || t.IsChildOf(Invocation.Weapon.transform)) return true;
            return flight.TargetValid && flight.Target.DamageRoot && t.IsChildOf(flight.Target.DamageRoot);
        }

        bool SweepBlocked(Vector3 from, Vector3 to, out RaycastHit hit)
        {
            hit = default; Vector3 d = to - from; float len = d.magnitude; if (len < 1e-4f) return false;
            // Callers supply body-centre points. Sweep the full capsule down to the feet as well as the visual margin.
            CharacterPlacement.Capsule(Body, from - Vector3.up * 0.9f, UprightRotation(), out Vector3 a, out Vector3 b, out float r);
            int n = Physics.CapsuleCastNonAlloc(a, b, Mathf.Max(0.01f, r - Body.skinWidth * 0.5f), d / len, arcHits, len,
                PlacementMask, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = n == arcHits.Length ? Physics.CapsuleCastAll(a, b, Mathf.Max(0.01f, r - Body.skinWidth * 0.5f),
                d / len, len, PlacementMask, QueryTriggerInteraction.Ignore) : arcHits;
            if (hits != arcHits) n = hits.Length;
            float best = float.MaxValue;
            for (int i = 0; i < n; i++) { if (IgnoreForFlight(hits[i].collider) || hits[i].distance <= 0f) continue; if (hits[i].distance < best) { best = hits[i].distance; hit = hits[i]; } }
            return best < float.MaxValue;
        }

        // lowest arc whose sampled path (at body-centre height) is free; otherwise the highest one tried
        void ChooseArcLift()
        {
            float dist = Vector3.Distance(arcStart, arcEnd);
            float lift = Settings.DashArcLift + Settings.DashArcLiftPerMeter * dist;
            Vector3 c = Vector3.up * 0.9f;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                arcLift = Mathf.Min(lift, Settings.DashArcMaxLift);
                bool free = true; Vector3 a = ArcPoint(0f) + c;
                for (int i = 1; i <= 16 && free; i++) { Vector3 b = ArcPoint(i / 16f) + c; if (SweepBlocked(a, b, out _)) free = false; a = b; }
                if (free || arcLift >= Settings.DashArcMaxLift) return;
                lift += 1.2f;
            }
        }

        void TickDash(float dt)
        {
            if (!DashGoal(out _, out _, out _)) { TargetLostCount++; EndDash(); return; }
            if (stateTime >= Settings.MaxDashTime || dashStuck) { EndDash(); return; }
            arcEnd = ArcEnd();   // follows a moving enemy; the arc shape stays smooth
            arcLength = ArcLength();
            float speed = Settings.DragonSpeed * (Settings.DashAccelTime > 0f ? Mathf.Lerp(Settings.DashStartSpeedFactor, 1f, Mathf.SmoothStep(0f, 1f, stateTime / Settings.DashAccelTime)) : 1f);
            float prevS = arcS;
            arcS = Mathf.Min(1f, arcS + speed * dt / arcLength);
            Vector3 before = transform.position, next = ArcPoint(arcS);
            // never through anything: sweep ALONG the curve in short sub-steps (a long chord at low FPS would cut
            // under the arc and hit what the arc flies over); a hit ends the flight right there
            Vector3 c = Vector3.up * 0.9f;
            int steps = Mathf.Clamp(Mathf.CeilToInt((arcS - prevS) * arcLength / 0.5f), 1, 12);
            Vector3 a = before;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 b = i == steps ? next : ArcPoint(Mathf.Lerp(prevS, arcS, i / (float)steps));
                if (SweepBlocked(a + c, b + c, out var hit))
                {
                    next = a + (b - a).normalized * Mathf.Max(0f, hit.distance - 0.05f); dashStuck = true; break;
                }
                a = b;
            }
            transform.position = next;
            dashTravel += Vector3.Distance(before, next);
            float remaining = (1f - arcS) * arcLength;
            // the camera lags behind the dragon and catches up on arrival (only a lock Z itself took)
            if (OrbitCamera && savedSharpness > 0f && Settings.DashCameraArrivalSharpness > 0f)
            {
                float k = 1f - Mathf.Clamp01(remaining / Settings.DashCameraCatchUpDistance);
                OrbitCamera.followSharpness = Mathf.Lerp(Settings.DashCameraSharpness, Settings.DashCameraArrivalSharpness, k * k);
            }
            Vector3 tangent = ArcPoint(Mathf.Min(1f, arcS + 0.02f)) - ArcPoint(Mathf.Max(0f, arcS - 0.02f));
            if (tangent.sqrMagnitude < 1e-6f) tangent = arcEnd - arcStart;
            Vector3 look = Vector3.ProjectOnPlane(SwordPosition - transform.position, Vector3.up);
            FaceHorizontal(look.sqrMagnitude > 0.04f ? look : tangent, 0f);
            PlaceDragon(tangent.normalized);
            if (arcS >= 1f) EndDash();
        }

        float TargetFeetY(Transform root)
        {
            var c = root.GetComponentInChildren<Collider>();
            return c ? c.bounds.min.y : root.position.y;
        }

        void PlaceDragon(Vector3 dir)
        {
            if (!Dragon) return;
            if (Mathf.Abs(Vector3.Dot(dir.normalized, Vector3.up)) > 0.95f) dir = DashDirection();   // avoid a degenerate look rotation
            Dragon.transform.SetPositionAndRotation(transform.position + Vector3.up * Settings.DragonHeight,
                Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(Settings.DragonRotationOffset));
        }

        // ------------------------------------------------------------------ teleport (replaces the dragon)
        // The player dissolves where he stands, stays hidden TeleportVanishTime and reappears at the same arrival point
        // the dragon used (in front of the enemy / stand-off from the surface), then the unchanged final attack runs.
        // The capsule is moved directly (no sweep through the level), so the arrival is checked for free space.
        void BeginTeleport()
        {
            if (!TryTeleportDestination(out Vector3 to)) { BlockedCount++; BeginAutoReturn(); return; }
            SetState(ZState.Teleport); DashCount++; dashTravel = 0f; dashStuck = false;
            LockLocomotion();
            arcStart = transform.position; arcS = 1f;
            FaceHorizontal(to - transform.position, 0f);
            LegendsAscend.World.LightFlashService.Flash(gameObject.scene, transform.position + Vector3.up, new Color(.4f, .72f, 1), 5, 6, .2f);
            TeleportDeparted?.Invoke(transform.position, to);   // before hiding: presentation copies the pose
            HidePlayer(true);
            Body.enabled = false; bodyOff = true;
        }

        void TickTeleport()
        {
            if (!DashGoal(out _, out _, out _)) { TargetLostCount++; EndDash(true); return; }   // reappear where he vanished
            if (stateTime < Settings.TeleportVanishTime) return;
            if (!TryTeleportDestination(out Vector3 to)) { RestoreAll(true); return; }
            Vector3 from = transform.position;
            transform.position = to;
            dashTravel = Vector3.Distance(from, to);
            EndDash(true);
        }

        // arrival point of the dragon flight, pulled back toward the start until the capsule fits (never inside walls)
        bool TryTeleportDestination(out Vector3 destination)
        {
            arcStart = transform.position;
            Vector3 end = ArcEnd(), start = transform.position;
            Quaternion upright = UprightRotation();
            for (int i = 0; i <= 10; i++)
            {
                Vector3 p = Vector3.Lerp(end, start, i / 10f);
                if (CharacterPlacement.TryUpright(Body, p, upright, PlacementMask, Body.height + 0.2f,
                    out destination, Invocation.Weapon.transform)) return true;
            }
            destination = start; return false;
        }
        Quaternion UprightRotation()
        {
            Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            return Quaternion.LookRotation(f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward, Vector3.up);
        }

        void EndDash() => EndDash(false);

        void EndDash(bool teleport)
        {
            Quaternion upright = UprightRotation();
            if (!CharacterPlacement.TryUpright(Body, transform.position, upright, PlacementMask, Body.height + 0.2f,
                out Vector3 arrival, Invocation.Weapon.transform))
            {
                if (CharacterPlacement.TryUpright(Body, arcStart, upright, PlacementMask, Body.height + 0.2f,
                    out arrival, Invocation.Weapon.transform)) transform.SetPositionAndRotation(arrival, upright);
                SafePlacementFallbackCount++; RestoreAll(true); return;
            }
            transform.SetPositionAndRotation(arrival, upright);
            if (bodyOff) { Body.enabled = true; bodyOff = false; }   // the wall pose may switch it off again below
            LastDashDistance = dashTravel;
            if (teleport) LegendsAscend.World.LightFlashService.Flash(gameObject.scene, transform.position + Vector3.up, new Color(.4f, .72f, 1), 5, 6, .2f);
            if (teleport) TeleportArrived?.Invoke(transform.position);
            else DragonDashEnded?.Invoke(transform.position, dashTravel);
            if (Dragon) Dragon.gameObject.SetActive(false);
            HidePlayer(false);
            RestoreCamera();
            FaceHorizontal(Vector3.ProjectOnPlane(SwordPosition - transform.position, Vector3.up).sqrMagnitude > 0.04f ? SwordPosition - transform.position : DashDirection(), 0f);
            SetState(ZState.FinalAttack); FinalAttackCount++; swingId++;
            grabbed = impactDone = false; vertical = 0f; struck.Clear();
            wallMode = uprighting = false;
            if (Settings.FinalOnWalls && flight.Target == null && flight.SurfaceValid && Mathf.Abs(flight.SurfaceNormal.y) < Settings.WallMaxNormalY)
                EnterWallPose(SwordPosition, flight.SurfaceNormal);
            poserWasOn = ArmPoser && ArmPoser.enabled; if (poserWasOn) { ArmPoser.enabled = false; poserOff = true; }   // its sword/arm pose would fight the two-handed swing
            StartOverlay(Settings.FinalAttackClip, 0f, Settings.FinalPlaybackSpeed, false, Settings.RecoveryStart, 0.02f);
            if (Settings.FinalBlendOut > 0f) ovOut = Settings.FinalBlendOut;   // slow rise out of the landing crouch
        }

        // ------------------------------------------------------------------ final attack
        void TickFinal(float dt)
        {
            if (!grabbed && ovTime >= Settings.GrabTime) { grabbed = true; flight.ClearTarget(); ReturnToHand(); FinalSwordGrabbed?.Invoke(); }
            if (!impactDone && ovTime >= Settings.ImpactTime) { impactDone = true; ApplyFinalDamage(); }
            if (wallMode) { TickWallFinal(dt); return; }
            vertical = Body.isGrounded ? -2f : vertical + Locomotion.gravity * dt;
            // arriving in the air: descend so the feet touch the ground exactly when the clip lands (no floating crouch)
            float landIn = (Settings.FinalLandTime - ovTime) / Mathf.Max(0.1f, Settings.FinalPlaybackSpeed);
            if (!Body.isGrounded && landIn > 0.02f && GroundDrop(out float drop) && drop > 0.02f && drop <= Settings.FinalMaxSyncDrop)
                vertical = -drop / landIn;   // exact: lands on the clip's landing frame, not earlier
            Body.Move(Vector3.up * (vertical * dt));
            if (ovTime >= Settings.RecoveryStart)
            {
                if (!grabbed) { grabbed = true; ReturnToHand(); }
                if (!impactDone) { impactDone = true; ApplyFinalDamage(); }
                FinishCycle();
            }
        }

        // The attack happens ON the wall: the root is rotated so its up is the wall normal and the feet stand on the
        // wall (the CharacterController is off meanwhile, it cannot tilt). The blade lands where the sword was stuck.
        void EnterWallPose(Vector3 swordPoint, Vector3 n)
        {
            n.Normalize();
            Vector3 heading = Vector3.ProjectOnPlane(DashDirection(), n);
            Vector3 fwd = heading.sqrMagnitude > 0.05f ? heading.normalized : Vector3.ProjectOnPlane(Vector3.up, n).normalized;
            Vector3 pose = swordPoint + n * 0.02f - fwd * (Settings.FinalForwardOffset * 0.9f);
            Quaternion rotation = Quaternion.LookRotation(fwd, n);
            // A low impact has no room to turn the body sideways. Keep the normal upright final attack instead.
            if (!CharacterPlacement.IsFree(Body, pose, rotation, PlacementMask, Invocation.Weapon.transform))
            { SafePlacementFallbackCount++; return; }
            wallSafeArrival = transform.position; wallSafeRotation = transform.rotation;
            wallPoint = swordPoint; wallNormal = n;
            if (!TryWallRelease(out Vector3 release, out Quaternion facing)) { SafePlacementFallbackCount++; return; }
            // Validate the whole un-tilt, not just its upright endpoint. This prevents the head/feet cutting through a floor.
            for (int i = 1; i <= 12; i++)
                if (!CharacterPlacement.IsFree(Body, Vector3.Lerp(pose, release, i / 12f), Quaternion.Slerp(rotation, facing, i / 12f),
                    PlacementMask, Invocation.Weapon.transform)) { SafePlacementFallbackCount++; return; }
            wallMode = true;
            Body.enabled = false;
            transform.SetPositionAndRotation(pose, rotation);
            vertical = 0f;
        }

        bool TryWallRelease(out Vector3 position, out Quaternion rotation)
        {
            Vector3 face = Vector3.ProjectOnPlane(-wallNormal, Vector3.up).normalized;
            rotation = Quaternion.LookRotation(face.sqrMagnitude > 0.001f ? face : Vector3.forward, Vector3.up);
            float radius = Body.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
            Vector3 desired = wallPoint - face * (radius + Settings.WallReleaseClearance) - Vector3.up * (Body.center.y * Mathf.Abs(transform.lossyScale.y));
            return CharacterPlacement.TryUpright(Body, desired, rotation, PlacementMask, Body.height + 0.2f, out position, Invocation.Weapon.transform);
        }

        void TickWallFinal(float dt)
        {
            if (ovTime < Settings.RecoveryStart) return;   // no gravity, no landing sync: the clip lands on the wall
            if (!grabbed) { grabbed = true; ReturnToHand(); }
            if (!impactDone) { impactDone = true; ApplyFinalDamage(); }
            if (!uprighting)
            {   // stand up off the wall: upright, facing the wall, chest at the impact height, then control is handed back
                uprighting = true; uprightT = 0f; uprightFrom = transform.rotation; uprightFromPos = transform.position;
                if (!TryWallRelease(out uprightToPos, out uprightTo)) { ExitWallPose(); FinishCycle(); return; }
            }
            uprightT += dt;
            float k = Settings.WallUprightTime > 0f ? Mathf.Clamp01(uprightT / Settings.WallUprightTime) : 1f;
            float e = Mathf.SmoothStep(0f, 1f, k);
            Vector3 next = Vector3.Lerp(uprightFromPos, uprightToPos, e);
            Quaternion nextRotation = Quaternion.Slerp(uprightFrom, uprightTo, e);
            if (!CharacterPlacement.IsFree(Body, next, nextRotation, PlacementMask, Invocation.Weapon.transform))
            { SafePlacementFallbackCount++; ExitWallPose(); FinishCycle(); return; }
            transform.SetPositionAndRotation(next, nextRotation);
            if (k < 1f) return;
            ExitWallPose(); vertical = 0f;
            FinishCycle();   // airborne next to the wall: pushing toward it starts the wall run, no input = fall
        }

        void ExitWallPose()
        {
            if (!wallMode) return;
            wallMode = uprighting = false;
            if (TryWallRelease(out Vector3 position, out Quaternion rotation)) transform.SetPositionAndRotation(position, rotation);
            else transform.SetPositionAndRotation(wallSafeArrival, wallSafeRotation);
            Body.enabled = true;
        }

        // Distance from the feet to the walkable ground below (ignores the player, the sword and triggers).
        bool GroundDrop(out float drop)
        {
            drop = 0f;
            Vector3 from = transform.position + Vector3.up * 0.1f;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, groundHits, Settings.FinalMaxSyncDrop + 0.2f, Settings.HitMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var t = groundHits[i].collider ? groundHits[i].collider.transform : null;
                if (!t || t.IsChildOf(transform) || t.IsChildOf(Invocation.Weapon.transform) || groundHits[i].normal.y < 0.5f) continue;
                best = Mathf.Min(best, groundHits[i].distance);
            }
            if (best == float.MaxValue) return false;
            drop = best - 0.1f; return true;
        }

        void ApplyFinalDamage()
        {
            hitStop = Settings.FinalHitStop;
            LastImpactNormal = wallMode ? wallNormal : Vector3.up;
            Vector3 c = transform.position + transform.up * 0.9f + transform.forward * Settings.FinalForwardOffset;
            int hitsBefore = FinalHitCount;
            int n = Physics.OverlapSphereNonAlloc(c, Settings.FinalRadius, overlap, Settings.HitMask, QueryTriggerInteraction.Collide);
            if (n == overlap.Length) { overlap = Physics.OverlapSphere(c, Settings.FinalRadius, Settings.HitMask, QueryTriggerInteraction.Collide); n = overlap.Length; }
            for (int i = 0; i < n; i++)
            {
                var d = overlap[i] ? overlap[i].GetComponentInParent<IDamageable>() : null;
                if (d == null || !d.IsAlive || !d.DamageRoot || d.DamageRoot.IsChildOf(transform) || struck.Contains(d)) continue;
                if (Occluded(transform.position + transform.up * 0.9f, overlap[i].ClosestPoint(c), d.DamageRoot)) continue;
                struck.Add(d);
                if (d.TakeDamage(new DamageRequest(gameObject, swingId, "SwordThrow.Final", Settings.FinalDamage, overlap[i].ClosestPoint(c), true)).Applied)
                    FinalHitCount++;
            }
            FinalImpact?.Invoke(c, FinalHitCount - hitsBefore);
        }

        // A solid that is neither the player nor the target between the chest and the hit point blocks the blow.
        bool Occluded(Vector3 from, Vector3 to, Transform target)
        {
            Vector3 d = to - from; float len = d.magnitude;
            if (len < 1e-3f) return false;
            int n = Physics.RaycastNonAlloc(from, d / len, losHits, len, Settings.HitMask, QueryTriggerInteraction.Ignore);
            if (n == losHits.Length) { losHits = Physics.RaycastAll(from, d / len, len, Settings.HitMask, QueryTriggerInteraction.Ignore); n = losHits.Length; }
            for (int i = 0; i < n; i++)
            {
                var t = losHits[i].collider ? losHits[i].collider.transform : null;
                if (!t || t.IsChildOf(transform) || t.IsChildOf(target) || t.IsChildOf(Invocation.Weapon.transform)) continue;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ common
        void SetState(ZState s) { State = s; stateTime = 0f; }

        void ReturnToHand()
        {
            var w = Invocation.Weapon;
            if (w && !w.IsHeld) w.AttachToHand();       // disappears where it was, reappears in the grip socket
        }

        void FinishCycle()
        {
            UnlockLocomotion();
            GiveBackComponents();
            Invocation.ExternalLock = false;
            if (ovActive) ovFading = true;
            SetState(ZState.Equipped);
            CooldownRemaining = Settings.Cooldown;
        }

        internal void ExitForCombat()
        {
            throwBuffer = waitBuffer = tapAfterTurn = 0f;
            bufferedFinisher = -1;
            press = Press.None;
            if (spinT >= 0f && OrbitCamera) OrbitCamera.RollOffset = 0f;
            spinT = -1f;
            if (State != ZState.Equipped)
            {
                if (bodyOff && !wallMode)
                {
                    Quaternion up = UprightRotation();
                    Vector3 p = CharacterPlacement.ExitOnFloor(Body,transform.position,arcStart,up,
                        PlacementMask,Invocation.Weapon.transform);
                    transform.SetPositionAndRotation(p,up);
                    Body.enabled = true;
                    bodyOff = false;
                    Body.Move(Vector3.down * .06f);
                }
                RestoreAll(false);
            }
            UndoConstantBones();
            ovActive = ovFading = false;
            ovWeight = 0f;
        }

        // Safety net: visible player, no dragon, sword in hand (or hidden if the invocation is gone), control back.
        public void RestoreAll(bool countIt)
        {
            // disabled while the roll tail is still finishing: level the horizon even on the early-out path
            if (!isActiveAndEnabled && spinT >= 0f) { spinT = -1f; if (OrbitCamera) OrbitCamera.RollOffset = 0f; }
            if (State == ZState.Equipped && !hidden && !lockedLocomotion && !ovActive) { if (Invocation) Invocation.ExternalLock = false; return; }
            if (countIt) RestoreCount++;
            Aborted?.Invoke();
            UndoConstantBones();                        // never leave the last overlay pose on bones the Animator skips
            ExitWallPose();
            if (bodyOff) { Body.enabled = true; bodyOff = false; }
            // aborted mid-roll: the roll keeps running to its end (no horizon snap); disabled: level the horizon now
            if (!isActiveAndEnabled) { spinT = -1f; if (OrbitCamera) OrbitCamera.RollOffset = 0f; }
            flight.ClearTarget();
            if (Dragon) Dragon.gameObject.SetActive(false);
            HidePlayer(false);
            RestoreCamera();
            var w = Invocation ? Invocation.Weapon : null;
            if (w && !w.IsHeld)
            {
                // reparenting is illegal while this hierarchy is being deactivated: hide now, reattach on enable
                // component disabled but hierarchy alive: reparenting is legal, bring it back now (no invisible sword)
                if (gameObject.activeInHierarchy && Invocation.isActiveAndEnabled && Invocation.IsEquipped) w.AttachToHand();
                else { w.HideVisual(); pendingReattach = Invocation && Invocation.IsEquipped; }
            }
            UnlockLocomotion();
            GiveBackComponents();
            if (Invocation) Invocation.ExternalLock = false;
            ovActive = false; ovWeight = 0f; press = Press.None;
            SetState(ZState.Equipped);
            CooldownRemaining = Settings ? Settings.Cooldown : 0f;   // aborting never grants an instant re-throw
        }

        void GiveBackComponents()
        {
            if (poserOff && ArmPoser) ArmPoser.enabled = poserWasOn;
            poserOff = false;
            if (comboWasOn && Combo) Combo.enabled = true;
            comboWasOn = false;
        }

        void LockLocomotion()
        {
            if (lockedLocomotion || !Locomotion.enabled) return;   // only give back a lock Z itself acquired
            Locomotion.enabled = false; lockedLocomotion = true;
        }

        void UnlockLocomotion()
        {
            if (!lockedLocomotion || !Locomotion) { lockedLocomotion = false; return; }
            bool moving = move != null && move.enabled && move.ReadValue<Vector2>().sqrMagnitude > 0.01f;
            Locomotion.ResetAfterExternalAction(moving, Body && !Body.isGrounded ? vertical : 0f, Body && !Body.isGrounded);
            Locomotion.enabled = true; lockedLocomotion = false;
        }

        void RestoreCamera()
        {
            if (OrbitCamera && savedSharpness > 0f) { OrbitCamera.followSharpness = savedSharpness; OrbitCamera.followSharpnessVertical = 0f; savedSharpness = 0f; }
        }

        void HidePlayer(bool hide)
        {
            if (hide == hidden) return;
            if (hide)
            {
                hiddenRenderers.Clear();
                var weapon = Invocation.Weapon ? Invocation.Weapon.transform : null;
                foreach (var r in Animator.GetComponentsInChildren<Renderer>(false))
                    if (r.enabled && (!weapon || !r.transform.IsChildOf(weapon))) { r.enabled = false; hiddenRenderers.Add(r); }
            }
            else
            {
                foreach (var r in hiddenRenderers) if (r) r.enabled = true;
                hiddenRenderers.Clear();
            }
            hidden = hide;
        }

        void FaceHorizontal(Vector3 dir, float degPerSec)
        {
            dir = Vector3.ProjectOnPlane(dir, Vector3.up);
            if (dir.sqrMagnitude < 1e-4f) return;
            var target = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = degPerSec <= 0f ? target : Quaternion.RotateTowards(transform.rotation, target, degPerSec * Time.deltaTime);
        }

        // ------------------------------------------------------------------ overlay
        void CollectBones()
        {
            var all = Animator.GetComponentsInChildren<Transform>(true);
            var list = new List<Transform>();
            Transform upperRoot = null;
            foreach (var t in all)
            {
                if (t == Animator.transform || t.IsChildOf(Invocation.Weapon.transform)) continue;
                list.Add(t);
                if (t.name == "Hips" && !hips) hips = t;
                if (t.name == Settings.UpperBodyRoot && !upperRoot) upperRoot = t;
            }
            if (!upperRoot && hips)
                foreach (Transform c in hips) if (c.name.Contains("Spine")) { upperRoot = c; break; }
            if (!upperRoot) Debug.LogWarning("SwordThrowAbility: upper body root not found; throw overlay will be full body", this);
            bones = list.ToArray(); upper = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++) upper[i] = !upperRoot || bones[i] == upperRoot || bones[i].IsChildOf(upperRoot);
            cachePos = new Vector3[bones.Length]; writtenPos = new Vector3[bones.Length];
            cacheRot = new Quaternion[bones.Length]; writtenRot = new Quaternion[bones.Length];
        }

        void StartOverlay(AnimationClip clip, float start, float speed, bool upperOnly, float end, float blendIn)
        {
            bool continuing = ovActive && ovWeight > 0f;
            ovClip = clip; ovTime = start; ovSpeed = speed; ovUpper = upperOnly; ovEnd = end;
            ovIn = blendIn; ovOut = Settings.BlendOut; ovFading = false; ovActive = true; hitStop = 0f;
            if (!continuing) ovWeight = blendIn <= 0f ? 1f : 0f;
        }

        void TickOverlay(float dt)
        {
            if (!ovActive) return;
            if (hitStop > 0f) hitStop = State == ZState.FinalAttack ? hitStop - dt : 0f;   // pose held on the impact
            else ovTime = Mathf.Min(ovTime + dt * ovSpeed, ovClip.length);
            if (ovEnd >= 0f && ovTime >= ovEnd) ovFading = true;
            float rate = ovFading ? (ovOut > 0f ? dt / ovOut : 1f) : (ovIn > 0f ? dt / ovIn : 1f);
            ovWeight = Mathf.MoveTowards(ovWeight, ovFading ? 0f : 1f, rate);
            if (ovFading && ovWeight <= 0f) ovActive = false;
        }

        // Bones the Animator does not rewrite (constant curves) would keep last frame's override: put them back.
        void UndoConstantBones()
        {
            if (!wrote) return;
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                if (!b) continue;
                if (b.localRotation == writtenRot[i]) b.localRotation = cacheRot[i];
                if (b.localPosition == writtenPos[i]) b.localPosition = cachePos[i];
            }
            wrote = false;
        }

        void LateUpdate()
        {
            if (!ovActive || ovWeight <= 0f || !ovClip) return;
            for (int i = 0; i < bones.Length; i++) { cachePos[i] = bones[i].localPosition; cacheRot[i] = bones[i].localRotation; }
            Vector3 hipsBefore = hips ? hips.position : Vector3.zero;
            Transform root = Animator.transform;
            Vector3 rootPos = root.localPosition; Quaternion rootRot = root.localRotation; Vector3 rootScale = root.localScale;
            ovClip.SampleAnimation(Animator.gameObject, ovTime);
            root.localPosition = rootPos; root.localRotation = rootRot; root.localScale = rootScale;
            float w = Mathf.SmoothStep(0f, 1f, ovWeight);
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                if (ovUpper && !upper[i]) { b.localPosition = cachePos[i]; b.localRotation = cacheRot[i]; }
                else
                {
                    // Hips keep the clip's height. Horizontal root motion is removed below in WORLD space: this rig's
                    // Armature is rotated/scaled (x100), so the pelvis' local Z is the vertical axis and clamping local
                    // X/Z here used to flatten the jump/landing crouch (feet floating over the ground).
                    b.localPosition = Vector3.Lerp(cachePos[i], b.localPosition, w);
                    b.localRotation = Quaternion.Slerp(cacheRot[i], b.localRotation, w);
                }
                writtenPos[i] = b.localPosition; writtenRot[i] = b.localRotation;
            }
            if (hips)   // upper-body overlays restore the pelvis above, so the drift there is zero
            {   // travel may be carried by any ancestor curve: cancel ALL horizontal drift of the pelvis in world space
                Vector3 drift = Vector3.ProjectOnPlane(hips.position - hipsBefore, transform.up);   // the character's floor plane (the wall when attacking on it)
                hips.position -= drift;
                int hi = System.Array.IndexOf(bones, hips);
                if (hi >= 0) writtenPos[hi] = hips.localPosition;
            }
            wrote = true;
        }
    }
}
