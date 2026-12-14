using UnityEngine;

namespace LegendsAscend.Enemies
{
    /// <summary>
    /// Patas procedurales de una bestia cuadrúpeda (05-12-2026). Los clips Walk/Run de las bestias del Cap. 1 tienen las patas
    /// «a saltos» (la pata queda fija muchos fotogramas y luego gira 100–170° y avanza 40–50 cm en UN fotograma; medido en Unity
    /// y por Codex en Blender), y además resbalan si la velocidad no coincide. Aquí cada pata:
    ///  - se APOYA en un punto fijo del suelo (no resbala nunca) y da el paso con un arco suave hasta donde estará el cuerpo
    ///    (predicción con la velocidad), siguiendo el orden de apoyos del clip (para ir a juego con el balanceo del cuerpo);
    ///  - en reposo o girando sobre sí misma, recoloca la pata solo cuando se aleja demasiado de su sitio (paso de ajuste);
    ///  - se resuelve con IK de dos huesos (Upper/Lower) desde la pose de referencia (Idle, fotograma 0), con la rodilla en el
    ///    mismo plano que en reposo (sin giros raros), y la pata (Foot) mantiene su orientación respecto al cuerpo.
    /// El resto del cuerpo (cadera, columna, cuello, cola) sigue viniendo del clip. Lo llama BeastProceduralMotion (orden fijo).
    /// Solo presentación: no toca la raíz lógica, colisiones ni daño. Valores provisionales.
    /// </summary>
    public sealed class BeastLegGait : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Leg
        {
            public string name;
            public Transform upper, lower, foot;
            [Tooltip("Fase (0–1) del apoyo a paso y a carrera (x). La duración del apoyo la calcula la marcha según la velocidad.")]
            public Vector2 walkContact, runContact;

            [System.NonSerialized] public Quaternion refUpper, refLower, refFoot, footInRoot, frameUpper, frameLower;
            [System.NonSerialized] public Vector3 restAnkle, kneeDir; // espacio de la raíz visual
            [System.NonSerialized] public float l1, l2, ankleHeight, restGap, hReach;
            [System.NonSerialized] public bool planted = true, forced, sawStance;
            [System.NonSerialized] public Vector3 plant, lift, ankle;
            [System.NonSerialized] public float swingU, forcedClock, stanceClock;
            [System.NonSerialized] public Quaternion animUpper, animLower, animFoot;
        }

        [SerializeField] private Leg[] legs = new Leg[0];
        [Tooltip("Clip de referencia de la pose de pie (fotograma 0).")]
        [SerializeField] private string referenceClip = "Idle";
        [Tooltip("Fracción del ciclo apoyada a paso y a carrera (máximo; se acorta si a esa velocidad la pata no llega).")]
        [SerializeField] private Vector2 duty = new Vector2(0.62f, 0.4f);
        [Tooltip("Recorrido máximo de la pata apoyada respecto al cuerpo (fracción de la pata, de delante a atrás).")]
        [SerializeField] private float stanceReach = 0.85f;
        [Tooltip("Separación lateral extra del apoyo respecto al hombro/cadera (m).")]
        [SerializeField] private float stanceWidth = 0.04f;
        [Tooltip("Altura del arco del paso (fracción de la longitud de la pata) a paso y a carrera.")]
        [SerializeField] private Vector2 stepHeight = new Vector2(0.16f, 0.22f);
        [Tooltip("Flexión de la pata al levantarla (°).")]
        [SerializeField] private float swingCurl = 35f;
        [Tooltip("Distancia (fracción de la pata) a la que una pata apoyada se recoloca sola (reposo/giros) o se adelanta (carrera).")]
        [SerializeField] private float adjustDistance = 0.32f;
        [SerializeField] private float overreachDistance = 0.75f;
        [Tooltip("Duración (s) de un paso de ajuste.")]
        [SerializeField] private float adjustStepSeconds = 0.2f;
        [SerializeField] private float groundProbe = 1.2f;
        [Tooltip("Cadera: hueso que se baja si las patas apoyadas no llegan al suelo (el clip Run sube mucho el cuerpo).")]
        [SerializeField] private Transform hips;
        [Tooltip("Bajada máxima de la cadera (fracción de la pata).")]
        [SerializeField] private float maxPelvisDrop = 0.3f;
        [Tooltip("Vuelo más rápido permitido de una pata (s).")]
        [SerializeField] private float minSwingSeconds = 0.12f;

        private Transform root;
        private bool ready;
        private float legLength = 1f;
        private float pelvisDrop, pelvisVel;
        private Vector3 hipsAnimated, hipsWritten; private bool hipsWrittenValid;
        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        public int LegCount => legs.Length;
        public bool Ready => ready;
        public int Steps { get; private set; }
        public float PelvisDrop => pelvisDrop;
        /// <summary>Objetivo del tobillo de la pata i este cuadro (QA).</summary>
        public Vector3 AnklePosition(int i) => legs[i].ankle;
        public bool IsPlanted(int i) => legs[i].planted;

        public Transform[] Bones()
        {
            var b = new Transform[legs.Length * 3];
            for (int i = 0; i < legs.Length; i++) { b[i * 3] = legs[i].upper; b[i * 3 + 1] = legs[i].lower; b[i * 3 + 2] = legs[i].foot; }
            return b;
        }

        /// <summary>Captura la pose de referencia muestreando el clip de reposo en el fotograma 0 (antes del primer cuadro del Animator).</summary>
        public void Capture(Animator animator)
        {
            root = transform; ready = false;
            if (!animator || !animator.runtimeAnimatorController || legs.Length == 0) return;
            AnimationClip clip = null;
            foreach (var c in animator.runtimeAnimatorController.animationClips) if (c && c.name == referenceClip) { clip = c; break; }
            if (!clip) return;
            clip.SampleAnimation(gameObject, 0f);
            float sum = 0f;
            foreach (var L in legs)
            {
                if (!L.upper || !L.lower || !L.foot) return;
                L.refUpper = L.upper.localRotation; L.refLower = L.lower.localRotation; L.refFoot = L.foot.localRotation;
                Vector3 A = L.upper.position, B = L.lower.position, C = L.foot.position;
                L.l1 = Vector3.Distance(A, B); L.l2 = Vector3.Distance(B, C);
                // apoyo neutro bajo el hombro/cadera (la pose del fotograma 0 tiene las patas adelantadas o abiertas)
                Vector3 a = root.InverseTransformPoint(A), c = root.InverseTransformPoint(C);
                L.ankleHeight = Mathf.Clamp(c.y, 0.02f, 0.5f);
                L.restAnkle = new Vector3(a.x + Mathf.Sign(a.x) * stanceWidth, L.ankleHeight, a.z + (L.name.StartsWith("F") ? 0.05f : -0.02f));
                // codo de las delanteras hacia atrás, rodilla de las traseras hacia delante (sin depender de una pose casi recta)
                bool front = L.name.StartsWith("F");
                L.kneeDir = (new Vector3(Mathf.Sign(a.x) * 0.12f, 0f, front ? -1f : 1f)).normalized;
                // altura del hombro/cadera sobre el tobillo en reposo y alcance horizontal con esa altura
                L.restGap = Mathf.Max(0.05f, a.y - L.ankleHeight);
                float reach = (Vector3.Distance(A, B) + Vector3.Distance(B, C)) * 0.97f;
                L.hReach = Mathf.Sqrt(Mathf.Max(0.0025f, reach * reach - L.restGap * L.restGap));
                L.footInRoot = Quaternion.Inverse(root.rotation) * L.foot.rotation;
                // Marco de cada hueso: eje del hueso (+Y local) y normal del plano sagital del cuerpo (derecha de la raíz) en su
                // espacio local. El IK construye la rotación con ambos ejes (sin FromToRotation, que salta cerca de 180°).
                L.frameUpper = Quaternion.Inverse(LocalFrame(Quaternion.Inverse(L.upper.rotation) * root.right));
                L.frameLower = Quaternion.Inverse(LocalFrame(Quaternion.Inverse(L.lower.rotation) * root.right));
                sum += L.l1 + L.l2;
            }
            legLength = sum / legs.Length;
            ready = true;
        }

        /// <summary>Restablece los apoyos en la posición animada actual (al activar, tras teletransporte o al volver de un ataque).</summary>
        public void ResetPlants()
        {
            if (!ready) return;
            foreach (var L in legs)
            {
                L.planted = true; L.forced = false; L.sawStance = false; L.stanceClock = 1f;
                L.plant = Grounded(L.foot.position, L);
                L.ankle = L.plant;
            }
        }

        /// <summary>
        /// Mueve las patas. weight = cuánto mandan las patas procedurales (1 en Idle/Walk/Run); locomotion = 0 reposo … 1 marcha;
        /// phase = fase de la zancada del clip; cycle = duración real (s) de un ciclo; velocity = velocidad del cuerpo.
        /// </summary>
        public void Solve(float dt, float weight, bool engaged, float locomotion, float phase, float runBlend, float cycle, Vector3 velocity)
        {
            if (!ready) return;
            // Sin control (ataque, golpe, salto, muerte): los apoyos siguen a la pose animada; así, al volver, no quedan anclas viejas.
            if (!engaged) FollowAnimated(dt);
            // guardia de la cadera (si el Animator no la escribió este cuadro, no acumular la bajada)
            if (hips)
            {
                if (hipsWrittenValid && hips.localPosition == hipsWritten) hips.localPosition = hipsAnimated;
                hipsAnimated = hips.localPosition;
            }
            if (weight <= 0.001f) { pelvisDrop = 0f; hipsWritten = hips ? hips.localPosition : Vector3.zero; hipsWrittenValid = hips; return; }
            bool run = runBlend > 0.5f;
            float stepH = Mathf.Lerp(stepHeight.x, stepHeight.y, runBlend) * legLength;
            foreach (var L in legs)
            {
                L.animUpper = L.upper.localRotation; L.animLower = L.lower.localRotation; L.animFoot = L.foot.localRotation;
                Vector3 rest = root.TransformPoint(L.restAnkle);
                Vector2 c = run ? L.runContact : L.walkContact;
                float down = Frac(c.x);
                // apoyo tan largo como permita el alcance de la pata a esta velocidad (a carrera el apoyo se acorta, como un animal real)
                float speedH = Horizontal(velocity).magnitude;
                float maxStance = speedH > 0.05f ? stanceReach * legLength / (speedH * Mathf.Max(0.05f, cycle)) : 1f;
                float stanceLen = Mathf.Clamp(Mathf.Min(run ? duty.y : duty.x, maxStance), 0.18f, 0.8f);
                float swingLen = 1f - stanceLen, up = Frac(down + stanceLen);
                bool inStance = Frac(phase - down) < stanceLen;
                L.stanceClock += dt;

                if (L.forced)
                {
                    L.forcedClock += dt; L.swingU = Mathf.Clamp01(L.forcedClock / adjustStepSeconds);
                    if (L.swingU >= 1f) Touchdown(L, Landing(L, rest, velocity, adjustStepSeconds * 0.5f));
                }
                else if (L.planted)
                {
                    float off = Horizontal(L.plant - rest).magnitude;
                    bool walking = locomotion > 0.5f;
                    // fuera de alcance desde el hombro/cadera: despega ya (si no, el tobillo resbalaría tras el cuerpo)
                    bool outOfReach = Horizontal(L.plant - L.upper.position).magnitude > L.hReach && L.stanceClock > 0.05f;
                    if (inStance) L.sawStance = true;
                    // despega al acabar SU apoyo (tras haber estado en la ventana de apoyo: sin pasos dobles si cambia la duración)
                    if (walking && ((L.sawStance && !inStance) || outOfReach) && L.stanceClock > 0.08f) { L.planted = false; L.sawStance = false; L.lift = L.ankle; L.swingU = 0f; Steps++; }
                    else if ((outOfReach || off > (walking ? overreachDistance : adjustDistance) * legLength) && L.stanceClock > 0.12f && !NeighbourSwinging(L))
                    { L.planted = false; L.forced = true; L.forcedClock = 0f; L.lift = L.ankle; L.swingU = 0f; Steps++; }
                }
                else
                {
                    // vuelo de la pata: progreso por la fase (o tiempo fijo si no hay marcha); avanza siempre y nunca más rápido
                    // que un vuelo completo en minSwingSeconds (al cambiar de tabla paso↔carrera no salta)
                    float target = locomotion > 0.5f ? (inStance ? 1f : Mathf.Clamp01(Frac(phase - up) / Mathf.Max(0.05f, swingLen))) : 1f;
                    float rate = locomotion > 0.5f ? 1f / minSwingSeconds : 1f / adjustStepSeconds;
                    L.swingU = Mathf.MoveTowards(L.swingU, Mathf.Max(L.swingU, target), dt * rate);
                    if (L.swingU >= 0.999f) Touchdown(L, Landing(L, rest, velocity, stanceLen * cycle * 0.5f));
                }

                if (L.planted) L.ankle = L.plant;
                else
                {
                    float swingTime = (L.forced ? adjustStepSeconds : swingLen * cycle);
                    Vector3 land = Landing(L, rest, velocity, (1f - L.swingU) * swingTime + (L.forced ? adjustStepSeconds * 0.5f : stanceLen * cycle * 0.5f));
                    float s = L.swingU * L.swingU * (3f - 2f * L.swingU);
                    L.ankle = Vector3.Lerp(L.lift, land, s) + root.up * (stepH * (L.forced ? 0.6f : 1f) * Mathf.Sin(L.swingU * Mathf.PI));
                    // el arco no atraviesa el suelo (inicio de rampa, escalón): como mínimo, a la altura del tobillo sobre el terreno
                    Vector3 floor = Grounded(L.ankle, L);
                    if (L.ankle.y < floor.y) L.ankle.y = floor.y;
                }
            }
            // Cadera: bajarla lo justo para que las patas apoyadas lleguen (sin esto, a carrera despegarían sin parar).
            float need = 0f;
            foreach (var L in legs)
                if (L.planted) need = Mathf.Max(need, Vector3.Distance(L.upper.position, L.ankle) - (L.l1 + L.l2) * 0.98f);
            need = Mathf.Clamp(need, 0f, maxPelvisDrop * legLength) * weight;
            pelvisDrop = Mathf.SmoothDamp(pelvisDrop, need, ref pelvisVel, need > pelvisDrop ? 0.04f : 0.12f, Mathf.Infinity, dt);
            if (hips && pelvisDrop > 1e-4f) hips.position -= root.up * pelvisDrop;
            if (hips) { hipsWritten = hips.localPosition; hipsWrittenValid = true; }
            foreach (var L in legs) SolveLeg(L, weight);
        }

        /// <summary>Sin control procedural: los apoyos se acercan con suavidad a la pose animada (sin saltos al soltar o volver).</summary>
        private void FollowAnimated(float dt)
        {
            float k = 1f - Mathf.Exp(-dt / 0.05f);
            foreach (var L in legs)
            {
                Vector3 target = Grounded(L.foot.position, L);
                L.plant = Vector3.Lerp(L.plant, target, k); L.ankle = L.plant;
                L.planted = true; L.forced = false; L.sawStance = false; L.stanceClock = 1f;
            }
        }

        private bool NeighbourSwinging(Leg leg)
        {
            // pasos de ajuste de uno en uno por par (delantero/trasero), como un animal real
            bool front = leg.name.StartsWith("F");
            foreach (var L in legs) if (L != leg && !L.planted && L.name.StartsWith("F") == front) return true;
            return false;
        }

        private void ResetPlantsSoft()
        {
            // sin peso: los apoyos siguen a la pose animada para empezar desde ahí cuando vuelva la marcha
            foreach (var L in legs) { L.planted = true; L.forced = false; L.sawStance = false; L.stanceClock = 1f; L.plant = Grounded(L.foot.position, L); L.ankle = L.plant; }
        }

        private void Touchdown(Leg L, Vector3 at) { L.plant = at; L.planted = true; L.forced = false; L.sawStance = false; L.stanceClock = 0f; L.swingU = 1f; }

        private Vector3 Landing(Leg L, Vector3 rest, Vector3 velocity, float ahead)
        {
            Vector3 v = Horizontal(velocity);
            Vector3 p = rest + v * Mathf.Clamp(ahead, 0f, 0.6f);
            // no más lejos de lo que alcanza la pata desde su sitio
            Vector3 d = Horizontal(p - rest); float max = overreachDistance * legLength * 0.9f;
            if (d.magnitude > max) p = rest + d.normalized * max + Vector3.up * (p.y - rest.y);
            p = Grounded(p, L);
            // y dentro del alcance real desde donde estará el hombro/cadera al apoyar
            Vector3 hip = L.upper.position + v * Mathf.Clamp(ahead, 0f, 0.6f);
            float maxH = L.hReach * 0.95f;
            Vector3 off = Horizontal(p - hip);
            if (off.magnitude > maxH) { Vector3 q = hip + off.normalized * maxH; p = Grounded(new Vector3(q.x, p.y, q.z), L); }
            return p;
        }

        private Vector3 Grounded(Vector3 p, Leg L)
        {
            Vector3 up = root.up;
            Vector3 from = new Vector3(p.x, root.position.y, p.z) + Vector3.up * groundProbe;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, Hits, groundProbe * 2.5f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; Vector3 hit = Vector3.zero;
            Transform logic = root.parent ? root.parent : root;
            for (int i = 0; i < n; i++)
            {
                var c = Hits[i].collider;
                if (!c || c.transform.IsChildOf(logic) || c is CharacterController || c.attachedRigidbody) continue;
                if (Hits[i].distance < best) { best = Hits[i].distance; hit = Hits[i].point; }
            }
            if (best == float.MaxValue) return new Vector3(p.x, root.position.y + L.ankleHeight, p.z);
            return hit + up * L.ankleHeight;
        }

        private void SolveLeg(Leg L, float weight)
        {
            L.foot.localRotation = L.refFoot;
            Vector3 A = L.upper.position;
            Vector3 toT = L.ankle - A; float dist = toT.magnitude;
            if (dist > 1e-4f)
            {
                float d = Mathf.Clamp(dist, Mathf.Abs(L.l1 - L.l2) + 1e-3f, L.l1 + L.l2 - 1e-3f);
                Vector3 dir = toT / dist;
                // polo en el plano sagital, perpendicular a la pata: continuo para cualquier dirección (sin proyecciones que
                // se inviertan); codo de las delanteras hacia atrás, rodilla de las traseras hacia delante
                Vector3 side = root.right;
                Vector3 pole = Vector3.Cross(dir, side) * (L.kneeDir.z >= 0f ? 1f : -1f);
                pole += side * (L.kneeDir.x * 0.5f); pole -= dir * Vector3.Dot(pole, dir);
                if (pole.sqrMagnitude < 1e-8f) pole = root.forward;
                pole.Normalize();
                float a = (L.l1 * L.l1 - L.l2 * L.l2 + d * d) / (2f * d);
                float h = Mathf.Sqrt(Mathf.Max(0f, L.l1 * L.l1 - a * a));
                Vector3 Bd = A + dir * a + pole * h, T = A + dir * d;
                // plano de la pata: contiene la dirección al objetivo y el polo; su normal se orienta como la derecha del cuerpo
                Vector3 n = Vector3.Cross(pole, dir);
                if (n.sqrMagnitude < 1e-6f) n = root.right;
                n.Normalize(); if (Vector3.Dot(n, root.right) < 0f) n = -n;
                L.upper.rotation = Frame(Bd - A, n) * L.frameUpper;
                L.lower.rotation = Frame(T - L.lower.position, n) * L.frameLower;
            }
            // pata: orientación de reposo respecto al cuerpo; se flexiona al levantarla
            var foot = root.rotation * L.footInRoot;
            if (!L.planted) foot = Quaternion.AngleAxis(Mathf.Sin(L.swingU * Mathf.PI) * swingCurl * (L.name.StartsWith("F") ? -1f : 1f), root.right) * foot;
            L.foot.rotation = foot;
            if (weight < 0.999f)
            {
                L.upper.localRotation = Quaternion.Slerp(L.animUpper, L.upper.localRotation, weight);
                L.lower.localRotation = Quaternion.Slerp(L.animLower, L.lower.localRotation, weight);
                L.foot.localRotation = Quaternion.Slerp(L.animFoot, L.foot.localRotation, weight);
            }
        }

        /// <summary>
        /// Muerte: pliega las patas cuyo pie quedaría bajo el suelo (el clip las clava en el terreno al caer de lado). Conserva el
        /// plano de flexión del clip (polo = rodilla animada) y gira los huesos lo mínimo (FromTo), sin tocar las patas que quedan
        /// por encima. weight = peso de la muerte.
        /// </summary>
        public void GroundForDeath(float groundY, float weight)
        {
            if (!ready || weight <= 0.001f) return;
            foreach (var L in legs)
            {
                float floor = groundY + L.ankleHeight;
                Vector3 A = L.upper.position, B = L.lower.position, C = L.foot.position;
                if (C.y >= floor && B.y >= groundY + 0.08f) continue;
                Vector3 T = new Vector3(C.x, Mathf.Max(C.y, floor), C.z);
                // objetivo alcanzable: si el hombro está tan bajo que no llega, se queda a la distancia mínima de pliegue
                Vector3 toT = T - A; float dist = toT.magnitude; if (dist < 1e-4f) continue;
                float d = Mathf.Clamp(dist, Mathf.Abs(L.l1 - L.l2) + 0.02f, L.l1 + L.l2 - 1e-3f);
                Vector3 dir = toT / dist;
                Vector3 pole = (B - A) - dir * Vector3.Dot(B - A, dir);
                float a = (L.l1 * L.l1 - L.l2 * L.l2 + d * d) / (2f * d), h = Mathf.Sqrt(Mathf.Max(0f, L.l1 * L.l1 - a * a));
                if (pole.sqrMagnitude < 1e-8f) pole = Vector3.up - dir * Vector3.Dot(Vector3.up, dir);
                pole.Normalize();
                Vector3 Bd = A + dir * a + pole * h;
                if (Bd.y < groundY + 0.08f) // rodilla bajo el suelo: doblarla hacia arriba
                {
                    Vector3 upPole = Vector3.up - dir * Vector3.Dot(Vector3.up, dir);
                    if (upPole.sqrMagnitude > 1e-6f) Bd = A + dir * a + upPole.normalized * h;
                }
                Vector3 Td = A + dir * d;
                var ru = Quaternion.FromToRotation(B - A, Bd - A);
                L.upper.rotation = Quaternion.Slerp(Quaternion.identity, ru, weight) * L.upper.rotation;
                Vector3 B2 = L.lower.position, C2 = L.foot.position;
                var rl = Quaternion.FromToRotation(C2 - B2, Td - B2);
                L.lower.rotation = Quaternion.Slerp(Quaternion.identity, rl, weight) * L.lower.rotation;
            }
        }

        /// <summary>Rotación cuyo +Y es <paramref name="axis"/> y cuyo +Z es <paramref name="normal"/> (ortogonalizada).</summary>
        private static Quaternion Frame(Vector3 axis, Vector3 normal)
        {
            axis.Normalize();
            Vector3 z = normal - axis * Vector3.Dot(normal, axis);
            if (z.sqrMagnitude < 1e-8f) z = Vector3.Cross(axis, Vector3.right);
            return Quaternion.LookRotation(z.normalized, axis);
        }

        /// <summary>Marco local: +Y del hueso y la normal dada (en espacio del hueso) como +Z.</summary>
        private static Quaternion LocalFrame(Vector3 normalLocal) => Frame(Vector3.up, normalLocal);

        private static float Frac(float x) => x - Mathf.Floor(x);
        private static Vector3 Horizontal(Vector3 v) { v.y = 0f; return v; }
    }
}
