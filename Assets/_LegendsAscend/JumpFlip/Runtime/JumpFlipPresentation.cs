using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Testing;
using UnityEngine;

namespace LegendsAscend.JumpFlip
{
    // Presentación de los saltos, 04-12-2026 (petición del usuario). Solo LEE la telemetría de ProtagonistaTestLocomotion
    // (contadores de salto, en el aire, tiempo estimado hasta aterrizar, WASD) y superpone clips sobre la pose del
    // Animator en LateUpdate, sin tocar el Animator Controller, la raíz, la física, el dash ni el contador de saltos:
    //  - Salto corriendo o hacia delante: Running Jump, normal (empuja el pie derecho) o espejo (empuja el izquierdo)
    //    según el pie apoyado en la carrera al pulsar. Al aterrizar se vuelve a la carrera con un fundido corto y en la
    //    fase de Run que continúa el pie que aterriza (sin animación de aterrizaje).
    //  - Salto en el sitio: el salto actual del Animator; si poco después se pulsa delante/atrás, pasa a Running Jump.
    //  - Segundo salto en el aire: Front Twist Flip. El vuelo del clip se ajusta al vuelo real: el avance se integra con
    //    el tiempo que falta para tocar el suelo (misma gravedad que el motor), así el giro termina al aterrizar.
    //  - Recuperación del flip: con WASD se acelera y se funde enseguida a la carrera; sin WASD baja a la flexión, la
    //    sostiene (pies plantados) y se funde a Idle. Combate, reacciones, pared, voltereta o giro la cortan al momento.
    // Los clips están en el sitio (sin avance horizontal ni arco vertical): la cápsula pone la trayectoria.
    [DefaultExecutionOrder(10110), DisallowMultipleComponent]
    public sealed class JumpFlipPresentation : MonoBehaviour
    {
        public enum Mode { Off, RunJump, RunLand, Flip, FlipRecover, Fading }

        public JumpFlipSettings Settings;
        public ProtagonistaTestLocomotion Locomotion;
        public Animator Animator;

        // ---- telemetría de QA (solo lectura) ----
        public Mode State { get; private set; } = Mode.Off;
        public string ClipName => clip ? clip.name : "";
        public float ClipFrame => time * JumpFlipSettings.ClipFps;
        public float Weight => active ? weight : 0f;
        public float FlightProgress => progress;
        public bool LastMirror { get; private set; }
        public int RunJumps { get; private set; }
        public int StaticToRunJumps { get; private set; }
        public int Flips { get; private set; }
        public int Recoveries { get; private set; }
        public int Interrupts { get; private set; }
        public int RunPhaseRequests { get; private set; }
        public float LastLandProgress { get; private set; } = -1f;
        public float LastRecoverySeconds { get; private set; } = -1f;
        public bool LastRecoverMoving { get; private set; }

        static readonly int RunHash = Animator.StringToHash("Run");

        SwordComboAttack combo;
        CombatReaction reaction;
        Transform[] bones;
        Transform hips, leftToes, rightToes;
        Vector3[] cachePos, writtenPos, fromPos;
        Quaternion[] cacheRot, writtenRot, fromRot;
        bool ready, wrote, haveFrom, active, fading;
        AnimationClip clip;
        float time, weight, blendIn, fadeTime, xfade, xfadeTotal;
        float flightStart, flightEnd, progress, flightRate0;
        int lastJumpCount, lastAirJumpCount, lastWallJumpCount;
        bool staticWatch, recoverMoving, measuringRecovery;
        float staticSince, landedAt;

        public bool Init()
        {
            if (!Locomotion) Locomotion = GetComponent<ProtagonistaTestLocomotion>();
            if (!Animator && Locomotion) Animator = Locomotion.animator;
            if (!Settings || !Locomotion || !Animator) return false;
            combo = GetComponent<SwordComboAttack>();
            reaction = GetComponent<CombatReaction>();
            var set = new HashSet<Transform>();
            foreach (var smr in Animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.bones != null)
                    foreach (var b in smr.bones) if (b) set.Add(b);
            var list = new List<Transform>(set);
            foreach (var b in list)
            {
                if (b.name == "Hips") hips = b;
                else if (b.name == "Left_Toes") leftToes = b;
                else if (b.name == "Right_Toes") rightToes = b;
            }
            if (list.Count == 0) return false;
            bones = list.ToArray();
            cachePos = new Vector3[bones.Length]; writtenPos = new Vector3[bones.Length]; fromPos = new Vector3[bones.Length];
            cacheRot = new Quaternion[bones.Length]; writtenRot = new Quaternion[bones.Length]; fromRot = new Quaternion[bones.Length];
            lastJumpCount = Locomotion.JumpCount; lastAirJumpCount = Locomotion.AirJumpCount; lastWallJumpCount = Locomotion.WallJumpCount;
            ready = true;
            return true;
        }

        void Start() { if (!ready) Init(); }
        void OnDisable() { UndoConstantBones(); active = false; fading = false; State = Mode.Off; staticWatch = false; }

        bool Blocked()
        {
            var L = Locomotion;
            return !L.enabled || L.IsWallRunning || L.IsVaulting || L.IsMantling || L.IsRolling || L.IsTurning ||
                   (combo && combo.OutputWeight > 0.05f) || (reaction && reaction.VisualWeight > 0.05f);
        }

        void Update()
        {
            UndoConstantBones();
            if (!ready || !Settings) return;
            var L = Locomotion;
            float dt = Time.deltaTime;
            bool air = L.IsAirborne;

            // ---- events from the motor's counters (never decide jumps here) ----
            if (L.AirJumpCount != lastAirJumpCount)
            {
                lastAirJumpCount = L.AirJumpCount; lastJumpCount = L.JumpCount;
                if (Settings.Enabled && !Blocked()) BeginFlip();
            }
            else if (L.JumpCount != lastJumpCount)
            {
                lastJumpCount = L.JumpCount;
                if (Settings.Enabled && !Blocked()) OnGroundJump();
            }
            if (L.WallJumpCount != lastWallJumpCount)
            {   // the wall run keeps its own presentation
                lastWallJumpCount = L.WallJumpCount; staticWatch = false;
                if (active && !fading) Interrupt();
            }
            if (active && !fading && Blocked()) Interrupt();

            // ---- in-place jump: forward/back shortly after take-off switches to the running jump ----
            if (staticWatch)
            {
                staticSince += dt;
                if (!air || staticSince > Settings.StaticToRunWindow || Blocked()) staticWatch = false;
                else if (Mathf.Abs(L.MoveInput.y) >= Settings.StaticToRunInput)
                {
                    staticWatch = false;
                    if (BeginRunJump(ChooseMirror(), Settings.StaticToRunBlend, true)) StaticToRunJumps++;
                }
            }

            switch (State)
            {
                case Mode.RunJump:
                case Mode.Flip:
                    if (!air) OnTouchdown(); else AdvanceFlight(dt);
                    break;
                case Mode.RunLand:
                    if (clip) time = Mathf.Min(time + dt, clip.length);
                    break;
                case Mode.FlipRecover:
                    if (air) Interrupt(); else UpdateRecover(dt);
                    break;
            }
            TickWeight(dt);
            if (xfade > 0f) xfade = Mathf.Max(0f, xfade - dt);
        }

        // ------------------------------------------------------------------ jumps
        void OnGroundJump()
        {
            staticWatch = false;
            var L = Locomotion;
            Vector3 v = L.HorizontalVelocity; v.y = 0f;
            if (L.LastJumpWasStatic || v.magnitude < Settings.RunMinTakeoffSpeed)
            {   // in place: the current Animator jump (Jump_Start / Air_Loop) stays visible
                if (active && !fading) FadeOut(Settings.InterruptFade);
                State = active ? Mode.Fading : Mode.Off;
                staticWatch = L.LastJumpWasStatic; staticSince = 0f;
                return;
            }
            if (BeginRunJump(ChooseMirror(), Settings.RunBlendIn, false)) RunJumps++;
        }

        // Lower foot = the planted one that pushes. Running Jump pushes with the right foot, the mirror with the left.
        bool ChooseMirror()
        {
            if (!leftToes || !rightToes) return LastMirror;
            return leftToes.position.y < rightToes.position.y;
        }

        bool BeginRunJump(bool mirror, float blend, bool fromStatic)
        {
            var c = mirror ? Settings.RunningJumpMirror : Settings.RunningJump;
            if (!c) return false;
            LastMirror = mirror;
            flightStart = Settings.RunTakeoffFrame; flightEnd = Settings.RunLandFrame;
            float tau = Mathf.Max(0.05f, Locomotion.TimeToLanding);
            float since = fromStatic ? Locomotion.TimeSinceLastJump : 0f;
            progress = fromStatic ? Mathf.Clamp01(since / (since + tau)) : 0f;
            flightRate0 = 1f / Mathf.Max(0.1f, since + tau);
            StartClip(c, Mathf.Lerp(flightStart, flightEnd, progress) / JumpFlipSettings.ClipFps, blend);
            State = Mode.RunJump;
            return true;
        }

        void BeginFlip()
        {
            var c = Settings.FrontTwistFlip;
            if (!c) return;
            staticWatch = false;
            flightStart = Settings.FlipTakeoffFrame; flightEnd = Settings.FlipLandFrame; progress = 0f;
            flightRate0 = 1f / Mathf.Max(0.1f, Locomotion.TimeToLanding);
            StartClip(c, flightStart / JumpFlipSettings.ClipFps, Settings.FlipBlendIn);
            State = Mode.Flip; Flips++;
        }

        // The clip's flight [flightStart..flightEnd] follows the real flight: each frame the progress covers dt/tau of
        // what is left (tau = estimated time to touchdown), so it reaches the contact frame when the feet touch down.
        void AdvanceFlight(float dt)
        {
            float tau = Mathf.Max(1e-3f, Locomotion.TimeToLanding);
            float dp = (1f - progress) * Mathf.Min(1f, dt / tau);
            if (flightRate0 > 0f) dp = Mathf.Min(dp, dt * flightRate0 * Mathf.Max(1f, Settings.FlipMaxProgressRate));
            progress = Mathf.Min(1f, progress + dp);
            time = Mathf.Lerp(flightStart, flightEnd, progress) / JumpFlipSettings.ClipFps;
        }

        void OnTouchdown()
        {
            LastLandProgress = progress;
            landedAt = Time.time; measuringRecovery = true;
            if (progress < 0.97f) SnapshotFrom(0.08f);   // landed early (higher ground): blend into the contact pose
            time = flightEnd / JumpFlipSettings.ClipFps;
            var L = Locomotion;
            if (State == Mode.RunJump)
            {   // single jump: straight back into the run, no landing clip
                State = Mode.RunLand;
                bool moving = L.HasMoveInput;
                FadeOut(moving ? Settings.RunLandBlendOut : Settings.RunIdleBlendOut);
                if (moving) RequestRunPhase(LastMirror ? Settings.RunPhaseAfterMirror : Settings.RunPhaseAfterNormal);
            }
            else
            {
                State = Mode.FlipRecover; Recoveries++;
                recoverMoving = L.HasMoveInput; LastRecoverMoving = recoverMoving;
            }
        }

        void UpdateRecover(float dt)
        {
            bool moving = Locomotion.HasMoveInput;
            float fps = JumpFlipSettings.ClipFps;
            if (recoverMoving)
            {
                if (!moving && !fading) { recoverMoving = false; LastRecoverMoving = false; }   // stopped: plant and settle
                else
                {
                    time = Mathf.Min(time + dt * Settings.RecoverMoveRate, clip ? clip.length : time);
                    if (!fading && time * fps >= Settings.RecoverMoveFadeFrame)
                    {
                        FadeOut(Settings.RecoverMoveFade);
                        RequestRunPhase(Settings.RunPhaseAfterFlip);
                    }
                    return;
                }
            }
            float hold = Settings.RecoverIdleHoldFrame / fps;
            if (moving)
            {   // WASD while settling: give the body back to the run quickly
                if (!fading) FadeOut(Settings.RecoverInputCutFade);
                else fadeTime = Mathf.Min(fadeTime, Mathf.Max(0.01f, Settings.RecoverInputCutFade));
                return;
            }
            if (time < hold) time = Mathf.Min(hold, time + dt * Settings.RecoverIdleRate);
            else if (!fading) FadeOut(Settings.RecoverIdleFade);   // the crouch is held while the Animator's Idle fades in
        }

        // Restart Run at the phase whose foot continues the landing (visual only; never during a hard landing/roll).
        void RequestRunPhase(float phase)
        {
            var L = Locomotion;
            if (!Animator || !L.enabled || !L.HasMoveInput || L.IsAirborne || L.LandingLocked || L.IsRolling || L.IsTurning) return;
            if (!Animator.HasState(0, RunHash)) return;
            Animator.CrossFadeInFixedTime(RunHash, Mathf.Max(0f, Settings.RunPhaseCrossFade), 0, Mathf.Repeat(phase, 1f) * Mathf.Max(0.05f, Settings.RunCycleSeconds));
            RunPhaseRequests++;
        }

        void Interrupt()
        {
            Interrupts++; staticWatch = false;
            FadeOut(Settings.InterruptFade);
            State = Mode.Fading;
        }

        // ------------------------------------------------------------------ overlay
        void StartClip(AnimationClip c, float t, float blend)
        {
            bool continuing = active && weight > 0f && wrote;
            if (continuing) SnapshotFrom(blend);
            else { haveFrom = false; xfade = xfadeTotal = 0f; }
            clip = c; time = t; blendIn = blend; fading = false; active = true; measuringRecovery = false;
            if (!continuing) weight = blend <= 0f ? 1f : 0f;
        }

        void SnapshotFrom(float duration)
        {
            if (!wrote || duration <= 0f) return;
            System.Array.Copy(writtenPos, fromPos, bones.Length); System.Array.Copy(writtenRot, fromRot, bones.Length);
            haveFrom = true; xfade = xfadeTotal = duration;
        }

        void FadeOut(float seconds) { fading = true; fadeTime = Mathf.Max(0.01f, seconds); }

        void TickWeight(float dt)
        {
            if (!active) return;
            if (fading)
            {
                weight = Mathf.MoveTowards(weight, 0f, dt / fadeTime);
                if (weight <= 0f)
                {
                    active = false; fading = false; State = Mode.Off;
                    if (measuringRecovery) { LastRecoverySeconds = Time.time - landedAt; measuringRecovery = false; }
                }
            }
            else weight = Mathf.MoveTowards(weight, 1f, blendIn > 0f ? dt / blendIn : 1f);
        }

        // bones the Animator does not rewrite (constant curves) would keep the overlay pose: give them back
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
            if (!ready || !active || weight <= 0f || !clip) return;
            for (int i = 0; i < bones.Length; i++) { cachePos[i] = bones[i].localPosition; cacheRot[i] = bones[i].localRotation; }
            Vector3 hipsBefore = hips ? hips.position : Vector3.zero;
            Transform root = Animator.transform;
            Vector3 rootPos = root.localPosition; Quaternion rootRot = root.localRotation; Vector3 rootScale = root.localScale;
            clip.SampleAnimation(Animator.gameObject, Mathf.Clamp(time, 0f, clip.length));
            root.localPosition = rootPos; root.localRotation = rootRot; root.localScale = rootScale;
            float w = Mathf.SmoothStep(0f, 1f, weight);
            float x = haveFrom && xfadeTotal > 0f ? Mathf.SmoothStep(0f, 1f, xfade / xfadeTotal) : 0f;
            for (int i = 0; i < bones.Length; i++)
            {
                var b = bones[i];
                Vector3 p = b.localPosition; Quaternion r = b.localRotation;
                if (x > 0f) { p = Vector3.Lerp(p, fromPos[i], x); r = Quaternion.Slerp(r, fromRot[i], x); }
                b.localPosition = Vector3.Lerp(cachePos[i], p, w);
                b.localRotation = Quaternion.Slerp(cacheRot[i], r, w);
            }
            if (hips)
            {   // the Armature is scaled x100: cancel any horizontal hips offset in world space (the capsule owns travel)
                Vector3 drift = Vector3.ProjectOnPlane(hips.position - hipsBefore, Vector3.up);
                hips.position -= drift;
            }
            for (int i = 0; i < bones.Length; i++) { writtenPos[i] = bones[i].localPosition; writtenRot[i] = bones[i].localRotation; }
            wrote = true;
        }
    }

    // Se instala sola en el jugador con salto (ProtagonistaTestLocomotion.enableJump) al cargar una escena; no modifica
    // escenas ni prefabs. Sin el asset de ajustes en Resources no hace nada.
    static class JumpFlipBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            AddAll();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => AddAll();

        static void AddAll()
        {
            var settings = Resources.Load<JumpFlipSettings>(JumpFlipSettings.ResourcePath);
            if (!settings) return;
            foreach (var l in Object.FindObjectsByType<ProtagonistaTestLocomotion>(FindObjectsInactive.Include))
            {
                if (!l || !l.enableJump || !l.animator || l.GetComponent<JumpFlipPresentation>()) continue;
                var p = l.gameObject.AddComponent<JumpFlipPresentation>();
                p.Settings = settings; p.Locomotion = l; p.Animator = l.animator;
                if (!p.Init()) Object.Destroy(p);
            }
        }
    }
}
