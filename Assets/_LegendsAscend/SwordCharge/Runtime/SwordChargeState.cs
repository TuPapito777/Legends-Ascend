using System;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Testing;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.SwordCharge
{
    // Gameplay state of the X charge (phase 1). X with the sword equipped charges it instantly; X again (or dismissing
    // the sword with R) discharges it. While charged the locomotion moves SpeedBonus faster (default +20 %). The next
    // light attack will consume the charge in a later phase through TryConsume(); nothing calls it yet.
    // No animation, no combat or Z changes. Presentation listens to Charged/Discharged (SwordChargeVisual).
    [DefaultExecutionOrder(240)]   // before SwordInvocationController (250): reads last frame's equip state
    [DisallowMultipleComponent]
    public sealed class SwordChargeState : MonoBehaviour, LegendsAscend.Combat.IDamageProtection
    {
        public SwordInvocationController Invocation;
        public ProtagonistaTestLocomotion Locomotion;
        public string Binding = "<Keyboard>/x";
        [Tooltip("Movement speed multiplier while charged (1.2 = +20 %). Provisional.")]
        [Range(1f, 2f)] public float SpeedBonus = 1.2f;
        [Tooltip("X again discharges. false = X only charges (the charge then waits for the empowered attack).")]
        public bool ToggleWithX = true;

        [Tooltip("Seconds after the charge ends before X can charge again (25-11, provisional 2 s).")]
        [Min(0f)] public float Cooldown = 2f;
        public float CooldownRemaining { get; private set; }

        public bool IsXCharged { get; private set; }
        /// <summary>La carga mejora la espada sin anular el daño recibido.</summary>
        public bool BlocksDamage => false;
        public int ChargeCount { get; private set; }
        public int ConsumeCount { get; private set; }
        public event Action Charged;
        /// <summary>true = consumed by an attack, false = cancelled (X again, sword dismissed, disabled).</summary>
        public event Action<bool> Discharged;

        InputAction x;

        void Awake()
        {
            if (!Invocation || !Locomotion) { Debug.LogError("SwordChargeState: missing references", this); enabled = false; return; }
            x = new InputAction("Sword Charge X", InputActionType.Button, Binding);
        }

        void OnEnable() { x?.Enable(); }
        void OnDisable() { x?.Disable(); if (IsXCharged) End(false); }
        void OnDestroy() { x?.Dispose(); }

        bool SwordReady => Invocation.isActiveAndEnabled && Invocation.IsEquipped && Invocation.Weapon;

        void Update()
        {
            if (x == null) return;
            if (CooldownRemaining > 0f) CooldownRemaining = Mathf.Max(0f, CooldownRemaining - Time.deltaTime);
            if (IsXCharged && !SwordReady) { End(false); return; }   // R dismissed the sword: nothing left to charge
            if (!x.WasPressedThisFrame()) return;
            if (!IsXCharged) { if (SwordReady && !Invocation.IsInvoking) Begin(); }
            else if (ToggleWithX) End(false);
        }

        /// <summary>Charge instantly (also callable by other systems/tests). Returns false without an equipped sword.</summary>
        public bool Begin()
        {
            if (IsXCharged || !SwordReady || CooldownRemaining > 0f) return false;
            if(!LegendsAscend.Progression.HeroResources.Ren(this,7))return false;
            IsXCharged = true; ChargeCount++;
            Locomotion.SpeedMultiplier = SpeedBonus;
            LegendsAscend.World.LightFlashService.Flash(gameObject.scene, transform.position + Vector3.up, new Color(.24f, .65f, 1), 4, 5, .25f);
            Charged?.Invoke();
            return true;
        }

        /// <summary>For the future empowered light attack: true once if charged, and the charge ends.</summary>
        public bool TryConsume()
        {
            if (!IsXCharged) return false;
            ConsumeCount++; End(true); return true;
        }

        internal void ExitForCombat()
        {
            if (IsXCharged) End(false);
        }

        void End(bool consumed)
        {
            if (IsXCharged) CooldownRemaining = Cooldown;
            IsXCharged = false;
            if (Locomotion) Locomotion.SpeedMultiplier = 1f;
            Discharged?.Invoke(consumed);
        }
    }
}
