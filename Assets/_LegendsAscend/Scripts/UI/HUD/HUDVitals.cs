using System;
using UnityEngine;

namespace LegendsAscend.UI.HUD
{
    /// <summary>
    /// HP / MP values shown by the HUD. Pure data with validation: the future combat system calls the public methods;
    /// the HUD only reads it (no dependency on enemies, weapons or the player controller).
    /// </summary>
    public sealed class HUDVitals : MonoBehaviour
    {
        [Header("Vida (HP)")]
        [SerializeField, Min(0f)] private float currentHealth = 100f;
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [Header("Maná (MP)")]
        [SerializeField, Min(0f)] private float currentMana = 100f;
        [SerializeField, Min(1f)] private float maxMana = 100f;

        /// <summary>(current, max, delta current) after every change. Delta &lt; 0 = damage / spent.</summary>
        public event Action<float, float, float> HealthChanged, ManaChanged;

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public float CurrentMana => currentMana;
        public float MaxMana => maxMana;
        public float Health01 => currentHealth / maxHealth;
        public float Mana01 => currentMana / maxMana;

        public const float MinMax = 1f;

        // --- health
        public void SetHealth(float current, float max)
        {
            float old = currentHealth;
            maxHealth = Sanitize(max, MinMax, MinMax);
            currentHealth = Mathf.Clamp(Sanitize(current, 0f, 0f), 0f, maxHealth);
            HealthChanged?.Invoke(currentHealth, maxHealth, currentHealth - old);
        }
        public void SetCurrentHealth(float current) => SetHealth(current, maxHealth);
        /// <summary>Changes the maximum; the current value is clamped (never raised).</summary>
        public void SetMaxHealth(float max) => SetHealth(currentHealth, max);
        public void Damage(float amount) => SetHealth(currentHealth - Mathf.Max(0f, Sanitize(amount, 0f, 0f)), maxHealth);
        public void Heal(float amount) => SetHealth(currentHealth + Mathf.Max(0f, Sanitize(amount, 0f, 0f)), maxHealth);
        public void RestoreHealth() => SetHealth(maxHealth, maxHealth);

        // --- mana
        public void SetMana(float current, float max)
        {
            float old = currentMana;
            maxMana = Sanitize(max, MinMax, MinMax);
            currentMana = Mathf.Clamp(Sanitize(current, 0f, 0f), 0f, maxMana);
            ManaChanged?.Invoke(currentMana, maxMana, currentMana - old);
        }
        public void SetCurrentMana(float current) => SetMana(current, maxMana);
        public void SetMaxMana(float max) => SetMana(currentMana, max);
        public void SpendMana(float amount) => SetMana(currentMana - Mathf.Max(0f, Sanitize(amount, 0f, 0f)), maxMana);
        public void RecoverMana(float amount) => SetMana(currentMana + Mathf.Max(0f, Sanitize(amount, 0f, 0f)), maxMana);
        public void RestoreMana() => SetMana(maxMana, maxMana);

        // NaN / infinity never reach the HUD; values below the minimum are clamped
        private static float Sanitize(float v, float min, float fallback)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return fallback;
            return Mathf.Max(min, v);
        }

        private void OnValidate()
        {   // Inspector edits: validate and, in Play Mode, notify the HUD (edit mode: the view reads the values directly)
            maxHealth = Sanitize(maxHealth, MinMax, MinMax); currentHealth = Mathf.Clamp(Sanitize(currentHealth, 0f, 0f), 0f, maxHealth);
            maxMana = Sanitize(maxMana, MinMax, MinMax); currentMana = Mathf.Clamp(Sanitize(currentMana, 0f, 0f), 0f, maxMana);
            pendingNotify = Application.isPlaying;   // raised from Update: OnValidate may not run on the main thread
        }

        private bool pendingNotify;
        private void Update()
        {
            if (!pendingNotify) return;
            pendingNotify = false;
            HealthChanged?.Invoke(currentHealth, maxHealth, 0f); ManaChanged?.Invoke(currentMana, maxMana, 0f);
        }
    }
}
