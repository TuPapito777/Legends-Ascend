using LegendsAscend.Combat;
using UnityEngine;

namespace LegendsAscend.Testing
{
    // Test-only (03-12-2026, user: "para probar quiero que pongas al npc con vida infinita").
    // The target still receives every hit (damage event, reaction, critical fall, wall impact), but it never dies:
    // damage can't take it below 1 HP and it refills to full once it drops under RefillBelow.
    // Remove the component (or untick it) to restore normal health.
    [DisallowMultipleComponent, RequireComponent(typeof(Health))]
    public sealed class InfiniteHealthForTest : MonoBehaviour
    {
        [Tooltip("Refill to full when health falls below this fraction of the maximum.")]
        [Range(0.05f, 1f)] public float RefillBelow = 0.5f;

        Health health;

        void Awake() { health = GetComponent<Health>(); }

        void OnEnable()
        {
            if (!health) return;
            health.MinimumHealth = 1f;   // a single big hit can't kill it
            health.Damaged += OnDamaged;
        }

        void OnDisable()
        {
            if (!health) return;
            health.Damaged -= OnDamaged;
            health.MinimumHealth = 0f;
        }

        void OnDamaged(DamageReport report)
        {
            if (health.IsAlive && health.CurrentHealth < health.MaximumHealth * RefillBelow) health.RestoreFull();
        }
    }
}
