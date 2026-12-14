using System;

namespace LegendsAscend.Progression
{
    /// <summary>
    /// Pure XP/level rules. Level only unlocks content: it never changes damage or cooldowns (GDD rule).
    /// Total XP is the single stored value; level is derived from it, so saves cannot desynchronise them.
    /// </summary>
    public sealed class LevelProgress
    {
        readonly ProgressionTuning tuning;
        public int TotalXp { get; private set; }
        public int Level { get; private set; } = 1;
        public bool IsMaxLevel => Level >= tuning.MaxLevel;
        /// <summary>XP gained inside the current level.</summary>
        public int XpIntoLevel => TotalXp - XpForLevel(Level);
        /// <summary>XP needed to go from the current level to the next one (0 at max level).</summary>
        public int XpToNextLevel => IsMaxLevel ? 0 : XpForLevel(Level + 1) - XpForLevel(Level);

        public event Action<int, int> LevelChanged; // (old, new)
        public event Action<int> XpGained;          // amount actually added

        public LevelProgress(ProgressionTuning tuning)
        {
            this.tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        }

        /// <summary>Cumulative XP needed to reach <paramref name="level"/> (level 1 = 0).</summary>
        public int XpForLevel(int level)
        {
            if (level <= 1) return 0;
            level = Math.Min(level, tuning.MaxLevel);
            long n = level - 1; // number of level-ups
            long total = n * tuning.FirstLevelXp + tuning.XpIncreasePerLevel * n * (n - 1) / 2;
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        public int LevelForXp(int totalXp)
        {
            int level = 1;
            while (level < tuning.MaxLevel && totalXp >= XpForLevel(level + 1)) level++;
            return level;
        }

        /// <summary>Adds XP (ignores negatives); returns levels gained. XP stops accumulating at max level.</summary>
        public int AddXp(int amount)
        {
            if (amount <= 0 || IsMaxLevel) return 0;
            int cap = XpForLevel(tuning.MaxLevel);
            long next = Math.Min((long)TotalXp + amount, cap);
            int added = (int)(next - TotalXp);
            if (added <= 0) return 0;
            int oldLevel = Level;
            TotalXp = (int)next;
            Level = LevelForXp(TotalXp);
            XpGained?.Invoke(added);
            if (Level != oldLevel) LevelChanged?.Invoke(oldLevel, Level);
            return Level - oldLevel;
        }

        /// <summary>Restores from a save, clamped to [0, max level XP]. Raises LevelChanged if the level differs.</summary>
        public void Restore(int totalXp)
        {
            int old = Level;
            TotalXp = Math.Max(0, Math.Min(totalXp, XpForLevel(tuning.MaxLevel)));
            Level = LevelForXp(TotalXp);
            if (Level != old) LevelChanged?.Invoke(old, Level);
        }

        public int XpForKill(EnemyRank rank)
        {
            switch (rank)
            {
                case EnemyRank.Elite: return tuning.EliteXp;
                case EnemyRank.Boss: return tuning.BossXp;
                default: return tuning.CommonXp;
            }
        }
    }
}
