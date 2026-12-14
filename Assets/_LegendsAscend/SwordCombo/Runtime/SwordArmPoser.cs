using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Testing;
using UnityEngine;

namespace LegendsAscend.Presentation.SwordCombo
{
    /// <summary>
    /// PROVISIONAL presentation only. With the summoned sword in hand, overrides ONLY the right arm after animation:
    ///  - armed idle: blade resting on the right shoulder;
    ///  - run: right arm back, dragging the sword behind;
    ///  - wall run, when the right (sword) hand is the one grabbing the wall: the blade is stabbed into the wall at the
    ///    grab point instead of the hand (the existing grab cycle drives timing: stab, hold while running past, re-stab).
    /// Never touches movement, physics, input, the Animator Controller or other limbs.
    /// Bones written here are restored to their animated pose in Update (before the Animator) so nothing accumulates when
    /// the Animator does not rewrite constant curves (same rule as ProtagonistaTestLocomotion's procedural limbs).
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class SwordArmPoser : MonoBehaviour
    {
        public Animator Animator;
        public ProtagonistaTestLocomotion Locomotion;
        public SwordInvocationController Invocation;
        public SwordComboAttack Combo;
        LegendsAscend.Combat.Powers.Dragon.DragonBasicCombo dragonBasics;

        [Header("Blend")]
        [Min(0.01f)] public float GroundBlendTime = 0.45f;
        [Tooltip("Fade-out when the sword is dismissed (R): short, so the empty arm returns to its animation at once.")]
        [Min(0.01f)] public float UnequipBlendTime = 0.1f;
        [Min(0.01f)] public float WallBlendTime = 0.1f;
        [Tooltip("After the summon (R) the arm carries the sword to the shoulder slowly and smoothly (s).")]
        [Min(0.05f)] public float EquipToShoulderTime = 0.9f;
        [Tooltip("Max turn rate (deg/s) of the posed hand/sword relative to the character: removes single-frame grip flips. 0 = off.")]
        [Min(0f)] public float MaxPoseTurnRate = 720f;

        [Header("Wrist: the hand follows the forearm; the blade may leave the 'across the fist' line at most this much (deg)")]
        [Range(0f, 80f)] public float IdleMaxWristBend = 30f;
        [Range(0f, 80f)] public float RunMaxWristBend = 12f;
        [Range(0f, 80f)] public float WallMaxWristBend = 35f;
        [Tooltip("Carry look (03-12 user): limit of the FINAL coupled grip on the shoulder rest (the sword lies back over the shoulder as before). Not reduced by the palm calibration.")]
        [Range(0f, 80f)] public float RestCarryBend = 30f;
        [Tooltip("Carry look (03-12 user): limit of the FINAL coupled grip while running, so the blade trails back and down (the charged X blade reaches the floor as before).")]
        [Range(0f, 90f)] public float RunDragBend = 55f;
        public float RunSpeedThreshold = 1.5f;

        [Header("Shoulder rest (idle); offsets in arm lengths from the shoulder: x right, y up, z forward")]
        public Vector3 IdleWrist = new Vector3(0.02f, -0.1f, 0.4f);
        public Vector3 IdleElbowHint = new Vector3(0.7f, -0.8f, 0.1f);
        [Tooltip("The blade is aimed from the grip to this point (arm lengths from the shoulder joint): the top of the shoulder, so the blade rests on it.")]
        public Vector3 ShoulderRestPoint = new Vector3(0.22f, 0.12f, -0.04f);
        [Tooltip("Shoulder rest: how much the flat of the blade turns to face the front (0 = follows the fist, 1 = fully facing front).")]
        [Range(0f, 1f)] public float IdleFlatToFront = 0.7f;

        [Header("Run drag (v2: arm straighter and further back)")]
        public Vector3 RunHandOffset = new Vector3(0.18f, -0.78f, -0.30f);
        public Vector3 RunElbowDir = new Vector3(0.4f, -0.3f, -0.9f);
        public Vector3 RunBladeDir = new Vector3(0.1f, -0.5f, -0.86f);
        [Tooltip("true = during ANY wall run (either side) the sword arm keeps exactly the normal run carry pose: no wall-run offsets and no wall stab (user request 22-11-2026).")]
        public bool RunPoseOnWall = false;
        [Header("Wall run drag (RunPoseOnWall)")]
        [Tooltip("Hand target from the shoulder (arm lengths): side = toward the sword side of the BODY (clears hips/legs), back = against the horizontal heading, down = world down.")]
        public float WallDragSide = 0.35f, WallDragBack = 0.7f, WallDragDown = 0.6f;
        [Tooltip("Blade direction while dragging: back, down and outward from the body (sword side).")]
        public float WallBladeBack = 0.9f, WallBladeDown = 0.3f, WallBladeSide = 0.35f;
        [Tooltip("Hand and blade never closer than this (m) to the wall being run on.")]
        public float WallClearance = 0.07f;
        public LayerMask WallClearanceMask = ~0;
        [Header("Wall run carry (sword hand free, wall on the other side)")]
        [Tooltip("Hand target relative to the shoulder (x right, y up, z forward, in arm lengths) while wall running.")]
        public Vector3 WallRunHandOffset = new Vector3(0.3f, -0.72f, -0.02f);
        public Vector3 WallRunElbowDir = new Vector3(0.75f, -0.55f, -0.25f);
        public Vector3 WallRunBladeDir = new Vector3(0.35f, -0.65f, -0.55f);
        [Tooltip("Run with a reverse grip (blade out of the pinky side): palm toward the body, so the back of the fist is what shows in profile.")]
        public bool RunReverseGrip = false;
        [Tooltip("Extend the running blade along the shoulder-to-hand line while keeping the hand pose independently aligned to the forearm.")]
        public bool RunBladeFollowsArm;

        [Header("Wall stab")]
        [Tooltip("Blade direction: into the wall (1) mixed with the run heading on the wall.")]
        public float StabInto = 0.75f, StabAlongHeading = 0.55f;
        [Tooltip("Fraction of the sword length that stays outside the wall (the rest is 'stabbed').")]
        [Range(0.4f, 1f)] public float StabExposed = 0.8f;
        public float SwordLength = 0.56f;
        [Tooltip("Wall stab: the stab point moves this far (m) to the character's right, so the arm is not glued to the body.")]
        public float StabSideOffset = 0.1f;
        [Tooltip("Wall stab: extra outward push of the elbow (m).")]
        public float StabElbowOut = 0.3f;

        [Header("Sword transitions")]
        [Tooltip("Direction (character space: x right, y up, z forward) the blade swings through when it changes pose, so it never crosses the body.")]
        public Vector3 SwingVia = new Vector3(1f, 0.15f, -0.3f);

        public float IdleWeight { get; private set; }
        public float RunWeight { get; private set; }
        /// <summary>Weight of the carry pose, retained through ordinary jumps and falls.</summary>
        public float GroundWeight { get; private set; }
        /// <summary>0 = shoulder rest, 1 = run drag.</summary>
        public float RunFraction { get; private set; }
        /// <summary>Weight of an external full-arm pose (sword guard) that covers the carry pose. Set every frame by its owner.</summary>
        [System.NonSerialized] public float ExternalCover;
        public float WallWeight { get; private set; }
        public bool WallStabActive => WallWeight > 0.01f;

        Transform upper, lower, hand, indexBase, pinkyBase, middleBase;
        readonly Transform[] bones = new Transform[3];
        readonly Quaternion[] baseLocal = new Quaternion[3];
        readonly Quaternion[] writtenLocal = new Quaternion[3];
        bool wroteBones, weaponTouched, slowToShoulder;
        Quaternion handAxesLocal = Quaternion.identity;
        Quaternion lastHand, lastMixHand; bool hasLastHand, hasMixHand;   // keep partial blends on a continuous arc   // hand-space frame: forward = fist line (pinky->index), up = wrist->knuckles
        float armLength, palmAxisSkew;
        LegendsAscend.Combat.CombatReaction reaction;
        Vector3 lastWallGrip, lastStabBlade;
        float summonCarry;

        void Awake()
        {
            if (!Animator || !Locomotion || !Invocation) { Debug.LogError("SwordArmPoser: incomplete references", this); enabled = false; return; }
            reaction = GetComponent<LegendsAscend.Combat.CombatReaction>();
            var r = Animator.transform;
            upper = Find(r, "Right_UpperArm"); lower = Find(r, "Right_LowerArm"); hand = Find(r, "Right_Hand");
            indexBase = Find(r, "Right_IndexProximal"); pinkyBase = Find(r, "Right_PinkyProximal"); middleBase = Find(r, "Right_MiddleProximal");
            if (!upper || !lower || !hand) { Debug.LogError("SwordArmPoser: right arm bones missing", this); enabled = false; return; }
            bones[0] = upper; bones[1] = lower; bones[2] = hand;
            if (!Combo) Combo = GetComponent<SwordComboAttack>();   // installed in either order
            armLength = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            RefreshHandAxes();
        }

        void RefreshHandAxes()
        {
            if (!indexBase || !pinkyBase || !middleBase) return;
            // Generic clips can animate finger-base translations too. Calibrate from this
            // frame's palm instead of assuming Awake's rest positions survive a turn/jump.
            Vector3 grip = hand.InverseTransformDirection(indexBase.position - pinkyBase.position).normalized;
            Vector3 palm = hand.InverseTransformDirection(middleBase.position - hand.position);
            Vector3 knuckle = Vector3.ProjectOnPlane(palm, grip);
            if (grip.sqrMagnitude < 1e-8f || knuckle.sqrMagnitude < 1e-8f) return;
            handAxesLocal = Quaternion.LookRotation(grip, knuckle.normalized);
            palmAxisSkew = Vector3.Angle(palm, knuckle);
        }

        // a low (moving) invocation already takes the run carry pose while the sword materialises in the hand
        bool Equipped => Invocation.Weapon && ((Invocation.IsEquipped && !Invocation.IsInvoking && Invocation.Weapon.IsHeld) || Invocation.IsMovingInvocation);
        bool Attacking => (Combo && Combo.IsAttacking) || (dragonBasics && dragonBasics.IsAttacking);
        bool Swinging => (Combo && Combo.IsAttacking && !Combo.IsEnding) || (dragonBasics && dragonBasics.IsAttacking && !dragonBasics.IsEnding);

        void Update()
        {   // undo last frame's override if the Animator will not rewrite these bones (constant curves)
            if (!wroteBones) return;
            for (int i = 0; i < 3; i++)
                if (bones[i] && Quaternion.Angle(bones[i].localRotation, writtenLocal[i]) < 0.01f) bones[i].localRotation = baseLocal[i];
            wroteBones = false;
        }

        void OnDisable()
        {
            Update();
            if (weaponTouched) RestoreWeapon();
            IdleWeight = RunWeight = WallWeight = 0f;
        }

        void LateUpdate()
        {
            if(!dragonBasics)dragonBasics=GetComponent<LegendsAscend.Combat.Powers.Dragon.DragonBasicCombo>();
            RefreshHandAxes();
            float dt = Time.deltaTime;
            bool equipped = Equipped;
            bool reaching = Invocation.IsMovingInvocation && Invocation.StationaryLowInvocation &&
                Locomotion.enabled && !Swinging && !Invocation.ExternalLock && (!reaction || reaction.VisualWeight < 0.01f);
            if(reaching)
            {
                // Reach down to the independent materialisation point. Do not start the shoulder pose before grabbing.
                summonCarry=1f; GroundWeight=1f; RunFraction=0f;
                IdleWeight=RunWeight=WallWeight=0f;
                for(int i=0;i<3;i++)baseLocal[i]=bones[i].localRotation;
                float reachTime=Mathf.Min(Invocation.Settings.LowReachTime,Invocation.Settings.MovingGrabTime*0.8f);
                float reach=Smoother(Mathf.Clamp01(Invocation.InvocationTime/Mathf.Max(0.01f,reachTime)));
                PoseLowReach(reach);
                for(int i=0;i<3;i++)writtenLocal[i]=bones[i].localRotation;
                wroteBones=true;
                return;
            }
            if(!equipped)summonCarry=0f;
            else summonCarry=Mathf.MoveTowards(summonCarry,0f,dt/Mathf.Max(0.05f,Invocation.Settings.LowToShoulderTime));
            bool locoOn = Locomotion.enabled;
            bool grounded = !Locomotion.IsAirborne && !Locomotion.IsWallRunning && !Locomotion.IsVaulting && !Locomotion.IsRolling && !Locomotion.IsMantling;
            // Jump clips animate the unarmed hand. Keep the carry pose through ordinary airtime
            // instead of fading back to that hand and resetting the weapon's grip orientation.
            // Freeze the idle/run mix in air so releasing WASD does not swing the sword to the shoulder.
            // Wall run with the wall on the LEFT: the left hand grabs, the sword hand is free. Keep the carry pose too,
            // otherwise the wall-run clip swings the armed hand and the sword snaps back to its rest rotation.
            // (Wall on the right side keeps the existing wall-stab behaviour.)
            bool rightHandGrab = Locomotion.WallGrabActive && !Locomotion.WallGrabIsLeft;
            bool wallOnLeft = Locomotion.IsWallRunning && (RunPoseOnWall || (!rightHandGrab && Vector3.Dot(Locomotion.WallRunNormal, Locomotion.transform.right) > -0.2f));
            wallCarry = Mathf.MoveTowards(wallCarry, wallOnLeft ? 1f : 0f, dt / GroundBlendTime);
            bool airborneCarry = (Locomotion.IsAirborne || wallOnLeft) && (!Locomotion.IsWallRunning || wallOnLeft) &&
                                 !Locomotion.IsVaulting && !Locomotion.IsRolling && !Locomotion.IsMantling;
            float speed = locoOn ? Locomotion.HorizontalVelocity.magnitude : 0f;
            // A pivot brakes to zero speed. Keep the carry pose through that brake and its
            // acceleration instead of briefly switching to the shoulder and exposing the run clip.
            bool pivotCarry = (Locomotion.IsTurning || Locomotion.IsTurnRecovering) && RunFraction > 0.5f;
            // caminando, la espada va al hombro como en reposo (10-12-2026)
            bool running = equipped && grounded && !Swinging && locoOn && !Locomotion.IsWalkGait && (speed > RunSpeedThreshold || pivotCarry);
            bool idle = equipped && grounded && !Swinging && !running && locoOn;
            bool wall = equipped && !Swinging && Locomotion.WallGrabActive && !Locomotion.WallGrabIsLeft && !RunPoseOnWall;

            float outTime = equipped ? GroundBlendTime : UnequipBlendTime;
            bool ground = idle || running || (equipped && airborneCarry && !Swinging && locoOn);
            if (Invocation.IsInvoking && !Invocation.IsMovingInvocation) slowToShoulder = true;              // the next shoulder rest comes from the summon
            else if (!ground || GroundWeight >= 1f) slowToShoulder = false;
            float groundIn = slowToShoulder ? EquipToShoulderTime : GroundBlendTime;
            GroundWeight = Mathf.MoveTowards(GroundWeight, ground ? 1f : 0f, dt / (ground ? groundIn : outTime));
            if (ground && grounded) RunFraction = Mathf.MoveTowards(RunFraction, running ? 1f : 0f, dt / GroundBlendTime);
            // Landing rolls temporarily hide this pose. Retain the armed carry selection so
            // a pivot immediately after the roll cannot restart from the unarmed/idle blend.
            else if (!equipped && GroundWeight <= 0f) RunFraction = 0f;
            // low summon while running: the arm goes straight to the run carry (no detour through the shoulder rest)
            if (Invocation.IsMovingInvocation && running) RunFraction = 1f;
            // same pose as the ground run on the wall, even if the wall run started from a near-standstill push
            if (RunPoseOnWall && equipped && Locomotion.IsWallRunning) RunFraction = Mathf.MoveTowards(RunFraction, 1f, dt / GroundBlendTime);
            wallDrag = Mathf.MoveTowards(wallDrag, RunPoseOnWall && Locomotion.IsWallRunning ? 1f : 0f, dt / GroundBlendTime);
            IdleWeight = GroundWeight * (1f - RunFraction); RunWeight = GroundWeight * RunFraction;
            // follows the grab IK's own (already faded) weight, rate-limited: no jump when the grab ends
            WallWeight = Mathf.MoveTowards(WallWeight, wall ? Locomotion.WallGrabWeight : 0f, dt / (equipped ? WallBlendTime : UnequipBlendTime));
            float cover = Combo ? Combo.OutputWeight : 0f;   // the combo fades out over the Animator; the arm pose fades in under it
            if(dragonBasics)cover=Mathf.Max(cover,dragonBasics.OutputWeight);
            cover = Mathf.Max(cover, ExternalCover);   // 03-12: the sword guard owns the arm while it is visible
            // The reaction owns the arm while its overlay is visible; carry fades underneath it.
            if (reaction) cover = Mathf.Max(cover, reaction.VisualWeight);
            float wg = Smoother(GroundWeight) * (1f - cover), fr = Smooth(RunFraction);
            float ww = Smooth(WallWeight) * (1f - (reaction ? reaction.VisualWeight : 0f));

            bool any = wg > 0.001f || ww > 0.001f;
            if (!any) { hasLastHand = hasMixHand = hasLimHand = hasLimSword = false; if (weaponTouched && !Attacking) EaseWeaponToRest(); return; }
            for (int i = 0; i < 3; i++) baseLocal[i] = bones[i].localRotation;

            // idle and run are ONE pose interpolated by their weights: a continuous path when starting / stopping
            if (wg > 0.001f) PoseGround(wg, fr);
            if (ww > 0.001f) PoseWallStab(wall, ww);

            for (int i = 0; i < 3; i++) writtenLocal[i] = bones[i].localRotation;
            wroteBones = true;
        }

        // Shoulder rest (idle) and sword drag (run) blended as a single target.
        void PoseGround(float total, float f)
        {
            Transform root = Locomotion.transform;
            Vector3 Rel(Vector3 v) => root.right * v.x + root.up * v.y + root.forward * v.z;
            Vector3 S = upper.position;
            float wc = RunPoseOnWall ? 0f : Smooth(wallCarry);   // RunPoseOnWall: the plain run carry values
            Vector3 runHand = Vector3.Lerp(RunHandOffset, WallRunHandOffset, wc);
            Vector3 runElbow = Vector3.Lerp(RunElbowDir, WallRunElbowDir, wc);
            Vector3 runBlade = Vector3.Lerp(RunBladeDir, WallRunBladeDir, wc);
            Vector3 wrist = S + Rel(Vector3.Lerp(IdleWrist, runHand, f)) * armLength;
            // Lift around the outside of the ribs, with zero displacement at both carry endpoints.
            wrist += root.right * (Mathf.Sin(f * Mathf.PI) * armLength * 0.16f);
            Vector3 elbow = S + Rel(Vector3.Lerp(IdleElbowHint, runElbow, f)) * armLength;
            Vector3 lowWrist=Vector3.zero;Quaternion lowHand=Quaternion.identity,lowSword=Quaternion.identity;
            bool fromSummon=summonCarry>0f && LowReachTarget(out lowWrist,out lowHand,out lowSword);
            float lift=Smoother(summonCarry);
            if(fromSummon)
            {
                wrist=Vector3.Lerp(wrist,lowWrist,lift);
                // A small outside arc clears the ribs while bringing the blade to the shoulder.
                wrist+=root.right*(Mathf.Sin(lift*Mathf.PI)*armLength*0.12f);
            }
            Vector3 runBladeWorld = Rel(runBlade).normalized;
            float wd = Smooth(wallDrag);
            if (wd > 0.001f)
            {   // wall run: the root is turned relative to the heading, so the run carry (root axes) pushed the hand away
                // from the wall. Build the relaxed drag in the WALL frame instead: arm hanging back/down along the wall,
                // hand never pulled off the wall on the sword side, blade trailing behind parallel to the wall.
                Vector3 n = Locomotion.WallRunNormal, h = Locomotion.WallRunHeadingDir;
                // body frame on the horizontal plane: the arm must clear the hips and legs, not only the wall
                Vector3 back = -Vector3.ProjectOnPlane(h, Vector3.up); if (back.sqrMagnitude < 1e-4f) back = -Vector3.ProjectOnPlane(root.forward, n); back.Normalize();
                // running straight UP the wall: "behind" is down along the wall (the horizontal heading vanishes and the
                // old fallback pointed off the wall, folding the arm onto the chest). Diagonal/side runs are unchanged.
                float vertical = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 0.98f, Mathf.Abs(h.y)));
                if (vertical > 0f) { Vector3 alongWall = -Vector3.ProjectOnPlane(h, n); if (alongWall.sqrMagnitude > 1e-4f) back = Vector3.Slerp(back, alongWall.normalized, vertical).normalized; }
                Vector3 side = Vector3.ProjectOnPlane(root.right, Vector3.up).normalized;
                Vector3 hangDir = (side * WallDragSide + back * WallDragBack - Vector3.up * WallDragDown).normalized;
                Vector3 elbowDir = (side * 0.8f + back * 0.45f - Vector3.up * 0.25f).normalized;
                Vector3 drag = (back * WallBladeBack - Vector3.up * WallBladeDown + side * WallBladeSide).normalized;
                // never into the wall: limit how far the hand/blade go toward it (one ray from the shoulder)
                float room = 0.6f;
                if (Physics.Raycast(S, -n, out RaycastHit wh, 1.5f, WallClearanceMask, QueryTriggerInteraction.Ignore) && !wh.collider.transform.IsChildOf(root))
                    room = Mathf.Max(0f, wh.distance - WallClearance);
                Vector3 handOffset = hangDir * (armLength * 0.97f);
                float into = Vector3.Dot(handOffset, -n);
                if (into > room) handOffset += n * (into - room);
                if (Vector3.Dot(drag, -n) > 0f) drag = Vector3.ProjectOnPlane(drag, n).normalized;   // blade parallel to the wall at most
                wrist = Vector3.Lerp(wrist, S + handOffset, wd);
                elbow = Vector3.Lerp(elbow, S + elbowDir * armLength, wd);
                runBladeWorld = Vector3.Slerp(runBladeWorld, drag, wd);
            }
            if (!TwoBoneIK(wrist, elbow, total, out Vector3 elbowT, out Vector3 wristT)) return;
            // everything below uses the TARGET arm (stable), not the partially blended one
            Vector3 restBlade = (S + Rel(ShoulderRestPoint) * armLength) - wristT;
            restBlade = restBlade.sqrMagnitude > 1e-6f ? restBlade.normalized : runBladeWorld;
            Vector3 forearm = wristT - elbowT;
            // shoulder rest: normal grip; run: (optionally) reverse grip. Both targets are blended on a continuous arc,
            // so going from one to the other the fist turns over smoothly instead of flipping.
            bool okRest = GripTarget(0, restBlade, IdleMaxWristBend, forearm, false, out Quaternion handRest, out Quaternion swordRest);
            if (okRest && IdleFlatToFront > 0f)
            {   // turn the flat of the blade toward the front on the shoulder (weapon local Z is the flat normal)
                Vector3 bladeR = swordRest * Vector3.up, flatR = swordRest * Vector3.forward;
                Vector3 front = Vector3.ProjectOnPlane(root.forward, bladeR);
                if (front.sqrMagnitude > 1e-6f) swordRest = Quaternion.LookRotation(Vector3.Slerp(flatR, front.normalized, IdleFlatToFront), bladeR);
            }
            bool okRun = GripTarget(1, runBladeWorld, RunMaxWristBend, forearm, RunReverseGrip, out Quaternion handRun, out Quaternion swordRun);
            if (okRun && RunBladeFollowsArm)
            {
                Vector3 blade = Vector3.Slerp((wristT - S).normalized, runBladeWorld, wd);   // on the wall: the drag direction, not the arm line
                Vector3 flat = Vector3.ProjectOnPlane(swordRun * Vector3.forward, blade);
                if (flat.sqrMagnitude < 1e-6f) flat = Vector3.ProjectOnPlane(root.up, blade);
                swordRun = Quaternion.LookRotation(flat.normalized, blade);
            }
            if (!okRest && !okRun) return;
            if (!okRest) { handRest = handRun; swordRest = swordRun; }
            if (!okRun) { handRun = handRest; swordRun = swordRest; }
            // Solve ONE anatomical grip along the carry arc. Interpolating the hand and blade
            // separately (and then redirecting only the running blade along the arm) tears the
            // handle out of the fist. The wrist limit also applies to RunBladeFollowsArm.
            Quaternion desiredSword = OutsidePath(swordRest, swordRun, f);
            // 03-12 user: the calibrated limit (minus palmAxisSkew) stood the blade up on the shoulder and lifted the run
            // drag off the floor; the carry keeps its designed look while hand and blade stay coupled.
            float bendLimit = Mathf.Lerp(RestCarryBend, RunDragBend, f);
            if (!GripTarget(3, desiredSword * Vector3.up, bendLimit, forearm, false,
                    out Quaternion handT, out Quaternion swordT)) return;
            // Optional reverse grip rolls the HAND and the same blade frame together.
            Quaternion gripInSword = GripHandOffset(RunReverseGrip ? f : 0f);
            if (fromSummon) swordT = OutsidePath(lowSword, swordT, 1f - lift);
            swordT = RateLimit(swordT, ref limSwordLocal, ref hasLimSword);
            // A turn-rate limiter cannot override anatomy when the forearm itself moves.
            if (!GripTarget(3, swordT * Vector3.up, bendLimit, hand.position - lower.position,
                    false, out handT, out swordT)) return;
            limSwordLocal = Quaternion.Inverse(root.rotation) * swordT;
            handT = swordT * gripInSword;
            ApplyCoupledGrip(handT, swordT, total);

        }

        float wallCarry, wallDrag;
        bool LowReachTarget(out Vector3 wrist,out Quaternion handRotation,out Quaternion swordRotation)
        {
            wrist=Vector3.zero;handRotation=swordRotation=Quaternion.identity;
            var socket=Invocation.Weapon.GripSocket;
            if(!socket||socket.parent!=hand||!Invocation.TryGetLowGrip(out Vector3 grip,out swordRotation))return false;
            Vector3 wantedBlade = swordRotation * Vector3.up;
            Transform root = Locomotion.transform;
            Vector3 hint = upper.position + (root.right * 0.8f - root.up * 0.45f + root.forward * 0.12f) * armLength;
            // Solve the same independent low target before attachment and throughout the lift.
            // Iteration compensates the actual palm/socket offset without bending the wrist to
            // match a blade direction that is impossible for the extended arm.
            for (int i = 0; i < 4; i++)
            {
                handRotation = swordRotation * GripHandOffset(0f);
                wrist = grip - handRotation * Vector3.Scale(socket.localPosition, hand.lossyScale);
                if (!SolveArmTarget(wrist, hint, out Vector3 elbowT, out Vector3 wristT) ||
                    !GripTarget(4, wantedBlade, Mathf.Max(0f, IdleMaxWristBend - palmAxisSkew), wristT - elbowT, false,
                        out handRotation, out swordRotation)) return false;
            }
            wrist = grip - handRotation * Vector3.Scale(socket.localPosition, hand.lossyScale);
            return true;
        }
        void PoseLowReach(float w)
        {
            if(!LowReachTarget(out Vector3 wrist,out Quaternion rotation,out Quaternion blade))return;
            Transform r=Locomotion.transform;
            Vector3 hint=upper.position+(r.right*0.8f-r.up*0.45f+r.forward*0.12f)*armLength;
            if(TwoBoneIK(wrist,hint,w,out _,out _))hand.rotation=Quaternion.Slerp(hand.rotation,rotation,w);
            // Keep the free sword and reaching hand in the same anatomical frame before the grab.
            if (!Invocation.Weapon.IsHeld) Invocation.Weapon.transform.rotation = blade;
        }
        // Sword Y runs across the closed fist; sword Z continues wrist -> knuckles.
        // This relation is constant in hand space, including every partial carry transition.
        Quaternion GripHandOffset(float reverse)
        {
            Quaternion normal = Quaternion.LookRotation(Vector3.up, Vector3.forward) * Quaternion.Inverse(handAxesLocal);
            Quaternion reversed = Quaternion.LookRotation(Vector3.down, Vector3.forward) * Quaternion.Inverse(handAxesLocal);
            return Quaternion.Slerp(normal, reversed, reverse);
        }

        void ApplyCoupledGrip(Quaternion handWorld, Quaternion swordWorld, float weight)
        {
            Quaternion swordInHand = Quaternion.Inverse(handWorld) * swordWorld;
            hand.rotation = BlendContinuous(hand.rotation, handWorld, weight, ref lastHand, ref hasLastHand);
            var weapon = Invocation.Weapon;
            if (!weapon || !weapon.IsHeld) return;
            Transform t = weapon.transform;
            Quaternion local = Quaternion.Inverse(t.parent.rotation) * hand.rotation * swordInHand;
            // Fade out underneath the combo's current alignment; never filter the held sword
            // independently of the hand, which introduces a visible lag through the fingers.
            t.localRotation = Attacking ? Quaternion.Slerp(t.localRotation, local, weight) : local;
            limApplyLocal = t.localRotation; hasLimApply = true; weaponTouched = true;
        }

        Quaternion limHandLocal, limSwordLocal, limApplyLocal; bool hasLimHand, hasLimSword, hasLimApply;
        Quaternion RateLimit(Quaternion world, ref Quaternion lastLocal, ref bool has)
        {
            Quaternion rootRot = Locomotion.transform.rotation;
            Quaternion local = Quaternion.Inverse(rootRot) * world;
            if (has && MaxPoseTurnRate > 0f) local = Quaternion.RotateTowards(lastLocal, local, MaxPoseTurnRate * Time.deltaTime);
            lastLocal = local; has = true;
            return rootRot * local;
        }

        void PoseWallStab(bool live, float w)
        {
            if (live)
            {
                Vector3 n = Locomotion.WallRunNormal, heading = Locomotion.WallRunHeadingDir;
                if (n.sqrMagnitude > 1e-6f && heading.sqrMagnitude > 1e-6f)
                {
                    n.Normalize();
                    heading = Vector3.ProjectOnPlane(heading, n).normalized;
                    // Carry the grip behind the shoulder. The ordinary wall-grab point jumps forward on
                    // every reach cycle, so using it as the sword target makes the armed hand jerk forward.
                    Vector3 shoulder = upper.position;
                    float wallDistance = Vector3.Dot(shoulder - Locomotion.WallGrabPoint, n);
                    lastWallGrip = shoulder - heading * 0.22f - n * (wallDistance - 0.10f) - Vector3.up * 0.14f;
                    lastStabBlade = (-heading * Mathf.Max(0.1f, StabAlongHeading) - n * Mathf.Max(0f, StabInto) * 0.16f).normalized;
                }
            }
            if (lastStabBlade.sqrMagnitude < 1e-6f) return;
            Vector3 elbowHint = upper.position + Locomotion.WallRunNormal * StabElbowOut - Locomotion.WallRunHeadingDir * 0.15f - Vector3.up * 0.2f;
            if (!TwoBoneIK(lastWallGrip, elbowHint, w, out Vector3 elbowT, out Vector3 wristT)) return;
            OrientHandAndSword(lastStabBlade, WallMaxWristBend, w, wristT - elbowT);
        }

        bool SolveArmTarget(Vector3 target, Vector3 hint, out Vector3 elbow, out Vector3 wrist)
        {
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            elbow = b; wrist = c;
            float la = Vector3.Distance(a, b), lb = Vector3.Distance(b, c);
            if (la < 1e-4f || lb < 1e-4f) return false;
            Vector3 toT = target - a;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 1e-3f, (la + lb) * 0.999f);
            Vector3 dir = toT.sqrMagnitude > 1e-8f ? toT.normalized : (c - a).normalized;
            Vector3 bend = Vector3.ProjectOnPlane(hint - a, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(b - a, dir);
            if (bend.sqrMagnitude < 1e-6f) return false;
            bend.Normalize();
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            elbow = a + dir * (la * cosA) + bend * (la * Mathf.Sqrt(1f - cosA * cosA));
            wrist = a + dir * d;
            return true;
        }

        bool TwoBoneIK(Vector3 target, Vector3 hint, float w, out Vector3 elbow, out Vector3 wrist)
        {
            if (!SolveArmTarget(target, hint, out elbow, out wrist)) return false;
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            Quaternion qa = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            upper.rotation = Quaternion.Slerp(upper.rotation, qa, w);
            b = lower.position; c = hand.position;
            Vector3 want = Vector3.Lerp(c, wrist, w) - b;
            if (want.sqrMagnitude > 1e-8f) lower.rotation = Quaternion.FromToRotation(c - b, want) * lower.rotation;
            return true;
        }

        // Deterministic wrist + sword: nothing is inherited from the animated hand, so no twist creeps in while running.
        // The knuckles continue the forearm (straight wrist); the blade lies across the fist and may leave that line by
        // maxBend degrees toward the wanted direction; the sword's roll is defined by the same frame.
        void OrientHandAndSword(Vector3 wanted, float maxBend, float w, Vector3 forearm)
        {
            if (!GripTarget(2, wanted, maxBend, forearm, false, out Quaternion handWorld, out Quaternion swordWorld)) return;
            hand.rotation = BlendContinuous(hand.rotation, handWorld, w, ref lastHand, ref hasLastHand);
            ApplySword(swordWorld, w);
        }

        // World rotations of the hand and the sword for a wanted blade direction. Straight wrist: the knuckles continue
        // the forearm; the blade lies across the fist and may leave that line by maxBend degrees. Normal grip: the blade
        // leaves the fist on the index side; reverse grip: on the pinky side.
        // Last blade-across direction per solver (rest/run/wall/carry/low summon), in character space.
        readonly Vector3[] lastAcrossLocal = new Vector3[5];
        readonly bool[] hasLastAcross = new bool[5];
        readonly Vector3[] lastKnucklesLocal = new Vector3[5];
        readonly bool[] hasLastKnuckles = new bool[5];

        bool GripTarget(int slot, Vector3 wanted, float maxBend, Vector3 forearm, bool reverse, out Quaternion handWorld, out Quaternion swordWorld)
        {
            handWorld = swordWorld = Quaternion.identity;
            if (forearm.sqrMagnitude < 1e-8f || wanted.sqrMagnitude < 1e-8f) return false;
            forearm.Normalize();
            Vector3 across = Vector3.ProjectOnPlane(wanted, forearm);
            // Near-singular case: the wanted blade is almost parallel to the forearm (run carry, wall runs). The tiny
            // projection then flips side from one frame to the next and the wrist/sword turn ~180 deg in one frame.
            // Blend towards last frame's direction while the projection is weak, so the solution stays continuous.
            Transform root = Locomotion.transform;
            float strength = across.magnitude / wanted.magnitude;
            if (hasLastAcross[slot] && strength < 0.35f)
            {
                Vector3 prev = Vector3.ProjectOnPlane(root.TransformDirection(lastAcrossLocal[slot]), forearm);
                if (prev.sqrMagnitude > 1e-6f)
                {
                    prev.Normalize();
                    if (Vector3.Dot(across, prev) < 0f) across = Vector3.zero;   // never let a weak projection flip sides
                    across = Vector3.Lerp(prev * wanted.magnitude * 0.35f, across, strength / 0.35f);
                }
            }
            if (across.sqrMagnitude < 1e-6f) across = Vector3.ProjectOnPlane(Locomotion.transform.up, forearm);
            if (across.sqrMagnitude < 1e-6f) return false;
            across.Normalize();
            lastAcrossLocal[slot] = root.InverseTransformDirection(across); hasLastAcross[slot] = true;
            float deviation = Vector3.Angle(across, wanted);
            Vector3 blade = Vector3.RotateTowards(across, wanted, Mathf.Deg2Rad * Mathf.Min(deviation, maxBend), 0f).normalized;
            Vector3 knuckles = Vector3.ProjectOnPlane(forearm, blade);
            // same singularity for the knuckle axis (forearm ~ parallel to the blade in the reverse run grip)
            float kStrength = knuckles.magnitude;
            if (hasLastKnuckles[slot] && kStrength < 0.35f)
            {
                Vector3 prevK = Vector3.ProjectOnPlane(root.TransformDirection(lastKnucklesLocal[slot]), blade);
                if (prevK.sqrMagnitude > 1e-6f)
                {
                    prevK.Normalize();
                    if (Vector3.Dot(knuckles, prevK) < 0f) knuckles = Vector3.zero;
                    knuckles = Vector3.Lerp(prevK * 0.35f, knuckles, kStrength / 0.35f);
                }
            }
            if (knuckles.sqrMagnitude < 1e-6f) return false;
            knuckles.Normalize();
            lastKnucklesLocal[slot] = root.InverseTransformDirection(knuckles); hasLastKnuckles[slot] = true;
            handWorld = Quaternion.LookRotation(reverse ? -blade : blade, knuckles) * Quaternion.Inverse(handAxesLocal);
            swordWorld = Quaternion.LookRotation(knuckles, blade);
            return true;
        }

        void ApplySword(Quaternion swordWorld, float w)
        {
            var weapon = Invocation.Weapon; if (!weapon || !weapon.IsHeld) return;
            Transform t = weapon.transform;
            weaponTouched = true;
            // base: this frame's combo alignment while the combo fades out, otherwise the socket rest (identity)
            Quaternion from = Attacking ? t.localRotation : Quaternion.identity;
            // every pose change of the sword (summon -> shoulder, combo -> idle, idle <-> run, wall) swings OUTSIDE the body
            Quaternion world = OutsidePath(t.parent.rotation * from, swordWorld, w);
            Quaternion local = Quaternion.Inverse(t.parent.rotation) * world;
            // same anti-flip limit on the final grip rotation (partial weights, e.g. while a vault fades the pose out)
            if (hasLimApply && MaxPoseTurnRate > 0f && !Attacking) local = Quaternion.RotateTowards(limApplyLocal, local, MaxPoseTurnRate * Time.deltaTime);
            limApplyLocal = local; hasLimApply = true;
            t.localRotation = local;
        }

        // Pose fully faded: bring the grip back to its socket rest at the limited turn rate instead of snapping.
        void EaseWeaponToRest()
        {
            var weapon = Invocation.Weapon;
            if (!weapon || !weapon.IsHeld || !hasLimApply || MaxPoseTurnRate <= 0f) { RestoreWeapon(); return; }
            Quaternion local = Quaternion.RotateTowards(limApplyLocal, Quaternion.identity, MaxPoseTurnRate * Time.deltaTime);
            weapon.transform.localRotation = local; limApplyLocal = local;
            if (Quaternion.Angle(local, Quaternion.identity) < 0.5f) RestoreWeapon();
        }

        void RestoreWeapon()
        {
            var weapon = Invocation.Weapon;
            if (weapon && weapon.IsHeld) weapon.transform.localRotation = Quaternion.identity;
            weaponTouched = false; hasLimApply = false;
        }

        // Blade direction path from a to b that goes around the outside of the body (through SwingVia: out to the right side, slightly back, away from the face) instead of the
        // shortest arc, which can pass through the torso/head. Roll (the blade's flat) follows its own interpolation.
        Quaternion OutsidePath(Quaternion a, Quaternion b, float w)
        {
            if (w >= 0.999f) return b;
            if (w <= 0.001f) return a;
            Transform r = Locomotion.transform;
            Vector3 O = (r.right * SwingVia.x + r.up * SwingVia.y + r.forward * SwingVia.z).normalized;
            Vector3 A = a * Vector3.up, B = b * Vector3.up;
            Vector3 blade;
            if (Vector3.Angle(A, B) < 25f) blade = Vector3.Slerp(A, B, w);
            else
            {
                Vector3 mid = (A + B).sqrMagnitude > 1e-4f ? (A + B).normalized : O;
                Vector3 via = (mid * 0.35f + O).normalized;   // always swing through the outside
                blade = w < 0.5f ? Vector3.Slerp(A, via, w * 2f) : Vector3.Slerp(via, B, (w - 0.5f) * 2f);
            }
            blade.Normalize();
            Vector3 fwd = Vector3.ProjectOnPlane(Vector3.Slerp(a * Vector3.forward, b * Vector3.forward, w), blade);
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.ProjectOnPlane(r.forward, blade);
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.ProjectOnPlane(r.right, blade);
            return Quaternion.LookRotation(fwd.normalized, blade);
        }

        // Slerp picks the shortest arc, which flips side in one frame when the two rotations pass 180 deg apart during a
        // partial blend. Here the arc (short or long) closest to last frame's result is kept, so the blend never jumps;
        // at w = 0 / 1 the result is exactly a / b.
        static Quaternion BlendContinuous(Quaternion a, Quaternion b, float w, ref Quaternion last, ref bool hasLast)
        {
            if (w >= 0.999f) { last = b; hasLast = true; return b; }
            if (w <= 0.001f) { hasLast = false; return a; }
            Quaternion rel = Quaternion.Inverse(a) * b;
            rel.ToAngleAxis(out float angle, out Vector3 axis);
            if (float.IsNaN(angle) || axis.sqrMagnitude < 1e-8f || angle < 1e-3f) { last = b; hasLast = true; return Quaternion.Slerp(a, b, w); }
            float shortA = angle > 180f ? angle - 360f : angle;
            float longA = shortA > 0f ? shortA - 360f : shortA + 360f;
            Quaternion qs = a * Quaternion.AngleAxis(shortA * w, axis);
            Quaternion r = qs;
            if (hasLast)
            {
                Quaternion ql = a * Quaternion.AngleAxis(longA * w, axis);
                if (Quaternion.Angle(ql, last) < Quaternion.Angle(qs, last)) r = ql;
            }
            last = r; hasLast = true;
            return r;
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);
        static float Smoother(float x) => x * x * x * (x * (x * 6f - 15f) + 10f);   // gentle start and arrival
        static Transform Find(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = Find(c, n); if (r) return r; }
            return null;
        }
    }
}
