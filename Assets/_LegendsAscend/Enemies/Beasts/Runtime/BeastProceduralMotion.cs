using UnityEngine;

namespace LegendsAscend.Enemies
{
    /// <summary>
    /// Movimiento secundario de una bestia cuadrúpeda (lobo, dragón), aplicado DESPUÉS del Animator y solo sobre el modelo visual.
    /// Petición del usuario (05-12-2026): «que se vea fluido… cuando avance, la cola y la columna, naturalmente».
    ///  - Raíz visual: suaviza el giro (el cerebro y el combo giran de golpe), sigue escalones con suavidad, se inclina con la pendiente
    ///    y se ladea un poco en las curvas a carrera. La raíz lógica (CharacterController) no se toca.
    ///  - Columna y cuello: se curvan hacia donde gira el animal (la cabeza adelanta el giro) y ondulan con la zancada.
    ///  - Cola: cadena con inercia (verlet + muelle hacia la pose animada, longitudes fijas y ángulo máximo por hueso), empujada
    ///    desde la base por la onda de la marcha; la onda viaja sola hasta la punta.
    /// Seguridad: no acumula nada si el Animator no escribe un cuadro (culling); reinicia al teletransportarse; límites de ángulo;
    /// sin NaN; pesos suaves por estado (ataques, golpes y muerte dejan mandar a la animación). Sin física ni colisiones propias.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class BeastProceduralMotion : MonoBehaviour
    {
        [Header("Huesos (nombres del rig de las bestias del Cap. 1)")]
        [SerializeField] private Animator animator;
        [SerializeField] private Transform hips;
        [Tooltip("Spine1, Spine2, Chest, Neck1, Neck2, Head (de la cadera a la cabeza).")]
        [SerializeField] private Transform[] spine = new Transform[0];
        [Tooltip("Reparto de la curva entre los huesos de la columna (misma longitud que Spine).")]
        [SerializeField] private float[] spineWeights = { 0.12f, 0.16f, 0.18f, 0.2f, 0.18f, 0.16f };
        [Tooltip("Tail1 … TailN (de la base a la punta).")]
        [SerializeField] private Transform[] tail = new Transform[0];
        [Tooltip("Patas procedurales (apoyos fijos + IK); vacío = patas del clip.")]
        [SerializeField] private BeastLegGait gait;

        [Header("Raíz visual")]
        [Tooltip("Tiempo (s) con el que el modelo alcanza el giro del cuerpo lógico.")]
        [Min(0f)] [SerializeField] private float yawSmoothTime = 0.11f;
        [Tooltip("Retraso máximo del modelo respecto al cuerpo lógico (°), para que nunca se separe mucho.")]
        [Range(0f, 90f)] [SerializeField] private float maxYawLag = 40f;
        [Min(0f)] [SerializeField] private float heightSmoothTime = 0.07f;
        [Min(0f)] [SerializeField] private float maxHeightLag = 0.35f;
        [Tooltip("Mitad de la longitud del cuerpo (m) para medir la pendiente con dos rayos.")]
        [Min(0.1f)] [SerializeField] private float halfLength = 0.8f;
        [Range(0f, 35f)] [SerializeField] private float maxSlopePitch = 22f;
        [Min(0f)] [SerializeField] private float pitchSmoothTime = 0.12f;
        [Tooltip("Ladeo en curva (° por cada (rad/s · m/s)), limitado por maxBank.")]
        [Min(0f)] [SerializeField] private float bankPerTurn = 2.2f;
        [Range(0f, 20f)] [SerializeField] private float maxBank = 9f;

        [Header("Columna")]
        [Tooltip("Curva por diferencia entre hacia dónde quiere mirar y hacia dónde mira el modelo.")]
        [Min(0f)] [SerializeField] private float bendFromLag = 0.75f;
        [Tooltip("Curva por velocidad de giro (° de curva por cada °/s).")]
        [Min(0f)] [SerializeField] private float bendFromRate = 0.09f;
        [Range(0f, 60f)] [SerializeField] private float maxBend = 34f;
        [Min(0f)] [SerializeField] private float bendSmoothTime = 0.1f;
        [Tooltip("Ondulación lateral de la columna con la zancada (°) a paso y a carrera.")]
        [SerializeField] private Vector2 gaitYaw = new Vector2(4f, 2.5f);
        [Tooltip("Flexión vertical de la columna con la zancada (°) a paso y a carrera.")]
        [SerializeField] private Vector2 gaitPitch = new Vector2(1.5f, 4f);

        [Header("Cola")]
        [Tooltip("Rigidez hacia la pose animada en la base y en la punta (por paso de 60 Hz).")]
        [SerializeField] private Vector2 tailStiffness = new Vector2(0.3f, 0.06f);
        [Range(0f, 1f)] [SerializeField] private float tailDrag = 0.14f;
        [Tooltip("Desviación máxima respecto a la pose animada (°) en la base y en la punta.")]
        [SerializeField] private Vector2 tailMaxAngle = new Vector2(35f, 60f);
        [Tooltip("Vaivén de la base de la cola con la zancada (°) a paso y a carrera.")]
        [SerializeField] private Vector2 tailGaitSwing = new Vector2(14f, 9f);
        [Tooltip("Vaivén lento en reposo (° y periodo en s).")]
        [SerializeField] private Vector2 tailIdleSway = new Vector2(7f, 3.2f);
        [Tooltip("Gravedad suave de la cola (m/s²); 0 = solo la pose animada.")]
        [Min(0f)] [SerializeField] private float tailGravity = 1.5f;

        [Header("Estados (nombres del controller)")]
        [SerializeField] private string walkState = "Walk";
        [SerializeField] private string runState = "Run";
        [SerializeField] private string idleState = "Idle";
        [SerializeField] private string deathState = "Death";
        [SerializeField] private string hitState = "Hit";
        [Min(0.01f)] [SerializeField] private float weightBlendTime = 0.2f;
        [Tooltip("Distancia (m) que, recorrida en un cuadro, se trata como teletransporte (reinicia la cola).")]
        [Min(0.5f)] [SerializeField] private float teleportDistance = 3f;
        [Tooltip("Al morir, eleva el modelo para que ningún hueso quede por debajo del suelo más esta holgura (m); los clips Death se hunden ~0,5–0,7 m.")]
        [Min(0f)] [SerializeField] private float deathClearance = 0.12f;
        [Tooltip("Velocidad angular máxima de cada hueso (°/s). Los clips de las bestias tienen saltos de 60–170° en un fotograma; con este límite se ven como un giro rápido y continuo. Un zarpazo real va por debajo (~1200 °/s).")]
        [Min(90f)] [SerializeField] private float maxBoneSpeed = 1500f;

        // Telemetría de solo lectura (QA).
        public float Bend => bend;
        public float YawLag => Mathf.DeltaAngle(visualYaw, LogicYaw);
        public float TailMaxDeviation { get; private set; }
        /// <summary>Peso actual de las patas procedurales (1 = mandan el IK y los apoyos).</summary>
        public float LegsWeight => wLegs;
        public float Pitch => pitch;
        public bool Active => initialized;

        private Transform logic;          // padre: cuerpo lógico (CharacterController/motor)
        private float visualYaw, yawVel, rateSmoothed, prevLogicYaw;
        private float heightOffset, heightVel, pitch, pitchVel, bank, bankVel;
        private float bend, bendVel, bendTarget;
        private float wBend = 1f, wGait, wIdle = 1f, wTail = 1f, wLegs, wDeath;
        private float deathLift, deathLiftVel, tailPrevH, deathGround;
        private bool legsEngaged, limitReady;
        private float airborneClock;
        private Transform[] lowBones = new Transform[0];
        private float idleClock;
        private Vector3 prevLogicPos;
        private bool initialized;

        // Cola
        private Vector3[] p, q, prevTarget, target;
        private float[] restLen;
        private Vector3 prevAnchor;

        // Guardia contra acumulación (si el Animator no escribe un cuadro, se restaura la pose animada guardada).
        private Transform[] guarded;
        private Quaternion[] animatedLocal, writtenLocal;
        private Vector3 rootLocalPos; private Quaternion rootLocalRot;

        private int walkHash, runHash, idleHash, deathHash, hitHash;
        private static readonly RaycastHit[] Hits = new RaycastHit[12];

        private float LogicYaw => logic ? logic.eulerAngles.y : transform.eulerAngles.y;

        private void Awake()
        {
            if (!animator) animator = GetComponent<Animator>();
            logic = transform.parent;
            walkHash = Animator.StringToHash(walkState); runHash = Animator.StringToHash(runState);
            idleHash = Animator.StringToHash(idleState); deathHash = Animator.StringToHash(deathState); hitHash = Animator.StringToHash(hitState);
            rootLocalPos = transform.localPosition; rootLocalRot = transform.localRotation;
            if (gait) gait.Capture(animator); // muestrea la pose de reposo antes del primer cuadro del Animator
            var legBones = gait && gait.Ready ? gait.Bones() : new Transform[0];
            int n = spine.Length + tail.Length + legBones.Length; guarded = new Transform[n]; animatedLocal = new Quaternion[n]; writtenLocal = new Quaternion[n];
            for (int i = 0; i < spine.Length; i++) guarded[i] = spine[i];
            for (int i = 0; i < tail.Length; i++) guarded[spine.Length + i] = tail[i];
            for (int i = 0; i < legBones.Length; i++) guarded[spine.Length + tail.Length + i] = legBones[i];
            // cuerpo (cadera, columna, cuello, cabeza, hombros y muslos): la muerte lo apoya en el suelo; codos/rodillas y patas
            // se pliegan aparte (BeastLegGait.GroundForDeath)
            var low = new System.Collections.Generic.List<Transform>(spine); if (hips) low.Add(hips);
            for (int i = 0; i < legBones.Length; i += 3) low.Add(legBones[i]);
            lowBones = low.ToArray();
            int m = tail.Length; p = new Vector3[m]; q = new Vector3[m]; prevTarget = new Vector3[m]; target = new Vector3[m]; restLen = new float[m];
            for (int i = 0; i < guarded.Length; i++) if (guarded[i]) { animatedLocal[i] = writtenLocal[i] = guarded[i].localRotation; }
        }

        private void OnEnable() { initialized = false; }

        private void OnDisable()
        {
            // Devuelve el modelo a su sitio para no dejarlo torcido si se desactiva el componente.
            transform.localPosition = rootLocalPos; transform.localRotation = rootLocalRot;
        }

        /// <summary>Reinicia la raíz y la cola en la pose actual (tras teletransportar o activar).</summary>
        public void ResetMotion() { initialized = false; }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 15f);
            if (dt <= 0f || !logic) return;

            // 1) Guardia: si el Animator no ha escrito este cuadro, recuperar la pose animada (no acumular curvas).
            for (int i = 0; i < guarded.Length; i++)
            {
                var b = guarded[i]; if (!b) continue;
                var lr = b.localRotation;
                if (lr == writtenLocal[i]) b.localRotation = animatedLocal[i];
                animatedLocal[i] = b.localRotation;
            }

            if (!initialized || (logic.position - prevLogicPos).sqrMagnitude > teleportDistance * teleportDistance) Initialize();
            UpdateWeights(dt);

            // 2) Raíz visual: giro suavizado, altura suave, inclinación con la pendiente y ladeo en curva.
            float logicYaw = LogicYaw;
            float rate = Mathf.DeltaAngle(prevLogicYaw, logicYaw) / dt; prevLogicYaw = logicYaw;
            rateSmoothed = Mathf.Lerp(rateSmoothed, rate, 1f - Mathf.Exp(-dt / 0.08f));
            visualYaw = Mathf.SmoothDampAngle(visualYaw, logicYaw, ref yawVel, yawSmoothTime, Mathf.Infinity, dt);
            float lag = Mathf.DeltaAngle(visualYaw, logicYaw);
            // nunca más de maxYawLag de retraso, pero sin saltar: alcanza la banda a 900 °/s (un giro lógico instantáneo de 180° se ve girar)
            if (Mathf.Abs(lag) > maxYawLag) { visualYaw = Mathf.MoveTowardsAngle(visualYaw, logicYaw - Mathf.Sign(lag) * maxYawLag, 900f * dt); lag = Mathf.DeltaAngle(visualYaw, logicYaw); }

            Vector3 vel = (logic.position - prevLogicPos) / dt; prevLogicPos = logic.position;
            // en el aire (salto, caída, lanzamiento): el cuerpo lógico está separado del suelo (las rampas no cuentan)
            // (solo por la separación del suelo: subir un escalón da un pico de velocidad vertical en un cuadro y no es un salto)
            bool supported = Ground(logic.position + Vector3.up * 0.5f, out float gy);
            bool air = supported ? logic.position.y - gy > 0.35f : vel.y < -1f; // sin suelo bajo el cuerpo y cayendo: en el aire
            airborneClock = air ? 0.15f : Mathf.Max(0f, airborneClock - dt);
            float planar = new Vector2(vel.x, vel.z).magnitude;
            heightOffset = Mathf.SmoothDamp(heightOffset, 0f, ref heightVel, heightSmoothTime, Mathf.Infinity, dt);
            // solo escalones (saltos de altura en un cuadro): en rampas continuas el modelo va pegado al cuerpo lógico
            // (escalón = desnivel en un cuadro Y velocidad vertical imposible en una rampa; a 30 fps una rampa de 30° a 4 m/s sube
            // 7,7 cm por cuadro pero solo a 2,3 m/s)
            float dy = vel.y * dt; if (Mathf.Abs(dy) > 0.035f && Mathf.Abs(vel.y) > 6f && supported) heightOffset -= dy;
            heightOffset = Mathf.Clamp(heightOffset, -maxHeightLag, maxHeightLag);
            // (no anular por velocidad vertical: un escalón de 0,3 m en un cuadro a 120 fps «va» a 36 m/s y el cuerpo caería de golpe;
            // los saltos y caídas reales son graduales, no entran en el umbral por cuadro, y el retraso se vacía en ~0,07 s)
            deathLift = Mathf.SmoothDamp(deathLift, DeathLiftTarget(), ref deathLiftVel, 0.12f, Mathf.Infinity, dt);

            Quaternion yawRot = Quaternion.Euler(0f, visualYaw, 0f);
            pitch = Mathf.SmoothDamp(pitch, SlopePitch(yawRot), ref pitchVel, pitchSmoothTime, Mathf.Infinity, dt);
            float bankTarget = Mathf.Clamp(-rateSmoothed * Mathf.Deg2Rad * planar * bankPerTurn, -maxBank, maxBank) * wGait;
            bank = Mathf.SmoothDamp(bank, bankTarget, ref bankVel, 0.15f, Mathf.Infinity, dt);
            transform.SetPositionAndRotation(logic.TransformPoint(rootLocalPos) + Vector3.up * (heightOffset + deathLift),
                yawRot * Quaternion.Euler(pitch, 0f, bank) * rootLocalRot);

            // 3) Columna: curva hacia el giro (la cabeza adelanta) + ondulación con la zancada.
            float phase = GaitPhase(out float runBlend);
            bendTarget = Mathf.Clamp(lag * bendFromLag + rateSmoothed * bendFromRate, -maxBend, maxBend) * wBend;
            bend = Mathf.SmoothDamp(bend, bendTarget, ref bendVel, bendSmoothTime, Mathf.Infinity, dt);
            float sway = Mathf.Lerp(gaitYaw.x, gaitYaw.y, runBlend) * wGait;
            float flex = Mathf.Lerp(gaitPitch.x, gaitPitch.y, runBlend) * wGait;
            Vector3 up = transform.up, right = transform.right;
            float wsum = 0f; for (int i = 0; i < spineWeights.Length; i++) wsum += spineWeights[i];
            for (int i = 0; i < spine.Length; i++)
            {
                if (!spine[i]) continue;
                float w = i < spineWeights.Length && wsum > 0f ? spineWeights[i] / wsum : 1f / spine.Length;
                // la onda lateral sube por la columna con un pequeño desfase; la flexión vertical va en los huesos centrales
                float s = Mathf.Sin((phase - i * 0.06f) * Mathf.PI * 2f) * sway * w * 2f;
                float f = (i >= 1 && i <= 3) ? Mathf.Sin(phase * Mathf.PI * 4f) * flex / 3f : 0f;
                spine[i].rotation = Quaternion.AngleAxis(bend * w + s, up) * Quaternion.AngleAxis(f, right) * spine[i].rotation;
            }
            // límite de velocidad angular de la columna ANTES del IK: el pecho es padre de las patas delanteras y limitarlo
            // después movería los hombros y haría resbalar las patas apoyadas
            float maxStep = maxBoneSpeed * dt;
            LimitBones(0, spine.Length, maxStep);

            // 4) Patas: apoyos fijos y pasos con arco (los clips Walk/Run tienen las patas a saltos).
            if (gait && gait.Ready)
            {
                float cycle = 1f;
                if (animator && animator.runtimeAnimatorController)
                {
                    var st = animator.GetCurrentAnimatorStateInfo(0);
                    cycle = st.length / Mathf.Max(0.1f, animator.speed);
                }
                gait.Solve(dt, wLegs, legsEngaged, wGait, phase, runBlend, Mathf.Clamp(cycle, 0.2f, 3f), vel);
            }

            // 4b) Muerte: el torso descansa en el suelo; las patas que lo atravesarían se pliegan (los clips Death las hunden).
            if (gait && wDeath > 0.01f) gait.GroundForDeath(deathGround, wDeath);

            // 5) Cola con inercia.
            SimulateTail(dt, phase, runBlend);

            // 6) Límite de velocidad angular de cola y patas (quita los saltos de un fotograma de los clips) y guardar lo escrito.
            // (también las patas apoyadas: eximirlas quita algo de deslizamiento pero deja saltos al apoyar tras un vuelo limitado)
            LimitBones(spine.Length, guarded.Length, maxStep);
            limitReady = true;
        }

        /// <summary>Limita el giro local de guarded[from..to) respecto a lo escrito el cuadro anterior y lo guarda.</summary>
        private void LimitBones(int from, int to, float maxStep)
        {
            for (int i = from; i < to; i++)
            {
                var b = guarded[i]; if (!b) continue;
                if (limitReady) b.localRotation = Quaternion.RotateTowards(writtenLocal[i], b.localRotation, maxStep);
                writtenLocal[i] = b.localRotation;
            }
        }

        private void Initialize()
        {
            initialized = true; limitReady = false;
            prevLogicPos = logic.position; prevLogicYaw = visualYaw = LogicYaw; yawVel = rateSmoothed = 0f;
            heightOffset = heightVel = pitch = pitchVel = bank = bankVel = bend = bendVel = 0f;
            transform.localPosition = rootLocalPos; transform.localRotation = rootLocalRot;
            for (int i = 0; i < tail.Length; i++)
            {
                Vector3 t = TailPoint(i); p[i] = q[i] = prevTarget[i] = target[i] = t;
                restLen[i] = Vector3.Distance(tail[i].position, t);
            }
            if (tail.Length > 0) prevAnchor = tail[0].position;
            if (gait) gait.ResetPlants();
            deathLift = deathLiftVel = 0f;
        }

        /// <summary>Elevación necesaria durante la muerte para que el torso quede apoyado en el suelo (los clips Death se hunden).</summary>
        private float DeathLiftTarget()
        {
            if (wDeath < 0.01f || lowBones.Length == 0) return 0f;
            float ground = logic.position.y, min = float.MaxValue;
            if (Ground(logic.position + Vector3.up * 1.2f, out float g)) ground = g; // suelo real (también si murió en el aire)
            deathGround = ground;
            foreach (var b in lowBones) if (b) min = Mathf.Min(min, b.position.y - deathLift); // sin la elevación ya aplicada
            if (min == float.MaxValue) return 0f;
            return Mathf.Clamp(ground + deathClearance - min, 0f, 1.2f) * wDeath;
        }

        private void UpdateWeights(float dt)
        {
            float tb = 1f, tg = 0f, ti = 0f, tt = 1f, tl = 0f, td = 0f;
            if (animator && animator.isActiveAndEnabled && animator.runtimeAnimatorController)
            {
                var st = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
                int h = st.shortNameHash;
                if (h == walkHash || h == runHash) { tb = 1f; tg = 1f; tl = 1f; }
                else if (h == idleHash) { tb = 1f; ti = 1f; tl = 1f; }
                else if (h == deathHash) { tb = 0f; tt = 0.6f; td = 1f; }
                else if (h == hitHash) { tb = 0.2f; }
                else { tb = 0.35f; } // ataques, rugido, salto: manda la animación
            }
            float k = 1f - Mathf.Exp(-dt / weightBlendTime);
            wBend = Mathf.Lerp(wBend, tb, k); wGait = Mathf.Lerp(wGait, tg, k); wIdle = Mathf.Lerp(wIdle, ti, k); wTail = Mathf.Lerp(wTail, tt, k);
            if (airborneClock > 0f) tl = 0f;
            legsEngaged = tl > 0.5f;
            // patas: entrar y salir rápido (la mezcla larga con los clips, que tienen saltos de pose, hace resbalar las apoyadas);
            // el límite de velocidad angular de los huesos suaviza el cambio
            float kl = 1f - Mathf.Exp(-dt / 0.06f);
            wLegs = Mathf.Lerp(wLegs, tl, kl); wDeath = Mathf.Lerp(wDeath, td, k);
        }

        /// <summary>Fase 0–1 de la zancada (tiempo normalizado del estado de locomoción) y mezcla paso→carrera.</summary>
        private float GaitPhase(out float runBlend)
        {
            runBlend = 0f;
            if (!animator || !animator.isActiveAndEnabled || !animator.runtimeAnimatorController) return 0f;
            var cur = animator.GetCurrentAnimatorStateInfo(0);
            float ph = cur.normalizedTime - Mathf.Floor(cur.normalizedTime);
            if (cur.shortNameHash == runHash) runBlend = 1f;
            if (animator.IsInTransition(0))
            {
                var nx = animator.GetNextAnimatorStateInfo(0);
                float t = animator.GetAnimatorTransitionInfo(0).normalizedTime;
                if (nx.shortNameHash == runHash) runBlend = Mathf.Lerp(runBlend, 1f, t);
                else if (nx.shortNameHash == walkHash) runBlend = Mathf.Lerp(runBlend, 0f, t);
                if (t > 0.5f) ph = nx.normalizedTime - Mathf.Floor(nx.normalizedTime);
            }
            return ph;
        }

        private float SlopePitch(Quaternion yawRot)
        {
            Vector3 fwd = yawRot * Vector3.forward, origin = logic.position + Vector3.up * 1.2f;
            if (!Ground(origin + fwd * halfLength, out float hf) || !Ground(origin - fwd * halfLength, out float hb)) return 0f;
            float ang = Mathf.Atan2(hf - hb, halfLength * 2f) * Mathf.Rad2Deg;
            return Mathf.Clamp(-ang, -maxSlopePitch, maxSlopePitch); // pitch positivo = morro abajo
        }

        private bool Ground(Vector3 from, out float height)
        {
            height = 0f;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, Hits, 2.6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (!c || c.transform.IsChildOf(logic) || c is CharacterController || c.attachedRigidbody) continue;
                if (Hits[i].distance < best) { best = Hits[i].distance; height = Hits[i].point.y; }
            }
            return best < float.MaxValue;
        }

        /// <summary>Punto final del hueso i de la cola en la pose actual (hijo, o punta proyectada en el último).</summary>
        private Vector3 TailPoint(int i)
        {
            if (i < tail.Length - 1) return tail[i + 1].position;
            var last = tail[i];
            Vector3 dir = i > 0 ? (last.position - tail[i - 1].position) : last.up;
            float len = i > 0 ? Vector3.Distance(last.position, tail[i - 1].position) : 0.2f;
            // el eje del hueso (+Y local, rig de Blender) da la dirección de la punta; la longitud es la del tramo anterior
            Vector3 axis = last.rotation * Vector3.up;
            if (Vector3.Dot(axis, dir) < 0f) axis = -axis;
            return last.position + axis * len;
        }

        private void SimulateTail(float dt, float phase, float runBlend)
        {
            int m = tail.Length; if (m == 0 || !tail[0]) return;
            // Empuje de la base: vaivén con la zancada y balanceo lento en reposo (rotación sobre el eje vertical del cuerpo).
            idleClock += dt;
            float swing = Mathf.Sin((phase - 0.12f) * Mathf.PI * 2f) * Mathf.Lerp(tailGaitSwing.x, tailGaitSwing.y, runBlend) * wGait
                        + Mathf.Sin(idleClock * Mathf.PI * 2f / Mathf.Max(0.5f, tailIdleSway.y)) * tailIdleSway.x * wIdle;
            if (Mathf.Abs(swing) > 0.01f) tail[0].rotation = Quaternion.AngleAxis(swing, transform.up) * tail[0].rotation;

            // Objetivos animados de este cuadro.
            for (int i = 0; i < m; i++) target[i] = TailPoint(i);
            Vector3 anchor = tail[0].position;

            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 60f), 1, 4); float h = dt / steps, h60 = h * 60f;
            float vScale = tailPrevH > 0f ? Mathf.Clamp(h / tailPrevH, 0.5f, 2f) : 1f; tailPrevH = h; // el desplazamiento p−q era de otro paso
            float maxDev = 0f;
            for (int s = 1; s <= steps; s++)
            {
                float u = (float)s / steps;
                Vector3 a = Vector3.Lerp(prevAnchor, anchor, u), parent = a, parentT = a;
                for (int i = 0; i < m; i++)
                {
                    float f = m > 1 ? (float)i / (m - 1) : 0f;
                    Vector3 tg = Vector3.Lerp(prevTarget[i], target[i], u);
                    Vector3 v = (p[i] - q[i]) * (Mathf.Pow(1f - tailDrag, h60) * (s == 1 ? vScale : 1f));
                    q[i] = p[i];
                    Vector3 np = p[i] + v + Vector3.down * (tailGravity * h * h);
                    float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(Mathf.Lerp(tailStiffness.x, tailStiffness.y, f)), h60);
                    np = Vector3.Lerp(np, tg, k);
                    // longitud fija y desviación limitada respecto a la dirección animada del tramo
                    Vector3 dir = np - parent, want = tg - parentT;
                    if (dir.sqrMagnitude < 1e-8f) dir = want;
                    if (want.sqrMagnitude < 1e-8f) want = dir;
                    float lim = Mathf.Lerp(tailMaxAngle.x, tailMaxAngle.y, f);
                    float ang = Vector3.Angle(dir, want);
                    if (ang > lim) dir = Vector3.Slerp(want.normalized, dir.normalized, lim / ang);
                    if (s == steps && ang > maxDev) maxDev = Mathf.Min(ang, lim);
                    np = parent + dir.normalized * restLen[i];
                    // tendida (muerte): la cola no atraviesa el suelo
                    if (wDeath > 0.5f && np.y < deathGround + 0.05f) { np.y = deathGround + 0.05f; np = parent + (np - parent).normalized * restLen[i]; }
                    if (float.IsNaN(np.x) || float.IsNaN(np.y) || float.IsNaN(np.z)) { initialized = false; return; }
                    p[i] = np; parent = np; parentT = tg;
                }
            }
            prevAnchor = anchor;
            for (int i = 0; i < m; i++) prevTarget[i] = target[i];
            TailMaxDeviation = maxDev;

            // Aplicar: cada hueso apunta a su partícula (de la base a la punta), mezclado con el peso de la cola.
            for (int i = 0; i < m; i++)
            {
                var b = tail[i]; if (!b) continue;
                Vector3 cur = TailPoint(i) - b.position, want = p[i] - b.position;
                if (cur.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-8f) continue;
                var delta = Quaternion.FromToRotation(cur, want);
                b.rotation = Quaternion.Slerp(Quaternion.identity, delta, wTail) * b.rotation;
            }
        }
    }
}
