using UnityEngine;

namespace LegendsAscend.Vfx.Screen
{
    public enum ScreenFxQuality { Low, High }

    [CreateAssetMenu(menuName = "Legends Ascend/VFX/Screen FX Profile")]
    public sealed class ScreenFxProfile : ScriptableObject
    {
        [ColorUsage(false, true)] public Color Violet = new Color(0.65f, 0.035f, 2.4f, 1);
        [ColorUsage(false, true)] public Color FlashColor = new Color(1.3f, 0.45f, 2.3f, 1);
        public Color EdgeBlack = new Color(0.008f, 0.002f, 0.015f, 1);
        public Color AccentRed = new Color(0.16f, 0.003f, 0.025f, 1);
        public bool Lines = true, Flash = true, Vignette = true, Rays = true;
        public bool Impact = true, PointLight = true, Grain = false, Aberration = false;
        public ScreenFxQuality Quality = ScreenFxQuality.High;
        [Range(8, 160)] public float LineDensity = 72;
        [Range(0, 4)] public float LineIntensity = 1.2f;
        [Range(0, 4)] public float RayIntensity = 0.8f;
        [Range(0, 4)] public float FlashIntensity = 0.35f;
        [Range(0, 0.5f)] public float VignetteIntensity = 0.25f;
        [Range(0, 1)] public float ImpactIntensity = 0.45f;
        [Range(1, 3)] public int ImpactFrames = 2;
        [Min(0.01f)] public float FlashDuration = 0.065f;
        [Min(0.01f)] public float DecayDuration = 0.4f;
        [Min(0.01f)] public float AppearanceRise = 0.14f;
        [Range(0, 1)] public float MovingScale = 0.4f;
        [Min(0.01f)] public float MovingDecay = 0.18f;
        [Min(0)] public float LightIntensity = 16;
        [Min(0.01f)] public float LightRange = 6;
        [Range(0, 0.1f)] public float GrainIntensity = 0.015f;
        [Range(0, 0.02f)] public float AberrationAmount = 0.003f;
        [Tooltip("Viewport fallback when the grip is behind camera. Values are provisional.")]
        public Vector2 DefaultCenter = new Vector2(0.5f, 0.5f);
    }
}
