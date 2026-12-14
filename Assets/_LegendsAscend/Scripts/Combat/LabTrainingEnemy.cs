using UnityEngine;

namespace LegendsAscend.Combat
{
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    public sealed class LabTrainingEnemy : MonoBehaviour, IAttractable
    {
        CharacterController capsule;
        Health health;
        float vertical;
        public float StunRemaining { get; private set; }
        public float MaximumLift { get; private set; }
        public Vector3 Home { get; private set; }
        public Health Health => health;
        void Awake() { capsule = GetComponent<CharacterController>(); health = GetComponent<Health>(); Home = transform.position; }
        void Update()
        {
            StunRemaining = Mathf.Max(0, StunRemaining - Time.deltaTime);
            vertical = capsule.isGrounded ? -2 : Mathf.Max(-25, vertical - 20 * Time.deltaTime);
            capsule.Move(Vector3.up * vertical * Time.deltaTime);
            MaximumLift = Mathf.Max(MaximumLift, transform.position.y - Home.y);
        }
        public void Attract(Vector3 center, float speed, float lift, float stun, float dt)
        {
            if (!health.IsAlive || !capsule.enabled) return;
            StunRemaining = Mathf.Max(StunRemaining, stun);
            var delta = Vector3.ProjectOnPlane(center - transform.position, Vector3.up);
            float distance = Mathf.Max(0, delta.magnitude - 0.7f);
            var motion = delta.normalized * Mathf.Min(distance, Mathf.Max(0, speed) * dt);
            if (lift > 0 && transform.position.y < Home.y + lift)
                motion.y = Mathf.Min(Home.y + lift - transform.position.y, 5 * dt);
            capsule.Move(motion);
            if (motion.y > 0) vertical = 0;
            MaximumLift = Mathf.Max(MaximumLift, transform.position.y - Home.y);
        }
        public void ResetTarget()
        {
            capsule.enabled = false; transform.position = Home; capsule.enabled = true;
            health.RestoreFull(); vertical = StunRemaining = MaximumLift = 0;
        }
    }
}
