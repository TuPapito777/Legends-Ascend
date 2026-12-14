using UnityEngine;

namespace LegendsAscend.Presentation.SwordCombo
{
    // Data of the sword guard (03-12-2026, user: hold the right mouse button, the sword protects with the other hand
    // supporting the blade; frontal hits are fully blocked). Lives in Resources so the guard can be added at runtime
    // without scene edits. All values are provisional.
    [CreateAssetMenu(menuName = "Legends Ascend/Combat/Sword Guard Settings")]
    public sealed class SwordGuardSettings : ScriptableObject
    {
        public const string ResourcePath = "Guard/SwordGuardSettings";
        public string Binding = "<Mouse>/rightButton";
        [Tooltip("Guard pose loop (Standing Block Idle retargeted, Generic).")]
        public AnimationClip IdleClip;
        [Tooltip("Blocked-hit reaction (Standing Block React Large retargeted, Generic).")]
        public AnimationClip ReactClip;
        [Header("Timing (s)")]
        [Tooltip("Transition into / out of the guard pose (s, smoothstep).")]
        [Min(0.01f)] public float BlendIn = 0.22f, BlendOut = 0.2f;
        [Tooltip("Blend into and out of the block reaction.")]
        [Min(0.01f)] public float ReactBlend = 0.05f, ReactOutBlend = 0.12f;
        [Tooltip("Playback speed of the reaction clip (1 = clip timing, which the user approved).")]
        [Range(0.5f, 2f)] public float ReactSpeed = 1f;
        [Header("Rules")]
        [Tooltip("Half-angle (deg) around the facing in which a hit counts as frontal and is blocked.")]
        [Range(10f, 120f)] public float FrontHalfAngle = 90f;   // 03-12 user: the whole front (180 deg); from behind the hit lands
        [Tooltip("Turn the body toward the camera forward while guarding (deg/s; 0 = keep facing). 03-12 user: off.")]
        [Min(0f)] public float FaceCameraSpeed = 0f;
        [Tooltip("On a blocked hit the body turns to face the attacker at this speed (deg/s).")]
        [Min(0f)] public float FaceAttackerSpeed = 900f;
        [Tooltip("Pushback (m) of a blocked hit, applied over PushTime.")]
        [Min(0f)] public float PushDistance = 0.22f, PushTime = 0.14f;
        [Header("Sword between the hands")]
        [Tooltip("The blade points from the right fist to the left palm; this lifts the target so the blade rests on the palm (m, world up).")]
        public float PalmLift = 0.035f;
        [Tooltip("How much the blade is turned toward the left palm (0 = clip pose of the hand, 1 = fully).")]
        [Range(0f, 1f)] public float BladeToPalm = 1f;
        [Tooltip("Maximum turn (deg) of the right wrist to aim the blade (03-12 user: the arm looked broken at ~90 deg).")]
        [Range(0f, 90f)] public float MaxWristTurn = 45f;
        [Tooltip("Left elbow hint for the palm IK: down and out from the body (keeps the elbow natural).")]
        [Range(0f, 1f)] public float ElbowDown = 0.7f;
        [Tooltip("Turn the flat of the blade toward the front (protects with the flat, readable from the camera).")]
        [Range(0f, 1f)] public float FlatToFront = 0.6f;
        [Tooltip("Pull the left palm onto the blade line (two-bone IK) when the clip leaves it off.")]
        [Range(0f, 1f)] public float LeftHandOnBlade = 1f;
        [Tooltip("Where the left palm may sit along the blade (fraction of BladeLength from the grip).")]
        public Vector2 PalmRange = new Vector2(0.3f, 0.8f);
        [Min(0.1f)] public float BladeLength = 1.1f;
        [Header("Effects (purple, RefFx)")]
        public bool Effects = true;
        [Range(0f, 3f)] public float EffectIntensity = 1f;
    }
}
