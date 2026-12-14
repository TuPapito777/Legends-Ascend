using LegendsAscend.Combat;
using LegendsAscend.Testing;
using LegendsAscend.UI.HUD;
using LegendsAscend.Vfx.Ascension;
using UnityEngine;

namespace LegendsAscend.Player
{
    // Gameplay side of the V4 "Ascenso Dorado" transformation (25-11-2026, user requests). All values provisional.
    //  - Y transforms only with the dragon charge bar full (when the scene has one).
    //  - While Ascended: movement x SpeedMultiplier (locomotion FormMultiplier, never overwrites X/C) and every hit the
    //    player deals (basics and all abilities) x DamageMultiplier, applied once in Health.TakeDamage.
    //  - The bar drains from full to 0 in DrainSeconds (hits do not refill it meanwhile); at 0 the player reverts.
    // Without a DragonCharge in the scene: no gate and no drain (the transformation behaves as before).
    // AscensionTransformation stays presentation-only; it just adds this component when missing.
    [DisallowMultipleComponent]
    public sealed class AscensionGameplay : MonoBehaviour, IOutgoingDamageModifier
    {
        public AscensionTransformation Transformation;
        public ProtagonistaTestLocomotion Locomotion;
        public DragonCharge Charge;
        public DragonChargeFromHits ChargeSource;
        [Range(1f, 2f)] public float SpeedMultiplier = 1.25f;
        [Range(1f, 3f)] public float DamageMultiplier = 1.6f;
        [Tooltip("Seconds for a full bar to empty while transformed.")]
        [Min(1f)] public float DrainSeconds = 20f;
        public bool RequireFullCharge = true;

        public bool Active { get; private set; }
        public int Reverts { get; private set; }
        public float OutgoingDamageMultiplier => Active ? DamageMultiplier : 1f;

        void Awake()
        {
            if (!Transformation) Transformation = GetComponent<AscensionTransformation>();
            if (!Locomotion) Locomotion = GetComponentInParent<ProtagonistaTestLocomotion>();
            if (!Locomotion) Locomotion = GetComponentInChildren<ProtagonistaTestLocomotion>();
        }

        void Start()
        {
            if (!Charge) Charge = FindAnyObjectByType<DragonCharge>();
            if (!ChargeSource) ChargeSource = FindAnyObjectByType<DragonChargeFromHits>();
            if (Transformation) Transformation.StartGate = CanTransform;
        }

        bool CanTransform() => !RequireFullCharge || !Charge || Charge.IsFull;

        void Update()
        {
            if (!Transformation) return;
            var state = Transformation.isActiveAndEnabled ? Transformation.State : AscensionState.Base;
            bool on = state == AscensionState.Ascended;
            if (on != Active)
            {
                Active = on;
                if (Locomotion) Locomotion.FormMultiplier = on ? SpeedMultiplier : 1f;
            }
            bool transformed = state != AscensionState.Base;
            if (ChargeSource) ChargeSource.Paused = transformed && Charge;
            if (Active && Charge)
            {
                Charge.AddPercent(-100f / DrainSeconds * Time.deltaTime);
                if (Charge.Percent <= 0f) { Reverts++; Transformation.Revert(); Update(); }   // back to base at 0
            }
        }

        void OnDisable()
        {
            if (Active && Locomotion) Locomotion.FormMultiplier = 1f;
            if (ChargeSource) ChargeSource.Paused = false;
            Active = false;
        }

        void OnDestroy() { if (Transformation && Transformation.StartGate == (System.Func<bool>)CanTransform) Transformation.StartGate = null; }
    }
}
