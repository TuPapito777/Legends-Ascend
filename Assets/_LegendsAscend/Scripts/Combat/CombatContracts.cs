using UnityEngine;

namespace LegendsAscend.Combat
{
    public interface IDamageable
    {
        Transform DamageRoot { get; }
        bool IsAlive { get; }
        DamageReport TakeDamage(DamageRequest request);
    }

    public readonly struct DamageRequest
    {
        public readonly GameObject Source;
        public readonly uint SwingId;
        public readonly string AttackName;
        public readonly float Amount;
        public readonly Vector3 Point;
        // Presentation metadata only; no critical roll or damage multiplier is introduced.
        public readonly bool IsCritical;
        public DamageRequest(GameObject source, uint swingId, string attackName, float amount, Vector3 point)
            : this(source, swingId, attackName, amount, point, false) { }
        public DamageRequest(GameObject source, uint swingId, string attackName, float amount, Vector3 point, bool isCritical)
        { Source = source; SwingId = swingId; AttackName = attackName; Amount = amount; Point = point; IsCritical = isCritical; }
    }
    public readonly struct DamageReport
    {
        public readonly DamageRequest Request;
        public readonly HealthChange Change;
        public readonly IDamageable Target;
        public bool Applied => Change.Applied > 0;
        public DamageReport(DamageRequest request, HealthChange change, IDamageable target)
        { Request = request; Change = change; Target = target; }
    }
    public readonly struct AttackContext
    {
        public readonly GameObject Source;
        public readonly uint SwingId;
        public readonly string StyleName;
        public readonly int ComboIndex; // 1..3 for light, 0 for heavy.
        public readonly AttackSpec Spec;
        public bool IsHeavy => ComboIndex == 0;
        public AttackContext(GameObject source, uint swingId, string styleName, int comboIndex, AttackSpec spec)
        { Source = source; SwingId = swingId; StyleName = styleName; ComboIndex = comboIndex; Spec = spec; }
    }
    // Optional observers only: no movement, animation clips, audio assets or VFX are required.
    public interface ICombatFeedback
    {
        void OnStyleChanged(CombatStyleDefinition style);
        void OnAttackStarted(AttackContext context);
        void OnAttackPhaseChanged(AttackContext context, AttackPhase phase);
        void OnImpact(AttackContext context, DamageReport report);
        void OnAttackFinished(AttackContext context, bool cancelled);
    }
}
