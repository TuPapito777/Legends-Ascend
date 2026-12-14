using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Hielo
{
    /// <summary>
    /// TEMPORARY first person walker to review the ice map before the portal brings the real player.
    /// WASD, mouse, Shift run, Space jump, F fly, Esc frees the cursor. Delete when the portal exists.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class HieloExplorador : MonoBehaviour
    {
        [SerializeField] private Transform eye;
        private CharacterController body;
        private float yaw, pitch, vertical;
        private bool flying;

        public void Configure(Transform cameraTransform) => eye = cameraTransform;

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            yaw = transform.eulerAngles.y;
            Cursor.lockState = CursorLockMode.Locked;
        }

        private void OnDisable() => Cursor.lockState = CursorLockMode.None;

        private void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || mouse == null || eye == null) return;
            if (keys.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 look = mouse.delta.ReadValue() * 0.09f;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
            }
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            eye.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            if (keys.fKey.wasPressedThisFrame) flying = !flying;

            var input = new Vector3((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0), 0f,
                (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
            input = Vector3.ClampMagnitude(input, 1f);
            bool fast = keys.leftShiftKey.isPressed;
            Vector3 move;
            if (flying)
            {
                move = eye.rotation * input * (fast ? 90f : 30f);
                vertical = 0f;
            }
            else
            {
                move = transform.rotation * input * (fast ? 11f : 5f);
                if (body.isGrounded) vertical = keys.spaceKey.wasPressedThisFrame ? 7.6f : -4f;   // 1,6 m, como el protagonista (escalones de las cuevas)
                vertical -= 18f * Time.deltaTime;
                move.y = vertical;
            }
            body.Move(move * Time.deltaTime);
        }
    }
}
