namespace LegendsAscend.Progression
{
    /// <summary>
    /// Stable ability ids used by Stone Fragments (save data and the TowerHud panel, agreed 26-11-2026) and the
    /// mapping from the AttackName that each ability writes in its DamageRequest.
    /// </summary>
    public static class AbilityIds
    {
        public const string Combo = "ability.combo";   // left-click combo ("Sword.Basic1..3")
        public const string Flash = "ability.flash";   // C ("SwordFlash.Cut1..3")
        public const string Throw = "ability.throw";   // Z ("SwordThrow", "SwordThrow.Final")
        public const string Charge = "ability.charge"; // X (deals no damage itself: fragments have no effect yet)
        public const string Power = "ability.skillv";   // V ("SkillV.Cut", "SkillV.Final")

        public static readonly string[] All = { Combo, Flash, Throw, Charge, Power };

        /// <summary>Ability id for a damage AttackName, or null when it is not a fragment-capable ability.</summary>
        public static string FromAttack(string attackName)
        {
            if (string.IsNullOrEmpty(attackName)) return null;
            if (attackName.StartsWith("Sword.Basic") || Combat.Powers.Dragon.DragonBasicCombo.IsDragonHit(attackName)) return Combo;
            if (attackName.StartsWith("SwordFlash")) return Flash;
            if (attackName.StartsWith("SwordThrow")) return Throw;
            if (attackName.StartsWith("SwordCharge")) return Charge;
            if (attackName.StartsWith("SkillV")) return Power;
            return null;
        }
    }
}
