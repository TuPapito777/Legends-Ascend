using UnityEngine;

namespace LegendsAscend.Combat
{
    [CreateAssetMenu(menuName = "Legends Ascend/Combat/Attack Definition")]
    public sealed class AttackDefinition : ScriptableObject
    {
        public string DisplayName = "Prototype Attack";
        [Min(0)] public float Damage = 10f;
        [Min(0.1f)] public float Reach = 1.5f;
        [Min(0.1f)] public float Width = 1f;
        [Min(0.1f)] public float Height = 1.2f;
        public float CenterHeight = 1f;
        [Min(0)] public float Windup = 0.12f;
        [Min(0.01f)] public float ActiveTime = 0.08f;
        [Min(0.01f)] public float Recovery = 0.3f;
        [Min(0)] public float ComboOpen = 0.18f;
        [Min(0)] public float ComboClose = 0.4f;
        [Range(0, 1)] public float DashCancelRecoveryFraction = 0.6f;

        public AttackSpec Capture() => new AttackSpec(this);
    }

    // Snapshot mutable asset data at the beginning of each swing.
    public readonly struct AttackSpec
    {
        public readonly string Name;
        public readonly float Damage, Reach, Width, Height, CenterHeight;
        public readonly AttackTiming Timing;
        public AttackSpec(AttackDefinition source)
        {
            Name = source.DisplayName;
            Damage = Safe(source.Damage, 0);
            Reach = Safe(source.Reach, 0.1f);
            Width = Safe(source.Width, 0.1f);
            Height = Safe(source.Height, 0.1f);
            CenterHeight = HealthPool.IsFinite(source.CenterHeight) ? source.CenterHeight : 1;
            Timing = new AttackTiming(source.Windup, source.ActiveTime, source.Recovery, source.ComboOpen, source.ComboClose, source.DashCancelRecoveryFraction);
        }
        private static float Safe(float value, float min) => HealthPool.IsFinite(value) ? Mathf.Max(min, value) : min;
    }
}
