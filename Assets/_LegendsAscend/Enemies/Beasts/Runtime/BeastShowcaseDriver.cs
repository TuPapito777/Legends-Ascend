using UnityEngine;

namespace LegendsAscend.Enemies
{
    /// <summary>
    /// SOLO PRUEBAS (Test_Bestias): mueve una bestia sin IA por un circuito de puntos con velocidades distintas para ver y medir
    /// la fluidez: reposo, paso, aceleración a carrera, giros cerrados, eslalon, rampa, frenada y una serie de acciones
    /// (ataques/rugido) al final de cada vuelta. Giro y aceleración limitados como el motor de ForestCreature (240 °/s, 12 m/s²).
    /// Sigue el suelo con un rayo; no usa física ni toca a otros objetos.
    /// </summary>
    public sealed class BeastShowcaseDriver : MonoBehaviour
    {
        [System.Serializable]
        public struct Waypoint
        {
            public Vector3 position;
            [Tooltip("Velocidad de crucero (m/s) hacia este punto.")]
            public float speed;
            [Tooltip("Espera (s) al llegar; si es mayor que 0 se para en el punto.")]
            public float wait;
            [Tooltip("Acción al llegar (estado del Animator), vacío = ninguna.")]
            public string action;
        }

        [SerializeField] private BeastEnemyVisual visual;
        [SerializeField] private Waypoint[] route = new Waypoint[0];
        [SerializeField] private float turnSpeed = 240f;
        [SerializeField] private float acceleration = 12f;
        [SerializeField] private float arriveRadius = 0.6f;
        [SerializeField] private float actionSeconds = 1.1f;

        private int index;
        private float speed, waitUntil;
        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        public int Index => index;
        public float Speed => speed;

        private void Update()
        {
            if (route == null || route.Length < 2) return;
            float dt = Time.deltaTime;
            if (Time.time < waitUntil) { speed = Mathf.MoveTowards(speed, 0f, acceleration * dt); Step(dt, Vector3.zero); return; }
            var wp = route[index];
            Vector3 to = wp.position - transform.position; to.y = 0f;
            if (to.magnitude < arriveRadius + speed * dt)
            {
                if (wp.wait > 0f) waitUntil = Time.time + wp.wait;
                if (!string.IsNullOrEmpty(wp.action) && visual) visual.PlayAction(wp.action, Mathf.Min(actionSeconds, Mathf.Max(0.2f, wp.wait)));
                index = (index + 1) % route.Length;
                return;
            }
            // Velocidad de crucero hacia el punto; si hay espera, frena a tiempo para pararse en él.
            float want = Mathf.Max(0.3f, wp.speed);
            if (wp.wait > 0f) want = Mathf.Min(want, Mathf.Sqrt(2f * acceleration * 0.6f * Mathf.Max(0f, to.magnitude - arriveRadius)) + 0.2f);
            speed = Mathf.MoveTowards(speed, want, acceleration * dt);
            var desired = Quaternion.LookRotation(to.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, turnSpeed * dt);
            Step(dt, transform.forward * speed);
        }

        private void Step(float dt, Vector3 velocity)
        {
            Vector3 p = transform.position + velocity * dt;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 1.5f, Vector3.down, Hits, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; float y = p.y;
            for (int i = 0; i < n; i++)
            {
                if (Hits[i].collider.transform.IsChildOf(transform)) continue;
                if (Hits[i].distance < best) { best = Hits[i].distance; y = Hits[i].point.y; }
            }
            // escalones: el cuerpo lógico salta de altura como un CharacterController (el visual lo suaviza)
            p.y = best < float.MaxValue ? y : p.y;
            transform.position = p;
        }
    }
}
