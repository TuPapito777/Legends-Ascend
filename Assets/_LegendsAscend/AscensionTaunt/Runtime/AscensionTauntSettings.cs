using UnityEngine;

namespace LegendsAscend.AscensionTaunt
{
    // Transformación (Y) con la animación Standing Taunt Battlecry, 04-12-2026. Valores PROVISIONALES.
    [CreateAssetMenu(menuName = "Legends Ascend/Combat/Ascension Taunt Settings")]
    public sealed class AscensionTauntSettings : ScriptableObject
    {
        public const string ResourcePath = "AscensionTaunt/AscensionTauntSettings";

        [Tooltip("Standing Taunt Battlecry retargeteada (Protagonista_Taunt).")]
        public AnimationClip TauntClip;
        [Tooltip("Velocidad de reproducción (1 = original, 2,83 s).")]
        [Range(.5f, 2f)] public float PlaySpeed = 1f;
        [Tooltip("Tiempo del clip (s) de la mejor pose: brazos abiertos, fotograma 17 de 86. Aquí estalla la transformación.")]
        [Min(0f)] public float BestPoseTime = .55f;
        [Tooltip("Los efectos empiezan este tiempo (s) antes de la mejor pose, para que el estallido caiga justo en ella.")]
        [Range(0f, .3f)] public float EffectLead = .08f;
        [Min(0f)] public float BlendIn = .12f;
        [Min(.01f)] public float BlendOut = .25f;

        [Header("Empuje al estallar (enemigos muy cerca)")]
        [Tooltip("Radio (m) desde el jugador.")]
        [Min(0f)] public float PushRadius = 3.2f;
        [Tooltip("Diferencia de altura máxima (m).")]
        [Min(0f)] public float PushHeight = 2.2f;
        [Tooltip("Daño bajo. La distancia de vuelo está en los ajustes de reacción del enemigo: LaunchForces «Ascension.Burst».")]
        [Min(0f)] public float PushDamage = 5f;
        public LayerMask HitMask = ~0;

        [Tooltip("Seguridad: tiempo máximo extra (s) sobre la duración del clip.")]
        [Min(.2f)] public float SafetyMargin = 1f;
    }
}
