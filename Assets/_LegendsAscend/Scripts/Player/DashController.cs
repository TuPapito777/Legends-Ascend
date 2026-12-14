using UnityEngine;

namespace LegendsAscend.Player
{
    [DisallowMultipleComponent]
    public sealed class DashController : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float distance = 7f;
        [SerializeField, Min(0.01f)] private float dashDuration = 0.22f;
        [Tooltip("Minimum time between dash starts; cancelled dashes also retain cooldown.")]
        [SerializeField, Min(0.01f)] private float cooldown = 0.65f;
        [Tooltip("Higher values give a more explosive start. Velocity smoothly reaches zero.")]
        [SerializeField, Range(1f, 4f)] private float decelerationPower = 2f;
        private float elapsed, cooldownRemaining;
        private float activeDistance, activeDuration, activePower;
        private Vector3 direction;
        public bool IsDashing { get; private set; }
        public float CooldownRemaining => cooldownRemaining;
        public Vector3 Direction => direction;

        public void Tick(float deltaTime)
        {
            cooldownRemaining = Mathf.Max(0, cooldownRemaining - Mathf.Max(0, deltaTime));
        }

        public bool TryStart(Vector3 movementDirection, Vector3 facingDirection)
        {
            if (IsDashing || cooldownRemaining > 0) return false;
            Vector3 horizontal = Vector3.ProjectOnPlane(movementDirection, Vector3.up);
            if (horizontal.sqrMagnitude < 0.001f)
                horizontal = Vector3.ProjectOnPlane(facingDirection, Vector3.up);
            if (horizontal.sqrMagnitude < 0.001f) return false;
            // Snapshot direction and profile: input/camera/Inspector changes cannot bend this dash.
            direction = horizontal.normalized;
            activeDistance = Mathf.Max(0.1f, distance);
            activeDuration = Mathf.Max(0.01f, dashDuration);
            activePower = Mathf.Clamp(decelerationPower, 1f, 4f);
            elapsed = 0;
            cooldownRemaining = Mathf.Max(0.01f, cooldown);
            IsDashing = true;
            return true;
        }

        // Integrate the ease-out velocity exactly over this frame, including its final partial frame.
        // Cumulative distance = D * (1 - (1 - t/T)^(power+1)); speed starts high and ends at zero.
        public Vector3 Displacement(float deltaTime)
        {
            if (!IsDashing) return Vector3.zero;
            float before = elapsed / activeDuration;
            elapsed = Mathf.Min(activeDuration, elapsed + Mathf.Max(0, deltaTime));
            float after = elapsed / activeDuration;
            float fraction = Mathf.Pow(1f - before, activePower + 1f) - Mathf.Pow(1f - after, activePower + 1f);
            if (elapsed >= activeDuration) IsDashing = false;
            return direction * (activeDistance * fraction);
        }

        public void Cancel() { IsDashing = false; }

        // Explicit CombatLab ability. Q keeps its original distance, duration and cooldown.
        public bool TryStartSkill(Vector3 requestedDirection, float skillDistance, float skillDuration)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(requestedDirection, Vector3.up);
            if (IsDashing || horizontal.sqrMagnitude < 0.001f) return false;
            direction = horizontal.normalized;
            activeDistance = Mathf.Max(0.1f, skillDistance);
            activeDuration = Mathf.Max(0.05f, skillDuration);
            activePower = 1.5f; elapsed = 0; IsDashing = true;
            return true;
        }
    }
}

