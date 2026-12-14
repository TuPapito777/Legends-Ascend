using System;
using System.Collections.Generic;
using LegendsAscend.Save;
using LegendsAscend.UI.HUD;
using UnityEngine;

namespace LegendsAscend.Progression
{
    /// <summary>
    /// Player-root component that owns XP/level, coins and Stone Fragments at runtime, loads them from
    /// <see cref="SaveService.Current"/> and writes them back on <see cref="SaveService.Saving"/>.
    /// Level only unlocks; it never modifies damage or cooldowns. The HUD level is a mirror (optional).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerProgression : MonoBehaviour
    {
        [SerializeField] ProgressionSettings settings;
        [Tooltip("Optional HUD mirror of the level.")]
        [SerializeField] HUDLevel hudLevel;

        ProgressionTuning tuning;
        public LevelProgress Level { get; private set; }
        /// <summary>Fragment/Magic Stone inventory (same object as <see cref="Stones"/>).</summary>
        public StoneFragmentLoadout Fragments { get; private set; }
        public StoneFragmentLoadout Stones => Fragments;
        [Tooltip("GDD v1.3 §3: stones and Resonance are reassigned only inside a safe zone. Disable where a floor has none.")]
        public bool RequireSafeZoneToReassign = true;
        public ProgressionTuning Tuning => tuning;
        public int Coins { get; private set; }
        /// <summary>Set by SafeZone: stones can only be reassigned while true (see <see cref="CanReassign"/>).</summary>
        public bool InSafeZone { get; internal set; }
        public bool CanReassign => InSafeZone || !RequireSafeZoneToReassign;

        public event Action<int, int> LevelChanged; // (old, new)
        public event Action<int> XpGained;
        public event Action<int> CoinsChanged;

        void Awake() { Build(); }

        /// <summary>
        /// Runtime setup (after AddComponent): replaces the settings and rebuilds the state from the current save.
        /// Call before gameplay starts; progress made since Awake that was not saved is discarded.
        /// </summary>
        public void Configure(ProgressionSettings value)
        {
            if (value == settings && Level != null) return;
            settings = value;
            if (Level != null) Level.LevelChanged -= OnLevelChanged;
            Build();
        }

        void Build()
        {
            tuning = ProgressionSettings.RuntimeTuning(settings);
            Level = new LevelProgress(tuning);
            Fragments = new StoneFragmentLoadout(tuning);
            Level.LevelChanged += OnLevelChanged;
            Level.XpGained += a => XpGained?.Invoke(a);
            Apply(SaveService.Current);
        }

        void OnEnable() { SaveService.Saving += Write; SaveService.Loaded += Apply; }
        void OnDisable() { SaveService.Saving -= Write; SaveService.Loaded -= Apply; }
        void Start() { SyncHud(); }

        public void SetHud(HUDLevel hud) { hudLevel = hud; SyncHud(); }

        public int AwardKill(EnemyRank rank) { int xp = Level.XpForKill(rank); AwardXp(xp); return xp; }
        public int AwardXp(int amount) => Level.AddXp(amount);

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            Coins = (int)Math.Min((long)Coins + amount, int.MaxValue);
            CoinsChanged?.Invoke(Coins);
        }

        public bool TrySpendCoins(int amount)
        {
            if (amount < 0 || Coins < amount) return false;
            Coins -= amount; CoinsChanged?.Invoke(Coins); return true;
        }

        // Collecting and forging work anywhere. Reassignment is free but gated by CanReassign (GDD v1.3 §3).
        public bool ForgeStone() => Fragments.ForgeStone();
        public int ForgeAllStones() => Fragments.ForgeAll();
        public bool TrySlotStone(string abilityId) => CanReassign && Fragments.TrySlotStone(abilityId);
        public bool TryUnslotStone(string abilityId) => CanReassign && Fragments.TryUnslotStone(abilityId);
        public bool TrySetResonance(string abilityId, Resonance r) => CanReassign && Fragments.TrySetResonance(abilityId, r);

        void OnLevelChanged(int oldLevel, int newLevel)
        {
            SyncHud();
            LevelChanged?.Invoke(oldLevel, newLevel);
        }

        void SyncHud() { if (hudLevel && Level != null) hudLevel.SetLevel(Level.Level); }

        void Apply(SaveData data)
        {
            if (data == null || Level == null) return;
            var p = data.Player;
            Level.Restore(p.TotalXp);
            Coins = Math.Max(0, p.Coins);
            var assignments = new List<KeyValuePair<string, int>>();
            var resonances = new List<KeyValuePair<string, Resonance>>();
            foreach (var f in p.Stones)
            {
                assignments.Add(new KeyValuePair<string, int>(f.AbilityId, f.Count));
                resonances.Add(new KeyValuePair<string, Resonance>(f.AbilityId, (Resonance)f.Resonance));
            }
            Fragments.Restore(p.FragmentsOwned, p.StonesOwned, assignments, resonances);
            SyncHud();
            CoinsChanged?.Invoke(Coins);
        }

        void Write(SaveData data)
        {
            var p = data.Player;
            p.TotalXp = Level.TotalXp;
            p.Coins = Coins;
            p.FragmentsOwned = Fragments.Fragments;
            p.StonesOwned = Fragments.Stones;
            p.Fragments.Clear();
            p.Stones.Clear();
            foreach (var a in Fragments.Assignments)
                p.Stones.Add(new FragmentSlotSave { AbilityId = a.Key, Count = a.Value, Resonance = (int)Fragments.ResonanceOf(a.Key) });
        }
    }
}
