using UnityEngine;
using LegendsAscend.SwordThrow.Vfx;
using LegendsAscend.Vfx.Extra;

namespace LegendsAscend.Vfx.Ascension
{
    // Camera work synchronised with the effect (reference video): a slow pull-back while charging, a sudden
    // pull-back with shake the moment the aura erupts, and a smooth return after the explosion.
    // The orbit camera still owns the pose: it rewrites its absolute position every LateUpdate (order 0); this
    // layer runs later (12600) and only adds a backward offset. If the orbit did not write this frame, the previous
    // offset is removed first (same restore pattern as ZCameraImpulse), so offsets never accumulate.
    // Shake uses ZCameraImpulse, FOV punch uses CameraFxController. Player zoom (distance) is never modified.
    public sealed class AscensionCameraLayer : AscensionLayer
    {
        ZCameraImpulse impulse; CameraFxController fx;
        Vector3 applied, lastWritten;
        // Smoothed dolly: the timeline/skills give a target; the camera leaves fast and always returns with a soft
        // critically damped ease (no jump when a target drops to 0, e.g. the transformation turning persistent).
        float dolly, dollyVel;

        protected override void Build()
        {
            if (!C.Camera) return;
            impulse = C.Camera.GetComponent<ZCameraImpulse>();
            fx = C.Camera.GetComponent<CameraFxController>();
        }

        void RemoveOffset()
        {
            if (!C.Camera) return;
            var t = C.Camera.transform;
            if ((t.position - lastWritten).sqrMagnitude < 1e-8f) t.position -= applied;
            applied = Vector3.zero;
        }

        public bool Returning => dolly > 0f;
        // After an effect ends naturally only the camera keeps ticking until it is home (a disable still uses Clear).
        public void Return(float dt) { if (dolly > 0f) ApplyDolly(0f, dt); }
        public static void ReturnAll(System.Collections.Generic.IEnumerable<AscensionLayer> layers, float dt)
        {
            if (layers == null) return;
            foreach (var l in layers) if (l is AscensionCameraLayer cam) cam.Return(dt);
        }

        bool ApplyDolly(float target, float dt)
        {
            var p = C.Profile;
            RemoveOffset();
            bool leaving = target > dolly;
            // the return is speed-capped (provisional, body heights/s) so a large dolly never snaps home in a few frames
            if (dt > 0f)
                dolly = Mathf.SmoothDamp(dolly, target, ref dollyVel, leaving ? p.DollyOutSmooth : p.DollyReturnSmooth, leaving ? Mathf.Infinity : p.DollyReturnMaxSpeed, dt);
            if (dolly < 0.0005f && target <= 0f) { dolly = 0f; dollyVel = 0f; }
            if (C.Camera && dolly > 0.0001f)
            {
                var t = C.Camera.transform;
                var back = -t.forward * (dolly * C.Height);
                // Keep clear of walls behind the camera (the orbit's own collision ignores this offset).
                float want = back.magnitude;
                if (Physics.SphereCast(t.position, 0.2f, back / want, out var hit, want, ~0, QueryTriggerInteraction.Ignore))
                    back = back / want * Mathf.Max(0, hit.distance - 0.05f);
                t.position += back; applied = back; lastWritten = t.position;
            }
            return leaving;
        }

        public override void Apply(in AscensionFrame f, float previousTime, float dt)
        {
            var p = C.Profile;
            bool leaving = ApplyDolly(Mathf.Max(0f, f.Dolly), dt);
            // a light tremble while the camera is being thrown back (the most intense moment), fading as it settles
            float pullShake = leaving ? Mathf.Clamp01(dollyVel / Mathf.Max(0.1f, p.DollyShakeVelocity)) * p.DollyShake : 0f;
            float shake = Mathf.Max(Mathf.Clamp01(f.Shake), pullShake) + C.StrikeEnergy * 0.15f;
            if (impulse && shake > 0.01f) impulse.Kick(p.MaxShake * Mathf.Clamp01(shake));
            if (fx && !f.Persistent && previousTime < p.ExplosionAt && f.Time >= p.ExplosionAt) fx.Punch(p.ExplosionFovPunch);
            if (fx && !f.Persistent && previousTime < p.FlashAt && f.Time >= p.FlashAt) fx.Punch(p.ExplosionFovPunch * 0.8f);
        }

        public override void Clear() { RemoveOffset(); dolly = 0f; dollyVel = 0f; }
    }
}
