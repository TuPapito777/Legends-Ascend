using System;
using System.Collections.Generic;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace LegendsAscend.Presentation.SwordCombo
{
    /// <summary>
    /// PROVISIONAL (pending user approval). Three-hit sword combo for the test protagonist, played on top of the
    /// existing Animator through a separate PlayableGraph output, so the scene's controller is not modified.
    /// Only works with the summoned sword in hand. No damage, hit detection or VFX: presentation and timing only.
    /// While attacking the test locomotion is paused; the optional lunge moves the SAME CharacterController
    /// (collisions respected), replacing the forward travel removed from the clips.
    /// </summary>
    [DefaultExecutionOrder(260)]
    public sealed class SwordComboAttack : MonoBehaviour
    {
        [Serializable] sealed class TravelClip { public string name; public float[] x; public float[] y; }
        [Serializable] sealed class TravelFile { public TravelClip[] clips; }

        public Animator Animator;
        public ProtagonistaTestLocomotion Locomotion;
        public CharacterController Body;
        public SwordInvocationController Invocation;
        [Tooltip("Attack 1, 2, 3 (Generic clips on this rig). Clip i ends on the exact start pose of clip i+1.")]
        public AnimationClip[] Attacks = new AnimationClip[3];
        public TextAsset TravelJson;
        public string Binding = "<Mouse>/leftButton";
        [Tooltip("Only attack while the orbit camera has captured the cursor (the first click captures it).")]
        public bool RequireLockedCursor = true;
        // Another equipped style may reuse this input without competing with the fallback sword combo.
        [NonSerialized] public bool SuppressBasicInput;
        public bool LightPressedThisFrame => (attack != null && attack.WasPressedThisFrame()) ||
            (Invocation && Invocation.Modes && Invocation.Modes.LinkedPress);
        internal void ExitForCombat()
        {
            restartPressedAt = -10f;
            if (IsAttacking && !IsExternal) Stop();
        }
        [Min(0f)] public float BlendIn = 0.08f;
        [Min(0f)] public float BlendOut = 0.28f;
        [Tooltip("Per attack: clip time (s) from which the swing is over (recovery). Moving (WASD) from here ends the combo into the run.")]
        public float[] RecoveryStart = { 11f / 30f, 9f / 30f, 20f / 30f };
        [Tooltip("Per attack: clip time (s) at which an unchained attack starts blending back (avoids holding the final guard pose).")]
        public float[] NaturalEnd = { 13f / 30f, 12f / 30f, 23f / 30f };
        public bool ApplyLunge = true;
        /// <summary>
        /// 03-12-2026 (C «Juicio del Trueno»): during an ability-driven sequence the ability places the body itself (blinks
        /// in the air): no lunge, no gravity, no edge abort, and the last hit holds its natural end until AbortExternal.
        /// Reset when the external sequence ends.
        /// </summary>
        [System.NonSerialized] public bool ExternalNoMotion;
        // Receptor ya alcanzado: limitar solo el avance que lo atravesaría durante una reacción.
        public LegendsAscend.Combat.CombatReaction ContactReaction;
        [Tooltip("Tras el primer impacto el receptor acompaña el avance del combo (mismo desplazamiento y trayectoria) y se mantiene delante, para que los golpes siguientes conecten. Desactivado: el atacante se detiene al contactar (comportamiento anterior).")]
        public bool CarryTarget = false;
        [Tooltip("Apuntado suave: al empezar cada golpe gira hacia el enemigo enganchado o el más cercano dentro del cono (evita pasarse de largo si no se apunta bien).")]
        public bool AutoAim = false;
        [Min(0.5f)] public float AutoAimRange = 3.5f;
        [Range(10f, 180f)] public float AutoAimAngle = 70f;
        [Tooltip("Distancia mínima (m) a la que el avance del golpe se detiene frente al objetivo apuntado.")]
        [Min(0f)] public float AimMinGap = 1.0f;
        [Tooltip("Minimum horizontal gap (m) kept to a hooked enemy that cannot be carried (downed / launched / rising). Provisional.")]
        [Min(0f)] public float HookedMinGap = 1.1f;
        LegendsAscend.Combat.IDamageable aimTarget;
        [Tooltip("Align the held sword with the fist (index→pinky line) while attacking.")]
        public bool AlignSwordToGrip = true;
        [Tooltip("Blender stance hips height of the source clips (m), used to scale the lunge to this character.")]
        public float SourceStanceHipsHeight = 0.5077f;

        [Header("Steering between hits")]
        [Tooltip("Each hit can face a new direction: WASD relative to the camera (read at the click or at the hit start). The root turns fast during SteerWindow and the lunge follows it. Without input the facing is kept.")]
        public bool SteerBetweenHits = false;
        [Min(0f)] public float SteerWindow = 0.12f;
        [Min(0f)] public float SteerTurnSpeed = 1440f;
        [Tooltip("Seconds a direction may be held in the recovery before it cancels the combo into the run (only with steering).")]
        [Min(0f)] public float MoveCancelGrace = 0.12f;
        float moveHeld;
        public int SteerCount { get; private set; }

        // ---- External mode (sword flash C): the same three clips, faster and auto-chained ----
        /// <summary>true while an ability drives the combo (no click, no steering, no move-cancel).</summary>
        public bool IsExternal => external && index >= 0;
        /// <summary>Clip time of the current hit (seconds of the clip, not real time).</summary>
        public float AttackTime => index >= 0 ? time : 0f;
        bool external; float externalSpeed = 1f, externalBlendIn, externalBlendOut, externalChainFraction = 1f;
        float savedBlendIn, savedBlendOut;

        /// <summary>
        /// Starts the three hits for an ability: playback x speed, each hit chains into the next as soon as its
        /// recovery starts (x chainFraction), with short blends; never returns to idle between hits. The normal combo
        /// is untouched (the parameters are restored when the sequence ends). Returns false without an equipped sword.
        /// </summary>
        public bool BeginExternal(float speed, float blendIn, float blendOut, float chainFraction)
        {
            if (!isActiveAndEnabled || !graph.IsValid() || index >= 0 || !Invocation.IsEquipped) return false;   // a disabled combo would never Update
            external = true; externalSpeed = Mathf.Max(.1f, speed); externalChainFraction = Mathf.Clamp(chainFraction, .3f, 1f);
            savedBlendIn = BlendIn; savedBlendOut = BlendOut; BlendIn = blendIn; BlendOut = blendOut;
            Begin(0);
            return true;
        }

        /// <summary>Stops an ability-driven sequence at once (locomotion handed back).</summary>
        public void AbortExternal() { if (external && index >= 0) Stop(); }

        /// <summary>Playback speed of an ability-driven sequence; may change between its hits (C: launcher vs. air cuts).</summary>
        public float ExternalSpeed { get => externalSpeed; set { if (external) externalSpeed = Mathf.Max(.1f, value); } }

        /// <summary>Ends a normal combo that is only blending back (control already returned), so an ability can start now.</summary>
        public void CancelEnding() { if (!external && index >= 0 && ending) Stop(); }

        /// <summary>
        /// Late-recovery cancel for abilities (C/Z/V): once the swing of the current hit is over (RecoveryStart) or the
        /// combo is only blending back, an ability may take over at once. The swing itself is never cancelled.
        /// </summary>
        public bool InAbilityCancelWindow => index >= 0 && !external && (ending || time >= RecoveryStart[index]);
        /// <summary>True when an ability may start now: no combo, or a combo in its late-recovery window.</summary>
        public bool AllowsAbility => index < 0 || InAbilityCancelWindow;
        public bool CancelForAbility() { if (!InAbilityCancelWindow) return false; Stop(); return true; }

        void EndExternal()
        {
            if (!external) return;
            external = false; externalSpeed = 1f; BlendIn = savedBlendIn; BlendOut = savedBlendOut; ExternalNoMotion = false;
        }
        public bool IsAttacking => index >= 0;
        /// <summary>True while the combo is fading back to the locomotion (control already returned).</summary>
        public bool IsEnding => index >= 0 && ending;
        public int CurrentAttack => index + 1;
        public int AttackCount { get; private set; }
        public int ChainCount { get; private set; }
        public int MoveCancelCount { get; private set; }
        /// <summary>Combos aborted because the lunge left the ground (the locomotion then handles the fall).</summary>
        public int FallAbortCount { get; private set; }
        /// <summary>Current blend weight of the combo over the Animator (0 = locomotion fully visible).</summary>
        public float OutputWeight => index >= 0 ? Mathf.SmoothStep(0f, 1f, weight) : 0f;

        static readonly string[] TravelKeys = { "Sword_Attack1", "Sword_Attack2", "Sword_Attack3" };
        readonly Dictionary<string, TravelClip> travel = new Dictionary<string, TravelClip>();
        PlayableGraph graph;
        AnimationPlayableOutput output;
        AnimationClipPlayable playable;
        InputAction attack, move;
        Transform hips, hand, indexBase, pinkyBase;
        int index = -1;
        float time, weight, lungeScale = 1f;
        bool queued, ending, lockedLocomotion;
        [Header("Basic combo feel (provisional)")]
        [Tooltip("Normal combo chains this many clip seconds after RecoveryStart. External C keeps its own chainFraction.")]
        [Min(0f)] public float ChainRecoveryDelay = .015f;
        [Tooltip("Local pose hold on a confirmed basic hit (seconds, hits 1..3). Physics and enemy motion keep running.")]
        public float[] BasicHitstop = { .045f, .05f, .065f };
        [Tooltip("Seconds the previous blow fades out when the next one starts early (normal combo only; the ability chain is unchanged). Provisional.")]
        [Range(0f, .2f)] public float ChainCrossfade = .08f;
        float hitstopRemaining;
        AnimationMixerPlayable mixer; AnimationClipPlayable previous; float fadeLeft, fadeTotal;
        public void NotifyBasicImpact(int blow)
        {
            if (external || ending || index != blow - 1 || BasicHitstop == null || index >= BasicHitstop.Length) return;
            hitstopRemaining = Mathf.Max(hitstopRemaining, Mathf.Clamp(BasicHitstop[index], 0f, .12f));
        }
        float restartPressedAt = -10f;   // click during the final blend: a new combo starts as soon as the blend ends
        [Tooltip("Clic durante la mezcla de salida del combo: se recuerda este tiempo (s) y el combo nuevo empieza al terminar la mezcla (que se acelera). Provisional.")]
        [Min(0f)] public float RestartBuffer = 0.3f;
        float verticalSpeed; int airFrames;   // own gravity while the locomotion is paused
        bool fellOffEdge;
        Vector3 lungeForward, lungeRight, lastLunge;   // lastLunge: clip travel in local (x right, z forward)
        Vector3 steerTarget, queuedSteer; bool steering, steeredThisCombo;
        static readonly Quaternion weaponRestLocal = Quaternion.identity;   // SummonedWeapon.AttachToHand uses identity

        void Awake()
        {
            if (!Animator || !Locomotion || !Body || !Invocation || Attacks == null || Attacks.Length != 3 || Array.Exists(Attacks, a => a == null))
            { Debug.LogError("SwordComboAttack: incomplete references", this); enabled = false; return; }
            // 03-12: sword guard (right mouse button) added with its Resources settings when the scene does not have it
            if (!GetComponent<SwordGuard>()) gameObject.AddComponent<SwordGuard>();
            if (!GetComponent<SwordAttackAudio>()) gameObject.AddComponent<SwordAttackAudio>();
            if (!GetComponent<Combat.Powers.Dragon.DragonStrikeFx>()) gameObject.AddComponent<Combat.Powers.Dragon.DragonStrikeFx>();
            if (TravelJson)
            {
                var f = JsonUtility.FromJson<TravelFile>(TravelJson.text);
                if (f?.clips != null) foreach (var c in f.clips) travel[c.name] = c;
            }
            hips = Find(Animator.transform, "Hips"); hand = Find(Animator.transform, "Right_Hand");
            indexBase = Find(Animator.transform, "Right_IndexProximal"); pinkyBase = Find(Animator.transform, "Right_PinkyProximal");
            graph = PlayableGraph.Create(name + "_SwordCombo");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            output = AnimationPlayableOutput.Create(graph, "SwordCombo", Animator);
            output.SetWeight(0f);
            mixer = AnimationMixerPlayable.Create(graph, 2);   // input 0 = current blow, input 1 = previous blow fading out
            output.SetSourcePlayable(mixer);
            attack = new InputAction("Sword Light Attack", InputActionType.Button, Binding);
            move = new InputAction("Sword Combo Move Probe", InputActionType.Value);   // read-only probe, same WASD as the locomotion
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        }

        void OnEnable() { attack?.Enable(); move?.Enable(); }
        void OnDisable() { attack?.Disable(); move?.Disable(); Stop(); restartPressedAt = -10f; }   // 03-12: no restart left pending across a disable
        void OnDestroy() { attack?.Dispose(); move?.Dispose(); if (graph.IsValid()) graph.Destroy(); }

        // 02-12 (auditoría Codex): C/V/Z ponen ExternalLock mientras actúan; el combo no arranca encima de ellas (C corre antes en el mismo fotograma)
        bool CanStart => Invocation.IsEquipped && !Invocation.IsInvoking && !Invocation.ExternalLock && Body.isGrounded &&
                         !Locomotion.IsAirborne && !Locomotion.IsWallRunning && !Locomotion.IsVaulting &&
                         !Locomotion.IsRolling && !Locomotion.IsTurning &&
                         (!RequireLockedCursor || Cursor.lockState == CursorLockMode.Locked);

        void Update()
        {
            if (!graph.IsValid()) return;
            bool pressed = Invocation.IsEquipped && !SuppressBasicInput && LightPressedThisFrame && (!RequireLockedCursor || Cursor.lockState == CursorLockMode.Locked);
            if (index < 0)
            {
                bool buffered = !SuppressBasicInput && Time.time - restartPressedAt <= RestartBuffer;
                if ((pressed || buffered) && CanStart) { restartPressedAt = -10f; Begin(0); }
                else if (pressed) restartPressedAt = Time.time;   // e.g. landing / end of a turn this frame: keep it briefly
                return;
            }
            if (pressed && ending && !external) restartPressedAt = Time.time;   // 02-12: no click lost during the final blend
            if (!Invocation.IsEquipped) { Stop(); return; }      // sword dismissed (R): abort, nothing to swing
            if (pressed && !ending && index < 2 && !external &&
                Combat.BasicChainWindow.Open(time, RecoveryStart[index] + ChainRecoveryDelay)) { queued = true; queuedSteer = SteerDirection(); }  // input buffer + its direction
            if (external && index < 2) queued = true;   // ability: the three hits always chain

            float dt = Time.deltaTime * (external ? externalSpeed : 1f);
            if (!external && hitstopRemaining > 0f)
            {
                hitstopRemaining = Mathf.Max(0f, hitstopRemaining - Time.unscaledDeltaTime);
                dt = 0f;
            }
            float len = Attacks[index].length;
            if (!ending)
            {
                time += dt;
                bool wantsMove = !external && move.ReadValue<Vector2>().sqrMagnitude > 0.01f;   // ability: no move-cancel
                // with steering, direction + click within MoveCancelGrace chains the next hit that way;
                // only a direction held longer without a click leaves the combo to run
                moveHeld = wantsMove && time >= RecoveryStart[index] ? moveHeld + dt : 0f;
                if (external && ExternalNoMotion && index == 2 && time >= NaturalEnd[2]) time = NaturalEnd[2] - 1e-4f;   // held until the ability aborts
                float grace = SteerBetweenHits && index < 2 ? MoveCancelGrace : 0f;
                if (!queued && wantsMove && time >= RecoveryStart[index] && moveHeld > grace)
                {   // player wants to run: leave the recovery now and hand control back to the locomotion
                    ending = true; MoveCancelCount++; ReleaseLocomotion();
                }
                else if (!queued && index == 2 && time >= NaturalEnd[2])
                {   // last hit: blend into idle/run from the recovery instead of freezing on the final guard pose
                    ending = true; ReleaseLocomotion();
                }
                else if (!external && queued && index < 2 && time >= RecoveryStart[index] + ChainRecoveryDelay)
                {   // overlap only after the current swing; the external ability below retains its original clock
                    float over = Mathf.Min(dt, time - (RecoveryStart[index] + ChainRecoveryDelay)); Begin(index + 1, ChainCrossfade); time = over; ChainCount++;
                }
                else if (external && index < 2 && time >= RecoveryStart[index] * externalChainFraction)
                {   // ability: chain at the start of the recovery (no pause, no guard pose between the blows)
                    float over = time - RecoveryStart[index] * externalChainFraction; Begin(index + 1); time = over; ChainCount++;
                }
                else if (time >= len)
                {
                    if (queued && index < 2) { float over = time - len; Begin(index + 1); time = over; ChainCount++; }
                    else { time = len; ending = true; ReleaseLocomotion(); }
                }
                weight = BlendIn > 0f ? Mathf.MoveTowards(weight, 1f, dt / BlendIn) : 1f;
            }
            else
            {
                // keep the clip moving through the blend so the end never looks frozen
                time = Mathf.Min(time + dt, len);
                float outRate = Time.time - restartPressedAt <= RestartBuffer ? 2.5f : 1f;   // a new combo is waiting: finish the blend faster
                weight = BlendOut > 0f ? Mathf.MoveTowards(weight, 0f, outRate * dt / BlendOut) : 0f;
                if (weight <= 0f) { Stop(); return; }
            }
            playable.SetTime(time);
            if (fadeLeft > 0f)
            {   // the previous blow keeps moving while it fades under the new one (no pose pop on an early chain)
                fadeLeft -= dt;
                if (fadeLeft <= 0f) DropPrevious();
                else { previous.SetTime(previous.GetTime() + dt); ApplyFade(); }
            }
            output.SetWeight(Mathf.SmoothStep(0f, 1f, weight));
            if (!ending) Steer(dt);
            if (!ending && !Lunge()) return;
        }

        // Soft aim: the enemy already hooked by this combo, else the closest living target inside the cone around the
        // requested direction (WASD) or the current facing. Zero when nothing qualifies (the hit keeps its direction).
        readonly Collider[] aimBuffer = new Collider[32];
        Vector3 AimAt(Vector3 want)
        {
            Vector3 basis = want.sqrMagnitude > 0.5f ? want : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            aimTarget = null;
            if (ContactReaction && ContactReaction.Health && ContactReaction.Health.IsAlive)
            {
                Vector3 to = Vector3.ProjectOnPlane(ContactReaction.transform.position - transform.position, Vector3.up);
                if (to.sqrMagnitude > 1e-4f && to.magnitude <= AutoAimRange && Vector3.Angle(basis, to) <= AutoAimAngle) { aimTarget = ContactReaction.Health; return to.normalized; }
            }
            int n = Physics.OverlapSphereNonAlloc(transform.position, AutoAimRange, aimBuffer, ~0, QueryTriggerInteraction.Ignore);
            Vector3 best = Vector3.zero; float bestScore = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var d = aimBuffer[i] ? aimBuffer[i].GetComponentInParent<LegendsAscend.Combat.IDamageable>() : null;
                if (d == null || !d.IsAlive || !d.DamageRoot || d.DamageRoot.IsChildOf(transform)) continue;
                Vector3 to = Vector3.ProjectOnPlane(d.DamageRoot.position - transform.position, Vector3.up);
                if (to.sqrMagnitude < 1e-4f) continue;
                float ang = Vector3.Angle(basis, to);
                if (ang > AutoAimAngle) continue;
                float score = to.magnitude + ang * 0.03f;   // closest first, slight preference for the aimed direction
                if (score < bestScore) { bestScore = score; best = to.normalized; aimTarget = d; }
            }
            return best;
        }

        // Camera-relative WASD on the ground plane (same convention as the locomotion); zero without input.
        Vector3 SteerDirection()
        {
            if (!SteerBetweenHits || move == null || external) return Vector3.zero;
            Vector2 m = move.ReadValue<Vector2>();
            if (m.sqrMagnitude < 0.01f) return Vector3.zero;
            Transform cam = Locomotion.cameraTransform ? Locomotion.cameraTransform : (Camera.main ? Camera.main.transform : null);
            Vector3 f = cam ? Vector3.ProjectOnPlane(cam.forward, Vector3.up) : transform.forward;
            if (f.sqrMagnitude < 1e-4f) f = transform.forward;
            f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f);
            return (f * m.y + r * m.x).normalized;
        }

        // Fast turn at the start of each hit; the lunge axes follow the root so the step goes where the blow goes.
        void Steer(float dt)
        {
            if (!steering) return;
            var target = Quaternion.LookRotation(steerTarget, Vector3.up);
            // the window always ends on the requested direction (a 180 deg turn never stays short at low FPS)
            bool last = time >= SteerWindow;
            transform.rotation = SteerTurnSpeed > 0f && !last ? Quaternion.RotateTowards(transform.rotation, target, SteerTurnSpeed * dt) : target;
            if (last || Quaternion.Angle(transform.rotation, target) < 0.5f) steering = false;
            lungeForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            lungeRight = Vector3.Cross(Vector3.up, lungeForward);
        }

        void DropPrevious()
        {
            if (previous.IsValid())
            {
                if (mixer.IsValid() && mixer.GetInput(1).IsValid()) graph.Disconnect(mixer, 1);
                previous.Destroy();
            }
            previous = default; fadeLeft = 0f; ApplyFade();
        }

        void ApplyFade()
        {
            if (!mixer.IsValid()) return;
            float f = fadeLeft > 0f && fadeTotal > 0f ? Mathf.SmoothStep(0f, 1f, fadeLeft / fadeTotal) : 0f;
            mixer.SetInputWeight(0, 1f - f); mixer.SetInputWeight(1, f);
        }

        void Begin(int i, float crossfade = 0f)
        {
            bool fromIdle = index < 0;
            index = i; time = 0f; queued = false; ending = false; moveHeld = 0f; hitstopRemaining = 0f; AttackCount++;
            DropPrevious();
            if (playable.IsValid())
            {
                if (mixer.GetInput(0).IsValid()) graph.Disconnect(mixer, 0);
                if (crossfade > 0f && !fromIdle) { previous = playable; graph.Connect(previous, 0, mixer, 1); fadeLeft = fadeTotal = crossfade; }
                else playable.Destroy();
            }
            playable = AnimationClipPlayable.Create(graph, Attacks[i]);
            playable.SetApplyFootIK(false); playable.SetSpeed(0); playable.SetTime(0);
            graph.Connect(playable, 0, mixer, 0);
            ApplyFade();
            if (!graph.IsPlaying()) graph.Play();
            if (fromIdle)
            {
                weight = BlendIn > 0f ? 0f : 1f;
                lungeForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                lungeRight = Vector3.Cross(Vector3.up, lungeForward);
                lungeScale = hips ? Mathf.Max(0.1f, hips.position.y - transform.position.y) / SourceStanceHipsHeight : 1f;
                if (!lockedLocomotion) { Locomotion.enabled = false; lockedLocomotion = true; }
                verticalSpeed = 0f; airFrames = 0;
            }
            lastLunge = SampleTravel(i, 0f);
            // direction of this hit: the one held when it was queued, otherwise the current input
            Vector3 want = fromIdle ? SteerDirection() : (queuedSteer.sqrMagnitude > 0.5f ? queuedSteer : SteerDirection());
            queuedSteer = Vector3.zero;
            if (AutoAim && !external) { var aim = AimAt(want); if (aim.sqrMagnitude > 0.5f) want = aim; }
            steering = want.sqrMagnitude > 0.5f && Vector3.Angle(Vector3.ProjectOnPlane(transform.forward, Vector3.up), want) > 2f;
            if (steering) { steerTarget = want; SteerCount++; steeredThisCombo = true; }
        }

        // Moves the same CharacterController (lunge + real gravity). Returns false if the combo was aborted.
        bool Lunge()
        {
            if (external && ExternalNoMotion) return true;   // the ability moves the body (C blinks)
            float dt = Time.deltaTime;
            Vector3 d = Vector3.zero;
            if (ApplyLunge)
            {   // local clip travel delta, mapped on the CURRENT axes (they turn while steering)
                Vector3 p = SampleTravel(index, time); Vector3 dl = p - lastLunge; lastLunge = p;
                d = lungeRight * dl.x + lungeForward * dl.z;
            }
            // Una vez confirmado el contacto: con CarryTarget el atacante sigue avanzando y el receptor recibe el MISMO
            // desplazamiento (sigue su trayectoria y se mantiene delante); sin él, encadenar en el sitio como antes.
            bool hooked = ContactReaction && ContactReaction.Health && ContactReaction.Health.IsAlive;
            // enemigo derribado o en el aire (crítico), o sin arrastre: encadenar en el sitio, nunca pasarle por debajo
            // sin arrastre, o enemigo derribándose/en el suelo: encadenar en el sitio; en el aire del juggle se le empuja
            // 25-11: receptor que no se puede arrastrar (derribado, lanzado o levantándose tras el remate de V/crítico):
            // antes el avance se anulaba y el protagonista golpeaba quieto. Ahora avanza con el clip y solo se frena a
            // HookedMinGap del receptor (nunca le pasa por debajo). Sin CarryTarget se mantiene el comportamiento anterior.
            if (hooked && !CarryTarget) d = Vector3.zero;
            else if (hooked && !ContactReaction.CanBeCarried)
            {
                Vector3 to = Vector3.ProjectOnPlane(ContactReaction.transform.position - transform.position, Vector3.up);
                float along = Vector3.Dot(to, lungeForward), step = Vector3.Dot(d, lungeForward);
                if (along > 0f && step > 0f && along - step < HookedMinGap) d -= lungeForward * (step - Mathf.Max(0f, along - HookedMinGap));
            }
            // nunca atravesar al objetivo apuntado: el avance se detiene a AimMinGap de él (no en el modo externo de C)
            if (AutoAim && !external && aimTarget is UnityEngine.Object aimObj && aimObj && aimTarget.IsAlive && aimTarget.DamageRoot)
            {
                Vector3 to = Vector3.ProjectOnPlane(aimTarget.DamageRoot.position - transform.position, Vector3.up);
                float along = Vector3.Dot(to, lungeForward), step = Vector3.Dot(d, lungeForward);
                if (along > 0f && step > 0f && along - step < AimMinGap) d -= lungeForward * (step - Mathf.Max(0f, along - AimMinGap));
            }
            // el receptor recibe exactamente el avance final del atacante (ya limitado)
            verticalSpeed = Body.isGrounded ? -2f : verticalSpeed + Locomotion.gravity * dt;
            Vector3 before = transform.position;
            Body.Move(d + Vector3.up * (verticalSpeed * dt));
            // Codex #6: the receiver follows what the attacker REALLY moved (a wall or slope stops both, no gap or overlap)
            if (hooked && CarryTarget && ContactReaction.CanBeCarried)
            {
                Vector3 moved = Vector3.ProjectOnPlane(transform.position - before, Vector3.up);
                if (moved.sqrMagnitude > d.sqrMagnitude) moved = moved.normalized * d.magnitude;
                ContactReaction.CarryAlong(moved, transform);
            }
            airFrames = Body.isGrounded ? 0 : airFrames + 1;
            if (airFrames >= 3)
            {   // the lunge went over an edge (or the floor vanished): stop swinging, the locomotion takes the fall
                FallAbortCount++; fellOffEdge = true; Stop(); fellOffEdge = false; return false;
            }
            return true;
        }

        Vector3 SampleTravel(int i, float t)
        {
            if (!travel.TryGetValue(TravelKeys[i], out var c) || c.x == null || c.x.Length == 0) return Vector3.zero;
            float f = t * 30f;
            int a = Mathf.Clamp(Mathf.FloorToInt(f), 0, c.x.Length - 1), b = Mathf.Min(a + 1, c.x.Length - 1);
            float u = Mathf.Clamp01(f - a);
            float bx = Mathf.Lerp(c.x[a], c.x[b], u), by = Mathf.Lerp(c.y[a], c.y[b], u);
            // Source (Blender) faces -Y with its right on -X. Local result: x = right, z = forward.
            return new Vector3(-bx, 0f, -by) * lungeScale;
        }

        void LateUpdate()
        {
            if (index < 0 || !AlignSwordToGrip || !Invocation.Weapon || !Invocation.Weapon.IsHeld || !hand || !indexBase || !pinkyBase) return;
            Transform w = Invocation.Weapon.transform;
            Vector3 axis = (indexBase.position - pinkyBase.position).normalized;      // blade exits on the index side
            Vector3 flat = Vector3.ProjectOnPlane(hand.forward, axis);
            if (flat.sqrMagnitude < 1e-6f) flat = Vector3.ProjectOnPlane(hand.right, axis);
            Quaternion aligned = Quaternion.LookRotation(flat.normalized, axis);
            Quaternion alignedLocal = Quaternion.Inverse(w.parent.rotation) * aligned;
            w.localRotation = Quaternion.Slerp(weaponRestLocal, alignedLocal, Mathf.SmoothStep(0f, 1f, weight));
        }

        void ReleaseLocomotion()
        {
            if (lockedLocomotion && Locomotion)
            {
                if (steeredThisCombo) Locomotion.AlignMoveDirToFacing();   // run/fall continue where the last blow faced
                steeredThisCombo = false;   // clear timers/speed frozen while paused; keep the run only if the player is still steering
                // after leaving an edge the fall continues with the speed gained here (no coyote jump, no slowed fall)
                Locomotion.ResetAfterExternalAction(move != null && move.ReadValue<Vector2>().sqrMagnitude > 0.01f,
                                                    fellOffEdge ? verticalSpeed : 0f, fellOffEdge);
                Locomotion.enabled = true;
            }
            lockedLocomotion = false;
        }

        void Stop()
        {
            ReleaseLocomotion();
            EndExternal();
            if (index >= 0 && Invocation && Invocation.Weapon) Invocation.Weapon.transform.localRotation = weaponRestLocal;
            DropPrevious();
            index = -1; queued = false; ending = false; weight = 0f; hitstopRemaining = 0f; ContactReaction = null; aimTarget = null;
            if (output.IsOutputValid()) output.SetWeight(0f);
            if (graph.IsValid() && graph.IsPlaying()) graph.Stop();   // nothing evaluated while idle
        }

        static Transform Find(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = Find(c, n); if (r) return r; }
            return null;
        }
    }
}
