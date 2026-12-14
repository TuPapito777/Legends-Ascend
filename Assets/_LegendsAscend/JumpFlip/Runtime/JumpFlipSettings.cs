using UnityEngine;

namespace LegendsAscend.JumpFlip
{
    /// <summary>
    /// Datos de presentación de los saltos (04-12-2026): Running Jump (normal/espejo), Front Twist Flip y su recuperación.
    /// Solo presentación: alturas, alcances y contador de saltos viven en ProtagonistaTestLocomotion. Valores provisionales.
    /// Fotogramas a 30 fps de los clips Generic retargeteados (ArtSource/Animation/Saltos_04-12).
    /// </summary>
    [CreateAssetMenu(menuName = "Legends Ascend/Saltos/Presentación de saltos", fileName = "JumpFlipSettings")]
    public sealed class JumpFlipSettings : ScriptableObject
    {
        public const string ResourcePath = "JumpFlip/JumpFlipSettings";
        public const float ClipFps = 30f;

        public bool Enabled = true;
        [Tooltip("Running Jump: empuja el pie derecho y adelanta el izquierdo; aterriza con el izquierdo.")]
        public AnimationClip RunningJump;
        [Tooltip("Running Jump (1), espejo: empuja el pie izquierdo y aterriza con el derecho.")]
        public AnimationClip RunningJumpMirror;
        public AnimationClip FrontTwistFlip;

        [Header("Running Jump")]
        [Tooltip("Velocidad horizontal mínima al despegar (m/s) para usar el salto en carrera; por debajo, el salto actual.")]
        public float RunMinTakeoffSpeed = 2.5f;
        [Tooltip("Fotograma del clip que corresponde al despegue (empuje ya iniciado).")]
        public float RunTakeoffFrame = 1.5f;
        [Tooltip("Fotograma del clip en que el pie delantero toca el suelo (fin del vuelo).")]
        public float RunLandFrame = 19.2f;
        public float RunBlendIn = 0.06f;
        [Tooltip("Al aterrizar corriendo: fundido directo a la carrera (s). Sin animación de aterrizaje.")]
        public float RunLandBlendOut = 0.1f;
        [Tooltip("Al aterrizar sin WASD: fundido a Idle (s).")]
        public float RunIdleBlendOut = 0.14f;
        [Tooltip("Fase de Run (0..1) con el pie izquierdo recién apoyado (aterrizaje del clip normal).")]
        [Range(0f, 1f)] public float RunPhaseAfterNormal = 0.63f;
        [Tooltip("Fase de Run (0..1) con el pie derecho recién apoyado (aterrizaje del clip espejo).")]
        [Range(0f, 1f)] public float RunPhaseAfterMirror = 0.17f;
        [Tooltip("Mezcla del Animator hacia la fase elegida de Run (s).")]
        public float RunPhaseCrossFade = 0.1f;
        [Tooltip("Duración de un ciclo del estado Run (s): Fast Run V2 dura 0,5 s (15 fotogramas).")]
        public float RunCycleSeconds = 0.5f;

        [Header("Salto en el sitio -> salto en carrera")]
        [Tooltip("Tras un salto en el sitio, pulsar delante/atrás antes de este tiempo (s) cambia a Running Jump.")]
        public float StaticToRunWindow = 0.25f;
        [Tooltip("Componente delante/atrás mínima de WASD (0..1) para ese cambio.")]
        [Range(0.1f, 1f)] public float StaticToRunInput = 0.5f;
        public float StaticToRunBlend = 0.12f;

        [Header("Front Twist Flip (segundo salto)")]
        [Tooltip("Fotograma del clip al despegar en el aire (empuje de piernas).")]
        public float FlipTakeoffFrame = 7f;
        [Tooltip("Fotograma del clip en que los pies tocan el suelo.")]
        public float FlipLandFrame = 25f;
        public float FlipBlendIn = 0.08f;
        [Tooltip("Velocidad máxima del avance del vuelo respecto al ritmo inicial (evita giros bruscos si el suelo sube).")]
        public float FlipMaxProgressRate = 3f;

        [Header("Recuperación del flip")]
        [Tooltip("Con WASD: ritmo de la recuperación (x) desde el aterrizaje; más rápido que el clip para no frenar el juego.")]
        public float RecoverMoveRate = 2.2f;
        [Tooltip("Con WASD: fotograma en que empieza el fundido a la carrera.")]
        public float RecoverMoveFadeFrame = 29f;
        public float RecoverMoveFade = 0.16f;
        [Tooltip("Fase de Run (0..1) que enlaza con la salida del flip (pie derecho apoyado).")]
        [Range(0f, 1f)] public float RunPhaseAfterFlip = 0.27f;
        [Tooltip("Sin WASD: ritmo hasta la flexión más baja, que se sostiene mientras se funde a Idle.")]
        public float RecoverIdleRate = 1.2f;
        public float RecoverIdleHoldFrame = 31f;
        public float RecoverIdleFade = 0.3f;
        [Tooltip("Si se pulsa WASD durante el fundido a Idle, se corta en este tiempo (s).")]
        public float RecoverInputCutFade = 0.12f;

        [Header("Interrupciones")]
        [Tooltip("Fundido al ceder el cuerpo a combate, reacción, pared, voltereta o giro (s).")]
        public float InterruptFade = 0.08f;
    }
}
