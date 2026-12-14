using UnityEngine;
using LegendsAscend.Input;

namespace LegendsAscend.Player
{
    [RequireComponent(typeof(CharacterController), typeof(PlayerInputReader))]
    [RequireComponent(typeof(JumpController), typeof(DashController))]
    [DisallowMultipleComponent]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [SerializeField] private Transform cameraTransform;
        [SerializeField, Min(0)] private float walkSpeed = 4f;
        [SerializeField, Min(0)] private float sprintSpeed = 7f;
        [SerializeField, Min(0)] private float turnSpeed = 720f;
        [SerializeField] private float gravity = -25f;
        [SerializeField, Min(1)] private float terminalSpeed = 45f;
        [SerializeField, Range(0.05f, 0.5f)] private float dashCollisionStep = 0.2f;        private CharacterController controller;
        private PlayerInputReader input;
        private JumpController jump;
        private DashController dash;
        private bool walkableContact;
        private float walkableSlopeLimit;
        public float VerticalVelocity { get; private set; }
        public bool Grounded { get; private set; }
        // Read-only presentation telemetry; never used to decide movement, jump or dash rules.
        public float PlanarSpeed { get; private set; }
        public bool SprintingThisFrame { get; private set; }
        public bool DashingThisFrame { get; private set; }
        public uint JumpSequence { get; private set; }
        public uint DashSequence { get; private set; }
        public int LastJumpNumber { get; private set; }
        // Fixed horizontal world direction of the current/last dash (presentation reads it for directional poses).
        public Vector3 DashDirection => dash != null ? dash.Direction : Vector3.zero;
        public void SetCamera(Transform value) { cameraTransform = value; }
        // Rotation-only request (e.g. aiming a swing at the crosshair). Never moves the capsule.
        public void FaceInstant(Vector3 direction)
        {
            Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (flat.sqrMagnitude > 0.0001f && !(dash != null && dash.IsDashing)) transform.rotation = Quaternion.LookRotation(flat.normalized);
        }
        public bool TryStartSkillDash(Vector3 direction, float distance, float duration)
        {
            if (!Grounded || !dash.TryStartSkill(direction, distance, duration)) return false;
            DashSequence++; return true;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            input = GetComponent<PlayerInputReader>();
            jump = GetComponent<JumpController>();
            dash = GetComponent<DashController>();
            if (cameraTransform == null)
            {
                Debug.LogError("Assign the movement camera to PlayerMotor.", this);
                enabled = false;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 positionBeforeMove = transform.position;
            input.Sample();
            Grounded = controller.isGrounded && walkableContact && VerticalVelocity <= 0;
            jump.ObserveGround(Grounded, VerticalVelocity, dt);
            if (Grounded) VerticalVelocity = -2f;
            float acceleration = -Mathf.Max(0.01f, Mathf.Abs(gravity));
            if (input.JumpPressed && jump.TryJump(acceleration, out float launch))
            {
                VerticalVelocity = launch;
                LastJumpNumber = jump.JumpsUsed;
                JumpSequence++;
            }
            VerticalVelocity = Mathf.Max(VerticalVelocity + acceleration * dt, -Mathf.Max(1f, terminalSpeed));

            // Only the motor moves the capsule. Dash never writes vertical velocity.
            Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
            Vector3 desired = Vector3.ClampMagnitude(forward * input.Move.y + right * input.Move.x, 1f);
            dash.Tick(dt);
            if (input.DashPressed && dash.TryStart(desired, transform.forward)) DashSequence++;
            bool dashing = dash.IsDashing;
            DashingThisFrame = dashing;
            SprintingThisFrame = !dashing && input.SprintHeld && desired.sqrMagnitude > 0.001f;
            Vector3 horizontal = dashing ? dash.Displacement(dt)
                : desired * (input.SprintHeld ? sprintSpeed : walkSpeed) * dt;
            if (desired.sqrMagnitude > 0.001f && !dashing)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(desired), turnSpeed * dt);

            float step = controller.stepOffset;
            float slope = controller.slopeLimit;
            walkableSlopeLimit = slope; // Dash zeroes the live limit below; ground classification must not change.
            // Prevent automatic stair/slope climbing during a horizontal dash.
            if (dashing) { controller.stepOffset = 0; controller.slopeLimit = 0; }
            walkableContact = false;
            // Short collision sweeps protect the explosive dash against thin obstacles/low FPS.
            Vector3 displacement = horizontal + Vector3.up * VerticalVelocity * dt;
            int steps = dashing ? Mathf.Clamp(Mathf.CeilToInt(displacement.magnitude / Mathf.Max(0.05f, dashCollisionStep)), 1, 256) : 1;
            Vector3 part = displacement / steps;
            CollisionFlags flags = CollisionFlags.None;
            for (int i = 0; i < steps; i++)
            {
                CollisionFlags contact = controller.Move(part);
                flags |= contact;
                if (dashing && (contact & CollisionFlags.Sides) != 0)
                {
                    dash.Cancel();
                    part.x = part.z = 0;
                }
                if ((contact & CollisionFlags.Above) != 0 && part.y > 0) part.y = 0;
            }
            controller.stepOffset = step;
            controller.slopeLimit = slope;
            if ((flags & CollisionFlags.Above) != 0 && VerticalVelocity > 0) VerticalVelocity = 0;
            if (dashing && (flags & CollisionFlags.Sides) != 0) dash.Cancel();
            PlanarSpeed = Vector3.ProjectOnPlane(transform.position - positionBeforeMove, Vector3.up).magnitude / dt;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Reject walls and steep slopes; only downward/support contacts count as landing.
            if (Vector3.Angle(hit.normal, Vector3.up) <= walkableSlopeLimit + 0.1f)
                walkableContact = true;
        }
        private void OnDisable() { if (dash != null) dash.Cancel(); }
    }
}


