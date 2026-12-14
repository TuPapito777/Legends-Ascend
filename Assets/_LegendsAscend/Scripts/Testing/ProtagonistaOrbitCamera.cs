using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Testing
{
    // Test-only third-person orbit camera for Test_Protagonista_Final.
    // Play: cursor locked and hidden, moving the mouse rotates the camera (no button needed), wheel = zoom.
    // Escape releases the cursor; left click in the Game view captures it again.
    // Mouse right -> camera turns right, mouse up -> camera looks up. Yaw 0 looks at the front of frontDirection.
    [RequireComponent(typeof(Camera))]
    public sealed class ProtagonistaOrbitCamera : MonoBehaviour
    {
        public Vector3 focus = new Vector3(0f, 0.55f, 0f);
        public Vector3 frontDirection = Vector3.forward;
        public float distance = 2.2f, yaw = 28f, pitch = 7f;
        public float minDistance = 0.2f, maxDistance = 10f;
        [Tooltip("Desplazamiento adicional temporal (efectos de velocidad). No modifica 'distance' (zoom del jugador).")]
        [System.NonSerialized] public float extraDistance;
        // La misma coordenada alimenta el HUD y los rayos de los dos personajes.
        public static Vector3 AimViewport(Camera cam)
        {
            if (!cam || !cam.TryGetComponent<ProtagonistaOrbitCamera>(out var orbit) || !orbit.followTarget)
                return new Vector3(.5f, .5f, 0);
            float depth = Mathf.Max(.1f, Vector3.Distance(cam.transform.position, orbit.focus));
            float height = 2f * depth * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * .5f);
            return new Vector3(.5f, .5f + Mathf.Clamp(.565f / height, .08f, .34f), 0);
        }

        void OnGUI()
        {
            // El laboratorio no crea el canvas de historia.
            if (Event.current.type != EventType.Repaint || gameObject.scene.name != "Estilos_Combate" ||
                !followTarget || Time.timeScale <= 0 || MagicDistance > .01f ||
                Personajes.CambioPersonaje.Volando || Personajes.CambioPersonaje.RuedaAbierta ||
                UI.RuedaMapas.Abierta || Demo.DemoPauseMenu.IsPaused) return;
            var point = AimViewport(GetComponent<Camera>());
            float x = Screen.width * point.x, y = Screen.height * (1-point.y);
            var old = GUI.color;
            for (int i=0; i<2; i++)
            {
                float w = i==0 ? 3 : 1.5f;
                GUI.color = i==0 ? new Color(0,0,0,.78f) : Color.white;
                GUI.DrawTexture(new Rect(x-w,y-w,2*w,2*w), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x-12,y-w*.5f,6,w), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(x+6,y-w*.5f,6,w), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }
        public float PhoenixFraming { get; set; }
        public float MagicDistance { get; set; }
        public float FlightDistance { get; set; }
        /// <summary>Temporary extra yaw (degrees) available for orbit effects. Use ReleaseYawOffset to keep the view.</summary>
        [System.NonSerialized] public float YawOffset;
        /// <summary>Temporary extra pitch (degrees, additive, clamped to the pitch limits) for ability framing; owners add and remove their own delta.</summary>
        [System.NonSerialized] public float PitchOffset;
        /// <summary>Bakes the temporary offset into the real yaw: the view does not move, the offset becomes 0.</summary>
        public void ReleaseYawOffset()
        {
            if (Mathf.Abs(YawOffset) < 1e-4f) { YawOffset = 0f; return; }
            float o = Mathf.Repeat(YawOffset, 360f);
            yaw += o; targetYaw += o; prevYaw += o;   // prevYaw too: no roll kick from a fake turn speed
            YawOffset = 0f;
        }
        /// <summary>Temporary roll (degrees) around the camera's own view axis, set by abilities (Z dragon barrel roll).
        /// The camera keeps its position and aim; 0 = level horizon.</summary>
        [System.NonSerialized] public float RollOffset;
        public bool inputEnabled = true;

        [Header("Ratón")]
        [Tooltip("Grados por unidad de movimiento horizontal del ratón.")]
        public float sensitivityX = 0.12f;
        [Tooltip("Grados por unidad de movimiento vertical del ratón.")]
        public float sensitivityY = 0.10f;
        public bool invertX = false, invertY = false;
        [Tooltip("Suavizado del giro (mayor = más inmediato).")]
        public float lookSharpness = 30f;
        public Vector2 pitchLimits = new Vector2(-30f, 70f);
        public float zoomSensitivity = 0.0015f;
        [Tooltip("Bloquea y oculta el cursor al iniciar Play.")]
        public bool lockCursorOnPlay = true;

        [Tooltip("Optional: keep the orbit focus on this target (third-person follow).")]
        public Transform followTarget;
        public Vector3 followOffset = new Vector3(0f, 0.55f, 0f);
        public float followSharpness = 10f;
        [Tooltip("Temporary vertical follow sharpness (0 = same as followSharpness). Lets abilities lag horizontally while keeping the height framed.")]
        [System.NonSerialized] public float followSharpnessVertical;

        // Automated Play Mode tests feed mouse deltas here (null = real mouse).
        public static Vector2? TestLookOverride;

        [Header("Colisión de cámara")]
        [Tooltip("Evita que la cámara atraviese paredes u obstáculos.")]
        public bool collisionEnabled = true;
        public float collisionRadius = 0.2f;
        public LayerMask collisionMask = ~0;
        [Tooltip("Velocidad con la que la cámara recupera su distancia tras un obstáculo.")]
        public float collisionRecoverSharpness = 6f;

        [Header("Camera Roll / Dynamic Camera Tilt")]
        public bool rollEnabled = true;
        [Tooltip("Inclinación máxima (grados).")]
        [Range(0f, 6f)] public float maxRoll = 3f;
        [Tooltip("Grados de inclinación por cada grado/segundo de giro horizontal.")]
        public float rollPerYawSpeed = 0.012f;
        [Tooltip("Giros más lentos que esto (grados/s) no inclinan la cámara (evita temblores).")]
        public float rollDeadZone = 20f;
        [Tooltip("Suavizado de entrada y retorno de la inclinación (s).")]
        public float rollSmoothTime = 0.14f;

        private float targetYaw, targetPitch;
        private bool initialised;
        private float roll, rollVel, prevYaw, currentDistance = -1f;
        private readonly RaycastHit[] hits = new RaycastHit[32];

        public float Roll => roll;
        public float CurrentDistance => currentDistance;

        public bool CursorCaptured => Cursor.lockState == CursorLockMode.Locked;

        public void Set(Vector3 newFocus, float newDistance, float newYaw, float newPitch)
        {
            focus = newFocus; distance = newDistance; yaw = newYaw; pitch = newPitch;
            targetYaw = prevYaw = yaw; targetPitch = pitch; initialised = true; Apply();
        }

        public void SetAngles(float newYaw, float newPitch, float newDistance)
        {
            yaw = targetYaw = prevYaw = newYaw; pitch = targetPitch = newPitch; distance = newDistance; initialised = true; roll = rollVel = 0f; Apply();
        }

        float gallery;
        private Vector3 OrbitDirection()
        {
            // Flight framing changes height and distance only; barrel roll must not orbit the target.
            float framing = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(FlightDistance / 4f));
            Vector3 dir = Quaternion.AngleAxis(yaw + YawOffset, Vector3.up) * frontDirection;
            float p = Mathf.Clamp(Mathf.Lerp(pitch, Mathf.Clamp(pitch + 7f, pitchLimits.x, pitchLimits.y), framing) + PitchOffset + gallery * 21f * Mathf.Clamp01((50f-pitch)/26f), pitchLimits.x, pitchLimits.y) * Mathf.Deg2Rad;
            return (dir * Mathf.Cos(p) + Vector3.up * Mathf.Sin(p)).normalized;
        }

        // Longest free distance from the focus along dir (ignores the followed character and triggers).
        private float FreeDistance(Vector3 dir, float wanted)
        {
            if (!collisionEnabled || !Application.isPlaying) return wanted;
            int n = Physics.SphereCastNonAlloc(focus, collisionRadius, dir, hits, wanted, collisionMask, QueryTriggerInteraction.Ignore);
            float best = wanted;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (followTarget != null && h.collider.transform.IsChildOf(followTarget)) continue;
                if (h.collider.GetComponentInParent<CharacterController>() != null) continue;      // never collide with the player
                if (h.distance <= 0f && h.point == Vector3.zero) continue;      // started inside: ignore
                best = Mathf.Min(best, Mathf.Max(minDistance * 0.5f, h.distance - 0.02f));
            }
            return best;
        }

        public void Apply() { ApplyInternal(true, 0f); }

        private void ApplyInternal(bool instant, float dt)
        {
            float slope = followTarget && FlightDistance<=0 && Application.isPlaying
                ? Hielo.AsteriaCavePassage.Descent(followTarget.position,-(Quaternion.AngleAxis(yaw+YawOffset,Vector3.up)*frontDirection)) : 0f;
            gallery = instant ? slope : Mathf.MoveTowards(gallery,slope,dt*3.5f);
            Vector3 dirP = OrbitDirection();
            float wanted = distance + extraDistance + FlightDistance + MagicDistance;
            wanted = Mathf.Lerp(wanted, Mathf.Min(distance + extraDistance,3.8f)+MagicDistance+FlightDistance,gallery);
            float free = FreeDistance(dirP, wanted);
            if (instant || currentDistance < 0f || free < currentDistance) currentDistance = free;                 // obstacle: snap closer at once
            else currentDistance = Mathf.Lerp(currentDistance, free, 1f - Mathf.Exp(-(FlightDistance > 0f ? Mathf.Max(22f, collisionRecoverSharpness) : collisionRecoverSharpness) * dt));
            if (!collisionEnabled) currentDistance = wanted;
            Vector3 pos = focus + dirP * currentDistance;
            transform.position = pos;
            // roll is applied on top of the computed orientation (rotation around the view axis only)
            transform.rotation = Quaternion.LookRotation(focus - pos, Vector3.up) * Quaternion.AngleAxis(roll + RollOffset, Vector3.forward);
        }

        private void Start()
        {
            if (!initialised) { targetYaw = yaw; targetPitch = pitch; initialised = true; }
            prevYaw = yaw;
            if (lockCursorOnPlay && Application.isPlaying) Capture(true);
        }

        private void OnDisable() { if (Application.isPlaying) Capture(false); }

        private static void Capture(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        private void LateUpdate()
        {
            if (!initialised) { targetYaw = yaw; targetPitch = pitch; initialised = true; }

            // La rueda debe conservar el puntero desde el clic hasta soltar el botón.
            if (Story.HistoriaDirector.Defeated) return;
            Keyboard k = Keyboard.current; Mouse m = Mouse.current;
            if (lockCursorOnPlay && !LegendsAscend.UI.RuedaMapas.ConsumeEsc)
            {
                if (k != null && k.escapeKey.wasPressedThisFrame) Capture(false);
                else if (!CursorCaptured && m != null && m.leftButton.wasPressedThisFrame && Application.isFocused) Capture(true);
            }

            Vector2 d = Vector2.zero;
            if (TestLookOverride.HasValue) d = TestLookOverride.Value;
            else if (inputEnabled && m != null && (CursorCaptured || !lockCursorOnPlay)) d = m.delta.ReadValue();

            targetYaw += d.x * sensitivityX * (invertX ? -1f : 1f);                                   // right -> turn right
            targetPitch = Mathf.Clamp(targetPitch - d.y * sensitivityY * (invertY ? -1f : 1f), pitchLimits.x, pitchLimits.y); // up -> look up

            if (inputEnabled && m != null)
            {
                float s = m.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f) distance = Mathf.Clamp(distance * Mathf.Exp(-s * zoomSensitivity), minDistance, maxDistance);
            }

            float a = 1f - Mathf.Exp(-lookSharpness * Time.unscaledDeltaTime);
            yaw = Mathf.LerpAngle(yaw, targetYaw, a);
            pitch = Mathf.Lerp(pitch, targetPitch, a);

            // Camera roll from the real (smoothed) horizontal turn speed: right turn -> tilt right, then back to 0
            float udt = Mathf.Max(1e-4f, Time.unscaledDeltaTime);
            float yawSpeed = Mathf.DeltaAngle(prevYaw, yaw) / udt; prevYaw = yaw;
            float rollTarget = 0f;
            if (rollEnabled && Mathf.Abs(yawSpeed) > rollDeadZone)
                rollTarget = -Mathf.Clamp((Mathf.Abs(yawSpeed) - rollDeadZone) * Mathf.Sign(yawSpeed) * rollPerYawSpeed, -maxRoll, maxRoll);
            roll = Mathf.SmoothDamp(roll, rollTarget, ref rollVel, rollSmoothTime, Mathf.Infinity, udt);
            roll = Mathf.Clamp(roll, -maxRoll, maxRoll);
            if (!rollEnabled && Mathf.Abs(roll) < 0.01f) roll = 0f;

            if (followTarget != null)
            {
                Vector3 goal = followTarget.position + followOffset + Vector3.up * (.68f * Mathf.Clamp01(FlightDistance / 4f));
                // En primer plano elevamos el foco hasta que la vista pase por encima del pelo.
                // Se conserva el zoom elegido y el eje horizontal del personaje.
                if (FlightDistance <= 0f && TryGetComponent<Camera>(out var cam))
                {
                    float viewportHeight = 2f * (distance + extraDistance + MagicDistance) *
                        Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
                    goal.y += Mathf.Max(0f, .575f - .34f * viewportHeight);
                }
                goal.y += .16f * PhoenixFraming;
                float sharpness = Mathf.Lerp(followSharpness, 35f, PhoenixFraming);
                float y = followSharpnessVertical > 0f ? Mathf.Lerp(focus.y, goal.y, 1f - Mathf.Exp(-followSharpnessVertical * Time.deltaTime)) : 0f;
                focus = Vector3.Lerp(focus, goal, 1f - Mathf.Exp(-sharpness * Time.deltaTime));
                if (followSharpnessVertical > 0f) focus.y = y;
            }
            ApplyInternal(false, Time.deltaTime);
        }
    }
}
