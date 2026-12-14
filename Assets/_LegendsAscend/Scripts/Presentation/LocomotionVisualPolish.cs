using LegendsAscend.Combat;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Testing;
using UnityEngine;

namespace LegendsAscend.Presentation
{
    /// <summary>Small additive upper-body motion. Legs, player root and gameplay are never written.</summary>
    [DefaultExecutionOrder(9000), DisallowMultipleComponent]
    public sealed class LocomotionVisualPolish : MonoBehaviour
    {
        [Range(0f, 8f)] public float AirPitch = 4f;
        [Range(0f, 4f)] public float RunSway = 1.25f;
        [Range(0.1f, 0.4f)] public float LandingSeconds = 0.24f;
        public float AppliedPitch { get; private set; }
        public float AppliedSway { get; private set; }
        public float AirWeight { get; private set; }
        ProtagonistaTestLocomotion locomotion;
        SwordInvocationController invocation;
        SwordComboAttack combo;
        CombatReaction reaction;
        readonly Transform[] bones = new Transform[4];
        readonly Quaternion[] before = new Quaternion[4], written = new Quaternion[4];
        bool posed;
        float landedAt = -10f, landingStrength, airAge;

        void Awake()
        {
            locomotion = GetComponent<ProtagonistaTestLocomotion>();
            invocation = GetComponent<SwordInvocationController>();
            combo = GetComponent<SwordComboAttack>(); reaction = GetComponent<CombatReaction>();
            if (!locomotion || !locomotion.animator) { enabled = false; return; }
            foreach (var t in locomotion.animator.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Spine") bones[0] = t;
                else if (t.name == "Chest") bones[1] = t;
                else if (t.name == "Left_UpperArm") bones[2] = t;
                else if (t.name == "Left_LowerArm") bones[3] = t;
            }
            if (!bones[0] || !bones[1]) enabled = false;
        }
        void OnEnable() { if (locomotion) locomotion.Landed += Landed; }
        void OnDisable()
        {
            if (locomotion) locomotion.Landed -= Landed;
            Restore(); AirWeight = AppliedPitch = AppliedSway = 0f; landedAt = -10f;
        }
        void Landed(float height, bool hard)
        {
            // The authored hard landing/roll already absorbs impact. Only soften the quick landing.
            landedAt = hard || locomotion.IsRolling ? -10f : Time.time;
            landingStrength = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(0.3f, 3.2f, height));
        }
        void Restore()
        {
            if (!posed) return;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] && Quaternion.Angle(bones[i].localRotation, written[i]) < 0.01f)
                    bones[i].localRotation = before[i];
            posed = false;
        }
        void Update() { Restore(); }
        void LateUpdate()
        {
            if (!locomotion || !locomotion.animator) return;
            bool special = !locomotion.enabled || locomotion.IsWallRunning || locomotion.IsClimbing || locomotion.IsVaulting ||
                locomotion.IsMantling || locomotion.IsRolling || locomotion.IsTurning ||
                (invocation && (invocation.IsInvoking || invocation.ExternalLock));
            float cover = Mathf.Max(combo ? combo.OutputWeight : 0f, reaction ? reaction.VisualWeight : 0f);
            if (special) { AirWeight = AppliedPitch = AppliedSway = 0f; airAge = 0f; landedAt = -10f; return; }
            bool air = locomotion.IsAirborne;
            airAge = air ? airAge + Time.deltaTime : 0f;
            AirWeight = Mathf.MoveTowards(AirWeight, air ? 1f : 0f, Time.deltaTime / 0.12f);
            float free = 1f - Mathf.Clamp01(cover);
            float speed = Mathf.Clamp01(locomotion.HorizontalVelocity.magnitude / Mathf.Max(0.1f, locomotion.runSpeed));
            var state = locomotion.animator.GetCurrentAnimatorStateInfo(0);
            float sway = !air && state.IsName("Run") ? Mathf.Sin(state.normalizedTime * Mathf.PI * 2f) * RunSway * speed : 0f;
            float fall = Mathf.InverseLerp(2f, -8f, locomotion.VerticalVelocity);
            float pitch = AirWeight * AirPitch * Mathf.Lerp(0.55f, 1f, fall);
            float age = (Time.time - landedAt) / Mathf.Max(0.1f, LandingSeconds);
            if (age >= 0f && age < 1f)
                pitch += Mathf.Sin(age * Mathf.PI) * (1f - age) * 7f * landingStrength;
            AppliedPitch = pitch * free; AppliedSway = sway * free;
            for (int i = 0; i < bones.Length; i++) if (bones[i]) before[i] = bones[i].localRotation;
            Rotate(bones[0], transform.right, AppliedPitch * 0.45f);
            Rotate(bones[1], transform.right, AppliedPitch * 0.55f);
            Rotate(bones[1], transform.forward, AppliedSway);
            // A restrained counterbalance above the preserved leg animation; no periodic flapping.
            float reach = AirWeight * free * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(airAge / 0.18f));
            Rotate(bones[2], transform.forward, -4f * reach);
            Rotate(bones[3], transform.right, -3f * reach);
            for (int i = 0; i < bones.Length; i++) if (bones[i]) written[i] = bones[i].localRotation;
            posed = true;
        }
        static void Rotate(Transform bone, Vector3 axis, float degrees)
        { if (bone) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation; }
    }
}
