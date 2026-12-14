using UnityEngine;

namespace LegendsAscend.Vfx.Ascension
{
    // Datos editables del aura corporal persistente del Ascenso (referencia: "referencia aura.mp4"): lenguas de energía
    // morada pegadas a la silueta, humo negro, brasas, escombros que suben y luz morada dinámica. Valores provisionales.
    [CreateAssetMenu(menuName = "Legends Ascend/VFX/Ascension Body Aura Profile")]
    public sealed class AscensionBodyAuraProfile : ScriptableObject
    {
        [Header("Materiales")]
        public Material FlameMaterial;
        public Material TongueMaterial;
        public Material SmokeMaterial;
        public Material EmberMaterial;
        public Material DebrisMaterial;
        public Material GroundGlowMaterial;
        [Tooltip("Cáscara de silueta (malla del cuerpo inflada): contorno continuo de llamas moradas.")]
        public Material ShellMaterial;
        [Tooltip("Cáscara oscura: lenguas de humo negro entre las llamas.")]
        public Material ShellDarkMaterial;
        [Header("Cáscara de silueta")]
        [Tooltip("Segundos de deriva que se convierten en desplazamiento de la cáscara al moverse (inclinación hacia atrás).")]
        public float ShellDriftSeconds = 0.12f;

        [Header("Activación")]
        [Tooltip("Segundos de fundido de entrada/salida del aura.")]
        [Min(0.01f)] public float FadeIn = 0.35f, FadeOut = 0.3f;
        [Tooltip("Empieza durante la transformación desde la explosión final (si no, solo en Ascended).")]
        public bool StartAtExplosion = true;
        [Tooltip("Segundo de la transformación desde el que se muestra el aura (03-12, usuario: usar el aura de después también durante la transformación). -1 = usa StartAtExplosion.")]
        public float StartAtTime = -1f;
        [Tooltip("Tamaño del aura durante la transformación (x grosor, tamaño, subida y cantidad de llamas); vuelve a 1 al terminar. 1 = sin cambio. Provisional.")]
        [Range(1f, 3f)] public float TransformScale = 1f;
        [Tooltip("Segundos en volver al tamaño normal al terminar la transformación.")]
        [Min(0.05f)] public float TransformSettle = 0.6f;

        [Header("Silueta (todo se escala con la altura del cuerpo)")]
        [Tooltip("Grosor relativo del aura alrededor de los huesos (x radio de cada segmento).")]
        [Range(0.5f, 2.5f)] public float BodyThickness = 1.15f;
        [Tooltip("Peso de emisión de cabeza/torso/hombros frente a piernas (la referencia concentra el aura arriba).")]
        [Range(0f, 1f)] public float LegWeight = 0.35f;
        [Tooltip("0 = las lenguas salen en todas direcciones; 1 = solo en el contorno visto desde la cámara (no tapan cara ni pecho).")]
        [Range(0f, 1f)] public float SilhouetteBias = 0.8f;

        [Header("Llamas (energía morada)")]
        public float FlameRate = 190f;
        public Vector2 FlameLifetime = new Vector2(0.28f, 0.46f);
        [Tooltip("Tamaño x altura del cuerpo.")]
        public Vector2 FlameSize = new Vector2(0.18f, 0.32f);
        public Vector2 FlameRise = new Vector2(0.5f, 1.2f);
        [ColorUsage(true, true)] public Color FlameTint = Color.white;
        [Header("Lenguas largas (estrías verticales)")]
        public float TongueRate = 55f;
        public Vector2 TongueLifetime = new Vector2(0.22f, 0.34f);
        public Vector2 TongueSize = new Vector2(0.16f, 0.26f);
        public Vector2 TongueRise = new Vector2(1.0f, 1.8f);
        [Header("Humo negro")]
        public float SmokeRate = 60f;
        public Vector2 SmokeLifetime = new Vector2(0.45f, 0.8f);
        public Vector2 SmokeSize = new Vector2(0.22f, 0.4f);
        public Vector2 SmokeRise = new Vector2(0.35f, 0.8f);
        [Tooltip("Fracción del humo que nace en brazos y piernas y cae como estrías oscuras.")]
        [Range(0f, 1f)] public float SmokeLimbBias = 0.45f;
        [Header("Brasas y motas")]
        public float EmberRate = 26f;
        public Vector2 EmberLifetime = new Vector2(0.6f, 1.1f);
        public Vector2 EmberSize = new Vector2(0.018f, 0.04f);
        public Vector2 EmberRise = new Vector2(1.2f, 2.4f);
        [ColorUsage(true, true)] public Color EmberColor = new Color(2.2f, 0.6f, 4.5f, 1f);
        [Range(0f, 1f)] public float DarkEmberFraction = 0.35f;
        [Header("Suelo: rocas lanzadas (solo en el suelo; color del suelo)")]
        public float DebrisRate = 12f;
        public Vector2 DebrisLifetime = new Vector2(0.9f, 1.6f);
        [Tooltip("Tamaño x altura del cuerpo.")]
        public Vector2 DebrisSize = new Vector2(0.05f, 0.13f);
        [Tooltip("Velocidad de subida y hacia fuera (m/s) al salir despedidas.")]
        public Vector2 DebrisRise = new Vector2(1.4f, 3.2f);
        public Vector2 DebrisOutward = new Vector2(0.4f, 1.8f);
        [Tooltip("Gravedad de las rocas (caen en arco y rebotan en el suelo).")]
        public float DebrisGravity = 0.45f;
        public bool UseGroundColor = true;
        [Header("Suelo: polvo con viento")]
        public Material DustMaterial;
        public float DustRate = 20f;
        public Vector2 DustLifetime = new Vector2(1.0f, 1.8f);
        public Vector2 DustSize = new Vector2(0.45f, 0.95f);
        [Tooltip("Velocidad con que el polvo rueda hacia fuera (m/s) y remolino tangencial (m/s).")]
        public Vector2 DustOutward = new Vector2(0.8f, 1.8f);
        public float DustSwirl = 0.9f;
        [Tooltip("Altura del centro de cada nube (x su tamaño): bajo = pegado al suelo; muy bajo corta la nube con el piso.")]
        [Range(0.15f, 0.5f)] public float DustLift = 0.24f;
        public Color DustColor = new Color(0.86f, 0.82f, 0.78f, 0.5f);
        [Range(0f, 1f)] public float DustGroundTint = 0.35f;
        [Header("Suelo: estelas de viento que giran")]
        public Material WindMaterial;
        public float WindRate = 9f;
        public Vector2 WindLifetime = new Vector2(0.35f, 0.6f);
        public Vector2 WindRadius = new Vector2(0.45f, 1.2f);
        public Vector2 WindSpeed = new Vector2(2.5f, 4.5f);
        [Tooltip("Giro de las estelas alrededor de los pies (rad/s).")]
        public float WindOrbit = 3.5f;
        [Tooltip("Longitud de la estela (fracción de la vida de la partícula).")]
        [Range(0.05f, 1f)] public float WindTrail = 0.45f;
        public Vector2 WindSize = new Vector2(0.025f, 0.05f);
        [ColorUsage(true, true)] public Color WindColor = new Color(1.1f, 1.05f, 1.15f, 1f);
        [Tooltip("Radio del anillo de escombros alrededor de los pies (x altura del cuerpo).")]
        public Vector2 DebrisRing = new Vector2(0.35f, 0.95f);
        [Tooltip("Por encima de esta velocidad (m/s) dejan de salir escombros (corriendo se levantan menos).")]
        public float DebrisMaxSpeed = 3f;

        [Header("Movimiento")]
        [Tooltip("Deriva hacia atrás (m/s) por cada m/s de velocidad del personaje.")]
        public float DragPerSpeed = 0.22f;
        [Tooltip("Deriva máxima hacia atrás (m/s).")]
        public float MaxDrag = 2.4f;
        [Tooltip("Rapidez (1/s) con que la deriva sigue a la velocidad (sin saltos al arrancar/parar).")]
        public float DragSharpness = 9f;
        [Tooltip("Wall Run: empuje (m/s) que separa la energía de la pared y distancia del sondeo (m).")]
        public float WallPush = 0.9f, WallProbe = 0.9f;

        [Header("Luz morada dinámica")]
        [ColorUsage(false, true)] public Color LightColor = new Color(0.62f, 0.18f, 1f);
        public float LightIntensity = 3.2f, LightRange = 3.6f;
        [Tooltip("Luz baja para el charco de luz en el suelo / la pared.")]
        public float GroundLightIntensity = 2.2f, GroundLightRange = 2.2f;
        [Range(0f, 1f)] public float LightFlicker = 0.35f;
        [Tooltip("Escala de la luz con una pared cercana (evita la mancha brillante en el muro durante el Wall Run).")]
        [Range(0f, 1f)] public float WallLightScale = 0.4f;
        public float LightFlickerSpeed = 9f;
        [Header("Brillo del suelo")]
        [Tooltip("Diámetro (x altura del cuerpo) y altura máxima (m) a la que aún se ve.")]
        public float GroundGlowSize = 1.9f, GroundGlowMaxHeight = 2.5f;
        [ColorUsage(true, true)] public Color GroundGlowColor = new Color(0.9f, 0.25f, 1.8f, 1f);

        [Header("Rendimiento")]
        public int MaxFlames = 160, MaxSmoke = 80, MaxEmbers = 60, MaxDebris = 40, MaxDust = 60, MaxWind = 30;
    }
}
