using UnityEngine;

namespace LegendsAscend.Testing
{
    // 04-12-2026 (petición del usuario): doble salto (Front Twist Flip) y salto en el sitio más bajo.
    // Decisión del usuario 04-12-2026: MÁXIMO 2 SALTOS por secuencia aérea (ya no 3); el segundo es acrobático y sirve
    // sobre todo para ir más lejos, con poca ganancia de altura.
    // Reglas que protege este archivo (el resto del flujo de salto sigue en ProtagonistaTestLocomotion.cs):
    //  - Como mucho maxJumpsPerSequence (2) saltos por secuencia aérea, contando suelo + pared + aire, y
    //    maxAirJumps (1) saltos en el aire. El contador solo se reinicia en la rama «grounded» del flujo normal (pies en
    //    el suelo con velocidad vertical <= 0); la carrera por pared o rozar un techo no lo reinician.
    //  - Salto de pared (decisión del usuario 04-12: «Sí, limítalo»): consume un salto de la secuencia y se rechaza si ya hay
    //    2; entonces la carrera por pared sigue como siempre (soltar, tiempo agotado o borde) y no hay tercer salto.
    //  - Salto en el aire: vy = max(vy, v2). Nunca acorta el salto en curso y, al ser una sola vez por secuencia, la
    //    altura no se acumula encadenando. Mantener Espacio no repite (solo cuenta la pulsación, con el búfer jumpBuffer).
    //  - Alcance realista: la velocidad horizontal se conserva y el tiempo de vuelo que queda decide la distancia: pulsar
    //    antes recorre menos. El impulso hacia delante (airJumpForwardBoost) crece con la fracción ya volada del primer
    //    salto, con tope fijo airJumpMaxHorizontalSpeed: no se acumula entre secuencias. Altura del segundo salto baja.
    //  - Si faltan menos de airJumpMinTimeToLand s para aterrizar, la pulsación se guarda para el salto desde el suelo.
    // La presentación (LegendsAscend.JumpFlip.JumpFlipPresentation) solo lee esta telemetría. Valores provisionales.
    public sealed partial class ProtagonistaTestLocomotion
    {
        [Header("Doble salto en el aire — Front Twist Flip (04-12-2026). Valores provisionales")]
        [Tooltip("Permite un segundo salto en el aire pulsando Espacio otra vez. Requiere enableJump.")]
        public bool enableAirJump = true;
        [Tooltip("Saltos en el aire por secuencia (sin tocar el suelo).")]
        [Range(0, 2)] public int maxAirJumps = 1;
        [Tooltip("Tope de saltos por secuencia aérea (suelo + pared + aire). Decisión del usuario 04-12-2026: como mucho 2.")]
        [Range(1, 2)] public int maxJumpsPerSequence = 2;
        [Tooltip("Altura del salto en el aire (m) partiendo de velocidad vertical nula. Baja: el segundo salto es para distancia. Provisional.")]
        public float airJumpHeight = 0.4f;
        [Tooltip("Tiempo mínimo desde el salto anterior (s). Una pulsación anterior queda en el búfer jumpBuffer.")]
        public float airJumpMinDelay = 0.1f;
        [Tooltip("Si faltan menos segundos que estos para aterrizar, la pulsación se guarda para el salto desde el suelo.")]
        public float airJumpMinTimeToLand = 0.15f;
        [Tooltip("Impulso horizontal máximo (fracción de la velocidad) si se pulsa al final del primer vuelo; 0 al despegar.")]
        [Range(0f, 0.6f)] public float airJumpForwardBoost = 0.35f;
        [Tooltip("Tope de velocidad horizontal tras el impulso del salto en el aire (m/s). El impulso nunca la supera.")]
        public float airJumpMaxHorizontalSpeed = 14f;
        [Tooltip("Tras un doble salto, caída mínima (m) para el aterrizaje largo; por debajo, la recuperación rápida del flip.")]
        public float airJumpHardLandingHeight = 5f;
        [Tooltip("Frenado al aterrizar del doble salto sin WASD (m/s²): planta los pies durante la recuperación.")]
        public float airJumpLandingBrake = 120f;

        [Header("Salto en el sitio (04-12-2026). Provisional")]
        [Tooltip("Altura del salto sin moverse (m); el salto en movimiento sigue usando jumpHeight.")]
        public float staticJumpHeight = 1.1f;
        [Tooltip("Sin WASD y por debajo de esta velocidad (m/s) el salto cuenta como «en el sitio».")]
        public float staticJumpMaxSpeed = 1f;

        // ---- telemetría (solo lectura) ----
        public int AirJumpsUsed { get; private set; }
        public int AirJumpCount { get; private set; }
        public int AirJumpRejectedCount { get; private set; }
        /// <summary>Saltos de pared rechazados por el tope de saltos de la secuencia (una vez por pulsación).</summary>
        public int WallJumpRejectedCount { get; private set; }
        public int JumpsInSequence => sequenceGroundJumps + AirJumpsUsed + Mathf.Max(0, WallJumpCount - sequenceWallJumpBase);
        public bool LastJumpWasStatic { get; private set; }
        public bool LastLandingAfterAirJump { get; private set; }
        /// <summary>Fracción (0..1) del primer vuelo transcurrida al pulsar el salto en el aire.</summary>
        public float AirJumpTiming { get; private set; }
        public float AirJumpPressedAfter { get; private set; }
        public float AirJumpSpeedBefore { get; private set; }
        public float AirJumpSpeedAfter { get; private set; }
        public float AirJumpVerticalBefore { get; private set; }
        public float FirstJumpAirTimeEstimate { get; private set; }
        public float LastSequenceDistance { get; private set; }
        public float LastSequenceApex { get; private set; }
        public float LastSequenceAirTime { get; private set; }
        public float TimeSinceLastJump => Time.time - lastJumpTime;
        public Vector2 MoveInput => lastMoveInput;
        /// <summary>The landing lock (long landing) is holding the character still.</summary>
        public bool LandingLocked => landingLock > 0f;

        private int sequenceGroundJumps, sequenceWallJumpBase;
        private float lastJumpTime = -10f, seqStartTime, seqPeakY;
        private Vector3 seqStartPos;
        private bool seqActive;
        private int ttlFrame = -1;
        private float ttlValue;
        private static readonly RaycastHit[] groundProbeHits = new RaycastHit[8];
        private const float LandingProbeMaxTime = 4f;

        /// <summary>Estimated seconds until touchdown on the ground below (same gravity rules as the motor); cached per frame.</summary>
        public float TimeToLanding
        {
            get
            {
                if (ttlFrame != Time.frameCount) { ttlFrame = Time.frameCount; ttlValue = ComputeTimeToLanding(); }
                return ttlValue;
            }
        }

        // Height of the jump that is starting (ground jump). In place: lower, provisional staticJumpHeight.
        private float TakeoffJumpHeight()
        {
            LastJumpWasStatic = !HasMoveInput && speed < staticJumpMaxSpeed;
            return LastJumpWasStatic ? Mathf.Min(staticJumpHeight, jumpHeight) : jumpHeight;
        }

        private void StartJumpSequence()
        {
            AirJumpsUsed = 0; sequenceGroundJumps = 0; sequenceWallJumpBase = WallJumpCount;
            seqActive = true; seqStartTime = Time.time; seqStartPos = transform.position; seqPeakY = seqStartPos.y;
            LastLandingAfterAirJump = false;
        }

        // Called right after a ground (or coyote) jump set verticalVelocity.
        private void OnGroundJumpStarted()
        {
            StartJumpSequence();
            sequenceGroundJumps = 1;
            lastJumpTime = Time.time;
            FirstJumpAirTimeEstimate = SimulateTimeToLanding(0f, verticalVelocity);
        }

        // Walked off a ledge: the ground jump is lost after the coyote time, the air jump is still available.
        private void OnLeftGroundWithoutJump()
        {
            StartJumpSequence();
            sequenceGroundJumps = 1;
            lastJumpTime = Time.time - airJumpMinDelay;
            FirstJumpAirTimeEstimate = Mathf.Max(0.01f, TimeToLanding);
        }

        // Feet on the ground (normal flow): the only place where the sequence count resets.
        private void ResetJumpSequence()
        {
            AirJumpsUsed = 0; sequenceGroundJumps = 0; sequenceWallJumpBase = WallJumpCount;
        }

        // First frame on the ground after being airborne (before the landing kind is chosen).
        private void BeginTouchdown()
        {
            LastLandingAfterAirJump = AirJumpsUsed > 0;
            if (!seqActive) return;
            seqActive = false;
            Vector3 d = transform.position - seqStartPos; d.y = 0f;
            LastSequenceDistance = d.magnitude;
            LastSequenceApex = Mathf.Max(seqPeakY, transform.position.y) - seqStartPos.y;
            LastSequenceAirTime = Time.time - seqStartTime;
        }

        private float HardLandingHeightNow(float baseHeight) =>
            LastLandingAfterAirJump ? Mathf.Max(baseHeight, airJumpHardLandingHeight) : baseHeight;

        private float LandingBrakeNow() =>
            LastLandingAfterAirJump ? Mathf.Max(landingBrake, airJumpLandingBrake) : landingBrake;

        // Second jump in the air. Evaluated every frame the ground jump does not fire; returns true if it jumped.
        /// <summary>
        /// Llamado por la carrera por pared al pulsar Espacio: el salto de pared cuenta para el tope de la secuencia
        /// (suelo + pared + aire <= 2). Si ya no quedan saltos se rechaza y la carrera por pared continúa sin cambios.
        /// </summary>
        private bool WallJumpAllowedByCap()
        {
            if (CarryingPassenger) return false;
            if (JumpsInSequence < Mathf.Clamp(maxJumpsPerSequence, 1, 2)) return true;
            WallJumpRejectedCount++;
            return false;
        }

        private bool TryAirJump(bool grounded)
        {
            if (seqActive && !grounded) seqPeakY = Mathf.Max(seqPeakY, transform.position.y);
            if (!enableAirJump || grounded || !airborne || turning || rolling) return false;
            if (sinceJumpPressed > jumpBuffer || sinceGrounded <= coyoteTime) return false;   // no press / still a coyote ground jump
            int maxSeq = Mathf.Clamp(maxJumpsPerSequence, 1, 2);   // user decision 04-12: never more than 2
            if (AirJumpsUsed >= Mathf.Max(0, maxAirJumps) || JumpsInSequence >= maxSeq)
            {
                if (sinceJumpPressed <= 0f) AirJumpRejectedCount++;   // once per press; it stays buffered for a ground jump
                return false;
            }
            if (Time.time - lastJumpTime < airJumpMinDelay) return false;          // stays buffered (jumpBuffer)
            if (TimeToLanding < airJumpMinTimeToLand) return false;                  // too late: buffered ground jump instead

            float since = Time.time - lastJumpTime;
            AirJumpPressedAfter = since;
            AirJumpTiming = FirstJumpAirTimeEstimate > 0.01f ? Mathf.Clamp01(since / FirstJumpAirTimeEstimate) : 1f;
            AirJumpSpeedBefore = speed;
            AirJumpVerticalBefore = verticalVelocity;
            float boosted = speed * (1f + Mathf.Max(0f, airJumpForwardBoost) * AirJumpTiming);
            speed = Mathf.Min(boosted, Mathf.Max(speed, airJumpMaxHorizontalSpeed));   // the extra never passes the cap
            AirJumpSpeedAfter = speed;
            float v2 = Mathf.Sqrt(2f * Mathf.Abs(jumpRiseGravity) * Mathf.Max(0.01f, airJumpHeight));
            verticalVelocity = Mathf.Max(verticalVelocity, v2);
            airForward = FlatForward();
            braking = false; landingBraking = false; turnExitAccelerating = false;
            sinceJumpPressed = 99f;
            AirJumpsUsed++; AirJumpCount++; JumpCount++;
            lastJumpTime = Time.time;
            ttlFrame = -1;
            return true;
        }

        private float ComputeTimeToLanding()
        {
            float gap = ProbeGroundGap();
            return gap < 0f ? LandingProbeMaxTime : SimulateTimeToLanding(gap, verticalVelocity);
        }

        // Vertical distance the capsule can fall before touching ground (-1 = nothing below within 80 m).
        private float ProbeGroundGap()
        {
            if (controller == null) return -1f;
            Vector3 c = transform.TransformPoint(controller.center);
            float r = Mathf.Max(0.05f, controller.radius * 0.95f);
            float half = Mathf.Max(0f, controller.height * 0.5f - controller.radius);
            Vector3 origin = c - Vector3.up * half;
            int n = Physics.SphereCastNonAlloc(origin, r, Vector3.down, groundProbeHits, 80f, ~0, QueryTriggerInteraction.Ignore);
            float best = -1f;
            for (int i = 0; i < n; i++)
            {
                var h = groundProbeHits[i];
                if (h.collider == null || h.collider == controller || h.collider.transform.IsChildOf(transform)) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) continue;   // started overlapping: not a ground below
                if (h.normal.y < 0.3f) continue;                              // walls are not landings
                if (best < 0f || h.distance < best) best = h.distance;
            }
            return best < 0f ? -1f : Mathf.Max(0f, best - controller.skinWidth);
        }

        /// <summary>Seconds to fall <paramref name="gap"/> metres below the current height starting at <paramref name="vy"/>,
        /// with the jump gravities (rise / fall / apex scale) of this motor.</summary>
        public float SimulateTimeToLanding(float gap, float vy)
        {
            const float step = 1f / 120f;
            float y = 0f, t = 0f;
            while (t < LandingProbeMaxTime)
            {
                float g = vy > 0f ? jumpRiseGravity : jumpFallGravity;
                if (Mathf.Abs(vy) < apexSpeedWindow) g *= apexGravityScale;
                vy += g * step; y += vy * step; t += step;
                if (vy <= 0f && y <= -gap) return t;
            }
            return LandingProbeMaxTime;
        }
    }
}
