using System;
using UnityEngine;

namespace LegendsAscend.Progression
{
    /// <summary>
    /// Provisional balance from GDD proposal v1.3 (approved for implementation 26-11-2026). Every value is editable and
    /// temporary; see Docs/PROGRESION_Y_GUARDADO.md. Plain data: no scene or Unity object references.
    /// </summary>
    [Serializable]
    public sealed class ProgressionTuning
    {
        [Header("Nivel")]
        [Min(1)] public int MaxLevel = 10;
        [Min(1)] public int FirstLevelXp = 100;       // XP from level 1 to 2
        [Min(0)] public int XpIncreasePerLevel = 150; // each following level costs this much more (100, 250, 400…)

        [Header("XP por derrota")]
        [Min(0)] public int CommonXp = 35;
        [Min(0)] public int EliteXp = 150;
        [Min(0)] public int BossXp = 700;

        [Header("Orbes (fracción del máximo)")]
        [Range(0f, 1f)] public float HealthOrbFraction = 0.30f;
        [Range(0f, 1f)] public float ManaOrbFraction = 0.40f;
        [Min(0f)] public float FixedOrbRespawnSeconds = 120f;
        [Range(0f, 1f)] public float DropOrbScale = 0.5f; // a dropped "small orb" restores this fraction of a map orb

        [Header("Drops de orbe")]
        [Range(0f, 1f)] public float CommonDropChance = 0.25f;
        [Range(0f, 1f)] public float EliteDropChance = 1f;
        [Range(0f, 1f)] public float BossDropChance = 1f;

        [Header("Fragmentos de Piedra")]
        [Range(1, 6)] public int SlotsPerAbility = 3;
        [Range(1, 10)] public int FragmentsPerStone = 3;          // forge cost of one Magic Stone
        [Min(0f)] public float DamagePerFragment = 0.10f;        // per slotted Magic Stone (name kept for saved assets)
        [Min(0f)] public float CcDurationPerFragment = 0.15f;
        [Min(1f)] public float CcDurationMultiplierCap = 1.45f;   // hard cap against stacking
        [Min(1f)] public float BossCcDurationMultiplierCap = 1.15f;
        [Min(0f)] public float FuryDamageBonus = 0.25f;
        [Range(0f, 1f)] public float LifeStealFraction = 0.15f;
        [Min(0f)] public float LifeStealCapPerUse = 15f;         // HP per ability use
        [Min(0f)] public float IgniteSeconds = 4f;
        [Range(0f, 1f)] public float IgniteSlow = 0.25f;
        [Range(0f, 1f)] public float IgniteDamageReduction = 0.15f;
        [Range(0f, 1f)] public float IgniteBossScale = 0.5f;

        public static ProgressionTuning Default() => new ProgressionTuning();

        /// <summary>Clamps every field to a safe range (NaN, negatives, inverted caps).</summary>
        public void Sanitize()
        {
            MaxLevel = Mathf.Clamp(MaxLevel, 1, 999);
            FirstLevelXp = Mathf.Max(1, FirstLevelXp);
            XpIncreasePerLevel = Mathf.Max(0, XpIncreasePerLevel);
            CommonXp = Mathf.Max(0, CommonXp); EliteXp = Mathf.Max(0, EliteXp); BossXp = Mathf.Max(0, BossXp);
            HealthOrbFraction = Frac(HealthOrbFraction); ManaOrbFraction = Frac(ManaOrbFraction);
            FixedOrbRespawnSeconds = NonNeg(FixedOrbRespawnSeconds); DropOrbScale = Frac(DropOrbScale);
            CommonDropChance = Frac(CommonDropChance); EliteDropChance = Frac(EliteDropChance); BossDropChance = Frac(BossDropChance);
            SlotsPerAbility = Mathf.Clamp(SlotsPerAbility, 1, 6);
            FragmentsPerStone = Mathf.Clamp(FragmentsPerStone, 1, 10);
            DamagePerFragment = NonNeg(DamagePerFragment); CcDurationPerFragment = NonNeg(CcDurationPerFragment);
            CcDurationMultiplierCap = Mathf.Max(1f, NonNeg(CcDurationMultiplierCap));
            BossCcDurationMultiplierCap = Mathf.Clamp(NonNeg(BossCcDurationMultiplierCap), 1f, CcDurationMultiplierCap);
            FuryDamageBonus = NonNeg(FuryDamageBonus); LifeStealFraction = Frac(LifeStealFraction);
            LifeStealCapPerUse = NonNeg(LifeStealCapPerUse); IgniteSeconds = NonNeg(IgniteSeconds);
            IgniteSlow = Frac(IgniteSlow); IgniteDamageReduction = Frac(IgniteDamageReduction); IgniteBossScale = Frac(IgniteBossScale);
        }

        static float Frac(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : Mathf.Clamp01(v);
        static float NonNeg(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : Mathf.Max(0f, v);
    }

    public enum EnemyRank { Common = 0, Elite = 1, Boss = 2 }
}
