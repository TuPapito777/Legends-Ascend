using UnityEngine;

namespace LegendsAscend.FistC
{
    // Esquiva C de puño, estilo Rayo (11-12-2026, petición del usuario). Valores provisionales.
    [CreateAssetMenu(menuName = "Legends Ascend/Puños/Esquiva C (Rayo)", fileName = "FistCSettings")]
    public sealed class FistCSettings : ScriptableObject
    {
        public const string ResourcePath = "FistC/FistCSettings";

        public string Binding = "<Keyboard>/c";
        [Header("Clips (Standing Dodge de Mixamo retargeteados, FistC/Animations)")]
        public AnimationClip Forward;
        public AnimationClip Backward, Left, Right;
        [Header("Desplazamiento")]
        [Min(.5f)] public float Distance = 12f;
        [Tooltip("Fracción del clip en la que termina el desplazamiento (los clips mueven el cuerpo hasta ~0,94 de su duración).")]
        [Range(.3f, 1f)] public float MoveEnd = .94f;
        [Range(1f, 5f)] public float EaseOut = 1.45f;
        [Range(.5f, 4f)] public float PlaybackSpeed = 2.82f;
        [Min(0f)] public float BlendIn = .05f;
        [Tooltip("Punto del clip en el que Ren reaparece y empieza a recuperar la postura.")]
        [Range(.3f,.95f)] public float RecoveryStart = .62f;
        [Min(.01f)] public float BlendOut = .1f;
        [Min(0f)] public float Cooldown = .1f;
        [Tooltip("Si el cuerpo avanza menos de esta fracción de lo pedido en un cuadro (pared), se corta el desplazamiento.")]
        [Range(0f, 1f)] public float BlockedRatio = .3f;
    }
}
