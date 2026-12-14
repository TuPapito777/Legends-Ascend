using UnityEngine;

namespace LegendsAscend.Story
{
    /// <summary>
    /// Datos del inicio del modo historia en Asteria_Mundo (11-12-2026): dónde despierta el protagonista, la puerta de la
    /// ciudad, el centro del pueblo donde esperan el capitán y los soldados y el reparto visual. Solo datos: la secuencia
    /// la lleva <see cref="AsteriaOpeningDirector"/>. Lo crea «Legends Ascend/Historia/Inicio en Asteria: crear o actualizar datos».
    /// Las posiciones son provisionales y se midieron en la escena el 11-12-2026.
    /// </summary>
    [CreateAssetMenu(menuName = "Legends Ascend/Historia/Inicio en Asteria")]
    public sealed class AsteriaOpeningConfig : ScriptableObject
    {
        public const string ResourcePath = "Story/Inicio_Asteria";

        [Header("Activación")]
        public bool Enabled = true;
        public bool UseHistoriaV2 = true;
        [Tooltip("Si está desactivado, la secuencia no arranca al pulsar Play en el Editor (sí en la build).")]
        public bool PlayInEditor = true;
        [Tooltip("En el Editor empieza siempre desde el árbol, aunque la partida guardada ya tenga el inicio hecho.")]
        public bool RepeatInEditor = true;

        [Header("Inicio: árbol junto a la montaña")]
        [Tooltip("Nombre del árbol de la escena donde está recostado el protagonista.")]
        public string TreeName = "lush_green_tree_8";
        [Tooltip("Posición del árbol si no se encuentra por nombre.")]
        public Vector3 TreeFallback = new Vector3(-211.08f, 2.06f, -43.66f);
        [Tooltip("Lado del tronco donde se apoya (dirección horizontal desde el árbol); mira hacia ese lado.")]
        public Vector3 RestSide = new Vector3(0.6f, 0f, -0.75f);
        [Tooltip("Dirección en que mira la cámara del despertar: hacia la montaña del suroeste, con Ren de perfil delante.")]
        public Vector3 ShotDirection = new Vector3(-0.75f, 0f, -0.6f);
        [Tooltip("Separación extra entre la cápsula del jugador y la corteza (m).")]
        public float TrunkGap = 0.05f;

        [Header("Hueco para la animación de recostado (sin clip todavía)")]
        [Tooltip("Estado del Animator del protagonista mientras está recostado. Vacío o inexistente = de pie (reposo).")]
        public string RestingState = "";
        [Tooltip("Estado opcional al levantarse. Vacío o inexistente = se omite.")]
        public string StandUpState = "";
        [Tooltip("Duración del estado de levantarse (s).")]
        public float StandUpSeconds = 1.2f;

        [Header("Camino a la ciudad")]
        [Tooltip("Punto ante la puerta principal (Puerta_Principal está en z = -101,7).")]
        public Vector3 CityGate = new Vector3(0f, 0f, -110f);
        public float GateRadius = 9f;
        [Tooltip("Centro de la ciudad (fuente) y radio interior de la muralla: dentro cuenta como haber llegado a la puerta.")]
        public Vector3 CityCenter = Vector3.zero;
        public float CityRadius = 95f;

        [Header("Centro del pueblo")]
        [Tooltip("Donde se reúnen el capitán y los soldados: al sur de la fuente de la plaza (su borde está en z = -12).")]
        public Vector3 TownCenter = new Vector3(0f, 0f, -17.5f);
        [Tooltip("Distancia al capitán a la que empieza el diálogo.")]
        public float CenterRadius = 8f;
        [Tooltip("Reparto visual (capitán V2 y soldados). Sin asignar se usa el del Capítulo 1.")]
        public StoryCastVisuals Cast;

        [Header("Tutorial")]
        [Tooltip("Segundos que espera cada indicación antes de pasar a la siguiente (nunca bloquea).")]
        public float StepTimeout = 45f;

        public static AsteriaOpeningConfig Load() => Resources.Load<AsteriaOpeningConfig>(ResourcePath);
    }
}
