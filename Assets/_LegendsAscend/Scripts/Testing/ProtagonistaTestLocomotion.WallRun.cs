using UnityEngine;

namespace LegendsAscend.Testing
{
    // Wall run for the Test_Salto prototype (disabled by default: Asteria and Test_Protagonista_Final are unaffected).
    // Running toward a tall wall (no jump needed) runs UP it; jumping alongside a wall runs HORIZONTALLY along it.
    // WASD (camera-relative) picks the heading on the wall from vertical (0°) to horizontal (90°, wallRunMaxHeadingAngle);
    // at the top it mantles onto the wall when there is a walkable surface.
    // Same CharacterController as the rest of the locomotion (always upright). The animation is the normal Run state:
    // only the model (Armature) is re-oriented in LateUpdate so the feet run on the wall. No root motion.
    public sealed partial class ProtagonistaTestLocomotion
    {
        [Header("Carrera por pared vertical (solo Test_Salto; desactivado por defecto). Valores provisionales")]
        public bool enableWallRun = false;
        [Tooltip("Capas consideradas pared.")]
        public LayerMask wallRunLayers = ~0;
        [Tooltip("Distancia de detección por delante del capsule (m): se engancha antes de chocar, sin perder velocidad.")]
        public float wallRunEntryDistance = 0.45f;
        [Tooltip("La pared debe llegar al menos a esta altura sobre los pies para entrar (m): bordillos y plataformas bajas no enganchan.")]
        public float wallRunMinWallHeight = 1.1f;
        [Tooltip("Velocidad mínima al engancharse (m/s): basta con acercarse a la pared, aunque se vaya despacio.")]
        public float wallRunStartSpeed = 7f;
        [Tooltip("Ángulo máximo entre la dirección pedida (WASD) y la perpendicular a la pared para entrar desde el suelo (grados).")]
        public float wallRunEntryMaxPushAngle = 75f;
        [Tooltip("Lo mismo en el aire (grados): >90 permite engancharse corriendo en paralelo a la pared tras saltar (carrera horizontal).")]
        public float wallRunAirEntryMaxPushAngle = 100f;
        [Tooltip("Rumbo máximo respecto a la vertical (grados). 90 = carrera horizontal. A/D no pasan de aquí (no provoca caída).")]
        [Range(0f, 90f)] public float wallRunMaxHeadingAngle = 90f;
        [Tooltip("Caída suave mientras se corre en horizontal (m/s, a 90°). 0 = totalmente plano.")]
        public float wallRunHorizontalSink = 0.4f;
        [Tooltip("Giro del rumbo con A/D sobre la pared (grados/s).")]
        public float wallRunSteerRate = 110f;
        [Tooltip("Velocidad máxima sobre la pared (m/s).")]
        public float wallRunMaxSpeed = 8f;
        [Tooltip("Pérdida de velocidad sobre la pared (m/s²).")]
        public float wallRunDeceleration = 1f;
        [Tooltip("Por debajo de esta velocidad el personaje se cae (m/s).")]
        public float wallRunMinSpeed = 5.5f;
        [Tooltip("Duración máxima sobre la pared (s).")]
        public float wallRunMaxTime = 1.6f;
        [Tooltip("Separación entre la raíz (eje del capsule) y la pared (m). Debe ser mayor que el radio del capsule.")]
        public float wallRunGap = 0.22f;
        [Tooltip("Corrección para mantener la separación (1/s).")]
        public float wallRunStickiness = 10f;
        [Tooltip("Altura del salto desde la pared con Espacio (m).")]
        public float wallJumpHeight = 1.3f;
        [Tooltip("Impulso horizontal que separa de la pared al saltar (m/s).")]
        public float wallJumpAwaySpeed = 4.5f;
        [Tooltip("Separación al caerse o soltar (m/s).")]
        public float wallReleaseAwaySpeed = 1.5f;
        [Tooltip("Velocidad vertical máxima conservada al caerse de la pared (m/s).")]
        public float wallFallMaxUpSpeed = 1.5f;
        [Tooltip("Tiempo tras salir de una pared antes de poder engancharse a OTRA (s). La misma pared exige tocar el suelo.")]
        public float wallRunReattachDelay = 0.25f;
        [Tooltip("02-12 (petición del usuario): saltar contra la pared o rozarla engancha aunque ya se esté cayendo, hasta esta velocidad de caída (m/s). Antes 6.")]
        public float wallRunMaxEntryFallSpeed = 12f;
        [Tooltip("02-12: entrando desde el AIRE el rumbo no pasa de este ángulo respecto a la vertical (grados): rozar la pared en un salto sube en diagonal hasta el borde en lugar de correr en horizontal. 90 = comportamiento anterior.")]
        [Range(0f, 90f)] public float wallRunAirMaxHeadingAngle = 55f;
        [Tooltip("02-12: margen extra (grados) sobre wallRunAirEntryMaxPushAngle para engancharse rozando la pared en el aire.")]
        [Range(0f, 30f)] public float wallRunAirGrazeExtraAngle = 12f;
        private bool wallRunFromAir;
        private float WallHeadingLimit => wallRunFromAir ? Mathf.Min(wallRunMaxHeadingAngle, wallRunAirMaxHeadingAngle) : wallRunMaxHeadingAngle;

        [Header("Trepar el borde superior")]
        [Tooltip("Altura sobre los pies del rayo que detecta el final de la pared (m).")]
        public float mantleProbeHeight = 0.25f;
        [Tooltip("Distancia desde la cara de la pared hasta donde se apoya encima (m).")]
        public float mantleInset = 0.3f;
        [Tooltip("Desnivel máximo entre los pies y la parte superior para trepar (m).")]
        public float mantleMaxRise = 0.6f;
        [Tooltip("Duración mínima / máxima de la subida al borde (s).")]
        public float mantleMinDuration = 0.12f, mantleMaxDuration = 0.35f;
        [Tooltip("Giro de la raíz hacia el borde durante la subida (grados/s). El giro normal en suelo (900) hacía girar el cuerpo de golpe.")]
        public float mantleTurnSpeed = 360f;

        [Header("Presentación sobre la pared (solo visual)")]
        [Tooltip("Transform del modelo que se reorienta (vacío = hijo 'Armature'). Solo visual: la física no cambia.")]
        public Transform wallRunVisualRoot;
        [Tooltip("Inclinación del cuerpo: 90 = perpendicular a la pared (pies sobre ella), 0 = vertical.")]
        [Range(0f, 90f)] public float wallRunBodyTilt = 90f;
        [Tooltip("Inclinación en carrera HORIZONTAL (grados desde la vertical): 90 = perpendicular a la pared, 0 = de pie. " +
                 "Entre medias el cuerpo queda medio inclinado con los pies en la pared. En vertical se usa wallRunBodyTilt.")]
        [Range(0f, 90f)] public float wallRunSideBodyTilt = 28f;
        [Tooltip("Torso (Spine/Chest) inclinado hacia la pared (grados). Solo visual.")]
        [Range(0f, 45f)] public float wallRunTorsoLean = 20f;
        [Tooltip("Separación del modelo respecto a la cara de la pared (m): los pies quedan delante de ella, no sobre su superficie.")]
        public float wallRunVisualWallOffset = 0.08f;
        [Tooltip("Hueco mínimo entre el calzado y la pared (m).")]
        public float wallRunFootClearance = 0.02f;
        [Tooltip("Grosor del calzado alrededor del tobillo / puntera (m): se suma al hueco para que la malla no entre.")]
        public float wallRunFootSoleThickness = 0.05f;
        [Tooltip("Cuánto se recoge hacia la cadera el pie del lado de la pared (m).")]
        public float wallRunFootTuck = 0.12f;
        [Tooltip("Mano del lado de la pared: 0 = animación intacta, 1 = mano en la pared (IK).")]
        [Range(0f, 1f)] public float wallRunGrabWeight = 1f;
        [Tooltip("Separación de la mano respecto a la pared (m).")]
        public float wallRunGrabHandGap = 0.045f;
        [Tooltip("Flexión absoluta de los dedos al agarrar (garra) / al estirarse hacia el siguiente agarre (abierta), grados por falange. El pulgar conserva la animación.")]
        [Range(0f, 80f)] public float wallRunGrabFingerCurl = 38f, wallRunGrabOpenCurl = 20f;
        [Tooltip("Dirección de los dedos sobre la pared: 0 = hacia delante (rumbo), 1 = a 45° hacia arriba.")]
        public float wallRunGrabFingersUp = 0.6f;
        [Tooltip("La muñeca queda separada de la pared esta distancia extra (m): la mano se apoya con la palma y los dedos, no con los nudillos.")]
        public float wallRunGrabWristLift = 0.05f;
        [Tooltip("Giro máximo del antebrazo para orientar la palma hacia la pared (grados).")]
        [Range(0f, 90f)] public float wallRunGrabForearmTwist = 50f;
        [Tooltip("Desviación máxima de la muñeca respecto a la pose del brazo (grados): por encima la mano parece rota.")]
        [Range(0f, 60f)] public float wallRunGrabMaxWristAngle = 40f;
        [Tooltip("Velocidad máxima de giro del antebrazo y de la muñeca al orientar la palma (grados/s): evita saltos.")]
        public float wallRunGrabRotationRate = 400f;
        [Tooltip("Agarre por delante / por detrás del hombro, a lo largo del rumbo (m).")]
        public float wallRunGrabReachAhead = 0.22f, wallRunGrabReachBehind = 0.08f;
        [Tooltip("Tiempo con la mano agarrada (s) y tiempo en soltarse y volver a agarrar más adelante (s).")]
        public float wallRunGrabHoldTime = 0.20f, wallRunGrabReachTime = 0.13f;
        [Tooltip("Velocidad a la que valen esos tiempos (m/s): más lento = ciclo más lento (x0,8 a x1,4).")]
        public float wallRunGrabReferenceSpeed = 7.5f;
        [Tooltip("Separación de la mano respecto a la pared entre agarres (m) y diferencia de altura entre agarres seguidos (m).")]
        public float wallRunGrabLiftOff = 0.1f, wallRunGrabAlternateHeight = 0.05f;
        [Tooltip("Giro máximo de la clavícula para acercar la mano a la pared cuando no llega (grados).")]
        [Range(0f, 45f)] public float wallRunGrabShoulderReach = 30f;
        public float wallRunVisualBlendIn = 0.18f, wallRunVisualBlendOut = 0.24f;
        [Tooltip("Las piernas y la mano vuelven a la animación en este tiempo al salir de la pared o al trepar (s).")]
        public float wallRunLimbBlendOut = 0.15f;
        [Tooltip("Mezcla hacia Run al engancharse desde el aire (s).")]
        public float wallRunRunCrossFade = 0.12f;

        [Header("Cadencia de Run sobre la pared (solo visual). Valores provisionales")]
        [Tooltip("Velocidad sobre la pared a la que Run se reproduce a 1.0x (m/s). Más bajo = piernas más rápidas.")]
        public float wallRunStrideSpeed = 5.5f;
        [Tooltip("Límites de la velocidad de reproducción de Run sobre la pared.")]
        public float wallRunMinPlayback = 1f, wallRunMaxPlayback = 1.6f;
        [Tooltip("Tiempo para que la reproducción cambie 1.0x (s): evita saltos de cadencia.")]
        public float wallRunPlaybackSmoothing = 0.08f;

        public bool IsWallRunning => wallRunning;
        public bool IsMantling => mantling;
        /// <summary>Heading on the wall in degrees from vertical (negative = left of the character, positive = right).</summary>
        public float WallRunAngle => wallRunning ? wallAngle : 0f;
        public int WallRunCount { get; private set; }
        public int WallJumpCount { get; private set; }
        public int MantleCount { get; private set; }
        public string LastWallRunExit { get; private set; } = "";
        // Read-only view of the procedural wall grab (presentation hooks such as the sword arm). No behaviour change.
        public bool WallGrabActive => grabActive && wallGrabApplied > 1e-3f;
        public bool WallGrabIsLeft => grabLeft;
        public bool WallGrabReaching => grabReaching;
        public Vector3 WallGrabPoint => grabHand;
        public Vector3 WallRunNormal => wallNormal;
        public Vector3 WallRunHeadingDir => WallHeading;
        /// <summary>Weight the grab IK used this frame (0..1, already faded with the limbs).</summary>
        public float WallGrabWeight => grabActive ? wallGrabApplied : 0f;
        private float wallGrabApplied;

        private bool wallRunning, mantling;
        private float wallAngle, wallRunTimer, wallReattachTimer, mantleTimer, mantleDuration;
        private Vector3 wallNormal, wallPoint, mantleStart, mantleTarget;
        private Collider wallCollider;
        private readonly System.Collections.Generic.HashSet<Collider> usedWalls = new System.Collections.Generic.HashSet<Collider>();   // cleared on landing
        // visual
        private float wallVisualWeight;
        private Quaternion wallVisualRotation = Quaternion.identity;
        private Vector3 wallVisualPivotOffset;   // pivot (wall surface) relative to the root

        private Vector3 WallRight => Vector3.Cross(Vector3.up, -wallNormal);   // character's right while facing the wall
        private Vector3 WallHeading => Quaternion.AngleAxis(wallAngle, wallNormal) * Vector3.up;    // positive angle -> WallRight

        // Returns true when the wall run (or the mantle) handled movement this frame.
        private bool WallRunStep(float dt, Vector2 input)
        {
            vaultFrameConsumed = false;
            if (!airborne && !wallRunning && !mantling && !vaulting && !climbing) usedWalls.Clear();
            if (wallReattachTimer > 0f) wallReattachTimer -= dt;
            Vector3 desired = DesiredFromInput(input);

            // the vault always consumes its frame, also the one where it ends or aborts (no second move by the normal flow)
            if (vaulting) { UpdateVault(dt, input); return true; }
            // a blocked mantle hands control back in the same frame (no frame without gravity)
            if (mantling) { UpdateMantle(dt); return mantling; }
            bool started = false;
            if (!wallRunning)
            {
                if (!CanStartWallRun(desired)) return false;
                StartWallRun();
                started = true;
            }
            UpdateWallRun(dt, desired);
            // the Run crossfade is issued only once the frame's final state is known (an entry that is lost in the same
            // frame must not start a Run transition after the normal flow already wrote Airborne)
            if (started && wallRunning && animator != null)
            {
                var cur = animator.GetCurrentAnimatorStateInfo(0);
                bool inRun = cur.shortNameHash == runStateHash && !animator.IsInTransition(0);
                if (!inRun && animator.HasState(0, runStateHash)) animator.CrossFadeInFixedTime(runStateHash, wallRunRunCrossFade, 0);
            }
            return wallRunning || mantling || vaulting || vaultFrameConsumed;   // a vault that aborted on its first frame already moved; on exit the normal flow moves the character in the same frame (no frozen frame)
        }

        // Called when the component is disabled: hands the character back without a wall run and restores the model.
        private void ResetWallRunState()
        {
            for (int i = 0; i < boneOverrides.Count; i++)
                if (boneOverrides[i].bone != null) boneOverrides[i].bone.localRotation = boneOverrides[i].baseRot;
            boneOverrides.Clear();
            if (visualOverridden && wallRunVisualRoot != null)
                wallRunVisualRoot.SetLocalPositionAndRotation(visualBaseLocalPos, visualBaseLocalRot);
            visualOverridden = false;
            if (wallRunning || mantling || vaulting || climbing) { airborne = true; sinceGrounded = 99f; }
            climbing = false; climbPush = 0f; slopeLean = Quaternion.identity;
            wallRunning = false; mantling = false; vaulting = false; grabActive = false;
            gripSpent = false; wallEffort = 0;
            wallVisualWeight = 0f; limbWeight = 0f; wallRunTimer = 0f; wallReattachTimer = 0f;
            // the wall it was on still counts as used: the same wall needs a landing first (usedWalls clears on landing)
            if (wallCollider != null) usedWalls.Add(wallCollider);
            wallCollider = null;
        }

        private Vector3 DesiredFromInput(Vector2 input)
        {
            if (input.sqrMagnitude < 0.01f) return Vector3.zero;
            Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
            Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up) : Vector3.forward;
            if (fwd.sqrMagnitude < 1e-4f && cam != null) fwd = Vector3.ProjectOnPlane(cam.up, Vector3.up);
            fwd.Normalize();
            return (fwd * input.y + Vector3.Cross(Vector3.up, fwd) * input.x).normalized;
        }

        private bool ProbeWall(Vector3 origin, Vector3 dir, float distance, out RaycastHit hit)
        {
            return Physics.Raycast(origin, dir, out hit, distance, wallRunLayers, QueryTriggerInteraction.Ignore)
                   && Mathf.Abs(hit.normal.y) < 0.25f && hit.collider != null && !BlocksWallGrip(hit.collider) && !hit.collider.transform.IsChildOf(transform)
                   && hit.collider.GetComponentInParent<LegendsAscend.Combat.IDamageable>() == null;   // what can be hit is not a wall to run on
        }

        /// <summary>Why the last frame did not start a wall run (diagnostics for the Inspector / QA).</summary>
        public string WallRunEntryBlock { get; private set; } = "";

        private bool CanStartWallRun(Vector3 desired)
        {
            // No minimum speed: just pushing toward a wall (even standing against it) starts the run at wallRunStartSpeed.
            WallRunEntryBlock = "";
            if (gripSpent || wallEffort >= wallEffortSeconds) { WallRunEntryBlock = "spent"; return false; }
            if (desired == Vector3.zero) { WallRunEntryBlock = "no_input"; return false; }
            if (turning || rolling) { WallRunEntryBlock = "turn_or_roll"; return false; }
            if (wallReattachTimer > 0f) { WallRunEntryBlock = "reattach_delay"; return false; }
            if (verticalVelocity < -Mathf.Max(0f, wallRunMaxEntryFallSpeed)) { WallRunEntryBlock = "falling_fast"; return false; }
            Vector3 dir = moveDir; dir.y = 0f;
            if (speed < 1f || dir.sqrMagnitude < 1e-4f) dir = desired;   // slow / blocked against the wall: use the requested direction
            dir.Normalize();
            float reach = controller.radius + wallRunEntryDistance;
            Vector3 origin = transform.position + Vector3.up * 0.3f;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            RaycastHit hit, high;
            // ahead, toward the requested direction, then sideways (shallow approaches alongside the wall)
            if (!ProbeWall(origin, dir, reach, out hit) && !ProbeWall(origin, desired, reach, out hit)
                && !ProbeWall(origin, side, reach, out hit) && !ProbeWall(origin, -side, reach, out hit)) { WallRunEntryBlock = "no_wall"; return false; }
            Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            float pushAngle = Vector3.Angle(desired, -n);
            // 03-12 (revisión Codex): el margen extra de roce en el aire solo vale si el cuerpo se acerca de verdad a la pared
            // (así no se engancha pulsando hacia fuera)
            float basePush = airborne ? wallRunAirEntryMaxPushAngle : wallRunEntryMaxPushAngle;
            bool graze = airborne && pushAngle <= basePush + wallRunAirGrazeExtraAngle && Vector3.Dot(HorizontalVelocity, -n) > 0.5f;
            if (pushAngle > basePush && !graze) { WallRunEntryBlock = "not_pushing_at_wall(" + pushAngle.ToString("F0") + ")"; return false; }
            if (usedWalls.Contains(hit.collider)) { WallRunEntryBlock = "same_wall_land_first"; return false; }
            // the wall must be tall enough (same collider at wallRunMinWallHeight): low obstacles keep the normal behaviour
            if (!ProbeWall(transform.position + Vector3.up * wallRunMinWallHeight, -n, reach + 0.3f, out high) || high.collider != hit.collider)
            { WallRunEntryBlock = "wall_too_low"; return false; }
            wallNormal = n; wallPoint = hit.point; wallCollider = hit.collider;
            // the approach angle becomes the initial heading (keeps lateral momentum): straight at the wall = up,
            // alongside it = horizontal (up to wallRunMaxHeadingAngle)
            float limit = airborne ? Mathf.Min(wallRunMaxHeadingAngle, wallRunAirMaxHeadingAngle) : wallRunMaxHeadingAngle;
            wallAngle = Mathf.Clamp(Vector3.SignedAngle(-n, dir, Vector3.up), -limit, limit);
            return true;
        }

        private void StartWallRun()
        {
            wallRunFromAir = airborne;   // read before airborne is cleared below
            wallRunning = true; wallRunTimer = 0f; WallRunCount++;
            grabActive = false;   // new wall: choose the grabbing side again
            turnExitAccelerating = false; staticAirJump = false; braking = false; landingBraking = false; landingLock = 0f;
            speed = Mathf.Clamp(speed, Mathf.Min(wallRunStartSpeed, wallRunMaxSpeed), wallRunMaxSpeed);
            verticalVelocity = 0f;
            airborne = false;   // on the wall the Animator keeps Run (Airborne false); exits set it back
            UpdateWallVisualTarget();   // the Run crossfade is issued by WallRunStep once the frame's state is final
        }

        private void UpdateWallRun(float dt, Vector3 desired)
        {
            wallRunTimer += dt;
            bool jumpPressed = TestJumpPressed || jump.WasPressedThisFrame();
            TestJumpPressed = false;

            // track the wall at foot level (it can end sideways or curve)
            float gapNow = Vector3.Dot(transform.position - wallPoint, wallNormal);
            RaycastHit hit;
            bool contact = ProbeWall(transform.position + Vector3.up * 0.1f, -wallNormal, Mathf.Max(gapNow, wallRunGap) + 0.4f, out hit)
                           && hit.collider == wallCollider;
            if (contact) { wallNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized; wallPoint = hit.point; }

            // steering: the requested direction (camera-relative WASD) picks the target heading on the wall:
            // straight at the wall = up, diagonal = diagonal, along the wall = horizontal (clamped to wallRunMaxHeadingAngle).
            // S / away from the wall releases.
            float side = Vector3.Dot(desired, WallRight), into = Vector3.Dot(desired, -wallNormal);
            if (desired != Vector3.zero && into >= -0.5f)
            {
                float targetAngle = Mathf.Clamp(Mathf.Atan2(side, Mathf.Max(into, 0f)) * Mathf.Rad2Deg,
                                                -WallHeadingLimit, WallHeadingLimit);
                wallAngle = Mathf.MoveTowards(wallAngle, targetAngle, wallRunSteerRate * dt);
            }

            string exit = null;
            if (jumpPressed && WallJumpAllowedByCap()) exit = "jump";   // 04-12: counts toward the 2-jump cap; refused -> keep running
            else if (desired == Vector3.zero || into < -0.5f) exit = "released";
            else if (wallRunTimer >= wallRunMaxTime || wallEffort >= wallEffortSeconds) exit = "timeout";
            else if (speed < wallRunMinSpeed) exit = "slow";
            // Foot contact can disappear on the same frame the feet clear the lip (especially on a diagonal).
            // Give the top probe one last chance before treating that frame as a lost wall.
            if (exit == null && TryStartMantle(dt)) return;
            if (exit == null && !contact) exit = "wall_lost";
            if (exit != null && TryClimbFromWall(exit, desired)) return;
            if (exit != null) { ExitWallRun(exit); return; }

            speed = Mathf.Max(0f, speed - wallRunDeceleration * dt);
            float lateral = Mathf.Clamp(-(gapNow - wallRunGap) * wallRunStickiness, -3f, 3f);   // smooth approach/hold, no teleport
            Vector3 heading = WallHeading;
            float sink = wallRunHorizontalSink * (1f - Mathf.Clamp01(heading.y));   // only noticeable when running sideways
            // ability boost (sword flash C) also on the wall: only the travel along the heading, never the wall stick
            Vector3 velocity = heading * (speed * Mathf.Max(0.01f, BoostMultiplier)) + wallNormal * lateral + Vector3.down * sink;
            verticalVelocity = velocity.y;
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z) - wallNormal * lateral;
            if (flat.sqrMagnitude > 1e-6f) moveDir = flat.normalized; else moveDir = -wallNormal;

            CollisionFlags flags = controller.Move(velocity * dt);
            // The root keeps its yaw on the wall (the capsule is symmetric): turning it 90° toward the wall at turnSpeed
            // dragged the body around during the visual blend-in (pop) and forced another 90° turn after a horizontal exit.
            UpdateWallVisualTarget();
            if ((flags & CollisionFlags.Above) != 0) { ExitWallRun("ceiling"); return; }
            if (dt > 0f && wallRunTimer > 0.06f && Vector3.Dot(controller.velocity, WallHeading) < speed * 0.3f) { ExitWallRun("blocked"); return; }
            WriteWallRunAnimator(false);
        }

        // At the top of the wall: climb onto it when there is a walkable surface with room for the capsule.
        private bool TryStartMantle(float dt)
        {
            if (WallHeading.y < 0.2f) return false;
            Vector3 p = transform.position;
            float gapNow = Mathf.Max(0f, Vector3.Dot(p - wallPoint, wallNormal));
            RaycastHit hit;
            if (ProbeWall(p + Vector3.up * mantleProbeHeight, -wallNormal, gapNow + 0.4f, out hit)) return false;   // wall continues
            if (!TryFindLedge(p, gapNow, dt, out hit)) return false;
            if (TryStartVault(dt, hit.point.y)) return true;   // room on the top: flip over the lip (ProtagonistaTestLocomotion.WallVault.cs)
            float bottom = controller.center.y - controller.height * 0.5f;
            Vector3 target = hit.point + Vector3.up * (controller.skinWidth + 0.01f - bottom);
            if (TryStartLedgeVault(target, 0f, dt)) return true;   // short or rounded top: same animation, shorter path

            wallRunning = false; mantling = true; MantleCount++; LastWallRunExit = "mantle";
            mantleStart = p; mantleTarget = target; mantleTimer = 0f;
            float path = Mathf.Max(0f, target.y - p.y) + 0.08f + new Vector2(target.x - p.x, target.z - p.z).magnitude;
            mantleDuration = Mathf.Clamp(path / Mathf.Max(speed, 3f), mantleMinDuration, mantleMaxDuration);
            UpdateMantle(dt);   // moves in this same frame (no frozen frame)
            return true;
        }

        private static readonly float[] LedgeInsets = { 1f, 0.65f, 0.35f, 0.15f };
        private static readonly float[] LedgeSides = { 0f, -1f, 1f };
        private readonly RaycastHit[] ledgeHits = new RaycastHit[16];
        /// <summary>Last result of the narrow/diagonal lip probe (read-only diagnostics).</summary>
        public string LedgeBlock { get; private set; } = "";
        private bool TryFindLedge(Vector3 p, float gap, float dt, out RaycastHit ledge)
        {
            ledge = default; LedgeBlock = "no_top";
            float sideReach = Mathf.Min(0.25f, controller.radius + speed * Mathf.Max(0f, dt));
            float downTolerance = Mathf.Max(0.15f, Mathf.Min(0.4f, speed * Mathf.Max(0f, dt) + 0.1f));
            foreach (float side in LedgeSides)
            foreach (float inset in LedgeInsets)
            {
                Vector3 over = p - wallNormal * (gap + Mathf.Max(0.04f, mantleInset * inset)) + WallRight * (side * sideReach);
                Vector3 origin = over + Vector3.up * (mantleProbeHeight + mantleMaxRise);
                int n = Physics.RaycastNonAlloc(origin, Vector3.down, ledgeHits,
                    mantleProbeHeight + mantleMaxRise + downTolerance, wallRunLayers, QueryTriggerInteraction.Ignore);
                // Saturation must never make a higher obstacle disappear from a query.
                RaycastHit[] hits = n == ledgeHits.Length ? Physics.RaycastAll(origin, Vector3.down,
                    mantleProbeHeight + mantleMaxRise + downTolerance, wallRunLayers, QueryTriggerInteraction.Ignore) : ledgeHits;
                if (hits != ledgeHits) n = hits.Length;
                float nearest = float.MaxValue; RaycastHit top = default;
                for (int i = 0; i < n; i++)
                {
                    var h = hits[i];
                    if (!h.collider || h.collider.transform.IsChildOf(transform) || h.distance >= nearest) continue;
                    nearest = h.distance; top = h;
                }
                if (!top.collider || top.normal.y < 0.7f) continue;
                // Never use the lower floor beyond a thin wall as its top. Adjacent platforms at the lip height work.
                if (top.point.y < p.y - downTolerance || top.point.y > p.y + mantleMaxRise) continue;
                float bottom = controller.center.y - controller.height * 0.5f;
                Vector3 target = top.point + Vector3.up * (controller.skinWidth + 0.01f - bottom);
                if (!LegendsAscend.Player.CharacterPlacement.IsFree(controller, target, transform.rotation, wallRunLayers))
                { LedgeBlock = "top_blocked"; continue; }
                ledge = top; LedgeBlock = ""; return true;
            }
            return false;
        }

        private Vector3 MantlePoint(float t)
        {   // up along the wall first (clears the lip), then over it
            float rise = Mathf.Max(0f, mantleTarget.y + 0.08f - mantleStart.y);
            Vector3 top = new Vector3(mantleStart.x, mantleStart.y + rise, mantleStart.z);
            float across = new Vector2(mantleTarget.x - mantleStart.x, mantleTarget.z - mantleStart.z).magnitude;
            float total = rise + across, d = t * total;
            if (total < 1e-4f) return mantleTarget;
            if (d <= rise) return mantleStart + Vector3.up * d;
            Vector3 end = new Vector3(mantleTarget.x, top.y, mantleTarget.z);
            return Vector3.Lerp(top, end, across > 1e-4f ? (d - rise) / across : 1f);
        }

        private void UpdateMantle(float dt)
        {
            float previousTimer = mantleTimer;
            mantleTimer += dt;
            float t = Mathf.Clamp01(mantleDuration > 0f ? mantleTimer / mantleDuration : 1f);
            float s = t * (2f - t);   // ease-out: quick push, soft finish
            Vector3 delta = MantlePoint(s) - transform.position;
            if (dt > 0f)
            {
                Vector3 before = transform.position;
                int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 40);
                for (int i = 1; i <= steps; i++)
                {
                    float time = Mathf.Lerp(previousTimer, mantleTimer, i / (float)steps);
                    float phase = Mathf.Clamp01(mantleDuration > 0f ? time / mantleDuration : 1f);
                    controller.Move(MantlePoint(phase * (2f - phase)) - transform.position);
                }
                float moved = (transform.position - before).magnitude, wanted = delta.magnitude;
                if (wanted > 0.02f && moved < wanted * 0.25f)
                {   // something blocks the climb: never finish it by time inside/against geometry, fall instead
                    mantling = false; LastWallRunExit = "mantle_blocked";
                    if (wallCollider != null) usedWalls.Add(wallCollider);
                    speed = wallReleaseAwaySpeed; moveDir = wallNormal; airForward = moveDir;
                    verticalVelocity = 0f; airborne = true; sinceGrounded = 99f; sinceJumpPressed = 99f;
                    WriteWallRunAnimator(true);
                    return;
                }
            }
            // the root keeps its yaw on the wall, so the mantle turns it to face the ledge: at mantleTurnSpeed, not the
            // 900 deg/s ground turn (that spun the body at the start of a diagonal mantle)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(-wallNormal, Vector3.up), mantleTurnSpeed * dt);
            moveDir = -wallNormal;
            // the body comes back upright while stepping over the lip, rate-limited (a short mantle un-tilted 90 deg in ~0.1 s)
            wallVisualWeight = Mathf.MoveTowards(wallVisualWeight, Mathf.Min(wallVisualWeight, 1f - s), dt / Mathf.Max(0.01f, wallRunVisualBlendOut));
            verticalVelocity = 0f;
            WriteWallRunAnimator(false);
            if (t < 1f) return;

            mantling = false;
            bool supported = (controller.Move(Vector3.down * 0.1f) & CollisionFlags.Below) != 0;   // settle on the top
            sinceJumpPressed = 99f;
            if (supported) { airborne = false; verticalVelocity = -2f; sinceGrounded = 0f; }
            else { airborne = true; airForward = -wallNormal; verticalVelocity = 0f; sinceGrounded = 99f; }   // narrow ledge: normal fall
            landingLock = 0f; landingBraking = false; braking = false;
            speed = HasMoveInput ? Mathf.Clamp(speed, launchSpeed, runSpeed) : 0f;
            buildUp = BuildUpFromSpeed(speed);
            if (supported && !HasMoveInput && animator && animator.HasState(0, IdleStateHash))
            {
                animator.SetBool(MovingHash, false);
                animator.CrossFadeInFixedTime(IdleStateHash, 0.1f, 0);
            }
            if (wallCollider != null) usedWalls.Add(wallCollider);
        }

        private void ExitWallRun(string reason)
        {
            if (reason == "timeout" || reason == "blocked" || reason == "ceiling" || reason == "slow") SpendGrip();
            wallRunning = false; LastWallRunExit = reason;
            if (wallCollider != null) usedWalls.Add(wallCollider);
            wallReattachTimer = wallRunReattachDelay;
            Vector3 along = WallHeading * speed;
            Vector3 horizontal = new Vector3(along.x, 0f, along.z);
            bool jumped = reason == "jump";
            if (jumped)
            {
                WallJumpCount++;
                verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(jumpRiseGravity) * Mathf.Max(0.01f, wallJumpHeight));
                horizontal += wallNormal * wallJumpAwaySpeed;
                if (animator != null) animator.SetTrigger(JumpHash);
                Jumped?.Invoke(2);
            }
            else
            {
                horizontal += wallNormal * wallReleaseAwaySpeed;
                verticalVelocity = Mathf.Clamp(along.y, 0f, wallFallMaxUpSpeed);
            }
            speed = horizontal.magnitude;
            moveDir = speed > 1e-3f ? horizontal / speed : wallNormal;
            airForward = moveDir; staticAirJump = false;
            airborne = true;                        // the normal flow handles the touchdown (Jump_Land or Roll with W)
            airPeakY = transform.position.y;        // fall height counts from the wall exit
            sinceGrounded = 99f; sinceJumpPressed = 99f;
            WriteWallRunAnimator(true);
        }

        private void WriteWallRunAnimator(bool inAir)
        {
            if (animator == null) return;
            animator.SetBool(MovingHash, true);
            animator.SetFloat(SpeedHash, speed);
            // On the wall the legs do not touch anything, so the cadence follows the speed (faster than on the ground,
            // where it is capped at 1.0x): avoids the slow-motion legs at 7-8 m/s. Smoothed, no jumps.
            float wanted = inAir || !syncRunAnimationToSpeed ? RunPlayback
                : Mathf.Clamp(speed / Mathf.Max(0.1f, wallRunStrideSpeed), wallRunMinPlayback, wallRunMaxPlayback);
            RunPlayback = Mathf.MoveTowards(RunPlayback, wanted, Time.deltaTime / Mathf.Max(0.01f, wallRunPlaybackSmoothing));
            animator.SetFloat(RunPlaybackHash, RunPlayback);
            animator.SetBool(AirborneHash, inAir);
            animator.SetFloat(VerticalSpeedHash, inAir ? verticalVelocity : 0f);
        }

        // ---- presentation only: re-orient the model after the Animator wrote the pose ----

        private void UpdateWallVisualTarget()
        {
            Vector3 heading = WallHeading;
            Quaternion onWall = Quaternion.LookRotation(heading, wallNormal);                       // feet on the wall, run along the heading
            // running sideways: roll the body around the heading from perpendicular (up = wall normal) toward upright,
            // so it is only partly tilted (wallRunSideBodyTilt); vertical runs keep the full tilt
            float horizontalness = Mathf.Clamp01(1f - heading.y * heading.y);
            Vector3 inPlaneUp = Vector3.ProjectOnPlane(Vector3.up, heading);
            if (horizontalness > 1e-3f && inPlaneUp.sqrMagnitude > 1e-4f)
            {
                Vector3 axis = Vector3.Cross(wallNormal, inPlaneUp.normalized);
                if (axis.sqrMagnitude > 1e-4f)
                    onWall = Quaternion.AngleAxis((90f - wallRunSideBodyTilt) * horizontalness, axis.normalized) * onWall;
            }
            Quaternion upright = Quaternion.LookRotation(-wallNormal, Vector3.up);
            wallVisualRotation = Quaternion.Slerp(upright, onWall, Mathf.Clamp01(wallRunBodyTilt / 90f));
            float gap = Mathf.Max(0f, Vector3.Dot(transform.position - wallPoint, wallNormal));
            wallVisualPivotOffset = -wallNormal * (gap - Mathf.Min(wallRunVisualWallOffset, gap));  // pivot just in front of the wall surface
        }

        private float limbWeight;   // procedural limbs, faded in/out on their own so exits and mantle ends do not pop

        private bool visualOverridden;
        private Vector3 visualBaseLocalPos, visualWrittenLocalPos;
        private Quaternion visualBaseLocalRot, visualWrittenLocalRot;

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            RestoreBoneOverrides();   // undo last frame's procedural limbs if the Animator did not rewrite those bones
            wallGrabApplied = 0f;     // read-only grab view: 0 unless the grab IK runs this frame
            if (!enableWallRun && !enableClimb && !enableSlopeLean)
            {   // disabled mid wall run / mantle: hand the character back to the normal flow as a fall, restore the model
                if (vaulting) AbortVault("disabled");
                if (wallRunning || mantling)
                {
                    wallRunning = false; mantling = false; LastWallRunExit = "disabled";
                    airborne = true; airForward = moveDir; sinceGrounded = 99f; verticalVelocity = Mathf.Min(verticalVelocity, 0f);
                }
                wallVisualWeight = 0f;
                if (!visualOverridden) return;
            }
            slopeLean = Quaternion.Slerp(slopeLean, SlopeLeanTarget(), 1f - Mathf.Exp(-9f * dt));
            bool leaning = Quaternion.Angle(slopeLean, Quaternion.identity) > 0.4f;
            if (wallRunning || climbing) wallVisualWeight = Mathf.MoveTowards(wallVisualWeight, 1f, dt / Mathf.Max(0.01f, wallRunVisualBlendIn));
            else if (!mantling) wallVisualWeight = Mathf.MoveTowards(wallVisualWeight, 0f, dt / Mathf.Max(0.01f, vaulting ? vaultVisualBlendOut : wallRunVisualBlendOut));
            if (wallRunVisualRoot == null)
            {
                if (wallVisualWeight <= 1e-3f && !leaning) return;
                wallRunVisualRoot = transform.Find("Armature");
                if (wallRunVisualRoot == null) return;
            }
            Transform vr = wallRunVisualRoot;
            // The Animator only rewrites Armature when its curves change (constant curves are not re-applied every frame):
            // if the pose is still the one written last frame, start again from the cached animated pose (no accumulation).
            if (visualOverridden && (vr.localPosition - visualWrittenLocalPos).sqrMagnitude < 1e-10f
                && Quaternion.Angle(vr.localRotation, visualWrittenLocalRot) < 0.01f)
                vr.SetLocalPositionAndRotation(visualBaseLocalPos, visualBaseLocalRot);
            visualBaseLocalPos = vr.localPosition; visualBaseLocalRot = vr.localRotation;
            if (wallVisualWeight <= 1e-3f)
            {   // base (animated) pose restored above; on a slope the standing body leans with the ground, pivoting at the feet
                visualOverridden = false;
                if (!leaning) return;
                Vector3 feet = transform.position;
                vr.SetPositionAndRotation(feet + slopeLean * (vr.position - feet), slopeLean * vr.rotation);
                visualOverridden = true; visualWrittenLocalPos = vr.localPosition; visualWrittenLocalRot = vr.localRotation;
                return;
            }

            float w = wallVisualWeight * wallVisualWeight * (3f - 2f * wallVisualWeight);
            // animated pose relative to the root
            Vector3 localPos = transform.InverseTransformPoint(vr.position);
            Quaternion localRot = Quaternion.Inverse(transform.rotation) * vr.rotation;
            // The wall pose is absolute (built from the wall frame, independent of the root's yaw); the upright pose follows
            // the root. Fading between them absorbs any root turn on exit / mantle (re-expressing the wall pose in the
            // turning root frame made the tilted body snap with a 900 deg/s exit turn).
            Vector3 pivot = transform.position + wallVisualPivotOffset;
            Vector3 targetPos = pivot + wallVisualRotation * localPos;
            Quaternion targetRot = wallVisualRotation * localRot;
            Vector3 uprightPos = transform.position + transform.rotation * localPos;
            Quaternion uprightRot = transform.rotation * localRot;
            vr.SetPositionAndRotation(Vector3.Lerp(uprightPos, targetPos, w), Quaternion.Slerp(uprightRot, targetRot, w));
            visualOverridden = true;
            visualWrittenLocalPos = vr.localPosition; visualWrittenLocalRot = vr.localRotation;
            bool hands = wallRunning || (climbing && Mathf.Abs(climbNormal.y) < 0.25f);   // grab the wall while running or climbing it
            limbWeight = Mathf.MoveTowards(limbWeight, hands ? 1f : 0f, dt / Mathf.Max(0.01f, hands ? wallRunVisualBlendIn : vaulting ? vaultVisualBlendOut : wallRunLimbBlendOut));
            ApplyWallLeanAndGrab(vr, Mathf.Min(w, limbWeight * limbWeight * (3f - 2f * limbWeight)));
        }

        // ---- procedural limbs (presentation only) ----
        // The rig is Generic (no Avatar): bones are found by name under the visual root. The Animator does not re-apply
        // constant curves every frame, so every bone touched here is restored to its animated pose before being modified
        // again (same rule as the Armature re-orientation above): nothing accumulates.

        private readonly System.Collections.Generic.Dictionary<string, Transform> wallBones = new System.Collections.Generic.Dictionary<string, Transform>();
        private Transform wallBonesRoot;
        private struct BoneOverride { public Transform bone; public Quaternion baseRot, writtenRot; }
        private readonly System.Collections.Generic.List<BoneOverride> boneOverrides = new System.Collections.Generic.List<BoneOverride>();

        private Transform Bone(string name)
        {
            if (wallRunVisualRoot == null) return null;
            if (wallBonesRoot != wallRunVisualRoot)
            {
                wallBones.Clear(); wallBonesRoot = wallRunVisualRoot;
                foreach (Transform t in wallRunVisualRoot.GetComponentsInChildren<Transform>(true))
                    if (!wallBones.ContainsKey(t.name)) wallBones.Add(t.name, t);
            }
            Transform b;
            return wallBones.TryGetValue(name, out b) ? b : null;
        }

        // restores the bones modified last frame when the Animator did not rewrite them
        private void RestoreBoneOverrides()
        {
            for (int i = 0; i < boneOverrides.Count; i++)
            {
                BoneOverride o = boneOverrides[i];
                if (o.bone != null && Quaternion.Angle(o.bone.localRotation, o.writtenRot) < 0.01f) o.bone.localRotation = o.baseRot;
            }
            boneOverrides.Clear();
        }

        private void BeginBoneOverride(Transform bone)
        {   // call before the first modification of the bone this frame
            for (int i = 0; i < boneOverrides.Count; i++) if (boneOverrides[i].bone == bone) return;
            boneOverrides.Add(new BoneOverride { bone = bone, baseRot = bone.localRotation });
        }

        private void CommitBoneOverrides()
        {
            for (int i = 0; i < boneOverrides.Count; i++)
            {
                BoneOverride o = boneOverrides[i];
                if (o.bone == null) continue;
                o.writtenRot = o.bone.localRotation; boneOverrides[i] = o;
            }
        }

        private void SetBoneRotation(Transform bone, Quaternion worldRotation)
        {
            // never write a degenerate rotation (collapsed bones / collinear vectors): it would poison the skeleton
            if (float.IsNaN(worldRotation.x) || float.IsNaN(worldRotation.y) || float.IsNaN(worldRotation.z) || float.IsNaN(worldRotation.w)
                || float.IsInfinity(worldRotation.x) || float.IsInfinity(worldRotation.w)
                || worldRotation.x * worldRotation.x + worldRotation.y * worldRotation.y + worldRotation.z * worldRotation.z + worldRotation.w * worldRotation.w < 0.5f)
                return;
            BeginBoneOverride(bone);
            bone.rotation = worldRotation;
        }

        private float WallDistance(Vector3 p) => Vector3.Dot(p - wallPoint, wallNormal);   // > 0 = in front of the wall

        private void ApplyWallLeanAndGrab(Transform vr, float weight)
        {
            wallGrabApplied = 0f;
            if (weight <= 1e-3f || Bone("Hips") == null) { grabActive = false; return; }

            Transform hips = Bone("Hips"), head = Bone("Head");
            if (wallRunTorsoLean > 0f && head != null)
            {
                // body up from the bones (the Armature's own axes are not the body's: its up is -Z in this rig)
                Vector3 axis = Vector3.Cross(head.position - hips.position, -wallNormal);   // rotates the body's up toward the wall
                Transform spine = Bone("Spine"), chest = Bone("Chest");
                if (axis.sqrMagnitude > 1e-8f && spine != null)
                {
                    Quaternion half = Quaternion.AngleAxis(wallRunTorsoLean * 0.5f * weight, axis.normalized);
                    SetBoneRotation(spine, half * spine.rotation);
                    if (chest != null) SetBoneRotation(chest, half * chest.rotation);
                }
            }

            if (wallRunGrabWeight > 0f && (wallRunning || climbing || grabActive)) { ReachWall(weight, Time.deltaTime); wallGrabApplied = wallRunGrabWeight * weight; }   // keeps going while fading out
            else grabActive = false;
            // feet last: nothing after this may move them back into the wall
            KeepFootOffWall("Left_", weight);
            KeepFootOffWall("Right_", weight);
            CommitBoneOverrides();
        }

        // Leg IK. The wall-side foot is tucked toward its hip; then each leg is pushed out so that the ankle, the ball of
        // the foot and the tip of the toes stay wallRunFootClearance (+ the shoe thickness at that point) in front of the
        // wall. The foot keeps its animated orientation (only translated) and the push is always applied in full.
        private void KeepFootOffWall(string side, float weight)
        {
            Transform hip = Bone(side + "UpperLeg"), knee = Bone(side + "LowerLeg"), foot = Bone(side + "Foot");
            if (hip == null || knee == null || foot == null) return;
            Transform toes = Bone(side + "Toes"), tip = Bone(side + "ToesEnd");
            Transform otherHip = Bone((side == "Left_" ? "Right_" : "Left_") + "UpperLeg");
            // same locked side as the grabbing hand (no per-frame flip); before the first grab, by distance
            bool wallSide = grabActive ? (side == "Left_") == grabLeft
                                       : otherHip == null || WallDistance(hip.position) <= WallDistance(otherHip.position);

            Vector3 target = foot.position;
            if (wallSide && wallRunFootTuck > 0f)
            {
                Vector3 toHip = hip.position - foot.position;
                if (toHip.sqrMagnitude > 1e-6f) target += toHip.normalized * (wallRunFootTuck * weight);
            }
            // required push measured at the tucked position (translation keeps the foot's shape)
            Vector3 delta = target - foot.position;
            float push = FootPush(foot.position + delta, wallRunFootClearance + wallRunFootSoleThickness);
            if (toes != null) push = Mathf.Max(push, FootPush(toes.position + delta, wallRunFootClearance + wallRunFootSoleThickness * 0.7f));
            if (tip != null) push = Mathf.Max(push, FootPush(tip.position + delta, wallRunFootClearance));
            float pushWeight = wallRunning ? 1f : weight;   // full on the wall (never inside it); fades with the limbs on exit / mantle
            target += wallNormal * (push * pushWeight);
            if ((target - foot.position).sqrMagnitude < 1e-8f) return;

            Quaternion footRot = foot.rotation;
            SolveTwoBone(hip, knee, foot, target, WallHeading, 1f);
            SetBoneRotation(foot, footRot);   // keep the animated foot orientation

            // the IK may fall short (leg fully stretched): last resort, swing the whole leg away from the wall
            float rest = FootPush(foot.position, wallRunFootClearance + wallRunFootSoleThickness);
            if (tip != null) rest = Mathf.Max(rest, FootPush(tip.position, wallRunFootClearance));
            rest *= pushWeight;
            if (rest > 1e-4f)
            {
                Vector3 from = foot.position - hip.position, to = from + wallNormal * rest;
                SetBoneRotation(hip, Quaternion.FromToRotation(from, to) * hip.rotation);
                SetBoneRotation(foot, footRot);
            }
        }

        // Only where the wall really is: a point above the top of the wall (mantling over it) or beyond its ends is not
        // "inside" it even if it is behind the wall plane (that pushed a foot 0.5 m out after a mantle).
        private float FootPush(Vector3 p, float clearance)
        {
            float d = WallDistance(p);
            if (d >= clearance) return 0f;
            if (wallCollider != null)
            {
                Vector3 onFace = p - wallNormal * (d + 0.01f);   // just inside the wall face
                Bounds b = wallCollider.bounds; b.Expand(0.02f);
                if (!b.Contains(onFace)) return 0f;
                // fades out over the last 10 cm below the top edge: crossing the edge while mantling must not switch the
                // correction off in one frame
                return (clearance - d) * Mathf.Clamp01((wallCollider.bounds.max.y - p.y) / 0.1f);
            }
            return clearance - d;
        }

        // Hand on the wall: a grab cycle. HOLD: the hand stays on the wall, fingers closed, and slides back relative to
        // the body (it holds while the body runs past). REACH: it lets go, comes off the wall in a small arc and grabs
        // again further ahead with the fingers open; each new grab alternates a little higher / lower.
        private bool grabActive, grabReaching, grabLeft;
        private float grabTimer, grabAlternate = 1f, lastTwist;
        private bool twistValid, wristValid, elbowValid;
        private Vector3 elbowDir = Vector3.down;
        private float appliedTwist;
        private Quaternion wristOffset = Quaternion.identity;   // hand rotation relative to its animated (neutral) rotation
        private Vector3 grabFrom, grabTo, grabHand;

        private void ReachWall(float weight, float dt)
        {
            Transform lu = Bone("Left_UpperArm"), ru = Bone("Right_UpperArm");
            if (lu == null || ru == null) { grabActive = false; return; }
            // the side is chosen once per wall run: re-evaluating it every frame flipped hands when both shoulders were at
            // the same distance (vertical runs) and the arm jumped
            bool left = grabActive ? grabLeft : WallDistance(lu.position) < WallDistance(ru.position);
            string side = left ? "Left_" : "Right_";
            Transform upper = left ? lu : ru, lower = Bone(side + "LowerArm"), hand = Bone(side + "Hand");
            if (lower == null || hand == null) { grabActive = false; return; }

            Vector3 heading = WallHeading;
            Vector3 alongUp = Vector3.Cross(wallNormal, heading).normalized;   // in the wall plane, across the heading
            if (Vector3.Dot(alongUp, Vector3.up) < 0f) alongUp = -alongUp;
            Vector3 shoulderOnWall = upper.position - wallNormal * (WallDistance(upper.position) - wallRunGrabHandGap);
            Vector3 Ahead(float s, float alt) => shoulderOnWall + heading * s + alongUp * (alt * wallRunGrabAlternateHeight);

            if (!grabActive || left != grabLeft)
            {   // first grab: from where the animated hand is now
                grabActive = true; grabLeft = left; grabReaching = true; grabTimer = 0f; twistValid = false; wristValid = false; elbowValid = false; appliedTwist = 0f;
                grabFrom = hand.position; grabAlternate = 1f;
                grabTo = Ahead(wallRunGrabReachAhead, grabAlternate);
            }

            if (wallRunning) grabTimer += dt;   // fading out (exit / mantle): no new grab phase starts, the hand just fades
            // the cycle follows the speed (times are given at wallRunGrabReferenceSpeed): slower run, slower grabs
            float paceScale = Mathf.Clamp(wallRunGrabReferenceSpeed / Mathf.Max(0.5f, speed), 0.8f, 1.4f);
            float curl;
            if (grabReaching)
            {
                float t = Mathf.Clamp01(grabTimer / Mathf.Max(0.01f, wallRunGrabReachTime * paceScale));
                float e = t * t * (3f - 2f * t);
                grabTo = Ahead(wallRunGrabReachAhead, grabAlternate);   // fully re-derived from the current wall frame (no stale components when the heading changes)
                grabHand = Vector3.Lerp(grabFrom, grabTo, e) + wallNormal * (Mathf.Sin(t * Mathf.PI) * wallRunGrabLiftOff);
                curl = Mathf.Lerp(wallRunGrabOpenCurl, wallRunGrabFingerCurl, e * e);
                if (t >= 1f) { grabReaching = false; grabTimer = 0f; grabHand = grabTo; }
            }
            else
            {   // holding: the grip slides back along the body, with a little drag on the wall
                float hold = Mathf.Max(0.01f, wallRunGrabHoldTime * paceScale);
                float t = Mathf.Clamp01(grabTimer / hold);
                float s = Mathf.Lerp(wallRunGrabReachAhead, -wallRunGrabReachBehind, t);
                grabHand = Ahead(s, grabAlternate);
                curl = wallRunGrabFingerCurl;
                if (t >= 1f)
                {
                    grabReaching = true; grabTimer = 0f; grabFrom = grabHand; grabAlternate = -grabAlternate;
                    grabTo = Ahead(wallRunGrabReachAhead, grabAlternate);
                }
            }

            float g = wallRunGrabWeight * weight;
            // the clavicle helps when the hand is out of reach: it swings the shoulder toward the grab point
            Transform clavicle = Bone(side + "Shoulder");
            float armLength = (lower.position - upper.position).magnitude + (hand.position - lower.position).magnitude;
            // progressive (no on/off threshold that made the shoulder twitch): 0 below 85% of the arm length, full at 100%
            float reachRatio = armLength > 1e-4f ? (grabHand - upper.position).magnitude / armLength : 0f;
            float clavicleWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, reachRatio));
            if (clavicle != null && wallRunGrabShoulderReach > 0f && clavicleWeight > 1e-3f)
            {
                Vector3 from = upper.position - clavicle.position, to = grabHand - clavicle.position;
                if (from.sqrMagnitude > 1e-10f && to.sqrMagnitude > 1e-10f)
                {
                    Quaternion full = Quaternion.FromToRotation(from, to);
                    float angle; Vector3 axis; full.ToAngleAxis(out angle, out axis);
                    if (angle > 180f) angle -= 360f;
                    if (axis.sqrMagnitude > 1e-8f && !float.IsNaN(angle))
                        SetBoneRotation(clavicle, Quaternion.AngleAxis(Mathf.Clamp(angle, -wallRunGrabShoulderReach, wallRunGrabShoulderReach) * g * clavicleWeight, axis) * clavicle.rotation);
                }
            }
            // The hand lies ALONG the wall (fingers ahead / up), so the wrist goes behind the grab point and slightly off
            // the wall; aiming the wrist straight at the wall made the knuckles hit it like a punch.
            Transform middleKnuckle = Bone(side + "MiddleProximal");
            Vector3 alongWall = Vector3.ProjectOnPlane(heading + alongUp * wallRunGrabFingersUp, wallNormal);
            alongWall = alongWall.sqrMagnitude > 1e-8f ? alongWall.normalized : heading;
            float handLength = middleKnuckle != null ? (middleKnuckle.position - hand.position).magnitude * 1.8f : 0.1f;
            Vector3 wristTarget = grabHand - alongWall * (handLength * 0.5f) + wallNormal * wallRunGrabWristLift;
            // elbow direction as a state: starts at the animated elbow and turns toward "back, down, away from the wall" at
            // a limited rate (a fixed hint could sit opposite to the animated elbow and flip near 180 deg; following the
            // animated elbow flipped when it crossed the shoulder-target line)
            Vector3 wantElbow = (-heading - alongUp * 0.5f + wallNormal * 0.5f).normalized;
            Vector3 animElbow = lower.position - upper.position;
            if (!elbowValid && animElbow.sqrMagnitude > 1e-8f) { elbowDir = animElbow.normalized; elbowValid = true; }
            elbowDir = Vector3.RotateTowards(elbowDir, wantElbow, wallRunGrabRotationRate * Mathf.Deg2Rad * dt, 0f);
            Vector3 elbowHint = elbowDir;
            SolveTwoBone(upper, lower, hand, wristTarget, elbowHint, g, true);

            // Palm toward the wall WITHOUT breaking the wrist: the forearm turns first (pronation, limited), then the
            // wrist bends at most wallRunGrabMaxWristAngle away from the arm's own pose.
            Transform middle = Bone(side + "MiddleProximal"), index = Bone(side + "IndexProximal"), pinky = Bone(side + "PinkyProximal");
            if (middle == null || index == null || pinky == null) return;
            Vector3 palm = PalmNormal(left, hand, middle, index, pinky);
            if (palm.sqrMagnitude > 0f)
            {
                Vector3 foreAxis = (hand.position - lower.position).normalized;
                Vector3 palmPerp = Vector3.ProjectOnPlane(palm, foreAxis), wallPerp = Vector3.ProjectOnPlane(-wallNormal, foreAxis);
                if (palmPerp.sqrMagnitude > 1e-6f && wallPerp.sqrMagnitude > 1e-6f)
                {
                    // near 180 deg the shortest turn flips sign from one frame to the next (the forearm jumped from +50 to
                    // -50): keep turning the way it was going, then clamp
                    float rawTwist = Vector3.SignedAngle(palmPerp, wallPerp, foreAxis);
                    if (twistValid) rawTwist = lastTwist + Mathf.DeltaAngle(lastTwist, rawTwist);   // continuous (unwrapped)
                    lastTwist = rawTwist; twistValid = true;
                    // rate-limited: when the palm faces ~180 deg away from the wall the best direction can flip; the forearm
                    // then turns smoothly instead of jumping
                    appliedTwist = Mathf.MoveTowards(appliedTwist, Mathf.Clamp(rawTwist, -wallRunGrabForearmTwist, wallRunGrabForearmTwist), wallRunGrabRotationRate * dt);
                    float twist = appliedTwist;
                    SetBoneRotation(lower, Quaternion.AngleAxis(twist * g, foreAxis) * lower.rotation);
                    palm = PalmNormal(left, hand, middle, index, pinky);
                }
                Quaternion neutral = hand.rotation;   // wrist as animated, carried by the arm
                // target: fingers along the wall, palm toward it
                Vector3 fingersDir = middle.position - hand.position;
                Quaternion facing = Quaternion.FromToRotation(fingersDir, alongWall) * neutral;
                Vector3 palmNow = Quaternion.FromToRotation(fingersDir, alongWall) * palm;
                Vector3 palmPerpW = Vector3.ProjectOnPlane(palmNow, alongWall), wantPerp = Vector3.ProjectOnPlane(-wallNormal, alongWall);
                if (palmPerpW.sqrMagnitude > 1e-8f && wantPerp.sqrMagnitude > 1e-8f)
                    facing = Quaternion.AngleAxis(Vector3.SignedAngle(palmPerpW, wantPerp, alongWall), alongWall) * facing;
                Quaternion wantOffset = Quaternion.Inverse(neutral) * Quaternion.RotateTowards(neutral, facing, wallRunGrabMaxWristAngle);
                // same for the wrist: its offset from the animated pose changes at most wallRunGrabRotationRate (no flips)
                wristOffset = wristValid ? Quaternion.RotateTowards(wristOffset, wantOffset, wallRunGrabRotationRate * dt) : wantOffset;
                wristValid = true;
                SetBoneRotation(hand, Quaternion.Slerp(neutral, neutral * wristOffset, g));
            }

            // Fingers: absolute bend per joint (the animated hand is a fist; adding to it over-curls and looks broken):
            // open while reaching, claw while holding. The thumb keeps its animation.
            palm = PalmNormal(left, hand, middle, index, pinky);
            if (palm.sqrMagnitude <= 0f) return;
            for (int f = 0; f < GrabFingers.Length; f++)
            {
                Transform prox = Bone(side + GrabFingers[f] + "Proximal");
                Transform inter = Bone(side + GrabFingers[f] + "Intermediate");
                Transform dist = Bone(side + GrabFingers[f] + "Distal");
                if (prox == null || inter == null || dist == null) continue;
                Vector3 handDir = (middle.position - hand.position).normalized;
                SetFingerBend(prox, inter.position, handDir, palm, curl * 0.6f, g);
                SetFingerBend(inter, dist.position, (inter.position - prox.position).normalized, palm, curl, g);
                if (dist.childCount > 0)
                    SetFingerBend(dist, dist.GetChild(0).position, (dist.position - inter.position).normalized, palm, curl * 0.7f, g);
            }

            // Fingertips never inside the wall: if a tip ends up closer than wallRunGrabHandGap*0.5, the arm is solved
            // again with the wrist pulled out by the missing distance (the hand keeps its orientation).
            float deficit = 0f;
            for (int f = 0; f < GrabFingers.Length; f++)
            {
                Transform tip = Bone(side + GrabFingers[f] + "DistalEnd");
                if (tip != null) deficit = Mathf.Max(deficit, FootPush(tip.position, wallRunGrabHandGap * 0.5f));   // only where the wall is (not over its top)
            }
            // solved every frame (a no-op when deficit is 0): switching this second solve on only past a threshold made
            // the hand jump ~2 cm the frame it engaged
            if (g > 1e-3f)
            {
                Quaternion handRot = hand.rotation;
                SolveTwoBone(upper, lower, hand, hand.position + wallNormal * deficit, elbowHint, g, true);
                SetBoneRotation(hand, handRot);
            }
        }

        // Rotates a finger bone so that it bends 'bend' degrees from its parent's direction toward the palm.
        private void SetFingerBend(Transform bone, Vector3 childPos, Vector3 parentDir, Vector3 palm, float bend, float weight)
        {
            Vector3 dir = childPos - bone.position;
            if (dir.sqrMagnitude < 1e-12f || parentDir.sqrMagnitude < 1e-8f) return;
            Vector3 axis = Vector3.Cross(parentDir, palm);   // rotating parentDir about it moves it toward the palm
            if (axis.sqrMagnitude < 1e-10f) return;
            Vector3 want = Quaternion.AngleAxis(bend, axis.normalized) * parentDir;
            Quaternion r = Quaternion.FromToRotation(dir, want);
            SetBoneRotation(bone, Quaternion.Slerp(bone.rotation, r * bone.rotation, weight));
        }

        private static readonly string[] GrabFingers = { "Index", "Middle", "Ring", "Pinky" };

        private static Vector3 PalmNormal(bool left, Transform hand, Transform middle, Transform index, Transform pinky)
        {
            Vector3 fingers = middle.position - hand.position, across = index.position - pinky.position;
            Vector3 palm = left ? Vector3.Cross(across, fingers) : Vector3.Cross(fingers, across);
            return palm.sqrMagnitude > 1e-12f ? palm.normalized : Vector3.zero;
        }


        // Analytic two-bone IK (world space): keeps the current bend plane, uses bendHint when the limb is straight.
        private void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 bendHint, float weight, bool hintOnly = false)
        {
            if (weight <= 1e-3f) return;
            Vector3 pa = a.position;
            float lab = (b.position - pa).magnitude, lbc = (c.position - b.position).magnitude;
            Vector3 at = target - pa;
            if (lab < 1e-5f || lbc < 1e-5f || at.sqrMagnitude < 1e-10f) return;
            Vector3 atDir = at.normalized;
            float lat = Mathf.Clamp(at.magnitude, Mathf.Abs(lab - lbc) + 1e-4f, (lab + lbc) * 0.999f);   // out of reach: stretch toward it
            // hintOnly: a fixed bend direction (the arm): following the animated elbow flipped the bend plane when the
            // elbow of the run cycle crossed the shoulder-target line (hand jumped ~9 cm)
            Vector3 bend = hintOnly ? Vector3.ProjectOnPlane(bendHint, atDir) : Vector3.ProjectOnPlane(b.position - pa, atDir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(hintOnly ? b.position - pa : bendHint, atDir);
            if (bend.sqrMagnitude < 1e-8f) return;
            Vector3 axis = Vector3.Cross(atDir, bend.normalized).normalized;   // rotating atDir about it moves it toward the bend side
            float cosA = Mathf.Clamp((lab * lab + lat * lat - lbc * lbc) / (2f * lab * lat), -1f, 1f);
            Vector3 jointTarget = pa + Quaternion.AngleAxis(Mathf.Acos(cosA) * Mathf.Rad2Deg, axis) * atDir * lab;

            SetBoneRotation(a, Quaternion.Slerp(a.rotation, Quaternion.FromToRotation(b.position - pa, jointTarget - pa) * a.rotation, weight));
            SetBoneRotation(b, Quaternion.Slerp(b.rotation, Quaternion.FromToRotation(c.position - b.position, target - b.position) * b.rotation, weight));
        }
    }
}
