using UnityEngine;

namespace LegendsAscend.FistX
{
    // X de puño del estilo Rayo (10-12-2026, petición del usuario). Todos los valores son PROVISIONALES (prueba, no balance).
    [CreateAssetMenu(menuName = "Legends Ascend/Fist X (Rayo) Settings")]
    public sealed class FistXSettings : ScriptableObject
    {
        public const string ResourcePath = "FistX/FistXSettings";

        public string Binding = "<Keyboard>/x";
        [Tooltip("Primer golpe del estilo Rayo (Flying Knee Punch Combo, FistStyle1): la carga usa su salto con la rodilla a cámara lenta y el golpe al suelo usa su puñetazo (11-12-2026).")]
        public AnimationClip PunchClip;

        [Header("Carga")]
        [Tooltip("Segundos hasta la carga completa. Se puede seguir manteniendo X: el rango se queda en el máximo.")]
        [Min(.2f)] public float ChargeTime = 2f;
        [Tooltip("Seguridad: manteniendo X más de esto se suelta sola.")]
        [Min(1f)] public float MaxHold = 8f;
        [Tooltip("Tiempo del clip donde empieza a levantar el brazo y donde queda cargado (justo antes del puñetazo).")]
        [Min(0f)] public float ChargePoseStart = 0f;
        [Min(0f)] public float ChargePoseEnd = .28f;
        [Min(0f)] public float PoseBlendIn = .12f;

        [Header("Rango (crece con la carga)")]
        [Min(1f)] public float MinRange = 4f;
        [Min(1f)] public float MaxRange = 18f;
        public LayerMask AimMask = ~0;

        [Header("Teletransporte y caída")]
        [Tooltip("Tiempo oculto mientras viaja como rayo.")]
        [Min(0f)] public float VanishTime = .12f;
        [Tooltip("Altura sobre el suelo donde reaparece (la del salto).")]
        [Min(0f)] public float DropHeight = 1.6f;
        [Tooltip("Duración de la caída hasta el suelo; el puño llega justo al tocarlo.")]
        [Min(.05f)] public float DropTime = .16f;
        [Tooltip("Tiempo del clip en que el puño llega (contacto del primer golpe).")]
        [Min(0f)] public float ImpactTime = .38f;

        [Header("Golpe al suelo (escala con la carga)")]
        [Min(.5f)] public float MinRadius = 2.5f;
        [Min(.5f)] public float MaxRadius = 4.5f;
        [Min(0f)] public float MinDamage = 20f;
        [Min(0f)] public float MaxDamage = 45f;
        [Tooltip("Segundos que los enemigos golpeados quedan sin actuar.")]
        [Min(0f)] public float StunTime = 1.5f;
        [Range(0f, .3f)] public float HitStop = .08f;

        [Header("Salida")]
        [Tooltip("Tras el impacto, tiempo hasta devolver el control (el puñetazo termina).")]
        [Min(0f)] public float RecoverTime = .3f;
        [Min(.01f)] public float BlendOut = .25f;
        [Min(0f)] public float Cooldown = 4f;
        [Min(.5f)] public float StateTimeout = 3f;

        [Header("Cámara")]
        [Min(0f)] public float CameraFollowSharpness = 4f;

        [Header("Ambiente y piedras (presentación)")]
        [Tooltip("Luz del ambiente y del sol a carga completa (1 = sin cambio).")]
        [Range(.05f, 1f)] public float DarkenTo = .22f;
        [Min(.05f)] public float LightRestoreTime = .6f;
        [Tooltip("Malla y material de las piedras que se levantan. Vacío = cubos grises.")]
        public Mesh RockMesh;
        public Material RockMaterial;
        [Range(4, 48)] public int MaxRocks = 30;
    }
}
