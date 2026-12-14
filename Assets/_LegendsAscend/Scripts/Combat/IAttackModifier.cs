namespace LegendsAscend.Combat
{
    /// <summary>
    /// Implemented by a component on (or above) a damage Source that scales hits by attack (e.g. Stone Fragments per
    /// ability, 26-11-2026) and reacts to the damage actually dealt (life steal, curses). Health.TakeDamage is the only
    /// caller. Return 1 for no change; Health clamps the multiplier to [0, 10].
    /// </summary>
    public interface IAttackModifier
    {
        float AttackMultiplier(in DamageRequest request, Health target);
        void AfterDamage(in DamageReport report, Health target);
    }
}
