using System;

namespace LegendsAscend.Combat
{
    // Pure health rules: usable without a scene, physics or any presentation component.
    public sealed class HealthPool
    {
        public float Maximum { get; private set; }
        public void Resize(float max)
        {
            if(!IsFinite(max)||max<1)return;
            if(IsAlive)Current=Math.Max(1,Math.Min(max,Current+max-Maximum));
            Maximum=max;
        }
        public float Current { get; private set; }
        public bool IsAlive => Current > 0;
        public HealthPool(float maximum)
        {
            if (!IsFinite(maximum) || maximum <= 0) throw new ArgumentOutOfRangeException(nameof(maximum));
            Maximum = Current = maximum;
        }
        public HealthChange Damage(float amount)
        {
            float before = Current;
            if (IsFinite(amount) && amount > 0 && IsAlive) Current = Math.Max(0, Current - amount);
            return new HealthChange(before, Current);
        }
        public void RestoreFull() { Current = Maximum; }
        // Capped at Maximum; never revives a dead pool.
        public HealthChange Heal(float amount)
        {
            float before = Current;
            if (IsFinite(amount) && amount > 0 && IsAlive) Current = Math.Min(Maximum, Current + amount);
            return new HealthChange(before, Current);
        }
        public static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    public readonly struct HealthChange
    {
        public readonly float Before, After;
        public float Applied => Before - After;
        public bool WasKilled => Before > 0 && After <= 0;
        public HealthChange(float before, float after) { Before = before; After = after; }
    }
}
