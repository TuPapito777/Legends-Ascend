using UnityEngine;
using LegendsAscend.Combat;
using LegendsAscend.Input;

namespace LegendsAscend.Player
{
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Vector3 pivotOffset = new Vector3(0, 1.4f, 0);
        [SerializeField, Min(0.2f)] private float distance = 5f;
        [SerializeField, Min(0)] private float mouseSensitivity = 0.12f;
        [SerializeField] private float minPitch = -25f;
        [SerializeField] private float maxPitch = 70f;
        [SerializeField] private float yaw;
        [SerializeField] private float pitch = 15f;
        [SerializeField, Min(0.01f)] private float collisionRadius = 0.2f;
        [SerializeField] private LayerMask obstructionMask = ~0;
        [Header("Optional mouse-camera profile (defaults keep the original camera)")]
        [Tooltip("Mouse wheel zoom between min and max distance.")]
        [SerializeField] private bool wheelZoom;
        [SerializeField, Min(0.5f)] private float minDistance = 2.2f;
        [SerializeField, Min(0.5f)] private float maxDistance = 9f;
        [SerializeField, Min(0.05f)] private float zoomStep = 0.9f;
        [SerializeField, Min(0.01f)] private float zoomSmoothTime = 0.12f;
        [Tooltip("Locked aim camera: over-the-shoulder offset (camera space) and a centred crosshair.")]
        [SerializeField] private Vector3 lockedShoulderOffset = new Vector3(0.6f, 0.2f, 0);
        [SerializeField, Min(0.01f)] private float shoulderSmoothTime = 0.1f;
        [SerializeField] private bool showCrosshair = true;
        [Tooltip("0 = original instant behaviour. >0: metres/second the camera eases back after an obstruction clears.")]
        [SerializeField, Min(0)] private float obstructionRecoverSpeed;
        private readonly RaycastHit[] obstructionHits = new RaycastHit[32];
        private float desiredDistance, zoomVelocity, currentDistance = -1, smoothedZoom = -1;
        private Vector3 shoulder, shoulderVelocity;
        private float shakeAmplitude, shakeUntil, shakeDuration;
        public bool IsLocked => input != null && input.CameraLocked;
        public float CurrentDistance => currentDistance;
        public float DesiredDistance => wheelZoom ? desiredDistance : distance;
        public void Configure(Transform follow, PlayerInputReader reader) { target = follow; input = reader; }
        /// <summary>Presentation-only camera shake (impacts). Does not affect aim direction.</summary>
        public void AddShake(float amplitude, float seconds)
        {
            if (amplitude <= shakeAmplitude * Mathf.Clamp01((shakeUntil - Time.unscaledTime) / Mathf.Max(0.001f, shakeDuration))) return;
            shakeAmplitude = amplitude; shakeDuration = Mathf.Max(0.01f, seconds); shakeUntil = Time.unscaledTime + shakeDuration;
        }
        private void Awake() { desiredDistance = Mathf.Clamp(distance, minDistance, Mathf.Max(minDistance, maxDistance)); }

        private void LateUpdate()
        {
            if (target == null || input == null) return;
            // Mouse delta is already a per-frame displacement; do not multiply by deltaTime.
            Vector2 delta = input.Look * mouseSensitivity;
            yaw = Mathf.Repeat(yaw + delta.x, 360f);
            pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);
            float wanted = distance;
            if (wheelZoom)
            {
                desiredDistance = Mathf.Clamp(desiredDistance - input.Zoom * zoomStep, minDistance, Mathf.Max(minDistance, maxDistance));
                if (smoothedZoom < 0) smoothedZoom = desiredDistance;
                smoothedZoom = Mathf.SmoothDamp(smoothedZoom, desiredDistance, ref zoomVelocity, zoomSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
                wanted = smoothedZoom;
            }
            Vector3 targetShoulder = IsLocked ? lockedShoulderOffset : Vector3.zero;
            shoulder = Vector3.SmoothDamp(shoulder, targetShoulder, ref shoulderVelocity, shoulderSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            Vector3 basePivot = target.position + pivotOffset;
            // Shoulder offset is itself collision-checked so it never pushes the pivot into a wall.
            Vector3 side = rotation * shoulder;
            Vector3 pivot = basePivot;
            if (side.sqrMagnitude > 0.0001f)
            {
                float sideLength = side.magnitude; float allowed = sideLength;
                if (Physics.SphereCast(basePivot, collisionRadius, side / sideLength, out RaycastHit wall, sideLength, obstructionMask, QueryTriggerInteraction.Ignore)
                    && !wall.collider.transform.IsChildOf(target) && wall.collider.GetComponentInParent<Health>() == null)
                    allowed = Mathf.Max(0, wall.distance - 0.05f);
                pivot = basePivot + side / sideLength * allowed;
            }
            Vector3 backward = rotation * Vector3.back;
            float actualDistance = wanted;
            int count = Physics.SphereCastNonAlloc(pivot, collisionRadius, backward, obstructionHits, wanted, obstructionMask, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = obstructionHits;
            // A saturated buffer has no guaranteed order, so it could omit the nearest wall.
            if (count == hits.Length) { hits = Physics.SphereCastAll(pivot, collisionRadius, backward, wanted, obstructionMask, QueryTriggerInteraction.Ignore); count = hits.Length; }
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider.transform.IsChildOf(target)) continue;
                // Only world geometry retracts the camera; a character walking past must not snap it.
                if (hit.collider.GetComponentInParent<Health>() != null) continue;
                actualDistance = Mathf.Min(actualDistance, Mathf.Max(0, hit.distance - 0.05f));
            }
            if (obstructionRecoverSpeed > 0)
            {
                // Walls pull the camera in instantly; it eases back out once the view clears.
                if (currentDistance < 0 || actualDistance < currentDistance) currentDistance = actualDistance;
                else currentDistance = Mathf.MoveTowards(currentDistance, actualDistance, obstructionRecoverSpeed * Time.unscaledDeltaTime);
                actualDistance = currentDistance;
            }
            else currentDistance = actualDistance;
            Vector3 position = pivot + backward * actualDistance;
            if (Time.unscaledTime < shakeUntil)
            {
                float k = (shakeUntil - Time.unscaledTime) / shakeDuration;
                float t = Time.unscaledTime * 47f;
                position += rotation * new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0) * (2f * shakeAmplitude * k * k);
            }
            transform.SetPositionAndRotation(position, rotation);
        }

        private void OnGUI()
        {
            if (!showCrosshair || !IsLocked || input == null || !input.Captured) return;
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f, s = Mathf.Max(6f, Screen.height / 140f), w = Mathf.Max(2f, Screen.height / 540f);
            Color previous = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.55f);
            GUI.DrawTexture(new Rect(cx - s - 1, cy - w * 0.5f - 1, s * 2 + 2, w + 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - w * 0.5f - 1, cy - s - 1, w + 2, s * 2 + 2), Texture2D.whiteTexture);
            GUI.color = new Color(0.86f, 0.72f, 1f, 0.95f);
            GUI.DrawTexture(new Rect(cx - s, cy - w * 0.5f, s * 2, w), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - w * 0.5f, cy - s, w, s * 2), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
