using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Input
{
    // All prototype bindings live here; the template Input Actions asset is untouched.
    [DisallowMultipleComponent]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        private InputActionMap map;
        private InputAction move, look, run, jump, dash, lightAttack, heavyAttack, switchStyle, releaseCursor, captureCursor;
        private InputAction dragon, pull, offensiveDash, goldenAscension;
        private InputAction orbit, lockToggle, zoom;
        private bool modalUi, engaged, orbitWasHeld;
        [SerializeField] MonoBehaviour gameplayGate;
        [Tooltip("Mouse camera profile: hold right button to orbit, wheel zooms (the locked aim camera has no key since 10-12-2026). " +
                 "Right button then never triggers the heavy attack. Off = original always-locked cursor.")]
        [SerializeField] bool mouseOrbitMode;
        public bool MouseOrbitMode => mouseOrbitMode;
        public bool CameraLocked { get; private set; }
        public bool OrbitHeld { get; private set; }
        /// <summary>Scroll notches this frame (positive = wheel forward).</summary>
        public float Zoom { get; private set; }
        public void ConfigureGameplayGate(MonoBehaviour source) { gameplayGate = source; }
        public void SuppressGameplayThisFrame()
        {
            Move = Vector2.zero;
            SprintHeld = JumpPressed = DashPressed = false;
            LightAttackPressed = HeavyAttackPressed = SwitchStylePressed = false;
            DragonPressed = PullPressed = OffensiveDashPressed = false;
        }
        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        /// <summary>Correr activo este fotograma: Control alterna correr/caminar (decisión del usuario 11-12-2026; antes Shift mantenido).</summary>
        public bool SprintHeld { get; private set; }
        /// <summary>Paso elegido con Control; persiste entre fotogramas y al perder el foco.</summary>
        public bool RunMode { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool DashPressed { get; private set; }
        public bool LightAttackPressed { get; private set; }
        public bool HeavyAttackPressed { get; private set; }
        public bool SwitchStylePressed { get; private set; }
        public bool DragonPressed { get; private set; }
        public bool PullPressed { get; private set; }
        public bool OffensiveDashPressed { get; private set; }
        public bool MenuPressed { get; private set; }
        public bool GoldenAscensionPressed { get; private set; }
        public void SetModalUi(bool open) { modalUi = open; SetCursor(!open); }
        public bool Captured => mouseOrbitMode ? engaged && !modalUi && Application.isFocused
            : Cursor.lockState == CursorLockMode.Locked && Application.isFocused;

        private void Awake()
        {
            map = new InputActionMap("PrototypeMovement");
            move = map.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            look = map.AddAction("Look", InputActionType.Value, "<Mouse>/delta");
            // 11-12-2026: Control alterna correr/caminar (igual que ProtagonistaTestLocomotion); Shift queda libre.
            run = map.AddAction("Sprint", InputActionType.Button, "<Keyboard>/leftCtrl");
            run.AddBinding("<Keyboard>/rightCtrl");
            jump = map.AddAction("Jump", InputActionType.Button, "<Keyboard>/space");
            dash = map.AddAction("Dash", InputActionType.Button, "<Keyboard>/q");
            lightAttack = map.AddAction("LightAttack", InputActionType.Button, "<Mouse>/leftButton");
            heavyAttack = map.AddAction("HeavyAttack", InputActionType.Button, "<Mouse>/rightButton");
            switchStyle = map.AddAction("SwitchStyle", InputActionType.Button, "<Keyboard>/tab");
            dragon = map.AddAction("Dragon", InputActionType.Button, "<Keyboard>/x");
            pull = map.AddAction("Pull", InputActionType.Button, "<Keyboard>/z");
            offensiveDash = map.AddAction("OffensiveDash", InputActionType.Button, "<Keyboard>/c");
            goldenAscension = map.AddAction("GoldenAscension", InputActionType.Button, "<Keyboard>/y");
            releaseCursor = map.AddAction("ReleaseCursor", InputActionType.Button, "<Keyboard>/escape");
            captureCursor = map.AddAction("CaptureCursor", InputActionType.Button, "<Mouse>/leftButton");
            orbit = map.AddAction("CameraOrbit", InputActionType.Button, "<Mouse>/rightButton");
            // 10-12-2026: Control pasa a ser caminar/correr; el bloqueo de cámara queda sin tecla (decisión del usuario).
            lockToggle = map.AddAction("CameraLock", InputActionType.Button);
            zoom = map.AddAction("CameraZoom", InputActionType.Value, "<Mouse>/scroll/y");
        }

        private void OnEnable() { map.Enable(); SetCursor(true); }
        private void OnDisable() { map.Disable(); Clear(); SetCursor(false); }
        private void OnDestroy() { map.Dispose(); }
        private void OnApplicationFocus(bool focused) { if (!focused) { Clear(); SetCursor(false); } }
        private void SetCursor(bool captured)
        {
            engaged = captured;
            if (!mouseOrbitMode)
            {
                Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !captured;
                return;
            }
            ApplyOrbitCursor();
        }
        // Orbit profile: hidden/locked only while rotating or aiming; otherwise visible and confined to the game view.
        private void ApplyOrbitCursor()
        {
            bool hide = engaged && !modalUi && (CameraLocked || OrbitHeld);
            Cursor.lockState = hide ? CursorLockMode.Locked : engaged && !modalUi ? CursorLockMode.Confined : CursorLockMode.None;
            Cursor.visible = !hide;
        }
        private void Clear()
        {
            Move = Look = Vector2.zero;
            SprintHeld = JumpPressed = false;
            DashPressed = false;
            LightAttackPressed = HeavyAttackPressed = SwitchStylePressed = false;
            DragonPressed = PullPressed = OffensiveDashPressed = MenuPressed = false;
            GoldenAscensionPressed = false;
            OrbitHeld = false; Zoom = 0;
        }

        // Called once by the motor; avoids relying on MonoBehaviour Update order.
        public void Sample()
        {
            bool capturedBeforeSample = Captured;
            MenuPressed = releaseCursor.WasPressedThisFrame();
            if (releaseCursor.WasPressedThisFrame()) SetCursor(false);
            else if (!modalUi && Application.isFocused && captureCursor.WasPressedThisFrame()) SetCursor(true);
            if (!Captured) { bool menu = MenuPressed; Clear(); MenuPressed = menu; if (mouseOrbitMode) ApplyOrbitCursor(); return; }
            Move = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
            if (mouseOrbitMode)
            {
                bool toggled = lockToggle.WasPressedThisFrame();
                if (toggled) CameraLocked = !CameraLocked;
                OrbitHeld = orbit.IsPressed();
                bool justEngaged = toggled || (OrbitHeld && !orbitWasHeld);
                orbitWasHeld = OrbitHeld;
                ApplyOrbitCursor();
                // Skip the frame the cursor gets locked: the OS warp to the centre is not player rotation.
                Look = (CameraLocked || OrbitHeld) && !justEngaged ? look.ReadValue<Vector2>() : Vector2.zero;
                float scroll = zoom.ReadValue<float>();
                // Raw Windows wheels report 120 per notch; normalised devices report about 1.
                float notches = Mathf.Abs(scroll) >= 1.5f ? scroll / 120f : scroll;
                Zoom = Mathf.Abs(scroll) > 0.01f ? Mathf.Clamp(notches, -3f, 3f) : 0;
            }
            else Look = look.ReadValue<Vector2>();
            if (run.WasPressedThisFrame()) RunMode = !RunMode;
            SprintHeld = RunMode;
            JumpPressed = jump.WasPressedThisFrame();
            DashPressed = dash.WasPressedThisFrame();
            // Recapturing the cursor must not also throw an attack.
            LightAttackPressed = capturedBeforeSample && lightAttack.WasPressedThisFrame();
            HeavyAttackPressed = capturedBeforeSample && !mouseOrbitMode && heavyAttack.WasPressedThisFrame();
            SwitchStylePressed = capturedBeforeSample && switchStyle.WasPressedThisFrame();
            DragonPressed = capturedBeforeSample && dragon.WasPressedThisFrame();
            PullPressed = capturedBeforeSample && pull.WasPressedThisFrame();
            OffensiveDashPressed = capturedBeforeSample && offensiveDash.WasPressedThisFrame();
            GoldenAscensionPressed = capturedBeforeSample && goldenAscension.WasPressedThisFrame();
            if (gameplayGate != null && gameplayGate is IGameplayInputGate gate && gate.BlocksGameplay) SuppressGameplayThisFrame();
        }
    }
}


