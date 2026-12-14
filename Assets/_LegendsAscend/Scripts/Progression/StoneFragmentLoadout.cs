using System;
using System.Collections.Generic;

namespace LegendsAscend.Progression
{
    /// <summary>Bonus chosen when every slot of one ability holds a Magic Stone.</summary>
    public enum Resonance { None = 0, LifeSteal = 1, IgneousCurse = 2, Fury = 3 }

    /// <summary>
    /// Pure inventory rules for Stone Fragments and Magic Stones (GDD v1.3 §3; forge requested by the user 27-11-2026).
    /// Fragments are raw loot; <see cref="ForgeStone"/> turns <see cref="FragmentsPerStone"/> of them into one Magic Stone.
    /// Stones are a pool (owned = free + slotted) placed in abilities (stable ids, <see cref="AbilityIds"/>), at most
    /// <see cref="SlotsPerAbility"/> each. Each stone gives what one slotted fragment gave before (+10 % damage, +15 % CC);
    /// with every slot full one Resonance can be chosen. Forging is one-way. Where reassignment is allowed is decided by
    /// the caller (PlayerProgression). Counts are capped and multipliers bounded against unlimited stacking.
    /// </summary>
    public sealed class StoneFragmentLoadout
    {
        public const int MaxCount = 999;

        readonly ProgressionTuning tuning;
        readonly Dictionary<string, int> slotted = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly Dictionary<string, Resonance> resonance = new Dictionary<string, Resonance>(StringComparer.Ordinal);

        /// <summary>Unforged Stone Fragments.</summary>
        public int Fragments { get; private set; }
        /// <summary>Magic Stones owned (free + slotted).</summary>
        public int Stones { get; private set; }
        public int SlottedStones { get; private set; }
        public int FreeStones => Stones - SlottedStones;
        public int SlotsPerAbility => tuning.SlotsPerAbility;
        public int FragmentsPerStone => tuning.FragmentsPerStone;
        public bool CanForge => Fragments >= tuning.FragmentsPerStone && Stones < MaxCount;
        public event Action Changed;

        public StoneFragmentLoadout(ProgressionTuning tuning)
        {
            this.tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        }

        public static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 64) return false;
            foreach (char c in id)
                if (!(char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-')) return false;
            return true;
        }

        public void AddFragments(int amount)
        {
            if (amount <= 0) return;
            Fragments = (int)Math.Min((long)Fragments + amount, MaxCount);
            Changed?.Invoke();
        }

        /// <summary>Direct stone reward (debug, future chests). Normal loot gives fragments.</summary>
        public void AddStones(int amount)
        {
            if (amount <= 0) return;
            Stones = (int)Math.Min((long)Stones + amount, MaxCount);
            Changed?.Invoke();
        }

        /// <summary>Spends <see cref="FragmentsPerStone"/> fragments for one free Magic Stone.</summary>
        public bool ForgeStone()
        {
            if (!CanForge) return false;
            Fragments -= tuning.FragmentsPerStone; Stones++;
            Changed?.Invoke(); return true;
        }

        /// <summary>Forges as many stones as possible; returns how many. Raises Changed once.</summary>
        public int ForgeAll()
        {
            int n = 0;
            while (CanForge) { Fragments -= tuning.FragmentsPerStone; Stones++; n++; }
            if (n > 0) Changed?.Invoke();
            return n;
        }

        public int StonesIn(string abilityId) => abilityId != null && slotted.TryGetValue(abilityId, out int n) ? n : 0;
        public bool IsFull(string abilityId) => StonesIn(abilityId) >= tuning.SlotsPerAbility;
        public Resonance ResonanceOf(string abilityId) =>
            IsFull(abilityId) && resonance.TryGetValue(abilityId, out var r) ? r : Resonance.None;

        public bool TrySlotStone(string abilityId)
        {
            if (!IsValidId(abilityId) || FreeStones <= 0 || IsFull(abilityId)) return false;
            slotted[abilityId] = StonesIn(abilityId) + 1; SlottedStones++;
            Changed?.Invoke(); return true;
        }

        /// <summary>Returns one stone to the free pool; the ability loses its Resonance because it is no longer full.</summary>
        public bool TryUnslotStone(string abilityId)
        {
            int n = StonesIn(abilityId);
            if (n <= 0) return false;
            if (n == 1) slotted.Remove(abilityId); else slotted[abilityId] = n - 1;
            resonance.Remove(abilityId); SlottedStones--;
            Changed?.Invoke(); return true;
        }

        public bool TrySetResonance(string abilityId, Resonance value)
        {
            if (!IsFull(abilityId) || !Enum.IsDefined(typeof(Resonance), value)) return false;
            if (value == Resonance.None) resonance.Remove(abilityId); else resonance[abilityId] = value;
            Changed?.Invoke(); return true;
        }

        public float DamageMultiplier(string abilityId)
        {
            float m = 1f + tuning.DamagePerFragment * StonesIn(abilityId);
            if (ResonanceOf(abilityId) == Resonance.Fury) m += tuning.FuryDamageBonus;
            return m;
        }

        public float CcDurationMultiplier(string abilityId, bool targetIsBoss)
        {
            float cap = targetIsBoss ? tuning.BossCcDurationMultiplierCap : tuning.CcDurationMultiplierCap;
            return Math.Min(cap, 1f + tuning.CcDurationPerFragment * StonesIn(abilityId));
        }

        /// <summary>HP healed by Life Steal for one ability use that dealt <paramref name="damageDealt"/>.</summary>
        public float LifeStealFor(string abilityId, float damageDealt)
        {
            if (ResonanceOf(abilityId) != Resonance.LifeSteal || float.IsNaN(damageDealt) || damageDealt <= 0) return 0;
            return Math.Min(tuning.LifeStealCapPerUse, damageDealt * tuning.LifeStealFraction);
        }

        /// <summary>(abilityId, stones) for every ability with at least one stone.</summary>
        public IEnumerable<KeyValuePair<string, int>> Assignments => slotted;

        public IEnumerable<KeyValuePair<string, Resonance>> Resonances
        {
            get { foreach (var r in resonance) if (IsFull(r.Key)) yield return r; }
        }

        /// <summary>
        /// Rebuilds from save data. Invalid ids, counts above the slot limit and assignments beyond the owned stones are
        /// discarded; resonances are kept only on full abilities.
        /// </summary>
        public void Restore(int fragments, int stones, IEnumerable<KeyValuePair<string, int>> assignments, IEnumerable<KeyValuePair<string, Resonance>> resonances)
        {
            slotted.Clear(); resonance.Clear();
            Fragments = Math.Max(0, Math.Min(fragments, MaxCount));
            Stones = Math.Max(0, Math.Min(stones, MaxCount)); SlottedStones = 0;
            if (assignments != null)
                foreach (var a in assignments)
                {
                    if (!IsValidId(a.Key) || slotted.ContainsKey(a.Key)) continue;
                    int n = Math.Min(Math.Min(a.Value, tuning.SlotsPerAbility), FreeStones);
                    if (n <= 0) continue;
                    slotted[a.Key] = n; SlottedStones += n;
                }
            if (resonances != null)
                foreach (var r in resonances)
                    if (r.Value != Resonance.None && IsFull(r.Key) && Enum.IsDefined(typeof(Resonance), r.Value) && !resonance.ContainsKey(r.Key))
                        resonance[r.Key] = r.Value;
            Changed?.Invoke();
        }

        // ---- Pre-forge names (v1 API, 26-11-2026). Kept so existing callers compile; they now act on stones. ----
        [Obsolete("Use Stones")] public int Owned => Stones;
        [Obsolete("Use SlottedStones")] public int Slotted => SlottedStones;
        [Obsolete("Use FreeStones")] public int Free => FreeStones;
        [Obsolete("Use StonesIn")] public int FragmentsIn(string abilityId) => StonesIn(abilityId);
        [Obsolete("Use TrySlotStone")] public bool TrySlot(string abilityId) => TrySlotStone(abilityId);
        [Obsolete("Use TryUnslotStone")] public bool TryUnslot(string abilityId) => TryUnslotStone(abilityId);
    }
}
