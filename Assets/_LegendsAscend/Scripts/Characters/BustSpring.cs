using UnityEngine;

namespace LegendsAscend.Characters
{
    /// <summary>
    /// Rebote procedural del busto (11-12-2026, petición del usuario: "cuando corran que vaya arriba y abajo de forma natural").
    /// Muelle amortiguado por hueso (Left_Breast / Right_Breast, hijos de UpperChest). Los clips no animan estos huesos: se lee
    /// la aceleración del pecho en el mundo y el muelle responde con inercia (al bajar el torso, el busto se retrasa y rebota).
    /// Solo presentación: corre en LateUpdate después del Animator y no toca física, movimiento ni combate.
    /// Valores provisionales, ajustables en el Inspector.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class BustSpring : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Bone
        {
            public Transform Transform;
            [System.NonSerialized] public Quaternion RestLocal;
            [System.NonSerialized] public Vector3 RestPos;
            [System.NonSerialized] public Vector3 Offset, Velocity;   // desplazamiento del muelle en espacio del padre (metros)
        }

        public Bone[] Bones = new Bone[0];
        [Tooltip("Rigidez del muelle (1/s²). Más alto = rebote más corto y rápido.")]
        [Min(1f)] public float Stiffness = 160f;
        [Tooltip("Amortiguación (1/s). Más bajo = rebota más veces.")]
        [Min(0f)] public float Damping = 9f;
        [Tooltip("Cuánto empuja la aceleración del pecho al muelle (1 = inercia física).")]
        [Min(0f)] public float Inertia = .6f;
        [Tooltip("Desplazamiento máximo en metros de mundo, antes de la escala del personaje.")]
        [Min(0f)] public float MaxOffset = .02f;
        [Tooltip("Grados de giro por cada centímetro de desplazamiento vertical (el busto pivota en su base).")]
        public float DegreesPerCm = 4.5f;
        [Tooltip("Peso del movimiento vertical frente al horizontal (el rebote natural es sobre todo arriba/abajo).")]
        [Range(0f, 1f)] public float Horizontal = .35f;
        [Tooltip("Fracción vertical del desplazamiento que acompaña al giro. Cero conserva la pose original.")]
        [Range(0f, 1f)] public float VerticalResponse;

        Vector3 lastPos, lastVel;
        bool primed;

        void OnEnable()
        {
            foreach (var b in Bones)
            {
                if (b == null || !b.Transform) continue;
                b.RestLocal = b.Transform.localRotation; b.RestPos = b.Transform.localPosition;
                b.Offset = b.Velocity = Vector3.zero;
            }
            primed = false;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || Bones.Length == 0 || !Bones[0].Transform) return;
            Transform chest = Bones[0].Transform.parent;
            if (!chest) return;
            // escala del mundo del pecho: el modelo mide 1 m en el FBX y el Armature va ×100, así que trabajamos en metros de mundo
            float worldScale = Mathf.Max(1e-4f, transform.lossyScale.y);
            Vector3 pos = chest.position;
            if (!primed || dt > .1f || (pos - lastPos).sqrMagnitude > worldScale * worldScale)
            {
                lastPos = pos; lastVel = Vector3.zero; primed = true;
                foreach (var b in Bones)
                    if (b != null && b.Transform)
                    {
                        b.Offset = b.Velocity = Vector3.zero;
                        b.Transform.localPosition = b.RestPos;
                        b.Transform.localRotation = b.RestLocal;
                    }
                return;
            }
            Vector3 vel = (pos - lastPos) / dt;
            Vector3 acc = (vel - lastVel) / dt;
            lastPos = pos; lastVel = vel;
            // limitar picos (teletransportes, primera vuelta tras reactivar)
            acc = Vector3.ClampMagnitude(acc, 120f * worldScale);
            Vector3 accLocal = chest.InverseTransformDirection(acc) / worldScale;   // m/s² en el espacio del pecho, por metro de altura
            accLocal = new Vector3(accLocal.x * Horizontal, accLocal.y, accLocal.z * Horizontal);

            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / (1f / 120f)), 1, 8);
            float h = dt / steps;
            foreach (var b in Bones)
            {
                if (b == null || !b.Transform) continue;
                for (int i = 0; i < steps; i++)
                {
                    // x'' = -k x - c x' - a   (la inercia empuja en sentido contrario a la aceleración del pecho)
                    Vector3 a = -Stiffness * b.Offset - Damping * b.Velocity - accLocal * Inertia;
                    b.Velocity += a * h;
                    b.Offset += b.Velocity * h;
                }
                if (b.Offset.sqrMagnitude > MaxOffset * MaxOffset)
                {
                    Vector3 normal = b.Offset.normalized;
                    b.Velocity -= normal * Mathf.Max(0f, Vector3.Dot(b.Velocity, normal));
                    b.Offset = normal * MaxOffset;
                }
                // giro alrededor del eje lateral del pecho: arriba/abajo; un poco de balanceo lateral
                float pitch = -b.Offset.y * 100f * DegreesPerCm;
                float roll = b.Offset.x * 100f * DegreesPerCm * .5f;
                Quaternion delta = Quaternion.AngleAxis(pitch, Vector3.right) * Quaternion.AngleAxis(roll, Vector3.forward);
                b.Transform.localRotation = b.RestLocal * delta;
                b.Transform.localPosition = b.RestPos + Vector3.up *
                    (b.Offset.y * VerticalResponse * worldScale / Mathf.Max(.0001f, chest.lossyScale.y));
            }
        }
    }
}
