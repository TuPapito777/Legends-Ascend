using System.Collections.Generic;
using LegendsAscend.Combat;
using UnityEngine;

namespace LegendsAscend.UI.HUD
{
    /// <summary>
    /// Provisional demo source for the dragon scale charge: damage the player deals to enemies fills it.
    /// Reads Health events only; never changes damage, health or abilities. Nothing consumes the charge yet.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DragonChargeFromHits : MonoBehaviour
    {
        public Health Player;
        public DragonCharge Charge;
        [Tooltip("Charge % per point of damage dealt (provisional). 0.6 = ~10 sword hits to fill.")]
        [Min(0f)] public float PercentPerDamage = 0.6f;

        /// <summary>Set by AscensionGameplay while transformed: hits do not refill the bar that is draining.</summary>
        [System.NonSerialized] public bool Paused;

        readonly List<Health> watched = new List<Health>();

        void OnEnable()
        {   // enemies present in the scene when the HUD starts (spawned later ones are not counted yet)
            foreach (var h in FindObjectsByType<Health>(FindObjectsInactive.Include))
                if (h && h != Player) { h.Damaged += OnDamaged; watched.Add(h); }
        }

        void OnDisable()
        {
            foreach (var h in watched) if (h) h.Damaged -= OnDamaged;
            watched.Clear();
        }

        void OnDamaged(DamageReport report)
        {
            if (!Charge || !report.Applied || Paused) return;
            Charge.AddPercent(report.Change.Applied * PercentPerDamage);
        }
    }
}
