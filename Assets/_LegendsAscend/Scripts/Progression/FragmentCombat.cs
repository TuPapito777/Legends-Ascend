using LegendsAscend.Combat;
using UnityEngine;

namespace LegendsAscend.Progression
{
    /// <summary>
    /// Applies the player's Stone Fragment loadout to the damage the player deals (proposal v1.3, provisional balance):
    /// +10 % damage per fragment in the ability, Fury +25 %; with Life Steal, heals 15 % of the damage dealt, capped per
    /// use (one use = consecutive hits of that ability less than 1.5 s apart); with Igneous Curse, the hit enemy is slowed and weakened
    /// (<see cref="IgneousCurse"/>, refreshed, never stacked). Called only by Health.TakeDamage.
    /// Pending: the CC-duration bonus (<see cref="StoneFragmentLoadout.CcDurationMultiplier"/>) is not applied yet,
    /// because CC durations live inside each reaction system.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FragmentCombat : MonoBehaviour, IAttackModifier
    {
        PlayerProgression progression;
        Health self;
        // one "use" = one activation: hits of the same ability less than UseGap apart (SkillV changes SwingId per cut)
        const float UseGap = 1.5f;
        string stealAbility; float stealLastAt = -999f; float stolen;

        public float LastMultiplier { get; private set; } = 1f;
        public float TotalHealed { get; private set; }

        StoneFragmentLoadout Loadout
        {
            get
            {
                if (!progression) progression = GetComponent<PlayerProgression>();
                return progression ? progression.Fragments : null;
            }
        }

        public float AttackMultiplier(in DamageRequest request, Health target)
        {
            var l = Loadout; string id = AbilityIds.FromAttack(request.AttackName);
            LastMultiplier = l != null && id != null ? l.DamageMultiplier(id) : 1f;
            return LastMultiplier;
        }

        public void AfterDamage(in DamageReport report, Health target)
        {
            var l = Loadout; string id = AbilityIds.FromAttack(report.Request.AttackName);
            if (l == null || id == null || !target) return;
            float dealt = report.Change.Before - report.Change.After;
            switch (l.ResonanceOf(id))
            {
                case Resonance.LifeSteal:
                    if (id != stealAbility || Time.time - stealLastAt > UseGap) { stealAbility = id; stolen = 0f; }
                    stealLastAt = Time.time;
                    float room = progression.Tuning.LifeStealCapPerUse - stolen;
                    float heal = Mathf.Min(room, l.LifeStealFor(id, dealt));
                    if (heal <= 0f) return;
                    if (!self) self = GetComponentInChildren<Health>();
                    if (!self || target == self || !self.IsAlive) return;
                    float healed = self.Heal(heal); stolen += healed; TotalHealed += healed;
                    break;
                case Resonance.IgneousCurse:
                    if (!target.IsAlive) return;
                    bool boss = target.GetComponentInParent<KillReward>() is KillReward kr && kr && kr.Rank == EnemyRank.Boss;
                    IgneousCurse.Apply(target, progression.Tuning, boss);
                    break;
            }
        }
    }
}
