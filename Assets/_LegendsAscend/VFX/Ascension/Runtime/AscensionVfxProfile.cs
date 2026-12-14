using UnityEngine;

namespace LegendsAscend.Vfx.Ascension
{
    // Editable data for the V4 golden transformation VFX. All values are PROVISIONAL (art pass pending).
    // Times are seconds from the start; when the definitive animation arrives, align these keys to its events
    // or drive AscensionTransformation in External mode with the clip's normalized time.
    [CreateAssetMenu(menuName = "Legends Ascend/VFX/Ascension VFX Profile")]
    public sealed class AscensionVfxProfile : ScriptableObject
    {
        [Header("Timeline (s, provisional — big-aura phase shortened 24-11 by user request)")]
        [Min(0.5f)] public float Duration = 4.6f;
        [Min(0.1f)] public float GatherEnd = 1.35f;       // energy accumulation, darkening, ground glow
        [Min(0.1f)] public float FlashAt = 1.35f;         // first white flash + vertical beam
        [Min(0.1f)] public float EruptionEnd = 2.5f;      // lightning columns, orbit rings, shockwaves
        [Min(0.1f)] public float ExplosionAt = 4.0f;      // final burst + impact frame
        [Min(0.05f)] public float ImpactFrameSeconds = 0.08f;
        public float[] ShockwaveTimes = { 1.35f, 1.65f, 2.0f, 2.5f, 4.0f };
        [Tooltip("Black Easy Impact Frame right before the aura erupts (seconds before FlashAt) and its length.")]
        [Min(0f)] public float DarkImpactLead = 0.14f;
        [Min(0.02f)] public float DarkImpactSeconds = 0.12f;
        [Tooltip("Black variant of Easy Impact Frames (user request 24-11): writes 0 to its Invert channel (pack default 1 = white).")]
        public bool DarkImpactInvert = true;

        [Header("After the transformation (user decision 24-11: only lightning + glowing tattoos remain)")]
        public bool KeepPersistentAura = false;   // body-hugging black/purple flame aura
        public bool KeepPersistentFog = false;    // dark fog + purple wisps from the body
        [Tooltip("Lightning arcs kept after the transformation: density (0-1), brightness and thickness.")]
        [Range(0, 1)] public float PersistentLightning = 0.4f;
        [Range(0, 4)] public float PersistentLightningBoost = 1.7f;
        [Range(0.5f, 3f)] public float PersistentLightningWidth = 1.6f;
        [ColorUsage(false, true)] public Color PersistentBoltColor = new Color(2.2f, 0.25f, 4.5f);
        [Tooltip("Everything that glows after the transformation glows purple (user request 24-11): body rim and tattoos.")]
        [ColorUsage(false, true)] public Color PersistentGlowColor = new Color(2.4f, 0.35f, 4.8f);
        [Range(0, 4)] public float PersistentRimGlow = 0.5f;

        [Header("Scale (multiples of measured body height)")]
        [Min(0.1f)] public float AuraHeight = 2.7f;
        [Min(0.1f)] public float AuraRadius = 0.85f;
        [Min(0.1f)] public float PersistentAuraScale = 0.48f;   // height of the persistent aura (x AuraHeight)
        [Tooltip("Radius of the persistent aura relative to the transformation aura: it hugs the body (user request 24-11).")]
        [Range(0.2f, 1f)] public float PersistentAuraRadius = 0.5f;
        [Min(0.1f)] public float ColumnRadiusMin = 0.7f, ColumnRadiusMax = 2.6f, ColumnHeight = 5.5f;
        [Min(0.1f)] public float ShockwaveRadius = 5f, ExplosionShockwaveRadius = 9f;
        [Min(0.1f)] public float GroundGlowRadius = 3.2f;

        [Header("Energy palette (reference video: violet / purple / magenta / electric blue)")]
        [ColorUsage(false, true)] public Color ChargeEdge = new Color(0.45f, 0.22f, 3.2f);
        [ColorUsage(false, true)] public Color ChargeMid = new Color(1.7f, 0.12f, 3.0f);
        [ColorUsage(false, true)] public Color ChargeCore = new Color(2.6f, 0.35f, 3.0f);
        [ColorUsage(false, true)] public Color ChargeBolt = new Color(0.8f, 0.55f, 4.0f);
        [ColorUsage(false, true)] public Color ChargeBoltRed = new Color(2.6f, 0.25f, 3.4f);
        [ColorUsage(false, true)] public Color ChargeGround = new Color(1.7f, 0.12f, 2.8f);
        [ColorUsage(false, true)] public Color ChargeLight = new Color(0.6f, 0.18f, 1f);

        [Header("Golden palette (character appearance; energy uses it only by FinalAuraGold)")]
        [Tooltip("0 = energy and persistent aura stay purple like the reference video; 1 = energy turns fully gold.")]
        [Range(0, 1)] public float FinalAuraGold = 0f;
        [Tooltip("Tattoo glow once ascended. User decision 24-11: purple, like the energy.")]
        [ColorUsage(false, true)] public Color TattooAscended = new Color(3.2f, 0.45f, 6.0f);
        [ColorUsage(false, true)] public Color GoldEdge = new Color(1.8f, 0.45f, 0.03f);
        [ColorUsage(false, true)] public Color GoldMid = new Color(3.4f, 1.8f, 0.3f);
        [ColorUsage(false, true)] public Color GoldCore = new Color(5.0f, 3.4f, 1.0f);
        [ColorUsage(false, true)] public Color GoldBolt = new Color(4.0f, 2.6f, 0.6f);
        [ColorUsage(false, true)] public Color GoldLight = new Color(1f, 0.72f, 0.28f);

        [Header("Intensity")]
        [Range(0, 4)] public float AuraIntensity = 1.6f;
        [Range(0, 1)] public float PersistentAuraIntensity = 0.6f;
        [Tooltip("Persistent aura: black tongues, purple only on the rims (user request 24-11).")]
        [Range(0, 1)] public float PersistentAuraBlack = 0.95f;
        [Tooltip("Dark backing of the persistent aura (0 = fully additive/light, 1 = deep dark tongues).")]
        [Range(0, 1)] public float PersistentAuraDarkness = 0.85f;
        [Tooltip("Optional dark decal on the ground under the aura. Off by default: the user wanted a dark FOG instead.")]
        [Range(0, 1)] public float GroundDarkness = 0f;
        [Tooltip("Solid dark root at the base of the aura flames.")]
        [Range(0, 1)] public float AuraRootDarkness = 0.85f;
        [Header("Dark fog emitted from the body (bones), darkens the surroundings")]
        [Range(0, 1)] public float FogDarkness = 0.92f;
        [ColorUsage(false, true)] public Color FogEdgeColor = new Color(0.6f, 0.08f, 1.2f);
        [Range(0, 8)] public float FogEdgeIntensity = 0.55f;
        [Range(0, 200)] public float FogRate = 60f, TransformationFogRate = 70f;
        [Min(0.05f)] public float FogSizeMin = 0.28f, FogSizeMax = 0.5f;   // x body height
        [Range(0, 300)] public float WispRate = 70f;
        [Range(0, 6)] public float LightningIntensity = 2.2f;
        [Range(0, 6)] public float GroundIntensity = 1.6f;
        [Range(0, 60)] public float PointLightIntensity = 10f;
        [Range(0, 1)] public float EnvironmentDarkening = 0.9f;   // sun/ambient reduction at climax
        [Range(-4, 0)] public float ClimaxExposure = -1.4f;
        [Range(0, 8)] public float ClimaxBloom = 1.2f;
        [Range(0, 4)] public float PersistentBloom = 0.5f;
        [Range(0, 0.08f)] public float Distortion = 0.03f;
        [Range(0, 1)] public float CharacterSilhouette = 0.75f;   // body darkening while veins glow (reference 2.8–4.7 s)
        [Range(0, 4)] public float TattooIntensity = 1.0f;
        [Range(0, 4)] public float PersistentTattoo = 1.6f;

        [Header("Camera / screen")]
        [Range(0, 0.08f)] public float MaxShake = 0.06f;
        [Range(0, 10)] public float ExplosionFovPunch = 5f;
        [Tooltip("Camera pull-back (multiples of body height): slow during the charge, sudden when the aura erupts.")]
        [Range(0, 3)] public float GatherDolly = 0.5f;
        [Range(0, 6)] public float EruptionDolly = 2.2f;
        [Min(0.05f)] public float DollySnapSeconds = 0.14f;
        [Min(0.1f)] public float DollyReturnSeconds = 1.1f;
        [Tooltip("Camera smoothing (s): pulling back (short = punchy) and returning (long = soft, never a jump).")]
        [Min(0.01f)] public float DollyOutSmooth = 0.06f;
        [Min(0.01f)] public float DollyReturnSmooth = 0.3f;
        [Tooltip("Maximum return speed of the camera (body heights/s, provisional).")]
        [Min(0.5f)] public float DollyReturnMaxSpeed = 8f;
        [Tooltip("Light tremble (0-1 of MaxShake) while the camera is thrown back; reaches full at this pull-back speed (body heights/s).")]
        [Range(0, 1)] public float DollyShake = 0.5f;
        [Min(0.1f)] public float DollyShakeVelocity = 10f;
        [Range(0, 1)] public float ScreenVignette = 0.85f;
        [Range(0, 1)] public float ScreenSlashes = 0.25f;
        [Range(0, 3)] public float FlashStrength = 1.0f;

        [Header("Budgets")]
        [Range(0, 24)] public int ColumnBolts = 12;
        [Range(0, 16)] public int ArcBolts = 8;
        [Range(0, 4)] public int OrbitRings = 3;

        [Header("Clean look multipliers (03-12 user: \"está muy cargado\"; 1 = unchanged)")]
        [Range(0, 1)] public float SpeedLinesScale = 1f;
        [Range(0, 1)] public float DarkRaysScale = 1f;
        [Range(0, 1)] public float BeamScale = 1f;
        [Range(0, 1)] public float StreamsScale = 1f;
        [Range(0, 600)] public int MaxStreamParticles = 420;
    }
}
