using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Testing
{
    // Test-scene locomotion for Test_Protagonista_Final: WASD relative to the camera, always runs (no walk),
    // launches immediately, then builds up speed to a configurable maximum; turns keep the speed; drives the
    // Idle / Run / Run_Stop animator (Run playback minRunPlayback 0.75x -> maxRunPlayback 1.0x with the real speed).
    // The CharacterController is the only authority that moves the character; Apply Root Motion stays off.
    // Not used by gameplay scenes; combat, parkour and abilities are untouched.
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class ProtagonistaTestLocomotion : MonoBehaviour
    {
        public Animator animator;
        public LegendsAscend.Combat.CombatReaction CombatReaction;
        public Transform cameraTransform;

        [Header("Carrera")]
        [Tooltip("Velocidad MÁXIMA de carrera (m/s) alcanzada tras la aceleración progresiva.")]
        public float runSpeed = 8f;
        [Tooltip("Velocidad de arranque (m/s): se alcanza casi al instante al pulsar WASD.")]
        public float launchSpeed = 5f;
        [Tooltip("Aceleración hasta la velocidad de arranque (m/s²).")]
        public float acceleration = 45f;
        [Tooltip("Segundos de carrera sostenida para pasar de launchSpeed a runSpeed.")]
        public float buildUpTime = 0.85f;
        [Tooltip("Forma de la aceleración progresiva (0..1 -> 0..1). Debe ser CRECIENTE (monótona). Ease-out: empuja fuerte al principio.")]
        public AnimationCurve buildUpCurve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 2.2f), new Keyframe(1f, 1f, 0.2f, 0f));
        [Tooltip("Giro de la dirección de la velocidad (grados/s); el giro conserva la velocidad.")]
        public float velocityTurnRate = 900f;
        [Tooltip("Giro visual del personaje (grados/s).")]
        public float turnSpeed = 900f;
        [Tooltip("Al invertir la dirección (>120°) la velocidad baja hacia esta fracción de launchSpeed.")]
        [Range(0f, 1f)] public float reversalKeep = 0.8f;
        public float reversalBrake = 30f;

        [Header("Animación Run (solo Unity)")]
        [Tooltip("Velocidad a la que los pies de Run no patinan con la animación a 1.0x (medido: 3.95 m/s).")]
        public float runStrideSpeed = 3.95f;
        [Tooltip("Ajusta la velocidad de Run de 0.75x a 1.0x según la velocidad real.")]
        public bool syncRunAnimationToSpeed = true;
        [Tooltip("Velocidad mínima de reproducción de Run (a launchSpeed).")]
        [Range(0.5f, 1f)] public float minRunPlayback = 0.75f;
        [Tooltip("Velocidad máxima de reproducción de Run (a runSpeed).")]
        [Range(0.75f, 1f)] public float maxRunPlayback = 1.0f;

        [Header("Frenado (Run_Stop)")]
        [Tooltip("Fracción de la velocidad inicial de frenado según el tiempo normalizado de Run_Stop. Debe terminar en 0.")]
        public AnimationCurve stopSpeedCurve = new AnimationCurve(
            new Keyframe(0f, 1f, 0f, -0.6f),
            new Keyframe(0.13f, 0.86f, -2.5f, -2.5f),
            new Keyframe(0.39f, 0.08f, -1.2f, -1.2f),
            new Keyframe(0.55f, 0.02f, -0.08f, -0.08f),
            new Keyframe(1f, 0f, 0f, 0f));
        [Tooltip("Frenado usado si Run_Stop no se está reproduciendo (por ejemplo, al soltar durante Idle->Run).")]
        public float fallbackDeceleration = 18f;
        public string stopStateName = "Run_Stop";

        public float gravity = -25f;

        [Header("Pegado al suelo al bajar (0 = desactivado)")]
        [Tooltip("Si al avanzar el suelo queda por debajo hasta esta distancia (rampas, escalones), el personaje sigue apoyado en vez de entrar en caída. No cambia saltos ni gravedad.")]
        [Min(0f)] public float groundSnapDistance = 0f;
        public int GroundSnapCount { get; private set; }
        [Tooltip("Resalte que se pasa andando por el suelo (m); 0 = el del CharacterController. No actúa en el aire ni trepando.")]
        [Min(0f)] public float groundStepHeight = 0f;
        private float ownStepOffset = -1f;
        private void RestoreStepOffset() { if (ownStepOffset >= 0f) { controller.stepOffset = ownStepOffset; ownStepOffset = -1f; } }

        [Header("Salto de prueba (solo Test_Salto; desactivado por defecto)")]
        [Tooltip("Activa el salto con Espacio. Desactivado: el script se comporta exactamente como antes.")]
        public bool enableJump = false;
        bool CarryingPassenger => Story.HistoriaDirector.Instance &&
            Story.HistoriaDirector.Instance.CarryingZoe && Story.HistoriaDirector.Instance.Player==transform;
        internal static bool BlocksWallGrip(Collider c)
        {
            if(c.GetComponentInParent<World.AsteriaGate>() || c.GetComponentInParent<Mundo.PortalMundo>())return true;
            if(c is BoxCollider && c.GetComponentInParent<Hielo.CavePlatforms>())return false;
            if(c.GetComponentInParent<Hielo.HieloCaveZone>() || c.GetComponentInParent<Story.FireVaults>())return true;
            // También las peñas de la boca, que pertenecen a la montaña exterior.
            if(c is MeshCollider)
                for(var node=c.transform;node;node=node.parent)
                    if(node.name=="Cuevas" || node.name=="CuevaNW" || node.name=="CuevaE" || node.name=="CuevaNorte")return true;
            return false;
        }
        [Tooltip("Altura máxima del salto (m). Provisional.")]
        public float jumpHeight = 1.6f;
        [Tooltip("Desvío máximo a izquierda/derecha respecto a la dirección de despegue (grados).")]
        public float airSteerMaxAngle = 12f;
        [Tooltip("Velocidad de ese desvío en el aire (grados/s).")]
        public float airSteerRate = 40f;
        [Tooltip("Entrada que apunte más allá de este ángulo (hacia atrás) se ignora en el aire (grados).")]
        public float airBackwardIgnoreAngle = 100f;
        [Tooltip("Gravedad durante la subida (m/s²).")]
        public float jumpRiseGravity = -22f;
        [Tooltip("Gravedad durante la caída (m/s²).")]
        public float jumpFallGravity = -32f;
        [Tooltip("Escala de gravedad cerca del punto más alto (|vy| < apexSpeedWindow) para una suspensión exagerada.")]
        [Range(0.2f, 1f)] public float apexGravityScale = 0.5f;
        public float apexSpeedWindow = 2.5f;
        [Tooltip("Multiplicador de la velocidad horizontal al despegar. 1 = el salto no da velocidad extra.")]
        public float jumpForwardBoost = 1f;
        [Tooltip("Velocidad horizontal mínima al despegar si hay entrada WASD (m/s). 0 = un salto desde parado no da velocidad.")]
        public float jumpMinForwardSpeed = 0f;
        [Tooltip("Margen para saltar justo después de dejar el suelo (s).")]
        public float coyoteTime = 0.1f;
        [Tooltip("Margen para aceptar Espacio pulsado justo antes de tocar suelo (s).")]
        public float jumpBuffer = 0.12f;
        [Tooltip("Frenado al aterrizar sin entrada WASD (m/s²).")]
        public float landingBrake = 40f;
        [Tooltip("Al aterrizar, el personaje se detiene por completo durante este tiempo (s); después arranca de nuevo si hay WASD.")]
        public float landingLockTime = 0.3f;

        [Header("Aterrizaje según la altura de caída y distancia del salto (02-12-2026). Valores provisionales")]
        [Tooltip("Caída mínima (m) para el aterrizaje largo (Jump_Land completo + landingLockTime). Por debajo: aterrizaje rápido sin parar.")]
        public float hardLandingHeight = 3.2f;
        [Tooltip("Aterrizaje rápido: mezcla directa a Run (con WASD) o Idle (sin WASD) en lugar del clip Jump_Land completo (s).")]
        public float quickLandCrossFade = 0.1f;
        // Solo presentación. Un clip con las piernas recogidas necesita tiempo para extenderlas.
        [System.NonSerialized] public float StaticLandingBlendSeconds;
        bool staticLandingCandidate, preparingStaticLanding;
        [Tooltip("Caída mínima (m) para la voltereta al aterrizar avanzando; por debajo se sigue corriendo sin voltereta.")]
        public float rollMinFallHeight = 2.2f;
        [Tooltip("Multiplicador extra de la velocidad horizontal al saltar con WASD (se aplica sobre jumpForwardBoost).")]
        public float jumpDistanceBoost = 1.15f;
        [Tooltip("Velocidad horizontal mínima al saltar con WASD (m/s): un salto desde parado también avanza. Se usa el mayor con jumpMinForwardSpeed.")]
        public float jumpMoveMinSpeed = 4.5f;
        [Tooltip("Extra al saltar en plena carrera (velocidad >= runJumpSpeedFraction x runSpeed).")]
        public float runJumpBoost = 1.12f;
        [Range(0.5f, 1f)] public float runJumpSpeedFraction = 0.9f;

        /// <summary>Touchdown after being airborne: (fall height from the highest point in m, hard landing). Presentation hooks only.</summary>
        public event System.Action<float, bool> Landed;
        /// <summary>Take-off: 1 = jump from the ground, 2 = jump from a wall. Presentation hooks only.</summary>
        public event System.Action<int> Jumped;
        public float LastFallHeight { get; private set; }
        public bool LastLandingHard { get; private set; }
        public int QuickLandingCount { get; private set; }
        private float airPeakY;
        private bool quickLandPending;
        private static readonly int IdleStateHash = Animator.StringToHash("Idle");

        [Header("Voltereta al aterrizar avanzando (solo Test_Salto; desactivado por defecto)")]
        [Tooltip("Si al tocar el suelo tras un salto/caída se sigue pidiendo avanzar (input relativo a cámara hacia donde viaja): estado Roll y la carrera continúa sin perder impulso. Si no: aterrizaje normal.")]
        public bool enableLandingRoll = false;
        public string rollStateName = "Roll";
        [Tooltip("Mezcla de entrada a Roll al tocar el suelo (s).")]
        public float rollCrossFade = 0.06f;
        [Tooltip("Duración de reserva si el Animator no entra en Roll (s).")]
        public float rollFallbackDuration = 0.75f;
        [Tooltip("Giro máximo durante la voltereta hacia la dirección pedida (grados/s).")]
        public float rollSteerRate = 90f;
        [Tooltip("Provisional. La voltereta se activa si el input relativo a la cámara apunta, como mucho a estos grados, " +
                 "hacia donde ya viaja el personaje (cualquier tecla: W, S, diagonales, cámara girada en el aire).")]
        [Range(10f, 120f)] public float rollMaxInputAngle = 60f;

        [Header("Control aéreo en salto estático (solo Test_Salto; desactivado por defecto)")]
        [Tooltip("Un salto que despega por debajo de staticAirMaxSpeed puede desplazarse un poco en el aire con WASD.")]
        public bool enableStaticAirControl = false;
        [Tooltip("Velocidad horizontal máxima alcanzable en el aire tras un salto estático (m/s). Provisional.")]
        public float staticAirMaxSpeed = 2.5f;
        [Tooltip("Aceleración horizontal en el aire tras un salto estático (m/s²). Provisional.")]
        public float staticAirAcceleration = 8f;

        [Header("Giro de 180° en carrera (solo Test_Salto; desactivado por defecto)")]
        public bool enableTurn180 = false;
        [Tooltip("Ángulo entre la dirección actual y la pedida a partir del cual se usa el giro de 180° (los de ~90° siguen igual).")]
        public float turnAngleThreshold = 110f;
        [Tooltip("Velocidad mínima para usar la animación de giro (m/s).")]
        public float turnMinSpeed = 3f;
        public string turnStateName = "Turn_180";
        [Tooltip("Estado del giro hacia el otro lado cuando se usa un clip propio en lugar del espejo Humanoid (vacío = no hay).")]
        public string turnStateNameMirrored = "";
        [Tooltip("Dirección en la que gira el clip original (se mide en el Editor). El otro lado usa el clip en espejo.")]
        public bool turnClipTurnsRight = true;
        [Tooltip("Fracción del giro (0..1) según el tiempo normalizado de la animación; se extrae del clip en el Editor.")]
        public AnimationCurve turnYawCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        [Tooltip("Duración de reserva si el Animator no entra en el estado (s).")]
        public float turnFallbackDuration = 0.7f;
        [Tooltip("Frenado durante el giro (m/s²): el cuerpo pivota sobre el sitio.")]
        public float turnBrake = 40f;
        [Tooltip("Initial animation fraction used for gradual deceleration to zero.")]
        [Range(0.1f, 0.9f)] public float turnDecelerationFraction = 0.6f;
        [Tooltip("Time to accelerate smoothly after the turn (s).")]
        public float turnExitAccelerationTime = 0.22f;
        [Tooltip("02-12: fracción de la animación de giro (0..1) desde la que empieza a salir hacia la nueva dirección (1 = esperar al final como antes). Provisional.")]
        [Range(0.5f, 1f)] public float turnEarlyExitStart = 0.75f;
        float turnEarlySpeed;
        [Tooltip("Giro máximo (grados/s) para alinearse con la dirección pedida al salir del giro de 180°.")]
        public float turnExitSteerRate = 360f;
        [Tooltip("Angle tolerance for using the run phase to break a straight-back side tie.")]
        [Range(0f, 45f)] public float turnSideTieBreakAngle = 12f;
        [Tooltip("Velocidad de salida tras el giro si se mantiene WASD (fracción de launchSpeed).")]
        [Range(0f, 1f)] public float turnExitSpeedFraction = 0.8f;
        [Tooltip("Mezcla de entrada a la animación de giro (s).")]
        public float turnCrossFade = 0.08f;
        [Tooltip("Tiempo mínimo entre el final de un giro y el siguiente (s): evita giros dobles accidentales.")]
        public float turnCooldown = 0.25f;
        [Tooltip("Estado de carrera cuyo ciclo se usa para elegir el clip de giro.")]
        public string runStateName = "Run";
        [Tooltip("Fase del ciclo de Run (0..1) cuya pose de piernas coincide con el inicio del clip de giro derecho.")]
        [Range(0f, 1f)] public float turnPhaseRight = 0.43f;
        [Tooltip("Fase del ciclo de Run (0..1) que coincide con el inicio del clip de giro izquierdo (espejo).")]
        [Range(0f, 1f)] public float turnPhaseLeft = 0.95f;
        [Tooltip("Margen de fase aceptado (fracción del ciclo).")]
        [Range(0f, 0.25f)] public float turnPhaseWindow = 0.08f;
        [Tooltip("Espera máxima para encontrar la fase (s); después se usa el clip más cercano con mezcla larga.")]
        public float turnMaxWait = 0.2f;
        [Tooltip("Mezcla de entrada cuando no se pudo esperar a la fase (s).")]
        public float turnCrossFadeForced = 0.16f;

        // Automated Play Mode tests feed input here instead of the keyboard (null = real keyboard).
        public static Vector2? TestInputOverride;
        public static bool TestJumpPressed;
        // Automated tests can force the roll key (W) state; null = real keyboard.
        public static bool? TestRollKeyOverride;

        public static readonly int MovingHash = Animator.StringToHash("Moving");
        public static readonly int SpeedHash = Animator.StringToHash("Speed");
        public static readonly int RunPlaybackHash = Animator.StringToHash("RunPlayback");
        public static readonly int JumpHash = Animator.StringToHash("Jump");
        public static readonly int AirborneHash = Animator.StringToHash("Airborne");
        public static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
        public static readonly int Turn180Hash = Animator.StringToHash("Turn180");
        public static readonly int TurnMirrorHash = Animator.StringToHash("TurnMirror");

        private bool turning;
        private float turnSign = 1f, turnTimer, landingLock;
        private Quaternion turnStartRotation;
        private Vector3 turnStartDir;
        private int turnStateHash, turnStateHashMirrored;
        private bool turnSeenState, turnRequestedThisFrame;
        private float turnCooldownLeft, turnWait, turnEntrySpeed;
        private bool turnExitAccelerating;
        private float turnExitTimer;
        private int runStateHash;

        private bool rolling, rollSeenState, staticAirJump;
        private float rollTimer;
        private int rollStateHash;
        public bool IsRolling => rolling;
        public int RollCount { get; private set; }
        public int HardLandingCount { get; private set; }

        private bool RollKeyHeld()
        {
            if (TestRollKeyOverride.HasValue) return TestRollKeyOverride.Value;
            // "seguir avanzando": the camera-relative input points along the current travel, whatever key that is
            // (before: literal W, so after turning the camera 180° in the air only S kept the direction and it never rolled)
            if (!HasMoveInput) return false;
            Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
            Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up) : Vector3.forward;
            if (fwd.sqrMagnitude < 1e-4f) return false;
            fwd.Normalize();
            Vector3 desired = fwd * lastMoveInput.y + Vector3.Cross(Vector3.up, fwd) * lastMoveInput.x;
            Vector3 travel = Vector3.ProjectOnPlane(moveDir, Vector3.up);
            if (desired.sqrMagnitude < 1e-4f || travel.sqrMagnitude < 1e-4f) return false;
            return Vector3.Angle(travel, desired) <= rollMaxInputAngle;
        }
        private Vector2 lastMoveInput;

        private void StartRoll()
        {
            rolling = true; rollTimer = 0f; rollSeenState = false; RollCount++;
            landingLock = 0f; braking = false; landingBraking = false;
            speed = Mathf.Min(speed, runSpeed);           // keep the landing momentum (never above run speed)
            buildUp = BuildUpFromSpeed(speed);
            if (animator != null && animator.HasState(0, rollStateHash))
                animator.CrossFadeInFixedTime(rollStateHash, rollCrossFade, 0, 0f);
        }

        // Roll keeps the horizontal momentum; the Animator decides when it ends (Roll -> Run/Idle).
        private void UpdateRoll(float dt, Vector2 input)
        {
            rollTimer += dt;
            bool inRoll = false;
            if (animator != null)
            {
                var cur = animator.GetCurrentAnimatorStateInfo(0);
                if (cur.shortNameHash == rollStateHash)
                {
                    inRoll = true;
                }
                else if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == rollStateHash) inRoll = true;
            }
            if (inRoll) rollSeenState = true;

            if (RollKeyHeld() || HasMoveInput)
            {
                if (HasMoveInput)
                {
                    Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
                    Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up) : Vector3.forward;
                    if (fwd.sqrMagnitude > 1e-4f)
                    {
                        fwd.Normalize();
                        Vector3 desired = (fwd * input.y + Vector3.Cross(Vector3.up, fwd) * input.x).normalized;
                        if (Vector3.Angle(moveDir, desired) <= airBackwardIgnoreAngle)
                            moveDir = Vector3.RotateTowards(moveDir, desired, rollSteerRate * Mathf.Deg2Rad * dt, 0f);
                    }
                }
                if (speed < launchSpeed) speed = Mathf.MoveTowards(speed, launchSpeed, acceleration * dt);   // never slower, only build up
                buildUp = BuildUpFromSpeed(speed);
            }
            else
            {
                speed = Mathf.MoveTowards(speed, 0f, fallbackDeceleration * dt);
                buildUp = 0f;
            }
            if (moveDir.sqrMagnitude > 1e-6f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(moveDir, Vector3.up), turnSpeed * dt);

            bool fallbackEnd = !rollSeenState && rollTimer > 0.15f + rollFallbackDuration;
            if ((rollSeenState && !inRoll) || fallbackEnd || rollTimer > rollFallbackDuration * 2f)   // ends after the exit blend: no jump while Roll is still blending out
            {
                rolling = false;
                turnExitAccelerating = false;
            }
        }

        public bool IsTurning => turning;
        public bool IsTurnRecovering => turnExitAccelerating;
        public int TurnCount { get; private set; }

        private CharacterController controller;
        private InputAction move;
        private InputAction jump;
        private bool airborne, landingBraking;
        private float sinceGrounded, sinceJumpPressed = 99f;

        private Vector3 airForward = Vector3.forward;

        // Take-off direction: the velocity direction when moving, otherwise the facing direction.
        private Vector3 FlatForward()
        {
            Vector3 d = speed > 0.2f ? moveDir : transform.forward;
            d.y = 0f;
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
        }

        // Phase (0..1) of the Run cycle if Run is the state being shown (current, or the one blending in).
        private bool TryGetRunPhase(out float phase)
        {
            phase = 0f;
            if (animator == null) return false;
            var cur = animator.GetCurrentAnimatorStateInfo(0);
            if (animator.IsInTransition(0))
            {
                var next = animator.GetNextAnimatorStateInfo(0);
                if (next.shortNameHash != runStateHash) return false;
                phase = Mathf.Repeat(next.normalizedTime, 1f); return true;
            }
            if (cur.shortNameHash != runStateHash) return false;
            phase = Mathf.Repeat(cur.normalizedTime, 1f); return true;
        }

        // Respond on the input frame. Blend from the visible stride into the authored
        // planted-foot pose; waiting for a whole Run cycle made reversals feel delayed.
        private void RequestTurn(Vector3 desired, float dt)
        {
            turnRequestedThisFrame = true;
            if (animator == null || !animator.HasState(0, turnStateHash)) return;
            StartTurn(turnCrossFade);
        }
        private void StartTurn(float crossFade)
        {
            turnWait = 0f;
            turning = true; turnTimer = 0f; turnSeenState = false; TurnCount++;
            turnEntrySpeed = speed;
            turnExitAccelerating = false; turnExitTimer = 0f;
            // start from where the character is actually facing (no snap to the velocity direction)
            turnStartDir = transform.forward; turnStartDir.y = 0f;
            if (turnStartDir.sqrMagnitude < 1e-6f) turnStartDir = moveDir;
            turnStartDir.Normalize();
            moveDir = turnStartDir;
            turnStartRotation = Quaternion.LookRotation(turnStartDir, Vector3.up);
            turnSign = turnClipTurnsRight ? 1f : -1f;
            braking = false; landingBraking = false; buildUp = 0f;
            if (animator != null)
            {
                animator.SetBool(TurnMirrorHash, false);
                animator.ResetTrigger(Turn180Hash);   // never leave a request pending
                // Enter the turn state directly: works from any grounded state or blend, so the animation and
                // the root rotation always start together (a trigger could wait for a state with a turn transition).
                int hash = turnStateHash;
                if (animator.HasState(0, hash)) animator.CrossFadeInFixedTime(hash, crossFade, 0, 0f);
            }
        }

        // Normalized time of the turn state (current or blending in); -1 if the Animator is not playing it.
        private float ReadTurnNormalizedTime()
        {
            if (animator == null) return -1f;
            var cur = animator.GetCurrentAnimatorStateInfo(0);
            if (animator.IsInTransition(0))
            {
                var next = animator.GetNextAnimatorStateInfo(0);
                if (next.shortNameHash == turnStateHash || next.shortNameHash == turnStateHashMirrored) return next.normalizedTime;
            }
            return (cur.shortNameHash == turnStateHash || cur.shortNameHash == turnStateHashMirrored) ? cur.normalizedTime : -1f;
        }

        private void UpdateTurn(float dt)
        {
            turnSign = turnClipTurnsRight ? 1f : -1f;
            turnTimer += dt;
            float n = ReadTurnNormalizedTime();
            bool leftState = false;
            if (n >= 0f) turnSeenState = true;
            else if (turnSeenState) { leftState = true; n = 1f; }                 // the Animator already left the turn: finish
            else if (turnTimer < 0.15f) n = 0f;                                  // CrossFade not applied yet: hold, one clock only
            else n = turnFallbackDuration > 0f ? (turnTimer - 0.15f) / turnFallbackDuration : 1f;   // turn state missing
            float k = Mathf.Clamp01(turnYawCurve.Evaluate(Mathf.Clamp01(n)));
            transform.rotation = turnStartRotation * Quaternion.Euler(0f, turnSign * 180f * k, 0f);
            float decelEnd = Mathf.Clamp(turnDecelerationFraction, 0.1f, 0.9f);
            float decelT = Mathf.Clamp01(n / decelEnd);
            // Smoothstep reaches a true pivot before the clip ends without an abrupt initial brake.
            speed = turnEntrySpeed * (1f - decelT * decelT * (3f - 2f * decelT));
            // 02-12 (auditoría Codex + QA: 0,35 s parado, 0,92 s hasta volver a correr): en el último tramo del giro, ya casi
            // de cara, empieza a salir hacia la nueva dirección (hasta la mitad de la velocidad de salida); el final enlaza sin escalón
            float exitFull = launchSpeed * turnExitSpeedFraction;
            if (HasMoveInput && turnEarlyExitStart < 1f && n > turnEarlyExitStart && k > 0.8f)
            {
                float e = Mathf.Clamp01((n - turnEarlyExitStart) / Mathf.Max(0.01f, 1f - turnEarlyExitStart));
                moveDir = -turnStartDir;
                // 03-12 (revisión Codex): con aceleración limitada, sin salto de velocidad cuando k cruza 0,8 o la animación avanza varios fotogramas
                float target = exitFull * 0.5f * e * e * (3f - 2f * e);
                turnEarlySpeed = Mathf.MoveTowards(turnEarlySpeed, target, exitFull / Mathf.Max(0.05f, turnExitAccelerationTime) * dt);
                speed = turnEarlySpeed;
            }
            else turnEarlySpeed = 0f;
            if (n >= 1f || leftState || turnTimer > turnFallbackDuration * 2f + 0.15f)
            {
                turning = false; turnCooldownLeft = turnCooldown;
                transform.rotation = turnStartRotation * Quaternion.Euler(0f, turnSign * 180f, 0f);
                bool earlyExit = HasMoveInput && Vector3.Dot(moveDir, -turnStartDir) > 0.99f && speed > 0.01f;
                float carried = earlyExit ? Mathf.Min(speed, exitFull) : 0f;
                moveDir = -turnStartDir;
                speed = carried;
                buildUp = 0f;
                turnExitAccelerating = HasMoveInput && turnExitAccelerationTime > 0f;
                // continue the exit ramp from the speed already reached (inverse smoothstep), not from zero
                float p = exitFull > 0.01f ? Mathf.Clamp01(carried / exitFull) : 0f;
                turnExitTimer = p > 0f ? (0.5f - Mathf.Sin(Mathf.Asin(1f - 2f * p) / 3f)) * turnExitAccelerationTime : 0f;
            }
        }

        [System.NonSerialized] public Personajes.PhoenixFlight Flight;
        public bool IsAirborne => airborne;
        public float VerticalVelocity => verticalVelocity;
        public int JumpCount { get; private set; }
        private Vector3 moveDir = Vector3.forward;
        private float speed, buildUp, verticalVelocity;
        private bool braking;
        private float brakeStartSpeed, brakeWait;
        private int stopStateHash;

        public Vector3 HorizontalVelocity => moveDir * (speed * Mathf.Max(0.01f, SpeedMultiplier * BoostMultiplier * FormMultiplier));
        /// <summary>Temporary multiplier of the horizontal displacement set by abilities (1 = none). Not serialized.</summary>
        [System.NonSerialized] public float SpeedMultiplier = 1f;
        /// <summary>Second, independent multiplier for movement abilities (sword flash C) so they never overwrite SpeedMultiplier (X).</summary>
        [System.NonSerialized] public float BoostMultiplier = 1f;
        /// <summary>Third independent multiplier: the Ascension transformation (AscensionGameplay). 1 = base form. Not serialized.</summary>
        [System.NonSerialized] public float FormMultiplier = 1f;
        /// <summary>Camera-relative move input supplied by an ability (e.g. sword flash C keeps running forward and is steered with WASD). Null = keyboard.</summary>
        [System.NonSerialized] public Vector2? ExternalMoveInput;
        public bool HasMoveInput { get; private set; }
        public bool IsBraking => braking;
        public float StopNormalizedTime { get; private set; } = -1f;
        public float RunPlayback { get; private set; } = 1f;

        /// <summary>
        /// Called by an external action (e.g. the sword combo) that paused this component, right before re-enabling it:
        /// clears timers frozen while disabled and, unless the run continues, the stored speed (no slide back into motion).
        /// </summary>
        /// <summary>An external action turned the root (e.g. the steered sword combo): resume moving the way it faces.</summary>
        public void AlignMoveDirToFacing()
        {
            Vector3 f = transform.forward; f.y = 0f;
            if (f.sqrMagnitude > 1e-4f) moveDir = f.normalized;
        }

        public void ResetAfterExternalAction(bool keepRunSpeed, float fallSpeed = 0f, bool leftGround = false)
        {
            landingLock = 0f; braking = false; landingBraking = false; turnExitAccelerating = false;
            if (!keepRunSpeed) { speed = 0f; buildUp = 0f; }
            else buildUp = BuildUpFromSpeed(speed);   // resume the run from the kept speed (no dip and re-acceleration)
            verticalVelocity = Mathf.Min(fallSpeed, 0f);   // continue a fall that started during the action
            if (leftGround) { sinceGrounded = 99f; airForward = moveDir; }   // no coyote-time jump after leaving an edge
        }

        internal float SkillVerticalStep(float vy, float dt)
        {
            if (controller.isGrounded && vy <= 0f) return -2f;
            float g = vy > 0f ? jumpRiseGravity : jumpFallGravity;
            if (Mathf.Abs(vy) < apexSpeedWindow) g *= apexGravityScale;
            return vy + g * dt;
        }

        internal void ResumeAfterSkill(bool moving, float vy)
        {
            bool inAir = !controller.isGrounded;
            ResetAfterExternalAction(moving, vy, inAir);
            if (inAir && airborne) verticalVelocity = vy;
        }

        internal void ResetForRespawn()
        {
            StopClimbing();
            ResetWallRunState();
            turning = rolling = airborne = staticAirJump = seqActive = quickLandPending = false;
            sinceJumpPressed = sinceGrounded = 99f;
            hitInputBlockedUntil = lastJumpPressTime = -100f;
            turnCooldownLeft = 0;
            ExternalMoveInput = null;
            ResetAfterExternalAction(false);
            AlignMoveDirToFacing();
            if (controller.enabled && (controller.Move(Vector3.down * .08f) & CollisionFlags.Below) != 0)
            {
                sinceGrounded = 0;
                ResetJumpSequence();
            }
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponent<Animator>();
            if (animator != null) animator.applyRootMotion = false;
            // Cosmetic observer only: no additional motor or changes to jump/turn/landing decisions.
            if (enableJump && animator && !GetComponent<LegendsAscend.Presentation.LocomotionVisualPolish>())
                gameObject.AddComponent<LegendsAscend.Presentation.LocomotionVisualPolish>();
            stopStateHash = Animator.StringToHash(stopStateName);
            turnStateHash = Animator.StringToHash(turnStateName);
            runStateHash = Animator.StringToHash(runStateName);
            rollStateHash = Animator.StringToHash(rollStateName);
            InitVaultHashes();
            // Legacy serialized mirrored-state names cannot select another clip.
            turnStateHashMirrored = turnStateHash;
            moveDir = transform.forward; moveDir.y = 0f; moveDir.Normalize();
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            jump.performed += _ => lastJumpPressTime = Time.time;
            InitGait();   // caminar / correr (ProtagonistaTestLocomotion.Walk.cs)
        }

        // 02-12 (auditoría Codex): the jump action stays enabled while a combo/ability pauses the locomotion, so a Space
        // pressed just before control comes back is buffered (jumpBuffer) instead of lost; a stale press never fires.
        private float lastJumpPressTime = -10f;
        private void OnEnable()
        {
            move.Enable(); jump.Enable();
            float ago = Time.time - lastJumpPressTime;
            sinceJumpPressed = ago <= jumpBuffer ? ago : 99f;
        }
        private void OnDisable() { move.Disable(); RestoreStepOffset(); ResetWallRunState(); }
        private void OnDestroy() { move.Dispose(); jump.Dispose(); DisposeGait(); }

        // Normalized time of Run_Stop whether it is the current state or the one being blended in (-1 if not playing).
        private float ReadStopNormalizedTime()
        {
            if (animator == null) return -1f;
            var cur = animator.GetCurrentAnimatorStateInfo(0);
            if (cur.shortNameHash == stopStateHash && !animator.IsInTransition(0)) return cur.normalizedTime;
            if (animator.IsInTransition(0))
            {
                var next = animator.GetNextAnimatorStateInfo(0);
                if (next.shortNameHash == stopStateHash) return next.normalizedTime;
                if (cur.shortNameHash == stopStateHash) return cur.normalizedTime;
            }
            return -1f;
        }

        private float BuildUpFromSpeed(float s)
        {   // inverse of the build-up curve (numeric) so resuming during braking continues from the current speed
            float f = Mathf.InverseLerp(launchSpeed, runSpeed, s);
            if (f <= 0f) return 0f;
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 12; i++) { float mid = (lo + hi) * 0.5f; if (buildUpCurve.Evaluate(mid) < f) lo = mid; else hi = mid; }
            return hi * buildUpTime;
        }

        [Tooltip("Seconds the move input stays ignored after a hit reaction releases the player (provisional), so the run does not restart between the blows of an enemy combo.")]
        [Min(0f)] public float hitInputGrace = 0.2f;
        float hitInputBlockedUntil = -1f;

        private void StopForHitReaction(bool wallRecovery)
        {
            speed = 0f; buildUp = 0f; braking = false; landingBraking = false; turnExitAccelerating = false;
            hitInputBlockedUntil = wallRecovery ? Time.time : Time.time + hitInputGrace;
            if (animator != null)
            {
                animator.SetBool(MovingHash, false);
                animator.SetFloat(SpeedHash, 0f);
            }
        }

        // Going down a ramp the floor drops faster than the stick-down speed: without this the character flickered into
        // the falling animation. Only snaps onto walkable ground within groundSnapDistance (a real drop still falls).
        private void SnapToGround()
        {
            float radius = controller.radius * 0.9f;
            Vector3 foot = transform.position + controller.center + Vector3.down * (controller.height * 0.5f - controller.radius);
            if (!Physics.SphereCast(foot, radius, Vector3.down, out RaycastHit hit, groundSnapDistance + controller.radius - radius, ~0, QueryTriggerInteraction.Ignore)) return;
            if (hit.collider.transform.IsChildOf(transform) || hit.normal.y < Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad)) return;
            if ((controller.Move(Vector3.down * (hit.distance + controller.skinWidth + 0.02f)) & CollisionFlags.Below) != 0) GroundSnapCount++;
        }

        private void Update()
        {
            RestoreStepOffset();
            if (inConversation) { ConversationStep(Time.deltaTime); return; }
            if (CombatReaction && CombatReaction.StepMotion(Time.deltaTime))
            {   // 25-11: hit reaction owns the body. Stop the run underneath it (speed + Animator), otherwise the legs
                // kept running under the reaction and the run restarted between the blows of an enemy combo.
                StopForHitReaction(CombatReaction.InWallRecovery);
                return;
            }
            if(Flight && Flight.Flying)
            {
                speed=buildUp=verticalVelocity=0;
                sinceGrounded=sinceJumpPressed=99f;
                turning=rolling=braking=false;
                airborne=true;
                controller.Move(Flight.Velocity * Time.deltaTime);
                return;
            }
            // Wall recovery gives motion back while the pose is still fading.
            if (CombatReaction && CombatReaction.VisualWeight > 0.1f && !CombatReaction.InWallRecovery) StopForHitReaction(false);
            float dt = Time.deltaTime;
            Vector2 input = TestInputOverride ?? ExternalMoveInput ?? move.ReadValue<Vector2>();
            if (Time.time < hitInputBlockedUntil && TestInputOverride == null && ExternalMoveInput == null) input = Vector2.zero;   // short grace after a hit
            if (input.sqrMagnitude > 1f) input.Normalize();
            lastMoveInput = input;
            bool hadInput = HasMoveInput;
            HasMoveInput = input.sqrMagnitude > 0.01f;
            if (landingLock > 0f) landingLock -= dt;
            if (turnCooldownLeft > 0f) turnCooldownLeft -= dt;
            turnRequestedThisFrame = false;
            TrackWallEffort(dt, input);
            if (climbing) { if (ClimbStep(dt, input)) return; }   // climbing owns the frame (ProtagonistaTestLocomotion.Climb.cs)
            else
            {
                if (enableWallRun && WallRunStep(dt, input)) return;   // wall run owns movement this frame (ProtagonistaTestLocomotion.WallRun.cs)
                if (!enableWallRun && mantling) { UpdateMantle(dt); if (mantling) return; }
                if (!enableWallRun && vaulting) { UpdateVault(dt, input); return; }
                if (enableClimb && !wallRunning && !mantling && !vaulting && ClimbStep(dt, input)) return;
            }

            if (enableTurn180 && turning)
            {   // 180° turn: the animation drives the timing, the transform follows the clip's own yaw curve
                UpdateTurn(dt);
            }
            else if (rolling)
            {   // landing roll (only reachable with enableLandingRoll)
                UpdateRoll(dt, input);
            }
            else if (enableJump && landingLock > 0f && !airborne)
            {   // landing: full stop, no sliding through Jump_Land
                speed = 0f; braking = false; landingBraking = false; buildUp = 0f;
            }
            else if (HasMoveInput)
            {
                Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
                Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up) : Vector3.forward;
                if (fwd.sqrMagnitude < 1e-4f && cam != null) fwd = Vector3.ProjectOnPlane(cam.up, Vector3.up);
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Vector3 desired = (fwd * input.y + right * input.x).normalized;

                landingBraking = false;
                if (turnExitAccelerating && !airborne)
                {
                    turnExitTimer += dt;
                    float exitT = Mathf.Clamp01(turnExitTimer / Mathf.Max(0.01f, turnExitAccelerationTime));
                    float smoothExit = exitT * exitT * (3f - 2f * exitT);
                    // finish aligning with the requested direction gently (no 900°/s snap right after the turn)
                    moveDir = Vector3.RotateTowards(moveDir, desired, turnExitSteerRate * Mathf.Deg2Rad * dt, 0f);
                    transform.rotation = Quaternion.LookRotation(moveDir, Vector3.up);
                    speed = launchSpeed * turnExitSpeedFraction * smoothExit;
                    buildUp = 0f;
                    if (exitT >= 1f) turnExitAccelerating = false;
                }
                else if (enableJump && airborne)
                {   // in the air: no turning back, only a slight left/right drift around the take-off direction;
                    // keep the take-off momentum (no build-up, no braking)
                    float signedAngle = Vector3.SignedAngle(airForward, desired, Vector3.up);
                    if (staticAirJump)
                    {   // jump from (almost) standing: small, capped air drift toward the input
                        if (Mathf.Abs(signedAngle) <= airBackwardIgnoreAngle)
                        {
                            Vector3 v = Vector3.MoveTowards(moveDir * speed, desired * staticAirMaxSpeed, staticAirAcceleration * dt);
                            speed = v.magnitude;
                            if (speed > 1e-3f) moveDir = v / speed;
                        }
                    }
                    else if (Mathf.Abs(signedAngle) <= airBackwardIgnoreAngle)
                    {
                        float clamped = Mathf.Clamp(signedAngle, -airSteerMaxAngle, airSteerMaxAngle);
                        Vector3 target = Quaternion.AngleAxis(clamped, Vector3.up) * airForward;
                        moveDir = Vector3.RotateTowards(moveDir, target, airSteerRate * Mathf.Deg2Rad * dt, 0f);
                    }
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(moveDir, Vector3.up), turnSpeed * dt);
                }
                else if (enableTurn180 && speed >= turnMinSpeed && Vector3.Angle(moveDir, desired) >= turnAngleThreshold)
                {   // keep the course while waiting (cooldown / leg phase): never an instant snap-turn
                    turnRequestedThisFrame = true;
                    if (turnCooldownLeft <= 0f) RequestTurn(desired, dt);
                }
                else
                {
                    if (!hadInput) { buildUp = braking ? BuildUpFromSpeed(speed) : 0f; braking = false; }
                    if (speed < 0.2f) moveDir = desired;
                    float angle = Vector3.Angle(moveDir, desired);
                    moveDir = Vector3.RotateTowards(moveDir, desired, velocityTurnRate * Mathf.Deg2Rad * dt, 0f);
                    if (angle > 120f && speed > launchSpeed * reversalKeep)
                    {   // sharp reversal: lose some speed (not all of it), keep part of the build-up
                        speed = Mathf.MoveTowards(speed, launchSpeed * reversalKeep, reversalBrake * dt);
                        buildUp = Mathf.Min(buildUp, BuildUpFromSpeed(speed));
                    }
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(desired, Vector3.up), turnSpeed * dt);

                    buildUp = Mathf.Min(buildUp + dt, buildUpTime);
                    float target = GaitTarget(Mathf.Lerp(launchSpeed, runSpeed, buildUpCurve.Evaluate(buildUpTime > 0f ? buildUp / buildUpTime : 1f)));
                    if (speed < launchSpeed) speed = Mathf.MoveTowards(speed, target, GaitRate(target) * dt);
                    else speed = Mathf.MoveTowards(speed, target, GaitRate(target) * dt);   // build-up target already ramps progressively
                }
            }
            else if (enableJump && airborne)
            {   // no input in the air: keep momentum
                braking = false; buildUp = 0f;
            }
            else if (enableJump && landingBraking)
            {   // landed without input: plant the feet quickly instead of sliding through Land
                braking = false; buildUp = 0f;
                speed = Mathf.MoveTowards(speed, 0f, LandingBrakeNow() * dt);
                if (speed <= 0f) landingBraking = false;
            }
            else if (StopWalking(dt)) { }
            else
            {
                turnExitAccelerating = false;
                if (hadInput && speed > 0.1f)
                {   // keys released: brake from the current speed, keeping the current direction
                    braking = true; brakeWait = 0f; brakeStartSpeed = speed;
                }
                StopNormalizedTime = ReadStopNormalizedTime();
                if (braking && StopNormalizedTime >= 0f)
                {   // speed follows the Run_Stop timeline and reaches exactly zero at its end
                    float k = StopNormalizedTime >= 1f ? 0f : Mathf.Max(0f, stopSpeedCurve.Evaluate(StopNormalizedTime));
                    speed = brakeStartSpeed * k;
                    if (StopNormalizedTime >= 1f) braking = false;
                }
                else if (braking && brakeWait < 0.15f)
                {   // the animator enters Run_Stop on its next update: hold the speed instead of a 1-frame dip
                    brakeWait += dt;
                }
                else
                {
                    speed = Mathf.MoveTowards(speed, 0f, fallbackDeceleration * dt);
                    if (speed <= 0f) braking = false;
                }
                buildUp = 0f;
            }
            if (!turnRequestedThisFrame) turnWait = 0f;   // the reversal was released: cancel the pending turn
            if (!HasMoveInput) { /* keep StopNormalizedTime from the braking branch */ }
            else StopNormalizedTime = ReadStopNormalizedTime();

            bool jumpedThisFrame = false;
            // highest point of the current air time (fall height for the landing choice)
            if (!airborne) airPeakY = transform.position.y; else airPeakY = Mathf.Max(airPeakY, transform.position.y);
            if (!enableJump)
            {
                if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
                verticalVelocity += gravity * dt;
            }
            else
            {
                bool grounded = controller.isGrounded && verticalVelocity <= 0f;
                sinceGrounded = grounded ? 0f : sinceGrounded + dt;
                bool pressed = TestJumpPressed || jump.WasPressedThisFrame();
                TestJumpPressed = false;
                sinceJumpPressed = CarryingPassenger ? 99f : pressed ? 0f : sinceJumpPressed + dt;

                if (!turning && !rolling && sinceJumpPressed <= jumpBuffer && sinceGrounded <= coyoteTime && verticalVelocity <= 0.01f)
                {   // single test jump (the game's triple jump lives in PlayerMotor/JumpController, not here)
                    float g = Mathf.Abs(jumpRiseGravity);
                    verticalVelocity = Mathf.Sqrt(2f * g * Mathf.Max(0.01f, TakeoffJumpHeight()));   // 04-12: lower in-place jump (AirJump.cs)
                    // boost from the capped run speed: chaining jumps can never stack the boost
                    if (HasMoveInput)
                    {   // 02-12: longer jumps (user request), a bit more at full run; provisional values
                        float baseSpeed = Mathf.Min(speed, runSpeed);
                        float v = baseSpeed * jumpForwardBoost * jumpDistanceBoost;
                        if (baseSpeed >= runSpeed * runJumpSpeedFraction) v *= runJumpBoost;
                        speed = Mathf.Max(v, Mathf.Max(jumpMinForwardSpeed, jumpMoveMinSpeed));
                    }
                    else speed = Mathf.Min(speed, runSpeed);
                    airForward = FlatForward();
                    staticAirJump = enableStaticAirControl && speed < staticAirMaxSpeed;
                    braking = false; landingBraking = false;
                    sinceJumpPressed = 99f; sinceGrounded = 99f;
                    airborne = true; turnExitAccelerating = false; jumpedThisFrame = true; JumpCount++;
                    OnGroundJumpStarted();   // 04-12: jump sequence count (AirJump.cs)
                    airPeakY = transform.position.y;
                    Jumped?.Invoke(1);
                }
                else if (TryAirJump(grounded)) jumpedThisFrame = true;   // 04-12: double jump, Front Twist Flip (AirJump.cs)
                else if (grounded)
                {
                    if (airborne)
                    {   // touchdown. 02-12 (user request): only a considerable fall plays the long landing (Jump_Land + full stop);
                        // a short drop / normal jump lands quickly and keeps running (or plants the feet without input)
                        staticAirJump = false; BeginTouchdown();   // 04-12 (AirJump.cs)
                        LastFallHeight = Mathf.Max(0f, airPeakY - transform.position.y);
                        LastLandingHard = LastFallHeight >= HardLandingHeightNow(hardLandingHeight);   // 04-12: the flip has its own quick recovery
                        if (enableLandingRoll && !turning && LastFallHeight >= rollMinFallHeight && !LastLandingAfterAirJump && RollKeyHeld()) StartRoll();   // never mid Turn180; still moving forward (camera-relative): roll and keep running
                        else if (LastLandingHard && landingLockTime > 0f) { landingLock = landingLockTime; speed = 0f; braking = false; buildUp = 0f; landingBraking = false; HardLandingCount++; }
                        else
                        {
                            speed = Mathf.Min(speed, runSpeed);
                            landingBraking = !HasMoveInput; braking = false;
                            if (HasMoveInput) buildUp = BuildUpFromSpeed(speed);
                            quickLandPending = true; QuickLandingCount++;
                        }
                        Landed?.Invoke(LastFallHeight, LastLandingHard);
                    }
                    airborne = false;
                    verticalVelocity = -2f;
                    ResetJumpSequence();   // 04-12: only feet on the ground reset the jump count (AirJump.cs)
                }
                else if (sinceGrounded > coyoteTime && !airborne) { airborne = true; airForward = FlatForward(); OnLeftGroundWithoutJump(); }   // walked off a ledge

                if (!jumpedThisFrame && !grounded)
                {
                    float g = verticalVelocity > 0f ? jumpRiseGravity : jumpFallGravity;
                    if (Mathf.Abs(verticalVelocity) < apexSpeedWindow) g *= apexGravityScale;
                    verticalVelocity += g * dt;
                }
            }
            float mult = Mathf.Max(0.01f, SpeedMultiplier * BoostMultiplier * FormMultiplier);   // temporary buffs: X charge x C extreme run x transformation; 1 = unchanged
            if (groundStepHeight > controller.stepOffset && !airborne && !jumpedThisFrame)
            { ownStepOffset = controller.stepOffset; controller.stepOffset = Mathf.Min(groundStepHeight, controller.height); }
            CollisionFlags flags = controller.Move((moveDir * (speed * mult) + Vector3.up * verticalVelocity) * dt);
            if (groundSnapDistance > 0f && !jumpedThisFrame && !airborne && verticalVelocity <= 0f && !controller.isGrounded) SnapToGround();
            if (enableJump && (flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;
            if ((flags & CollisionFlags.Sides) != 0 && dt > 0f)
            {   // against a wall: keep only the speed the controller could actually travel
                Vector3 real = controller.velocity; real.y = 0f;
                float along = Mathf.Max(0f, Vector3.Dot(real, moveDir)) / mult;   // back to unbuffed units
                if (along < speed)
                {
                    if (braking && StopNormalizedTime >= 0f)
                    {
                        float k = Mathf.Max(0.01f, stopSpeedCurve.Evaluate(StopNormalizedTime));
                        brakeStartSpeed = Mathf.Min(brakeStartSpeed, along / k);
                    }
                    speed = along;
                    if (HasMoveInput) buildUp = Mathf.Min(buildUp, BuildUpFromSpeed(speed));
                }
            }

            if (animator != null)
            {
                animator.SetBool(MovingHash, HasMoveInput);
                animator.SetFloat(SpeedHash, speed);
                RunPlayback = syncRunAnimationToSpeed
                    ? Mathf.Lerp(Mathf.Clamp(minRunPlayback, 0.5f, 1f), Mathf.Clamp(maxRunPlayback, 0.75f, 1f), Mathf.InverseLerp(launchSpeed, runSpeed, speed))
                    : 1f;
                animator.SetFloat(RunPlaybackHash, RunPlayback);
                if (enableJump)
                {
                    if (jumpedThisFrame) animator.SetTrigger(JumpHash);
                    if (jumpedThisFrame) staticLandingCandidate = StaticLandingBlendSeconds > 0f && LastJumpWasStatic;
                    if (!airborne || HasMoveInput) staticLandingCandidate = false;
                    bool wasPreparing = preparingStaticLanding;
                    preparingStaticLanding = staticLandingCandidate && verticalVelocity < 0f && JumpsInSequence == 1
                        && airPeakY - transform.position.y < hardLandingHeight
                        && TimeToLanding <= StaticLandingBlendSeconds && animator.HasState(0, IdleStateHash);
                    animator.SetBool(AirborneHash, airborne && !preparingStaticLanding);
                    if (preparingStaticLanding && !wasPreparing)
                        animator.CrossFadeInFixedTime(IdleStateHash, Mathf.Max(.01f, TimeToLanding), 0);
                    animator.SetFloat(VerticalSpeedHash, verticalVelocity);
                    if (quickLandPending && !airborne && (!wasPreparing || HasMoveInput))
                    {   // skip the long Jump_Land clip: blend straight into the locomotion state
                        int target = HasMoveInput ? runStateHash : IdleStateHash;
                        if (target != 0 && animator.HasState(0, target)) animator.CrossFadeInFixedTime(target, quickLandCrossFade, 0);
                    }
                }
            }
            quickLandPending = false;
        }
    }
}
