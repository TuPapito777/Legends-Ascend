using UnityEngine;

namespace LegendsAscend.Player
{
    [DisallowMultipleComponent]
    public sealed class JumpController : MonoBehaviour
    {
        [SerializeField] private Vector3 jumpHeights = new Vector3(1.8f, 1.6f, 1.4f);
        [SerializeField, Min(0.01f)] private float stableLandingTime = 0.08f;
        private float groundedTime;
        public const int MaxJumps = 2;
        public int JumpsUsed { get; private set; }
        public bool StableGrounded => groundedTime >= stableLandingTime;

        public void ObserveGround(bool grounded, float verticalVelocity, float deltaTime)
        {
            groundedTime = grounded && verticalVelocity <= 0 ? groundedTime + deltaTime : 0f;
            if (StableGrounded) JumpsUsed = 0;
        }

        public bool TryJump(float gravity, out float velocity)
        {
            velocity = 0;
            if (JumpsUsed >= MaxJumps) return false;   // decisión del usuario 04-12-2026: máximo 2 saltos (antes 3)
            float height = JumpsUsed == 0 ? jumpHeights.x : jumpHeights.y;   // jumpHeights.z ya no se usa (no hay tercer salto)
            velocity = Mathf.Sqrt(2f * Mathf.Max(0.01f, height) * Mathf.Abs(gravity));
            JumpsUsed++;
            groundedTime = 0;
            return true;
        }
    }
}
