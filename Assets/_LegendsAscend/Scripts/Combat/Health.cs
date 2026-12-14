using System;
using UnityEngine;

namespace LegendsAscend.Combat
{
    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1)] private float maximumHealth = 100f;
        private HealthPool pool;
        // Spawn configuration before Health.Awake; never resets an existing live pool.
        public bool InitializeMaximum(float value)
        {
            if (pool != null || !HealthPool.IsFinite(value) || value < 1) return false;
            maximumHealth = value; return true;
        }
        [SerializeField] private MonoBehaviour damageProtection;
        public void ConfigureProtection(MonoBehaviour source) { damageProtection = source; }
        public Transform DamageRoot => transform;
        public float MaximumHealth => pool != null ? pool.Maximum : maximumHealth;
        public float CurrentHealth => pool != null ? pool.Current : maximumHealth;
        public bool IsAlive => CurrentHealth > 0;
        /// <summary>Runtime-only floor for scripted fights (e.g. the story boss cannot kill Ren). 0 = disabled.</summary>
        [NonSerialized] public float MinimumHealth;
        // Umbral por receptor. Se aplica después de críticos y mejoras del atacante.
        internal float BasicGuardFraction { get; set; }
        internal static bool IsBasicHit(string id) => id != null && (id == "Zoe.Basic" ||
            id.StartsWith("Fist.Basic", StringComparison.Ordinal) ||
            id.StartsWith("Sword.Basic", StringComparison.Ordinal) ||
            id.StartsWith("Dragon.Basic", StringComparison.Ordinal));
        public event Action<DamageReport> Damaged;
        public event Action<Health> Changed;
        public event Action<Health> Died;
        /// <summary>Raised after <see cref="Damaged"/> for every Health (presentation: damage numbers). Never decide rules here.</summary>
        public static event Action<DamageReport> AnyDamaged;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { AnyDamaged = null; }
        internal IDamageProtection EvadeProtection { get; set; }
        private IDamageGuard guard;   // optional active guard on this receiver (sword block)
        private void Awake() { EnsurePool(); guard = GetComponent<IDamageGuard>(); }
        /// <summary>Guard added at runtime (after Awake).</summary>
        public void ConfigureGuard(IDamageGuard g) { guard = g; }
        private void EnsurePool()
        {
            if (pool == null) pool = new HealthPool(HealthPool.IsFinite(maximumHealth) ? Mathf.Max(1, maximumHealth) : 100);
        }
        public void SetLevelMaximum(float value)
        {
            if(!HealthPool.IsFinite(value)||value<1)return;
            maximumHealth=value;
            pool?.Resize(value);
            Changed?.Invoke(this);
        }
        public void ConfigureMaximum(float value)
        {
            if (Application.isPlaying) { Debug.LogWarning("ConfigureMaximum is an edit-time setup operation.", this); return; }
            maximumHealth = HealthPool.IsFinite(value) ? Mathf.Max(1, value) : 100;
        }
        public DamageReport TakeDamage(DamageRequest request)
        {
            EnsurePool();
            if ((Companion && request.Source && request.Source.transform.IsChildOf(Companion.transform)) ||
                EvadeProtection?.BlocksDamage == true ||
                (damageProtection != null && damageProtection is IDamageProtection protection && protection.BlocksDamage))
                return new DamageReport(request, new HealthChange(pool.Current, pool.Current), this);
            if (guard is UnityEngine.Object g && g && pool.IsAlive && guard.TryGuard(request))   // blocked: no damage, no reaction
                return new DamageReport(request, new HealthChange(pool.Current, pool.Current), this);
            // attacker-side multiplier (e.g. Ascension transformation); never applied to self-inflicted requests
            IAttackModifier attackMod = null;
            if (request.Source && !request.Source.transform.IsChildOf(transform))
            {
                var mod = request.Source.GetComponentInParent<IOutgoingDamageModifier>();
                float k = mod != null ? mod.OutgoingDamageMultiplier : 1f;
                // per-attack multiplier (Stone Fragments); multiplies with the one above
                attackMod = request.Source.GetComponentInParent<IAttackModifier>();
                if (attackMod != null) { float a = attackMod.AttackMultiplier(request, this); if (HealthPool.IsFinite(a)) k *= a; }
                if (HealthPool.IsFinite(k) && !Mathf.Approximately(k, 1f))
                    request = new DamageRequest(request.Source, request.SwingId, request.AttackName, request.Amount * Mathf.Clamp(k, 0f, 10f), request.Point, request.IsCritical);
            }
            // scripted floor (story fights): damage never takes the pool below MinimumHealth; 0 = disabled
            float floor = HealthPool.IsFinite(MinimumHealth) ? MinimumHealth : 0;
            if (BasicGuardFraction > 0 && IsBasicHit(request.AttackName))
                floor = Mathf.Max(floor, pool.Maximum * Mathf.Clamp01(BasicGuardFraction));
            if (floor > 0f && pool.IsAlive)
            {
                float allowed = Mathf.Max(0f, pool.Current - floor);
                if (request.Amount > allowed)
                    request = new DamageRequest(request.Source, request.SwingId, request.AttackName, allowed, request.Point, request.IsCritical);
            }
            var report = new DamageReport(request, pool.Damage(request.Amount), this);
            if (!report.Applied) return report;
            Changed?.Invoke(this);
            Damaged?.Invoke(report);
            AnyDamaged?.Invoke(report);
            if (attackMod is UnityEngine.Object live && live) attackMod.AfterDamage(report, this);
            if (report.Change.WasKilled) Died?.Invoke(this);
            return report;
        }
        /// <summary>Heals up to the maximum and returns the amount restored. Never revives a dead target.</summary>
        public float Heal(float amount)
        {
            EnsurePool();
            var change = pool.Heal(amount);
            float restored = change.After - change.Before;
            if (restored > 0) Changed?.Invoke(this);
            return restored;
        }
        // Reincorporación narrativa sin simular un golpe ni otorgar XP.
        internal void ReviveWounded(float fraction)
        {
            EnsurePool();
            if (!HealthPool.IsFinite(fraction)) return;
            pool.RestoreFull();
            pool.Damage(Mathf.Max(0, pool.Maximum - Mathf.Max(1, pool.Maximum * Mathf.Clamp01(fraction))));
            Changed?.Invoke(this);
        }
        internal Health Companion { get; set; }
        internal void StoryDefeat(DamageRequest request)
        {
            var shield=guard;
            var protection=damageProtection;
            var evade=EvadeProtection;
            try
            {
                guard=null;
                damageProtection=null;
                EvadeProtection=null;
                TakeDamage(request);
            }
            finally
            {
                guard=shield;
                damageProtection=protection;
                EvadeProtection=evade;
            }
        }
        public void RestoreFull()
        {
            EnsurePool(); pool.RestoreFull(); Changed?.Invoke(this);
        }
    }
}
