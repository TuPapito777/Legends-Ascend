using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Presentation.SwordCombo
{
    /// <summary>
    /// 03-12-2026 (petición del usuario, referencia «Referencias_Videos/basicos.mp4»): capa de pose SOLO visual sobre los
    /// clips del combo básico. Guardia baja y ancha con la cadera hundida, torso volcado hacia el golpe y pies clavados
    /// con IK de dos huesos, con el mismo reloj del combo (AttackTime). No cambia clips, ImpactTimes, RecoveryStart,
    /// NaturalEnd, daño, colisiones, avance ni la cápsula: solo huesos después del Animator. No actúa durante la C
    /// (modo externo). Valores provisionales, editables en el Inspector.
    /// </summary>
    [DefaultExecutionOrder(250)]   // después del Animator y antes de la alineación de la espada del combo (260)
    public sealed class SwordComboPoseShaper : MonoBehaviour
    {
        [Serializable]
        public sealed class Key
        {
            [Tooltip("Tiempo del clip (s), el mismo reloj que AttackTime.")] public float Time;
            [Tooltip("Hundimiento de la cadera (m).")] public float Drop;
            [Tooltip("Inclinación del torso hacia delante (grados).")] public float Lean;
            public Key(float time, float drop, float lean) { Time = time; Drop = drop; Lean = lean; }
        }

        public SwordComboAttack Combo;
        [Range(0f, 2f)] public float Strength = 1f;
        [Tooltip("Suavizado (s) de la pose: une los golpes encadenados sin saltos.")]
        [Min(0.005f)] public float SmoothTime = 0.055f;
        [Tooltip("Extensión mínima de la pierna (fracción del largo) al hundir la cadera.")]
        [Range(0.3f, 0.95f)] public float MinLegExtension = 0.66f;
        [Tooltip("Altura mínima de cada rodilla sobre el suelo (fracción del largo de la espinilla): sin quedar arrodillado.")]
        [Range(0f, 1.2f)] public float MinKneeHeight = 0.8f;
        [Tooltip("Parte de la inclinación que la cabeza devuelve para mantener la mirada en el objetivo.")]
        [Range(0f, 1f)] public float HeadCounter = 0.6f;
        [Tooltip("Retroceso de la cadera (fracción del hundimiento, a 30° de inclinación) para equilibrar el torso.")]
        [Range(0f, 1f)] public float HipsBack = 0.35f;
        [Tooltip("Pie apoyado: se aplana como en reposo (sin puntillas ni pie torcido). 0 = rotación del clip.")]
        [Range(0f, 1f)] public float FootFlatten = 1f;
        [Tooltip("Pie apoyado: el tobillo baja a su altura de reposo (talón en el suelo) si la pierna llega.")]
        [Range(0f, 1f)] public float HeelPlant = 1f;
        [Tooltip("Altura del tobillo sobre su reposo (m) a partir de la cual el pie se considera en el aire y no se toca.")]
        [Min(0.01f)] public float AirborneFootHeight = 0.12f;

        // Golpe 1: diagonal descendente con zancada. Golpe 2: revés horizontal desde la guardia baja.
        // Golpe 3: carga alta, corte, remate horizontal y subida lenta a la guardia (como 1,0–1,3 s del vídeo).
        public Key[] Hit1 =
        {
            new Key(0f, .06f, 7f), new Key(.17f, .09f, 15f), new Key(.26f, .13f, 22f),
            new Key(.32f, .19f, 30f), new Key(.40f, .18f, 25f), new Key(.433f, .17f, 23f),
        };
        public Key[] Hit2 =
        {
            new Key(0f, .17f, 23f), new Key(.12f, .13f, 15f), new Key(.20f, .16f, 23f),
            new Key(.25f, .18f, 29f), new Key(.33f, .16f, 24f), new Key(.40f, .15f, 21f),
        };
        public Key[] Hit3 =
        {
            new Key(0f, .15f, 21f), new Key(.14f, .10f, 11f), new Key(.27f, .10f, 12f),
            new Key(.34f, .22f, 32f), new Key(.46f, .21f, 26f), new Key(.57f, .19f, 20f),
            new Key(.65f, .21f, 28f), new Key(.78f, .11f, 13f), new Key(1f, .02f, 3f),
        };

        Transform hips, spine, chest, upperChest, head;
        readonly Transform[] upper = new Transform[2], lower = new Transform[2], foot = new Transform[2];
        float drop, lean, dropVel, leanVel;
        // restaurar lo escrito si el Animator no lo reescribe (mismo patrón que LocomotionVisualPolish)
        Transform[] written = Array.Empty<Transform>();
        Quaternion[] beforeRot = Array.Empty<Quaternion>(), afterRot = Array.Empty<Quaternion>();
        Vector3 hipsBefore, hipsAfter; bool posed;
        // reposo de cada pie medido en el propio personaje (quieto en el suelo): orientación plana y altura del tobillo
        readonly Vector3[] restUpLocal = new Vector3[2];
        readonly float[] restAnkle = { 0.08f, 0.08f };
        bool restMeasured;

        public float AppliedDrop { get; private set; }
        public float AppliedLean { get; private set; }

        void Awake() { Bind(); }

        /// <summary>Busca los huesos del rig del protagonista. Devuelve false si falta alguno (la capa no hace nada).</summary>
        public bool Bind()
        {
            if (!Combo) Combo = GetComponent<SwordComboAttack>();
            Transform root = Combo && Combo.Animator ? Combo.Animator.transform : transform;
            hips = Find(root, "Hips"); spine = Find(root, "Spine"); chest = Find(root, "Chest");
            upperChest = Find(root, "UpperChest"); head = Find(root, "Head");
            string[] side = { "Left_", "Right_" };
            for (int i = 0; i < 2; i++)
            {
                upper[i] = Find(root, side[i] + "UpperLeg"); lower[i] = Find(root, side[i] + "LowerLeg"); foot[i] = Find(root, side[i] + "Foot");
            }
            bool ok = hips && spine && chest && upperChest && head && upper[0] && lower[0] && foot[0] && upper[1] && lower[1] && foot[1];
            if (!ok) { enabled = false; return false; }
            written = new[] { hips, spine, chest, upperChest, head, upper[0], lower[0], foot[0], upper[1], lower[1], foot[1] };
            beforeRot = new Quaternion[written.Length]; afterRot = new Quaternion[written.Length];
            MeasureRest(1f);
            return true;
        }

        void Update()
        {
            if (!posed) return;
            posed = false;
            if (hips.localPosition == hipsAfter) hips.localPosition = hipsBefore;
            for (int i = 0; i < written.Length; i++) if (written[i].localRotation == afterRot[i]) written[i].localRotation = beforeRot[i];
        }

        void LateUpdate()
        {
            bool active = Combo && Combo.IsAttacking && !Combo.IsExternal;
            if (!active)
            {
                drop = lean = dropVel = leanVel = 0f; AppliedDrop = AppliedLean = 0f;
                var body = Combo ? Combo.Body : null;
                if (body && body.isGrounded && body.velocity.sqrMagnitude < 0.04f) MeasureRest(0.1f);   // quieto en el suelo
                return;
            }
            Shape(Combo.CurrentAttack, Combo.AttackTime, Combo.OutputWeight * Strength, Time.deltaTime);
        }

        /// <summary>
        /// Aplica la pose del golpe <paramref name="attack"/> (1..3) en el tiempo de clip <paramref name="clipTime"/>
        /// sobre la pose ya evaluada. Público para pruebas de render fuera de Play Mode.
        /// </summary>
        public void Shape(int attack, float clipTime, float weight, float dt)
        {
            if (!hips || weight <= 0f || attack < 1 || attack > 3) return;
            Sample(attack == 1 ? Hit1 : attack == 2 ? Hit2 : Hit3, clipTime, out float wantDrop, out float wantLean);
            float smooth = Mathf.Max(0.005f, SmoothTime), step = Mathf.Max(dt, 1e-4f);
            // el límite de rodilla entra ANTES del suavizado: sin saltos cuando el clip alza una pierna de golpe
            float limit = Mathf.Min(Mathf.Min(MaxDrop(0, foot[0].position), MaxDrop(1, foot[1].position)),
                                    Mathf.Min(KneeRoom(0), KneeRoom(1)));
            drop = Mathf.SmoothDamp(drop, Mathf.Min(wantDrop, limit), ref dropVel, smooth, Mathf.Infinity, step);
            // tope firme tras el suavizado: el límite sigue al clip (continuo), así que no produce saltos
            if (drop > limit) { drop = limit; dropVel = Mathf.Min(dropVel, 0f); }
            lean = Mathf.SmoothDamp(lean, wantLean, ref leanVel, smooth, Mathf.Infinity, step);

            for (int i = 0; i < written.Length; i++) beforeRot[i] = written[i].localRotation;
            hipsBefore = hips.localPosition;

            Vector3 up = Vector3.up;
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, up).normalized;
            Vector3 right = Vector3.Cross(up, fwd);
            Vector3 footPos0 = foot[0].position, footPos1 = foot[1].position;
            Quaternion footRot0 = foot[0].rotation, footRot1 = foot[1].rotation;

            float l = lean * weight;
            Vector3 back = -fwd * (HipsBack * Mathf.Clamp01(Mathf.Abs(l) / 30f));
            float d = drop * weight;
            hips.position += -up * d + back * d;

            // torso volcado hacia el golpe, repartido en la columna; la cabeza devuelve parte para mirar al objetivo
            Rotate(spine, right, l * 0.4f); Rotate(chest, right, l * 0.3f); Rotate(upperChest, right, l * 0.3f);
            Rotate(head, right, -l * HeadCounter);

            float k = Mathf.Clamp01(weight);
            PlantFoot(0, footPos0, footRot0, k, fwd);
            PlantFoot(1, footPos1, footRot1, k, fwd);

            AppliedDrop = d; AppliedLean = l;
            for (int i = 0; i < written.Length; i++) afterRot[i] = written[i].localRotation;
            hipsAfter = hips.localPosition; posed = true;
        }

        // Mayor hundimiento con el que la pierna conserva MinLegExtension de su largo hasta el pie animado.
        float MaxDrop(int i, Vector3 footPos)
        {
            float l1 = Vector3.Distance(upper[i].position, lower[i].position), l2 = Vector3.Distance(lower[i].position, foot[i].position);
            float m = MinLegExtension * (l1 + l2);
            Vector3 v = footPos - upper[i].position;      // tras bajar la cadera: v + up*drop
            float b = Vector3.Dot(v, Vector3.up), c = v.sqrMagnitude - m * m;
            if (c <= 0f) return 0f;
            float disc = b * b - c;
            if (disc <= 0f) return float.PositiveInfinity;   // nunca llega al mínimo
            return Mathf.Max(0f, -b - Mathf.Sqrt(disc));
        }

        // Mide la orientación «plana» de cada pie y la altura del tobillo respecto a la raíz (blend = 1: valor directo).
        // Cuánto puede bajar la cadera sin que la rodilla quede por debajo de MinKneeHeight. Medido en Play: con la pierna
        // de atrás estirada la rodilla baja hasta ~1,4 veces lo que baja la cadera, de ahí el divisor.
        float KneeRoom(int i)
        {
            float shin = Vector3.Distance(lower[i].position, foot[i].position);
            return Mathf.Max(0f, lower[i].position.y - transform.position.y - MinKneeHeight * shin) / 1.4f;
        }

        void MeasureRest(float blend)
        {
            for (int i = 0; i < 2; i++)
            {
                Vector3 upLocal = Quaternion.Inverse(foot[i].rotation) * Vector3.up;
                float ankle = Mathf.Clamp(foot[i].position.y - transform.position.y, 0.02f, 0.2f);
                if (!restMeasured || blend >= 1f) { restUpLocal[i] = upLocal; restAnkle[i] = ankle; }
                else { restUpLocal[i] = Vector3.Lerp(restUpLocal[i], upLocal, blend).normalized; restAnkle[i] = Mathf.Lerp(restAnkle[i], ankle, blend); }
            }
            restMeasured = true;
        }

        // Pie apoyado (cerca de su altura de reposo): talón al suelo y planta plana como en reposo, conservando hacia
        // dónde apunta. En el aire (saltitos del clip) se deja la pose animada. Siempre con la IK de la pierna.
        void PlantFoot(int i, Vector3 animPos, Quaternion animRot, float k, Vector3 fwd)
        {
            float ground = transform.position.y, h = animPos.y - ground;
            float near = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(restAnkle[i] + 0.03f, restAnkle[i] + AirborneFootHeight, h));
            float plant = near * k;
            Vector3 target = animPos;
            if (h > restAnkle[i]) target.y = Mathf.Lerp(animPos.y, ground + restAnkle[i], plant * HeelPlant);
            // si la pierna no llega al talón plantado (zancada muy abierta), el pie se queda donde lo puso el clip y
            // apenas se aplana: el talón levantado del pie de atrás es natural y forzarlo plano lo tuerce
            float reach = Vector3.Distance(upper[i].position, lower[i].position) + Vector3.Distance(lower[i].position, foot[i].position);
            float flatten = plant * FootFlatten;
            if (Vector3.Distance(upper[i].position, target) > reach * 0.985f) { target = animPos; flatten *= 0.3f; }
            Quaternion flat = Quaternion.FromToRotation(animRot * restUpLocal[i], Vector3.up) * animRot;
            Quaternion rot = Quaternion.Slerp(animRot, flat, flatten);
            SolveLeg(i, target, rot, fwd);
        }

        // IK analítica de dos huesos: el pie llega al objetivo con la rotación dada; la rodilla conserva su plano.
        void SolveLeg(int i, Vector3 target, Quaternion footRot, Vector3 fwd)
        {
            Transform a = upper[i], b = lower[i], c = foot[i];
            Vector3 A = a.position, B = b.position, C = c.position;
            float l1 = Vector3.Distance(A, B), l2 = Vector3.Distance(B, C);
            Vector3 toT = target - A; float dist = Mathf.Clamp(toT.magnitude, 1e-4f, l1 + l2 - 1e-4f);
            Vector3 dir = toT.normalized;
            Vector3 pole = Vector3.ProjectOnPlane(B - A, dir);
            if (pole.sqrMagnitude < 1e-8f) pole = Vector3.ProjectOnPlane(fwd, dir);
            pole.Normalize();
            float cosA = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
            Vector3 knee = A + dir * (l1 * cosA) + pole * (l1 * Mathf.Sqrt(1f - cosA * cosA));
            a.rotation = Quaternion.FromToRotation(B - A, knee - A) * a.rotation;
            B = b.position; C = c.position;
            b.rotation = Quaternion.FromToRotation(C - B, target - B) * b.rotation;
            c.rotation = footRot;
        }

        static void Sample(Key[] keys, float t, out float dropOut, out float leanOut)
        {
            dropOut = leanOut = 0f;
            if (keys == null || keys.Length == 0) return;
            if (t <= keys[0].Time) { dropOut = keys[0].Drop; leanOut = keys[0].Lean; return; }
            for (int k = 1; k < keys.Length; k++)
            {
                if (t > keys[k].Time) continue;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(keys[k - 1].Time, keys[k].Time, t));
                dropOut = Mathf.Lerp(keys[k - 1].Drop, keys[k].Drop, u); leanOut = Mathf.Lerp(keys[k - 1].Lean, keys[k].Lean, u);
                return;
            }
            var last = keys[keys.Length - 1]; dropOut = last.Drop; leanOut = last.Lean;
        }

        static void Rotate(Transform bone, Vector3 axis, float degrees) { bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation; }

        static Transform Find(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform ch in t) { var r = Find(ch, n); if (r) return r; }
            return null;
        }
    }

    /// <summary>Añade la capa de pose a cada combo de espada de las escenas cargadas (sin modificar escenas ni el combo).</summary>
    static class SwordComboPoseShaperBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded;
            AddMissing();
        }
        static void OnLoaded(Scene s, LoadSceneMode m) { AddMissing(); }
        static void AddMissing()
        {
            foreach (var combo in UnityEngine.Object.FindObjectsByType<SwordComboAttack>(FindObjectsInactive.Include))
                if (!combo.GetComponent<SwordComboPoseShaper>()) combo.gameObject.AddComponent<SwordComboPoseShaper>().Combo = combo;
        }
    }
}
