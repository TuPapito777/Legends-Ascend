using LegendsAscend.Combat;
using UnityEngine;

namespace LegendsAscend.UI.HUD
{
    /// <summary>
    /// Presentation only: mirrors the player's <see cref="Health"/> (the single authority on life) into the HUD's
    /// <see cref="HUDVitals"/>. Never writes back to Health.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerHealthHUDBridge : MonoBehaviour
    {
        public Health Source;
        public HUDVitals Vitals;

        Health subscribed;

        void OnEnable() { Subscribe(); }
        void Start() { Sync(Source); }   // Health may build its pool in its own Awake/Start
        void OnDisable() { Unsubscribe(); }

        /// <summary>Points the HUD at another Health (e.g. after a respawn that replaces the player).</summary>
        public void SetSource(Health source) { Unsubscribe(); Source = source; Subscribe(); Sync(Source); }

        void Subscribe()
        {
            if (!Source || subscribed == Source) return;
            Source.Changed += Sync; subscribed = Source;
            Sync(Source);
        }

        void Unsubscribe()
        {
            if (subscribed) subscribed.Changed -= Sync;
            subscribed = null;
        }

        void Sync(Health h)
        {
            if (!h || !Vitals) return;
            Vitals.SetHealth(h.CurrentHealth, h.MaximumHealth);
        }
    }
}
