using UnityEngine;

namespace LegendsAscend.Testing
{
    // Test-scene speed feedback for Test_Protagonista_Final: camera pull-back and FOV that follow the REAL
    // horizontal speed, plus directional anime wind lines. The character's velocity is transformed into camera
    // space; particles move opposite to it (apparent air flow), are emitted by script into one reused particle
    // system (camera-local simulation) and every spawn is rejected if its screen path would cross the centre.
    // Presentation only: never moves the character and never changes the player's zoom (adds an extra offset).
    public sealed class ProtagonistaSpeedFeedback : MonoBehaviour
    {
        public ProtagonistaTestLocomotion locomotion;
        public ProtagonistaOrbitCamera orbit;
        public Camera cam;
        public ParticleSystem speedLines;

        [Header("Intensidad (según velocidad real)")]
        [Tooltip("Velocidad (m/s) por debajo de la cual no hay efecto.")]
        public float minSpeedThreshold = 1.0f;
        [Tooltip("Velocidad con intensidad máxima. 0 = usar la velocidad máxima del protagonista (runSpeed).")]
        public float fullIntensitySpeed = 0f;
        [Tooltip("Suavizado de la intensidad (s). Evita fluctuaciones por pequeñas variaciones de velocidad.")]
        public float intensitySmoothTime = 0.1f;
        [Tooltip("Respuesta de la intensidad a la velocidad (0..1 -> 0..1).")]
        public AnimationCurve intensityCurve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 1.2f), new Keyframe(1f, 1f, 0.8f, 0f));

        [Header("Cámara")]
        [Tooltip("Distancia adicional a velocidad máxima (m). Se suma al zoom del jugador.")]
        public float extraDistance = 1.7f;
        [Tooltip("Aumento máximo del FOV (grados) a velocidad máxima.")]
        public float fovBoost = 8f;
        [Tooltip("Suavizado de cámara (s).")]
        public float cameraSmoothTime = 0.12f;
        [Tooltip("FOV sin efecto. Se toma de la cámara al iniciar si es 0.")]
        public float baseFov = 0f;
        [Tooltip("Hold camera and wind intensity steady during the 180 turn.")]
        public bool holdDuringTurn = true;

        [Header("Viento direccional")]
        [Tooltip("Partículas por segundo a intensidad máxima.")]
        public float maxEmissionRate = 90f;
        [Tooltip("Velocidad de las líneas (m/s) a intensidad máxima, relativa a la cámara.")]
        public float particleSpeed = 22f;
        [Range(0f, 1f)] public float particleOpacity = 0.45f;
        [Tooltip("Longitud de las líneas: factor de estiramiento por velocidad a intensidad mínima/máxima.")]
        public Vector2 lengthScaleRange = new Vector2(0.035f, 0.085f);
        public Vector2 lifetimeRange = new Vector2(0.22f, 0.32f);
        public Vector2 sizeRange = new Vector2(0.012f, 0.026f);
        [Tooltip("Intensidad mínima para emitir.")]
        public float emissionThreshold = 0.05f;
        [Tooltip("Zona central libre en pantalla (0 = centro, 1 = borde; elipse normalizada).")]
        [Range(0.2f, 0.9f)] public float clearRadius = 0.5f;
        [Tooltip("Profundidad de la zona donde nacen las partículas (m delante de la cámara).")]
        public Vector2 spawnDepth = new Vector2(1.5f, 7f);

        public float Intensity { get; private set; }
        public float RawIntensity { get; private set; }
        public Vector3 FlowDirectionCamera { get; private set; } = Vector3.back;   // particle direction in camera space

        private float intensityVel, camIntensity, camVel, emitAccumulator;
        private ParticleSystemRenderer lineRenderer;
        private Color lineColor = new Color(0.86f, 0.93f, 1f, 1f);
        private Vector3 flow = Vector3.back;

        private void Start()
        {
            if (cam == null && orbit != null) cam = orbit.GetComponent<Camera>();
            if (baseFov <= 0f && cam != null) baseFov = cam.fieldOfView;
            if (speedLines != null)
            {
                var main = speedLines.main; lineColor = main.startColor.color; lineColor.a = 1f;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;   // Emit() positions/velocities are in camera space
                speedLines.transform.SetParent(cam != null ? cam.transform : speedLines.transform.parent, false);
                speedLines.transform.localPosition = Vector3.zero; speedLines.transform.localRotation = Quaternion.identity; speedLines.transform.localScale = Vector3.one;
                var em = speedLines.emission; em.rateOverTime = 0f;
                var vel = speedLines.velocityOverLifetime; vel.enabled = false;      // velocities come from Emit()
                var sh = speedLines.shape; sh.enabled = false;
                lineRenderer = speedLines.GetComponent<ParticleSystemRenderer>();
                speedLines.Play();
            }
        }

        private void Update()
        {
            if (locomotion == null) return;
            float dt = Time.deltaTime;
            if (holdDuringTurn && (locomotion.IsTurning || locomotion.IsTurnRecovering))
            {
                RawIntensity = 0f;
                if (speedLines != null) emitAccumulator = 0f;
                return;
            }
            Vector3 v = locomotion.HorizontalVelocity;
            float speed = v.magnitude;
            float full = fullIntensitySpeed > 0f ? fullIntensitySpeed : locomotion.runSpeed;
            float raw = Mathf.Clamp01(intensityCurve.Evaluate(Mathf.InverseLerp(minSpeedThreshold, Mathf.Max(minSpeedThreshold + 0.01f, full), speed)));
            if (speed <= minSpeedThreshold) raw = 0f;
            RawIntensity = raw;
            Intensity = Mathf.Clamp01(Mathf.SmoothDamp(Intensity, raw, ref intensityVel, intensitySmoothTime, Mathf.Infinity, dt));
            camIntensity = Mathf.Clamp01(Mathf.SmoothDamp(camIntensity, raw, ref camVel, cameraSmoothTime, Mathf.Infinity, dt));
            if (raw == 0f && camIntensity < 1e-3f) { camIntensity = 0f; camVel = 0f; }
            if (raw == 0f && Intensity < 1e-3f) { Intensity = 0f; intensityVel = 0f; }

            if (orbit != null) orbit.extraDistance = extraDistance * camIntensity;
            if (cam != null) cam.fieldOfView = baseFov + fovBoost * camIntensity;

            if (speedLines == null || cam == null) return;
            // apparent air flow = opposite of the character velocity, expressed in camera space
            if (speed > 0.1f)
            {
                Vector3 target = -cam.transform.InverseTransformDirection(v / speed);
                flow = Vector3.Slerp(flow, target, 1f - Mathf.Exp(-12f * dt)).normalized;
            }
            FlowDirectionCamera = flow;
            if (lineRenderer != null) lineRenderer.velocityScale = Mathf.Lerp(lengthScaleRange.x, lengthScaleRange.y, Intensity);
            if (Intensity <= emissionThreshold) { emitAccumulator = 0f; return; }

            emitAccumulator += maxEmissionRate * Intensity * dt;
            int n = Mathf.Min((int)emitAccumulator, 12);
            emitAccumulator -= n;
            float sp = particleSpeed * Mathf.Lerp(0.55f, 1f, Intensity);
            var c = lineColor; c.a = particleOpacity * Mathf.Lerp(0.45f, 1f, Intensity);
            for (int i = 0; i < n; i++) EmitOne(flow, sp, c);
        }

        // Screen-normalised radius of a camera-space point: 1 on the screen border ellipse, 0 at the centre.
        private float ScreenRadius(Vector3 p, float tanY, float tanX)
        {
            if (p.z <= 0.05f) return 99f;
            float x = p.x / (p.z * tanX), y = p.y / (p.z * tanY);
            return Mathf.Sqrt(x * x + y * y);
        }

        private void EmitOne(Vector3 dir, float sp, Color color)
        {
            float tanY = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), tanX = tanY * cam.aspect;
            float life = Random.Range(lifetimeRange.x, lifetimeRange.y);
            Vector3 travel = dir * sp * life;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                // a point that is inside the visible band (between clearRadius and the border) somewhere mid-path
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float r = Random.Range(clearRadius + 0.05f, 1.05f);
                float z = Random.Range(spawnDepth.x, spawnDepth.y);
                Vector3 mid = new Vector3(Mathf.Cos(ang) * r * tanX * z, Mathf.Sin(ang) * r * tanY * z, z);
                Vector3 start = mid - travel * 0.5f;
                bool ok = true;
                for (int s = 0; s <= 8 && ok; s++)
                {
                    Vector3 p = start + travel * (s / 8f);
                    float sr = ScreenRadius(p, tanY, tanX);
                    if (sr < clearRadius) ok = false;
                }
                if (!ok) continue;
                var ep = new ParticleSystem.EmitParams
                {
                    position = start, velocity = dir * sp, startLifetime = life,
                    startSize = Random.Range(sizeRange.x, sizeRange.y), startColor = color, applyShapeToPosition = false
                };
                speedLines.Emit(ep, 1);
                return;
            }
        }

        private void OnDisable()
        {
            if (orbit != null) orbit.extraDistance = 0f;
            if (cam != null && baseFov > 0f) cam.fieldOfView = baseFov;
        }
    }
}
