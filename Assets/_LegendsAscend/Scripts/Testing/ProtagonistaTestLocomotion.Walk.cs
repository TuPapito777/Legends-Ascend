using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Testing
{
    // Caminar / correr (10-12-2026, pedido del usuario): se empieza caminando; una pulsación de Control pasa a correr y
    // otra vuelve a caminar. Solo decide la velocidad en el suelo: saltos, parkour, combate y habilidades no cambian.
    public sealed partial class ProtagonistaTestLocomotion
    {
        [Header("Caminar / correr (Control alterna)")]
        [Tooltip("Velocidad al caminar (m/s). Provisional.")]
        public float walkSpeed = 1.4f;
        [Tooltip("Frenado al pasar de correr a caminar y al soltar WASD caminando (m/s²). Provisional.")]
        public float walkDeceleration = 14f;

        /// <summary>Pruebas automáticas: null = decide Control (y una entrada simulada con TestInputOverride corre).</summary>
        public static bool? TestRunModeOverride;
        public bool RunMode { get; private set; }
        /// <summary>Paso elegido: caminar. Una habilidad que mueve al personaje (ExternalMoveInput distinto de cero) corre;
        /// las que solo lo frenan (entrada a cero, como la guardia) conservan el paso.</summary>
        public bool IsWalkGait => inConversation || !(TestRunModeOverride ?? (TestInputOverride.HasValue || RunMode)) &&
                                  !(ExternalMoveInput.HasValue && ExternalMoveInput.Value != Vector2.zero);

        private InputAction gait;
        bool inConversation;
        Vector3 talkPoint, interlocutor;
        float approachTime;
        internal bool AtConversationPoint { get; private set; }

        internal void BeginConversation(Vector3 position, Vector3 lookAt)
        {
            talkPoint = position;
            interlocutor = lookAt;
            inConversation = true;
            AtConversationPoint = false;
            approachTime = 0;
            ResetAfterExternalAction(false);
            turning = rolling = turnRequestedThisFrame = false;
            sinceJumpPressed = 99f;
            lastMoveInput = Vector2.zero;
            HasMoveInput = false;
            if (animator)
            {
                animator.ResetTrigger(JumpHash);
                animator.SetBool(MovingHash, false);
                animator.SetBool(AirborneHash, false);
                animator.SetFloat(SpeedHash, 0f);
                if (animator.HasState(0, IdleStateHash)) animator.CrossFadeInFixedTime(IdleStateHash,.14f,0);
            }
        }

        void ConversationStep(float dt)
        {
            if (dt<=0 || !controller.enabled) return;
            approachTime += dt;
            Vector3 delta = Vector3.ProjectOnPlane(talkPoint-transform.position, Vector3.up);
            float distance = delta.magnitude;
            // No encallar la historia ante un obstáculo imprevisto ni atravesarlo.
            bool walk = distance > .045f && approachTime < 4.5f && !AtConversationPoint;
            Vector3 face = walk ? delta : Vector3.ProjectOnPlane(interlocutor-transform.position,Vector3.up);
            if (face.sqrMagnitude>.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), 420f*dt);
            moveDir = walk ? delta.normalized : transform.forward;
            float target = walk && Vector3.Dot(moveDir,transform.forward)>.8f
                ? Mathf.Min(walkSpeed, Mathf.Sqrt(8f*distance)) : 0;
            speed = walk ? Mathf.Min(distance/dt, Mathf.MoveTowards(speed,target,9f*dt)) : 0f;
            HasMoveInput = speed>.03f;
            controller.Move((moveDir*speed + Vector3.down*2f)*dt);
            if (!walk && (face.sqrMagnitude<.0001f || Vector3.Angle(face,transform.forward)<1f))
                AtConversationPoint = true;
            if (animator)
            {
                // WalkPresentation anima el paso sobre la pose de reposo.
                animator.SetBool(MovingHash,false);
                animator.SetFloat(SpeedHash,0f);
            }
        }

        internal void EndConversation()
        {
            if (!inConversation) return;
            inConversation = false;
            AtConversationPoint = false;
            HasMoveInput = false;
            sinceJumpPressed = 99f;
            ResetAfterExternalAction(false);
            AlignMoveDirToFacing();
        }

        private void InitGait()
        {
            gait = new InputAction("Walk Run Toggle", InputActionType.Button, "<Keyboard>/leftCtrl");
            gait.AddBinding("<Keyboard>/rightCtrl");
            gait.performed += _ => { if (!inConversation) RunMode = !RunMode; };   // también cuenta mientras un combo pausa la locomoción
            gait.Enable();
            if (animator && !GetComponent<LegendsAscend.Presentation.WalkPresentation>())
                gameObject.AddComponent<LegendsAscend.Presentation.WalkPresentation>();
        }

        private void DisposeGait() => gait?.Dispose();

        private float GaitTarget(float runTarget)
        {
            if (!IsWalkGait || airborne) return runTarget;
            buildUp = 0f;   // al pasar a correr, la carrera vuelve a coger velocidad desde el arranque
            return Mathf.Min(walkSpeed, runTarget);
        }

        private float GaitRate(float target) => IsWalkGait && !airborne && speed > target ? walkDeceleration : acceleration;

        // Caminando no hay frenada de carrera (Run_Stop): se detiene en seco y el animador vuelve al reposo.
        private bool StopWalking(float dt)
        {
            if (!IsWalkGait || airborne || speed > walkSpeed + 0.5f) return false;
            braking = false; landingBraking = false; turnExitAccelerating = false; buildUp = 0f;
            speed = Mathf.MoveTowards(speed, 0f, walkDeceleration * dt);
            StopNormalizedTime = -1f;
            if (animator != null && !animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == runStateHash)
                animator.CrossFadeInFixedTime(IdleStateHash, 0.2f, 0);
            return true;
        }
    }
}
