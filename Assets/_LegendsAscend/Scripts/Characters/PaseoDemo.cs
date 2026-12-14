using UnityEngine;

namespace LegendsAscend.Characters
{
    /// <summary>
    /// Escena de prueba (11-12-2026): pasea a un personaje por un circuito alternando una vuelta caminando y una corriendo,
    /// para revisar animaciones y el rebote del busto. Solo para revisión; no es IA ni NPC de juego.
    /// Mueve el transform (sin física) y ajusta la velocidad del clip a la zancada medida para que los pies no patinen.
    /// </summary>
    public sealed class PaseoDemo : MonoBehaviour
    {
        public Animator Animator;
        [Tooltip("Metros por segundo, por metro de altura, a los que el clip va a 1× (zancada medida por Codex).")]
        public float WalkStride = .96f, RunStride = 3.58f;
        [Tooltip("Velocidad real (m/s) caminando y corriendo; el clip se acelera o frena para cuadrar.")]
        public float WalkSpeed = 1.6f, RunSpeed = 5.5f;
        public float Radius = 4f;
        [Tooltip("Vueltas caminando antes de pasar a correr (y al revés).")]
        public int LapsPerMode = 1;

        Vector3 center; float angle; int laps; bool running; float lastAngle;

        void Start()
        {
            center = transform.position - transform.right * Radius;
            Play();
        }

        void Play()
        {
            if (!Animator) return;
            Animator.CrossFadeInFixedTime(running ? "Run" : "Walk", .2f);
        }

        void Update()
        {
            float height = Mathf.Max(.1f, transform.lossyScale.y);
            float speed = running ? RunSpeed : WalkSpeed;
            angle += speed / Radius * Time.deltaTime;
            if (angle - lastAngle >= Mathf.PI * 2f)
            {
                lastAngle = angle;
                if (++laps >= LapsPerMode) { laps = 0; running = !running; Play(); }
            }
            Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            transform.position = center + dir * Radius;
            transform.rotation = Quaternion.LookRotation(new Vector3(-dir.z, 0f, dir.x));
            if (Animator) Animator.speed = speed / ((running ? RunStride : WalkStride) * height);
        }
    }
}
