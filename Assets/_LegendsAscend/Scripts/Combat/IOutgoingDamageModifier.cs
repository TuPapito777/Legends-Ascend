namespace LegendsAscend.Combat
{
    /// <summary>
    /// Implemented by a component on (or above) a damage Source to scale every hit it deals. Health.TakeDamage is the
    /// single place that applies it, so basics and every ability share it (25-11-2026: Ascension transformation).
    /// Return 1 for no change. Values are clamped to [0, 10] by Health.
    /// </summary>
    public interface IOutgoingDamageModifier
    {
        float OutgoingDamageMultiplier { get; }
    }
}
