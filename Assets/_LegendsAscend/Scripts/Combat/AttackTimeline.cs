using System;

namespace LegendsAscend.Combat
{
    public enum AttackPhase { Windup, Active, Recovery, Finished }

    public readonly struct AttackTiming
    {
        public readonly float Windup, Active, Recovery, ComboOpen, ComboClose, DashCancelAt;
        public float Duration => Windup + Active + Recovery;
        public AttackTiming(float windup, float active, float recovery, float comboOpen, float comboClose, float cancelFraction)
        {
            Windup = Positive(windup, 0);
            Active = Positive(active, 0.01f);
            Recovery = Positive(recovery, 0.01f);
            float total = Windup + Active + Recovery;
            ComboOpen = Clamp(comboOpen, 0, total);
            ComboClose = Clamp(comboClose, ComboOpen, total);
            DashCancelAt = Windup + Active + Recovery * Clamp(cancelFraction, 0, 1);
        }
        private static float Positive(float value, float minimum) => HealthPool.IsFinite(value) ? Math.Max(minimum, value) : minimum;
        private static float Clamp(float value, float min, float max) => HealthPool.IsFinite(value) ? Math.Max(min, Math.Min(max, value)) : min;
    }

    // Pure timing and combo admission rules; render frame length cannot skip a whole hit window.
    public sealed class AttackTimeline
    {
        private AttackTiming timing;
        private bool allowsCombo;
        public float Elapsed { get; private set; }
        public bool QueuedFollowup { get; private set; }
        public bool Finished => Elapsed >= timing.Duration;
        public bool CanCancelForDash => Elapsed >= timing.DashCancelAt;
        public AttackPhase Phase => Finished ? AttackPhase.Finished : Elapsed < timing.Windup ? AttackPhase.Windup
            : Elapsed < timing.Windup + timing.Active ? AttackPhase.Active : AttackPhase.Recovery;

        public void Start(AttackTiming value, bool canCombo)
        {
            timing = value; allowsCombo = canCombo; Elapsed = 0; QueuedFollowup = false;
        }
        public bool TryQueueLight(float bufferSeconds)
        {
            if (!allowsCombo || Finished || !HealthPool.IsFinite(bufferSeconds)) return false;
            float firstValid = Math.Max(Elapsed, timing.ComboOpen);
            if (firstValid > timing.ComboClose || firstValid > Elapsed + Math.Max(0, bufferSeconds)) return false;
            QueuedFollowup = true;
            return true;
        }
        public bool Advance(float deltaTime)
        {
            if (Finished || !HealthPool.IsFinite(deltaTime) || deltaTime <= 0) return false;
            float before = Elapsed;
            Elapsed = Math.Min(timing.Duration, Elapsed + deltaTime);
            return before < timing.Windup + timing.Active && Elapsed >= timing.Windup;
        }
    }
}
