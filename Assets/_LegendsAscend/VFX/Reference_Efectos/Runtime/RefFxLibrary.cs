using UnityEngine;

namespace LegendsAscend.Vfx.ReferenceEfectos
{
    // Shaders of the "efectos" reference look, kept in Resources so they are included in builds.
    // Pure presentation: nothing here reads or changes gameplay.
    [CreateAssetMenu(menuName = "Legends Ascend/VFX/Reference Efectos Library")]
    public sealed class RefFxLibrary : ScriptableObject
    {
        public const string ResourcePath = "ReferenceEfectos/RefFxLibrary";
        public Shader Energy, Glow, Shadow;
        [Tooltip("Shared CombatFX screen warp (refraction ring + radial blur). Optional.")]
        public Shader ScreenWarp;

        [Header("Palette (HDR, provisional; 03-12-2026 purple: white-lilac core, intense purple halo, no cyan)")]
        [ColorUsage(true, true)] public Color Halo = new Color(2.6f, 0.30f, 5.4f, 1f);
        [ColorUsage(true, true)] public Color Core = new Color(8.5f, 6.5f, 10f, 1f);
        [ColorUsage(true, true)] public Color Deep = new Color(0.70f, 0.04f, 1.7f, 1f);
        [ColorUsage(true, true)] public Color Wind = new Color(2.5f, 1.7f, 3.2f, 1f);
        public Color Smoke = new Color(0.060f, 0.035f, 0.075f, 0.55f);
        public Color Ink = new Color(0.008f, 0.004f, 0.012f, 0.93f);

        [Header("Budgets")]
        [Range(16, 160)] public int MaxLines = 110;
        [Range(4, 48)] public int MaxQuads = 40;
        [Range(2, 24)] public int MaxMeshes = 18;
        [Range(1, 8)] public int MaxLights = 5;
    }
}
