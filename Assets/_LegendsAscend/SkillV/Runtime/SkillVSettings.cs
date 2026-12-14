using UnityEngine;
using LegendsAscend.Vfx.Ascension;

namespace LegendsAscend.SkillV
{
    // Skill V (power slash) — presentation only. All values are PROVISIONAL and editable in the Inspector.
    // No damage, reactions, mana or definitive cooldown in this first implementation.
    [CreateAssetMenu(menuName = "Legends Ascend/Skills/Skill V Settings")]
    public sealed class SkillVSettings : ScriptableObject
    {
        [Header("Input (provisional)")]
        public string Binding = "<Keyboard>/v";
        [Min(0f)] public float Cooldown = 0.5f;

        [Header("Animation: Great Sword Slash retargeted (ArtSource/Animation/SkillV_PowerSlash)")]
        public AnimationClip Clip;
        [Tooltip("Source frames (30 fps) of the clip phases.")]
        public float RaiseStartFrame = 19f, StrikeStartFrame = 31f, VanishFrame = 39f;
        [Tooltip("Playback speed of the forward step (natural).")]
        [Range(0.1f, 3f)] public float ForwardSpeed = 1f;
        [Tooltip("Raising the sword: progressive slowdown from start to end speed (power accumulation).")]
        [Range(0.02f, 2f)] public float RaiseSpeedStart = 0.55f, RaiseSpeedEnd = 0.12f;
        [Tooltip("Downward strike: much faster.")]
        [Range(0.5f, 8f)] public float StrikeSpeed = 3.2f;
        [Min(0f)] public float BlendIn = 0.12f, BlendOut = 0.2f;
        [Tooltip("Forward travel (m) by source frame, extracted from the retarget report (root motion removed from the clip).")]
        public AnimationCurve ForwardTravel = AnimationCurve.Linear(1, 0, 45, 0.6f);

        [Header("Slash sequence (player invisible)")]
        [Min(0.2f)] public float SlashDuration = 1.1f;
        [Range(4, 80)] public int SlashCount = 22;
        [Range(0, 8)] public int OpeningArcs = 3;              // wide curved blade arcs that open the sequence
        [Range(0, 1)] public float ShortSegmentFraction = 0.15f; // short secondary cuts among the long ones
        [Min(0.02f)] public float SlashDrawSeconds = 0.06f;    // swipe speed of a single cut
        public Vector2 SlashLinger = new Vector2(0.5f, 0.9f);   // seconds a cut stays glowing before fading
        public Vector2 SlashWidth = new Vector2(0.022f, 0.055f); // x body height
        public Vector2 SlashDistance = new Vector2(2.5f, 8f);   // metres in front of the camera
        [ColorUsage(false, true)] public Color SlashHalo = new Color(1.2f, 0.08f, 3.0f);
        [ColorUsage(false, true)] public Color SlashCore = new Color(4.0f, 3.6f, 5.0f);
        [Range(0, 8)] public float SlashIntensity = 3.0f;
        [Range(0, 0.08f)] public float SlashDistortion = 0.012f;
        [Range(0, 40)] public float ScreenBoltsPerSecond = 16f;
        [Min(0.05f)] public float FinalSlashDelay = 0.12f;      // pause before the last, strongest cut
        [Range(1, 4)] public float FinalSlashScale = 2.4f;
        [Min(0.05f)] public float ImpactFrameSeconds = 0.1f;
        [Tooltip("Easy Impact Frame the instant the player vanishes (seconds).")]
        [Min(0.05f)] public float VanishImpactSeconds = 0.18f;
        [Min(0.05f)] public float EndFadeSeconds = 0.35f;
        [Header("Charge field")]
        [Min(1f)] public float PerimeterRadius = 16f;          // x body height: energy circle around the player
        [Min(0.05f)] public float PerimeterGrowSeconds = 0.35f;
        [Range(0, 6)] public float PerimeterIntensity = 2.4f;

        [Header("Camera (pull-back like the transformation eruption)")]
        [Tooltip("Slow pull-back while charging (x body height).")]
        [Range(0, 3)] public float ChargeDolly = 1.0f;
        [Tooltip("Sudden pull-back the moment the strike ends (x body height).")]
        [Range(0, 10)] public float StrikeDolly = 6.5f;
        [Min(0.03f)] public float StrikeDollySnapSeconds = 0.2f;

        [Header("Recovery")]
        [Tooltip("Visual restore after reappearing (lighting / cuts fade). Control is given back at the reappearance.")]
        [Min(0.1f)] public float RecoverSeconds = 0.8f;
        [Tooltip("If the player moves/attacks during the recovery, the end pose blends out this fast.")]
        [Min(0.02f)] public float InterruptBlendOut = 0.08f;

        [Header("Effects (variant profile of the transformation VFX: bigger and stronger)")]
        public AscensionVfxProfile EffectsProfile;
        [Range(0, 2)] public float ChargeDarkness = 1f;
        [Range(0, 1)] public float SilhouetteWhileCharging = 0.55f;
        [Tooltip("Scene darkening while the cuts play (lower = the scene stays readable).")]
        [Range(0, 1)] public float SlashDarkness = 0.45f;
        [Tooltip("Show the refractive shock dome on the two impacts.")]
        public bool ImpactDome = false;
    }
}
