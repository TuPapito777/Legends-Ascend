using System;
using UnityEngine;

namespace LegendsAscend.FistCombo
{
    /// <summary>
    /// Combo ligero de puños (10-12-2026, pedido del usuario). TODOS los valores son PROVISIONALES (balance pendiente).
    /// Clips: FBX Generic del rig de 67 huesos (retargeteados desde Mixamo) en Resources/FistCombo/Clips.
    ///  1 = Punching (1): jab izquierdo · 2 = Punching (2): directo derecho · 3 = Punch Combo: ráfaga de 4 golpes.
    /// Tiempos en segundos de CLIP (la velocidad de reproducción se aplica aparte).
    /// </summary>
    [CreateAssetMenu(menuName = "Legends Ascend/Combat/Fist Combo Settings")]
    public sealed class FistComboSettings : ScriptableObject
    {
        public const string ResourcePath = "FistCombo/FistComboSettings";
        /// <summary>Estilo Rayo: 4 golpes (Flying Knee → Cross → Surprise Uppercut → Hook), aparte del básico.</summary>
        public const string LightningResourcePath = "FistCombo/FistComboRayoSettings";

        [Tooltip("ID estable del estilo de combate (contrato ESTILOS_COMBATE_Y_PODER: fists.<estilo>).")]
        public string StyleId = "fists.basic";
        public bool Lightning => StyleId == "fists.lightning";
        [Header("Rayo · avance y retroceso por contacto")]
        [Range(.06f,.24f)] public float RushTime = .145f;
        [Min(0)] public float FreeRush = 1.1f;
        [Min(0)] public float FirstPush = 1.65f;
        [Min(0)] public float ExtraPush = .48f;
        [Min(0)] public float FinalPush = 5.3f;
        public string DisplayName = "Puños";
        [Tooltip("Habilidades que pertenecen a este estilo (IDs estables). Rayo: fists.z (la Z de puño). Aún sin selector: solo datos.")]
        public string[] AbilityIds = new string[0];

        [Serializable]
        public sealed class Blow
        {
            [Tooltip("Ruta en Resources del FBX del golpe.")]
            public string Clip;
            [Tooltip("Momentos de contacto (s de clip). El golpe 3 es una ráfaga con varios contactos.")]
            public float[] Impacts = { .2f };
            [Tooltip("Daño de cada contacto (mismo orden que Impacts).")]
            public float[] Damage = { 10f };
            [Tooltip("Desde aquí el gesto terminó: un clic en búfer encadena el siguiente golpe y WASD sale a correr.")]
            public float RecoveryStart = .4f;
            [Tooltip("Sin más clics, el golpe empieza a volver a la locomoción aquí.")]
            public float NaturalEnd = .6f;
            [Tooltip("Velocidad de reproducción (1 = original).")]
            [Min(.1f)] public float Speed = 1f;
            [Tooltip("Metros de avance repartidos hasta RecoveryStart (0 = en el sitio).")]
            [Min(0f)] public float Lunge = .1f;
            [Tooltip("Opcional: avance hacia delante de la cadera de la fuente por fotograma (30 fps, unidades del rig). Si tiene datos sustituye a Lunge y el CharacterController sigue esa curva (el clip va en el sitio).")]
            public float[] Travel = new float[0];
            [Tooltip("Pausa de la pose del atacante en cada contacto confirmado (s).")]
            [Range(0f, .12f)] public float Hitstop = .045f;
        }

        public Blow[] Blows =
        {
            new Blow { Clip = "FistCombo/Clips/Protagonista_FistBasic1_G", Impacts = new[] { .38f }, Damage = new[] { 10f }, RecoveryStart = .57f, NaturalEnd = .73f, Speed = 1.3f, Lunge = .12f, Hitstop = .045f },
            new Blow { Clip = "FistCombo/Clips/Protagonista_FistBasic2_G", Impacts = new[] { .25f }, Damage = new[] { 12f }, RecoveryStart = .47f, NaturalEnd = .6f, Speed = 1.2f, Lunge = .12f, Hitstop = .05f },
            new Blow { Clip = "FistCombo/Clips/Protagonista_FistBasic3_G", Impacts = new[] { .27f, .44f, .61f, .77f }, Damage = new[] { 4f, 4f, 4f, 4f }, RecoveryStart = .9f, NaturalEnd = 1.05f, Speed = 1.15f, Lunge = .25f, Hitstop = .035f },
        };

        public string Binding = "<Mouse>/leftButton";
        [Tooltip("Solo golpear con el cursor capturado por la cámara (como el combo de espada).")]
        public bool RequireLockedCursor = true;

        [Header("Mezclas (s)")]
        [Min(0f)] public float BlendIn = .07f;
        [Min(0f)] public float BlendOut = .22f;
        [Range(0f, .2f)] public float ChainCrossfade = .08f;
        [Tooltip("Tiempo que se recuerda un clic pulsado antes de poder empezar o encadenar.")]
        [Min(0f)] public float InputBuffer = .35f;

        [Header("Avance")]
        [Tooltip("Altura de cadera del rig de los clips (unidades del rig) para escalar Travel al personaje.")]
        [Min(.05f)] public float SourceHipsHeight = .553f;
        [Tooltip("Distancia mínima a la que el avance se detiene frente al objetivo.")]
        [Min(0f)] public float MinGap = .85f;

        [Header("Apuntado suave")]
        public bool AutoAim = true;
        [Min(.5f)] public float AutoAimRange = 3f;
        [Range(10f, 180f)] public float AutoAimAngle = 75f;

        [Header("Contacto")]
        [Min(.1f)] public float Radius = .8f;
        public float Forward = .75f;
        public float Height = 1.05f;
        public LayerMask HitMask = ~0;
    }
}
