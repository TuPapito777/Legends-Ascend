using LegendsAscend.Combat;
using LegendsAscend.Save;
using UnityEngine;

namespace LegendsAscend.Progression
{
    /// <summary>
    /// Enemy-side reward ("EnemyRewards"): when this Health dies, grants XP, coins and fragments to the player that
    /// killed it (or that hit it during the last <see cref="CreditSeconds"/>, e.g. pushed into lava) and may drop an
    /// orb. Self-subscribes to Health.Damaged; never changes damage, AI or death behaviour. Can be added at runtime:
    /// <c>KillReward.Attach(enemy, EnemyRank.Elite)</c>.
    /// Gólmar: tick IsGolmar so the first victory is recorded once (permanent portal unlock); repeats only count.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KillReward : MonoBehaviour
    {
        public Health Health;
        public EnemyRank Rank = EnemyRank.Common;
        [Tooltip("Negative = ProgressionTuning value for the rank.")]
        public int XpOverride = -1;
        [Min(0)] public int Coins = 5;
        [Min(0)] public int Fragments;
        [Tooltip("Negative = ProgressionTuning drop chance for the rank.")]
        public float DropChanceOverride = -1f;
        [Tooltip("Orb prefabs (ResourceOrb). Empty = provisional primitive orb, random health/mana.")]
        public ResourceOrb[] DropPrefabs;
        public Vector3 DropOffset = new Vector3(0f, 0.6f, 0f);
        [Min(0f)] public float CreditSeconds = 5f;
        public bool IsGolmar;
        [Tooltip("Fragments granted only on the first Gólmar victory.")]
        [Min(0)] public int GolmarFirstVictoryFragments = 1;

        bool rewarded;
        PlayerProgression lastHitter; float lastHitTime = -999f;

        public event System.Action<KillReward, PlayerProgression> Rewarded;

        /// <summary>Adds (or returns) the component on <paramref name="enemy"/>, which must have a Health.</summary>
        public static KillReward Attach(GameObject enemy, EnemyRank rank, int coins = 5, int fragments = 0)
        {
            if (!enemy.TryGetComponent(out KillReward r)) r = enemy.AddComponent<KillReward>();
            r.Rank = rank; r.Coins = Mathf.Max(0, coins); r.Fragments = Mathf.Max(0, fragments);
            if (!r.Health) r.SetHealth(enemy.GetComponentInChildren<Health>());
            return r;
        }

        void Reset() { Health = GetComponentInChildren<Health>(); }
        void Awake() { if (!Health) Health = GetComponentInParent<Health>(); if (!Health) Health = GetComponentInChildren<Health>(); }
        void OnEnable() { Subscribe(); }
        void OnDisable() { Unsubscribe(); }

        Health subscribed;
        /// <summary>Points the reward at a Health (e.g. on a child) and re-subscribes; safe after AddComponent.</summary>
        public void SetHealth(Health value) { Unsubscribe(); Health = value; if (isActiveAndEnabled) Subscribe(); }
        void Subscribe() { if (Health && subscribed != Health) { Unsubscribe(); Health.Damaged += OnDamaged; subscribed = Health; } }
        void Unsubscribe() { if (subscribed) subscribed.Damaged -= OnDamaged; subscribed = null; }

        void OnDamaged(DamageReport report)
        {
            var source = report.Request.Source;
            var player = source ? source.GetComponentInParent<PlayerProgression>() : null;
            if (player) { lastHitter = player; lastHitTime = Time.time; }
            if (rewarded || !report.Change.WasKilled) return;
            if (!player && lastHitter && Time.time - lastHitTime <= CreditSeconds) player = lastHitter;
            if (!player) return; // killed by the environment or another enemy without player involvement
            rewarded = true;

            player.AwardXp(XpOverride >= 0 ? XpOverride : player.Level.XpForKill(Rank));
            player.AddCoins(Coins);
            int fragments = Fragments;
            if (IsGolmar && SaveService.Current.World.RecordGolmarVictory()) fragments += GolmarFirstVictoryFragments;
            player.Fragments.AddFragments(fragments);
            TryDrop(player.Tuning);
            Rewarded?.Invoke(this, player);
            if (IsGolmar) SaveService.Save(); // the unique unlock must survive a crash right after the fight
        }

        void TryDrop(ProgressionTuning tuning)
        {
            float chance = DropChanceOverride >= 0f ? DropChanceOverride
                : Rank == EnemyRank.Boss ? tuning.BossDropChance
                : Rank == EnemyRank.Elite ? tuning.EliteDropChance : tuning.CommonDropChance;
            if (Random.value >= Mathf.Clamp01(chance)) return;
            Vector3 pos = transform.position + DropOffset;
            if (DropPrefabs != null && DropPrefabs.Length > 0)
            {
                var prefab = DropPrefabs[Random.Range(0, DropPrefabs.Length)];
                if (!prefab) return;
                var orb = Instantiate(prefab, pos, Quaternion.identity);
                orb.Respawns = false; orb.Scale = tuning.DropOrbScale;
            }
            else ResourceOrb.CreatePrimitive(Random.value < 0.5f ? OrbKind.Health : OrbKind.Mana, pos, false, tuning.DropOrbScale);
        }

        /// <summary>Allows the same enemy instance to reward again (pooled/respawned enemies).</summary>
        public void ResetReward() { rewarded = false; lastHitter = null; }
    }
}
