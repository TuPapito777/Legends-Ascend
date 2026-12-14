using System;
using LegendsAscend.UI.HUD;
using UnityEngine;

namespace LegendsAscend.Progression
{
    /// <summary>
    /// Player mana. HeroResources applies costs and timed regeneration for playable heroes.
    /// Skills that should cost mana call <see cref="TrySpend"/>.
    /// HUDVitals only mirrors the value.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerMana : MonoBehaviour
    {
        [SerializeField, Min(1)] float maximum = 100f;
        [Tooltip("Optional HUD mirror (MP bar).")]
        [SerializeField] HUDVitals vitals;

        ManaPool pool;
        public float Maximum => Pool.Maximum;
        public float Current => Pool.Current;
        public event Action<PlayerMana> Changed;

        ManaPool Pool => pool ??= new ManaPool(Valid(maximum) ? Mathf.Max(1, maximum) : 100f);

        public void SetLevelMaximum(float max){Pool.Resize(max);Sync();}
        void Start() { Sync(); }
        public void SetHud(HUDVitals hud) { vitals = hud; Sync(); }

        public bool TrySpend(float amount) { if (!Pool.TrySpend(amount)) return false; Sync(); return true; }
        public float Restore(float amount) { float r = Pool.Restore(amount); if (r > 0) Sync(); return r; }
        public float RestoreFraction(float fraction) => Restore(Maximum * Mathf.Clamp01(Valid(fraction) ? fraction : 0));
        public void RestoreFull() { Pool.RestoreFull(); Sync(); }

        void Sync()
        {
            if (vitals) vitals.SetMana(Pool.Current, Pool.Maximum);
            Changed?.Invoke(this);
        }

        static bool Valid(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        void OnValidate() { maximum = Valid(maximum) ? Mathf.Max(1, maximum) : 100; }
    }
}
