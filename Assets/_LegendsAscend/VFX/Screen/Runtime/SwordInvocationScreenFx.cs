using LegendsAscend.Presentation.SwordInvocation;
using UnityEngine;

namespace LegendsAscend.Vfx.Screen
{
    // Optional bridge: an adapter owned by phase 3 may implement this. No camera/Volume writes here.
    public interface IScreenFxPulseReceiver { void PulseSwordInvocation(float strength, bool moving); }

    [DefaultExecutionOrder(400), DisallowMultipleComponent]
    public sealed class SwordInvocationScreenFx : MonoBehaviour
    {
        public SwordInvocationController Source;
        public ScreenFxOverlay Overlay;
        public ScreenFxProfile Profile;
        public Light HandLight;
        public MonoBehaviour OptionalPulseReceiver;
        private IScreenFxPulseReceiver receiver;
        private int invocation, grab, interrupted, impactStart = -100;
        private bool active, moving, grabbed;
        private float grabAt;

        private void OnEnable()
        {
            receiver = OptionalPulseReceiver as IScreenFxPulseReceiver;
            Snapshot(); ResetFx();
        }
        private void Snapshot()
        {
            if (!Source) return;
            invocation = Source.InvocationCount; grab = Source.GrabCount; interrupted = Source.InterruptedCount;
        }
        private void OnDisable() { ResetFx(); }
        private void ResetFx()
        {
            active = false; grabbed = false; impactStart = -100;
            if (Overlay) Overlay.Clear();
            if (HandLight) { HandLight.intensity = 0; HandLight.enabled = false; }
        }
        private void LateUpdate()
        {
            if (!Source || !Source.isActiveAndEnabled || !Source.Settings || !Profile || !Overlay || !Overlay.isActiveAndEnabled)
            { ResetFx(); Snapshot(); return; }
            if (invocation != Source.InvocationCount)
            {
                ResetFx(); active = true;
                // Moving invocation can start AND finish before this poll (slow frame).
                moving = Source.IsMovingInvocation || (!Source.IsInvoking && Source.IsEquipped &&
                    Source.Settings.AllowWhileMoving && Source.InvocationTime < Source.Settings.GrabTime &&
                    Source.InvocationTime >= Source.Settings.MovingGrabTime);
            }
            if (interrupted != Source.InterruptedCount || (active && !Source.IsInvoking && !Source.IsEquipped))
            { ResetFx(); Snapshot(); return; }
            if (active && grab != Source.GrabCount)
            {
                grabbed = true; grabAt = Time.time; impactStart = Time.frameCount;
                if (OptionalPulseReceiver && receiver != null)
                    receiver.PulseSwordInvocation(moving ? Profile.MovingScale : 1, moving);
            }
            Snapshot();
            if (!active) return;
            if (!Source.IsInvoking && !grabbed) { ResetFx(); return; }
            float age = grabbed ? Mathf.Max(0, Time.time - grabAt) : 0;
            float duration = Mathf.Max(0.01f, moving ? Profile.MovingDecay : Profile.DecayDuration);
            if (grabbed && age >= duration) { ResetFx(); return; }
            float fade = grabbed ? Mathf.Pow(1 - Mathf.Clamp01(age / duration), 2) : 1;
            float scale = moving ? Mathf.Clamp01(Profile.MovingScale) : 1;
            float appearance = moving ? Source.Settings.MovingAppearanceTime : Source.Settings.AppearanceTime;
            float rise = Mathf.Clamp01((Source.InvocationTime - appearance) / Mathf.Max(0.01f, Profile.AppearanceRise));
            float lines = (grabbed ? fade : 0.12f) * scale;
            float rays = (grabbed ? fade : rise * 0.5f) * scale;
            float flash = grabbed ? Mathf.Clamp01(1 - age / Mathf.Max(0.01f, Profile.FlashDuration)) * scale : 0;
            float vignette = moving ? 0 : fade * (0.7f + 0.15f * Mathf.Sin(Time.time * 9));
            // Frame cap plus wall-clock cap: never leave an impact stuck at low frame rates or pause.
            float impact = grabbed && Time.frameCount - impactStart < Mathf.Clamp(Profile.ImpactFrames, 1, 3) && age < 0.05f ? scale : 0;
            Vector2 center = Profile.DefaultCenter;
            Transform grip = Source.Weapon ? Source.Weapon.GripSocket : null;
            if (grip && Overlay.TargetCamera)
            {
                Vector3 viewport = Overlay.TargetCamera.WorldToViewportPoint(grip.position);
                if (viewport.z > 0) center = new Vector2(Mathf.Clamp(viewport.x, 0.05f, 0.95f), Mathf.Clamp(viewport.y, 0.05f, 0.95f));
            }
            Overlay.Present(center, lines, flash, vignette, rays, impact);
            if (HandLight)
            {
                float energy = (grabbed ? fade : rise * 0.6f) * scale;
                HandLight.enabled = Profile.PointLight && grip && energy > 0.001f;
                if (grip) HandLight.transform.position = grip.position;
                HandLight.color = Profile.Violet;
                HandLight.range = Mathf.Max(0.01f, Profile.LightRange) * Mathf.Lerp(0.3f, 1, Mathf.Clamp01(energy));
                HandLight.intensity = Profile.PointLight ? Mathf.Max(0, Profile.LightIntensity) * energy : 0;
            }
        }
    }
}
