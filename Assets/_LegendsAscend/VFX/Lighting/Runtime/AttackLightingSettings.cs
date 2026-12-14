using UnityEngine;

namespace LegendsAscend.Vfx.Lighting
{
    [CreateAssetMenu(menuName = "Legends Ascend/VFX/Attack Lighting Settings")]
    public sealed class AttackLightingSettings : ScriptableObject
    {
        [ColorUsage(false, true)] public Color Violet = new Color(.65f, .12f, 1f);
        [Min(0)] public float BladeIntensity = 7f, ChargedIntensity = 10f;
        [Min(0)] public float ImpactIntensity = 20f, CriticalIntensity = 28f, ZIntensity = 30f;
        [Min(1)] public float ThirdCutMultiplier = 1.4f;
        [Range(.1f, 5)] public float BladeRange = 3.5f, ImpactRange = 4f;
        [Min(.01f)] public float AttackRise = .035f, AttackFade = .18f, ImpactDuration = .16f;
        [Tooltip("Subida del destello de impacto (s): el daño se aplica ~0,05 s antes de la pasada visible de la hoja.")]
        [Min(0)] public float ImpactRise = .04f;
        [Min(.01f)] public float BladeSpeedForPeak = 9f;
        [Range(0, 1)] public float PhaseFloor = .55f;
        [Tooltip("Local to SummonedWeapon, taken from this scene's BladeRibbon endpoints.")]
        public Vector3 BladePoint = new Vector3(0, .34345f, 0);
        public LayerMask WallMask = ~0;
        [Min(.001f)] public float WallClearance = .04f;
        [Range(.05f, 2)] public float NearWallMinimumRange = 1f;
        [Tooltip("Junto a una pared la luz llega a la pared y solo este margen más allá (la pared se ilumina; apenas pasa al otro lado). Provisional.")]
        [Min(0)] public float WallSpill = 1.2f;
        [Tooltip("Separación (m) de la luz respecto a una pared cuando la hoja entra en ella.")]
        [Min(0)] public float WallOffset = .2f;
        [Min(0)] public float EmissionBoost = 2f;
    }
}
