using System;
using UnityEngine;

namespace LegendsAscend.UI.HUD
{
    /// <summary>
    /// Dragon charge 0..100 %. Stays at 100 % until an external system changes or resets it. How much each enemy gives
    /// and the transformation are NOT implemented here.
    /// </summary>
    public sealed class DragonCharge : MonoBehaviour
    {
        [SerializeField, Range(0f, 100f)] private float chargePercent = 0f;

        /// <summary>(old percent, new percent).</summary>
        public event Action<float, float> ChargeChanged;
        /// <summary>Raised once when the charge reaches 100 % (from below).</summary>
        public event Action FullyCharged;

        public float Percent => chargePercent;
        public float Charge01 => chargePercent / 100f;
        public bool IsFull => chargePercent >= 100f;

        public void SetPercent(float percent)
        {
            if (float.IsNaN(percent) || float.IsInfinity(percent)) return;
            float old = chargePercent;
            chargePercent = Mathf.Clamp(percent, 0f, 100f);
            lastValidated = chargePercent;
            ChargeChanged?.Invoke(old, chargePercent);
            if (old < 100f && chargePercent >= 100f) FullyCharged?.Invoke();
        }
        public void AddPercent(float percent) => SetPercent(chargePercent + percent);
        public void ResetCharge() => SetPercent(0f);
        public void Complete() => SetPercent(100f);

        private float lastValidated;
        private bool pendingNotify;
        private static float Sanitize(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : Mathf.Clamp(v, 0f, 100f);
        private void OnValidate()
        {
            chargePercent = Sanitize(chargePercent);
            pendingNotify = Application.isPlaying;   // raised from Update (OnValidate may not run on the main thread)
        }
        private void Awake() { chargePercent = Sanitize(chargePercent); lastValidated = chargePercent; }
        private void Update()
        {
            if (!pendingNotify) return;
            pendingNotify = false;
            if (Mathf.Approximately(lastValidated, chargePercent)) return;
            float old = lastValidated; lastValidated = chargePercent;
            ChargeChanged?.Invoke(old, chargePercent);
            if (old < 100f && chargePercent >= 100f) FullyCharged?.Invoke();
        }
    }
}
