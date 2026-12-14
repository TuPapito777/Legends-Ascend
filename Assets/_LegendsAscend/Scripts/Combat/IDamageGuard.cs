namespace LegendsAscend.Combat
{
    /// <summary>
    /// Optional active guard on a damage receiver (03-12: sword block of the protagonist). Health asks it before applying
    /// damage; returning true blocks the hit completely (no damage, no hit reaction). The guard decides direction/timing
    /// and plays its own block reaction; it never changes the attacker or the request.
    /// </summary>
    public interface IDamageGuard { bool TryGuard(DamageRequest request); }
}
