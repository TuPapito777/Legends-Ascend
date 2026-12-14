using System;

namespace LegendsAscend.Progression
{
    /// <summary>Pure mana rules: no time-based regeneration. Only orbs, drops and the safe zone restore it.</summary>
    public sealed class ManaPool
    {
        public float Maximum { get; private set; }
        public float Current { get; private set; }

        public ManaPool(float maximum)
        {
            if (!IsFinite(maximum) || maximum <= 0) throw new ArgumentOutOfRangeException(nameof(maximum));
            Maximum = Current = maximum;
        }

        public bool CanSpend(float amount) => IsFinite(amount) && amount >= 0 && Current >= amount;

        /// <summary>All or nothing: returns false and spends nothing if there is not enough mana.</summary>
        public bool TrySpend(float amount)
        {
            if (!CanSpend(amount)) return false;
            Current -= amount;
            return true;
        }

        /// <summary>Returns the amount actually restored (capped at Maximum).</summary>
        public float Restore(float amount)
        {
            if (!IsFinite(amount) || amount <= 0) return 0;
            float before = Current;
            Current = Math.Min(Maximum, Current + amount);
            return Current - before;
        }

        public void Resize(float max)
        {
            if(!IsFinite(max)||max<1)return;
            Current=Math.Max(0,Math.Min(max,Current+max-Maximum));
            Maximum=max;
        }

        public void RestoreFull() { Current = Maximum; }

        /// <summary>Loads a saved value, clamped to [0, Maximum]. NaN becomes full.</summary>
        public void SetCurrent(float value) { Current = IsFinite(value) ? Math.Max(0, Math.Min(Maximum, value)) : Maximum; }

        static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    }
}
