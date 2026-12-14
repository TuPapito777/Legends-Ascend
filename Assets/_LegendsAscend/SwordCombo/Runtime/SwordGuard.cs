using System;
using LegendsAscend.Combat;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Testing;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace LegendsAscend.Presentation.SwordCombo
{
    /// <summary>
    /// Sword guard of the protagonist (03-12-2026, user): hold the right mouse button with the sword equipped and on the
    /// ground. The body plays «Standing Block Idle» (retargeted, Generic) through its own PlayableGraph output (the scene's
    /// Animator Controller is not modified); a frontal hit is blocked completely (Health asks <see cref="IDamageGuard"/>):
    /// no damage, no hit reaction, «Standing Block React Large» plays, a short pushback and purple sparks on the blade.
    /// The blade is held across the body: the right fist turns so the blade rests on the left palm, flat toward the front,
    /// and the left palm is pulled onto the blade (two-bone IK) when the clip leaves it off. Locomotion keeps owning the
    /// capsule (zero move input while guarding); the guard never moves the root except the blocked-hit pushback.
    /// Values are provisional (<see cref="SwordGuardSettings"/>).
    /// </summary>
    [DefaultExecutionOrder(13000), DisallowMultipleComponent]
    public sealed class SwordGuard : MonoBehaviour, IDamageGuard
    {
        public SwordGuardSettings Settings;
        public SwordComboAttack Combo;
        public SwordArmPoser ArmPoser;

        public bool IsGuarding => guarding;
        /// <summary>0..1 visible weight of the guard pose.</summary>
        public float Weight => weight;
        public bool IsReacting => reactTime[0] >= 0f || reactTime[1] >= 0f;
        public int BlockedHits { get; private set; }
        public int RejectedHits { get; private set; }
        /// <summary>Blocked hit: contact point on the blade, attacker direction (from the guard toward the attacker).</summary>
        public event Action<Vector3, Vector3> Blocked;

        Animator animator; ProtagonistaTestLocomotion loco; CharacterController body; SwordInvocationController invocation;
        Health health; LegendsAscend.SkillV.SkillVAbility skillV; LegendsAscend.SwordFlash.SwordFlashAbility skillC;
        LegendsAscend.SwordThrow.SwordThrowAbility skillZ; CombatReaction reaction;
        PlayableGraph graph; AnimationPlayableOutput output; AnimationMixerPlayable mixer; AnimationClipPlayable idle;
        readonly AnimationClipPlayable[] react = new AnimationClipPlayable[2];   // Codex #7: two channels, a new block crossfades instead of rewinding
        InputAction action;
        Transform rHand, lHand, lUpper, lLower;
        bool guarding, inputOwned, ready;
        float weight, idleTime, pushLeft, flatSign = 1f;
        readonly float[] reactW = new float[2], reactTime = { -1f, -1f }; int reactCur;
        Vector3 pushDir, faceDir; bool facing;

        void Awake()
        {
            if (!Combo) Combo = GetComponent<SwordComboAttack>();
            if (!ArmPoser) ArmPoser = GetComponent<SwordArmPoser>();
            if (!Settings) Settings = Resources.Load<SwordGuardSettings>(SwordGuardSettings.ResourcePath);
            if (!Combo || !Settings || !Settings.IdleClip || !Settings.ReactClip) { enabled = false; return; }
            animator = Combo.Animator; loco = Combo.Locomotion; body = Combo.Body; invocation = Combo.Invocation;
            health = GetComponent<Health>(); reaction = GetComponent<CombatReaction>();
            skillV = GetComponent<LegendsAscend.SkillV.SkillVAbility>();
            skillC = GetComponent<LegendsAscend.SwordFlash.SwordFlashAbility>();
            skillZ = GetComponent<LegendsAscend.SwordThrow.SwordThrowAbility>();
            if (!animator || !loco || !body || !invocation) { enabled = false; return; }
            foreach (var t in animator.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Right_Hand") rHand = t; else if (t.name == "Left_Hand") lHand = t;
                else if (t.name == "Left_UpperArm") lUpper = t; else if (t.name == "Left_LowerArm") lLower = t;
            }
            graph = PlayableGraph.Create(name + "_SwordGuard");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            output = AnimationPlayableOutput.Create(graph, "SwordGuard", animator);
            output.SetWeight(0f);
            mixer = AnimationMixerPlayable.Create(graph, 3);
            output.SetSourcePlayable(mixer);
            idle = AnimationClipPlayable.Create(graph, Settings.IdleClip); idle.SetApplyFootIK(false); idle.SetSpeed(0);
            graph.Connect(idle, 0, mixer, 0); mixer.SetInputWeight(0, 1f);
            for (int i = 0; i < 2; i++)
            {
                react[i] = AnimationClipPlayable.Create(graph, Settings.ReactClip); react[i].SetApplyFootIK(false); react[i].SetSpeed(0);
                graph.Connect(react[i], 0, mixer, 1 + i); mixer.SetInputWeight(1 + i, 0f);
            }
            action = new InputAction("Sword Guard", InputActionType.Button, Settings.Binding);
            ready = true;
        }

        void Start() { if (ready && health) health.ConfigureGuard(this); }

        void OnEnable() { action?.Enable(); }

        void OnDisable()
        {
            action?.Disable();
            guarding = false; weight = 0f; pushLeft = 0f; facing = false;
            for (int i = 0; i < 2; i++) { reactTime[i] = -1f; reactW[i] = 0f; }
            ReleaseInput();
            if (ArmPoser) ArmPoser.ExternalCover = 0f;
            if (output.IsOutputValid()) output.SetWeight(0f);
            if (graph.IsValid() && graph.IsPlaying()) graph.Stop();
        }

        void OnDestroy() { action?.Dispose(); if (graph.IsValid()) graph.Destroy(); }

        bool CanGuard =>
            invocation.IsEquipped && invocation.Weapon && invocation.Weapon.IsHeld && invocation.Weapon.IsVisible && !invocation.IsInvoking &&
            loco.enabled && !loco.IsAirborne && !loco.IsRolling && !loco.IsWallRunning && (body.isGrounded || !loco.IsAirborne) &&
            !(Combo.isActiveAndEnabled && Combo.IsAttacking) &&
            !(skillV && skillV.isActiveAndEnabled && skillV.IsActive) &&
            !(skillC && skillC.isActiveAndEnabled && skillC.State != LegendsAscend.SwordFlash.SwordFlashAbility.Phase.Ready) &&
            !(skillZ && skillZ.isActiveAndEnabled && skillZ.State != LegendsAscend.SwordThrow.SwordThrowAbility.ZState.Equipped) &&
            !(reaction && reaction.Locked);

        void Update()
        {
            if (!ready) return;
            float dt = Time.deltaTime; var s = Settings;
            bool want = action.IsPressed() && (Cursor.lockState == CursorLockMode.Locked || Application.isEditor);
            guarding = want && CanGuard;
            weight = Mathf.MoveTowards(weight, guarding ? 1f : 0f, dt / (guarding ? s.BlendIn : s.BlendOut));
            if (guarding) OwnInput(); else ReleaseInput();
            if (ArmPoser) ArmPoser.ExternalCover = Mathf.SmoothStep(0f, 1f, weight);   // Codex #9: published before the poser runs this frame
            if (weight <= 0f && !IsReacting)
            {
                if (output.IsOutputValid()) output.SetWeight(0f);
                if (graph.IsPlaying()) graph.Stop();
                idleTime = 0f; return;
            }
            if (!graph.IsPlaying()) graph.Play();
            // face where the camera looks (aim the guard), only while holding it
            var cam = Camera.main;
            if (guarding && cam && s.FaceCameraSpeed > 0f)
            {
                Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                if (f.sqrMagnitude > 1e-4f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(f.normalized, Vector3.up), s.FaceCameraSpeed * dt);
            }
            // a blocked hit turns the guard to face its attacker (03-12 user)
            if (facing && faceDir.sqrMagnitude > 1e-4f)
            {
                var goal = Quaternion.LookRotation(faceDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, s.FaceAttackerSpeed * dt);
                if (Quaternion.Angle(transform.rotation, goal) < .5f) facing = false;
            }
            idleTime += dt;
            idle.SetTime(Mathf.Repeat(idleTime, Mathf.Max(.01f, s.IdleClip.length)));
            float len = s.ReactClip.length, rsum = 0f;
            for (int i = 0; i < 2; i++)
            {
                if (reactTime[i] < 0f) { reactW[i] = 0f; continue; }
                reactTime[i] += dt * s.ReactSpeed;
                // the older channel fades out under the newer one; each fades out near its own end
                bool leaving = i != reactCur || reactTime[i] >= len - s.ReactOutBlend * s.ReactSpeed;
                reactW[i] = Mathf.MoveTowards(reactW[i], leaving ? 0f : 1f, dt / (leaving ? (i != reactCur ? s.ReactBlend : s.ReactOutBlend) : s.ReactBlend));
                react[i].SetTime(Mathf.Min(reactTime[i], len));
                if ((reactTime[i] >= len || i != reactCur) && reactW[i] <= 0f) reactTime[i] = -1f;
                rsum += reactW[i];
            }
            if (rsum > 1f) { reactW[0] /= rsum; reactW[1] /= rsum; rsum = 1f; }
            mixer.SetInputWeight(0, 1f - rsum); mixer.SetInputWeight(1, reactW[0]); mixer.SetInputWeight(2, reactW[1]);
            output.SetWeight(Mathf.SmoothStep(0f, 1f, weight));
            if (pushLeft > 0f && body.enabled)
            {
                float step = Mathf.Min(pushLeft, dt);
                body.Move(pushDir * (s.PushDistance * step / Mathf.Max(.01f, s.PushTime)));
                pushLeft -= step;
            }
        }

        void OwnInput() { if (!inputOwned && loco.ExternalMoveInput == null) { loco.ExternalMoveInput = Vector2.zero; inputOwned = true; } }
        void ReleaseInput() { if (inputOwned && loco) { loco.ExternalMoveInput = null; inputOwned = false; } }

        public bool TryGuard(DamageRequest request)
        {
            if (!ready || !isActiveAndEnabled || !guarding || weight < .5f) return false;
            if (request.AttackName != null && request.AttackName.StartsWith("Env.")) return false;   // Codex #5: lava/environment is not parried
            if (!action.IsPressed() || !CanGuard) return false;   // Codex #4: state of THIS moment, not of the last Update
            Vector3 from = request.Source ? request.Source.transform.position : request.Point;
            Vector3 to = Vector3.ProjectOnPlane(from - transform.position, Vector3.up);
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (to.sqrMagnitude > 1e-4f && Vector3.Angle(fwd, to) > Settings.FrontHalfAngle) { RejectedHits++; return false; }   // from behind: the hit lands
            BlockedHits++;
            if (reactTime[reactCur] >= 0f) reactCur = 1 - reactCur;   // a new block while reacting: crossfade from the current pose
            reactTime[reactCur] = 0f;
            Vector3 dir = to.sqrMagnitude > 1e-4f ? to.normalized : fwd.normalized;
            pushDir = -dir; pushLeft = Settings.PushTime;
            faceDir = dir; facing = Settings.FaceAttackerSpeed > 0f;
            Vector3 contact = ContactPoint(request.Point);
            if (Settings.Effects) BlockFx(contact, dir);
            Blocked?.Invoke(contact, dir);
            return true;
        }

        Vector3 ContactPoint(Vector3 hit)
        {
            var w = invocation.Weapon ? invocation.Weapon.transform : null;
            if (!w) return hit;
            Vector3 a = w.position, b = a + w.up * Settings.BladeLength;
            Vector3 ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(hit - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return Vector3.Lerp(a, b, Mathf.Max(t, .35f));
        }

        void BlockFx(Vector3 p, Vector3 toAttacker)
        {
            float k = Settings.EffectIntensity;
            RefFx.Sparks(p, 22, 3f, 9f, .32f, toAttacker * .9f + Vector3.up * .3f, .8f, .035f);   // sparks thrown back at the attacker
            RefFx.Flare(p, .9f * k, .1f, 1f * k);
            RefFx.Glow(p, .2f, .7f, .12f, .7f * k);
            RefFx.Ring(p, toAttacker, .1f, .55f, .18f, false, .7f * k, true);
            RefFx.Flash(p, 3f * k, 3.5f, .12f);
            RefFx.Shake(.012f);
        }

        void LateUpdate()
        {
            if (!ready) return;
            float w = Mathf.SmoothStep(0f, 1f, weight);
            if (ArmPoser) ArmPoser.ExternalCover = w;
            if (w <= .001f) flatSign = 0f;
            if (w <= .001f) return;
            w *= w;   // 03-12 fluidity: the hand/blade corrections engage once the guard pose has mostly blended in (the left hand jumped 20-29 cm/frame)
            var weapon = invocation.Weapon;
            if (!weapon || !weapon.IsHeld || !rHand || !lHand) return;
            var s = Settings; Transform sword = weapon.transform;
            // 1. the right fist turns so the blade points at the left palm (the blade rests on it)
            Vector3 palm = lHand.position + Vector3.up * s.PalmLift;
            Vector3 want = palm - sword.position;
            if (want.sqrMagnitude > .01f && s.BladeToPalm > 0f)
            {
                Quaternion turn = Quaternion.FromToRotation(sword.up, want.normalized);
                turn.ToAngleAxis(out float ang, out Vector3 axis);
                if (ang > 180f) ang -= 360f;
                ang = Mathf.Clamp(ang * s.BladeToPalm, -s.MaxWristTurn, s.MaxWristTurn);   // never a broken wrist
                rHand.rotation = Quaternion.AngleAxis(ang * w, axis) * rHand.rotation;
            }
            // 2. flat of the blade toward the front (the shortest of the two faces)
            Vector3 blade = sword.up;
            Vector3 front = Vector3.ProjectOnPlane(transform.forward, blade);
            if (front.sqrMagnitude > 1e-4f && s.FlatToFront > 0f)
            {
                Vector3 flat = sword.forward;
                float a1 = Vector3.SignedAngle(flat, front, blade), a2 = Vector3.SignedAngle(flat, -front, blade);
                // Codex #10: keep the chosen face; switch only when the other one is clearly closer (no 108 deg flips)
                if (flatSign == 0f) flatSign = Mathf.Abs(a1) <= Mathf.Abs(a2) ? 1f : -1f;
                else if (flatSign > 0f && Mathf.Abs(a2) + 35f < Mathf.Abs(a1)) flatSign = -1f;
                else if (flatSign < 0f && Mathf.Abs(a1) + 35f < Mathf.Abs(a2)) flatSign = 1f;
                float a = Mathf.Clamp(flatSign > 0f ? a1 : a2, -s.MaxWristTurn, s.MaxWristTurn);
                rHand.rotation = Quaternion.AngleAxis(a * s.FlatToFront * w, blade) * rHand.rotation;
            }
            // 3. the left palm sits on the blade line
            if (s.LeftHandOnBlade > 0f && lUpper && lLower)
            {
                blade = sword.up;
                float t = Mathf.Clamp(Vector3.Dot(palm - sword.position, blade), s.PalmRange.x * s.BladeLength, s.PalmRange.y * s.BladeLength);
                Vector3 target = sword.position + blade * t - Vector3.up * s.PalmLift;
                Vector3 down = Vector3.Lerp(lLower.position - lUpper.position, -Vector3.up * .7f - transform.right * .5f, s.ElbowDown);
                if ((target - lHand.position).sqrMagnitude > 1e-4f) TwoBoneIK(lUpper, lLower, lHand, target, w * s.LeftHandOnBlade, down);
            }
        }

        static void TwoBoneIK(Transform upper, Transform lower, Transform hand, Vector3 target, float w, Vector3 hintDir)
        {
            Quaternion handRot = hand.rotation;
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            float la = (b - a).magnitude, lb = (c - b).magnitude;
            Vector3 toT = target - a; float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
            Vector3 dir = toT.normalized;
            Vector3 hint = Vector3.ProjectOnPlane(hintDir, dir);
            hint = hint.sqrMagnitude > 1e-6f ? hint.normalized : Vector3.Cross(dir, Vector3.up).normalized;
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            Vector3 elbow = a + dir * (la * cosA) + hint * (la * Mathf.Sqrt(1f - cosA * cosA));
            upper.rotation = Quaternion.Slerp(upper.rotation, Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation, w);
            b = lower.position; c = hand.position;
            lower.rotation = Quaternion.Slerp(lower.rotation, Quaternion.FromToRotation(c - b, (a + dir * d) - b) * lower.rotation, w);
            hand.rotation = handRot;   // keep the palm orientation of the clip
        }
    }
}
