using UnityEngine;

namespace LegendsAscend.SwordThrow
{
    // Ability Z tuning. Every value is PROVISIONAL (functional test values, not balance).
    [CreateAssetMenu(menuName = "Legends Ascend/Sword Throw (Z) Settings")]
    public sealed class SwordThrowSettings : ScriptableObject
    {
        [Header("Input")]
        public string Binding = "<Keyboard>/z";
        [Tooltip("Seconds Z must stay pressed (sword away) to recall it without the dragon.")]
        [Min(0.05f)] public float HoldThreshold = 0.35f;
        [Tooltip("Seconds between the end of one Z cycle and the next throw.")]
        [Min(0f)] public float Cooldown = 0.6f;
        [Tooltip("A throw pressed slightly early (cooldown, combo swing, end of the R invocation) fires as soon as it is allowed.")]
        [Min(0f)] public float ThrowBufferTime = 0.3f;

        [Header("Clips (Generic, retargeted to the protagonist)")]
        public AnimationClip ThrowClip;
        public AnimationClip FinalAttackClip;
        [Tooltip("Optional dedicated recall clip. Empty: a segment of ThrowClip is used.")]
        public AnimationClip RecallClip;
        [Tooltip("Bone whose subtree is the upper body (throw/recall overlay keeps the legs on locomotion).")]
        public string UpperBodyRoot = "Spine";

        [Header("Throw animation")]
        [Min(0.1f)] public float ThrowPlaybackSpeed = 1.3f;
        [Tooltip("Clip time (s, before speed) where the sword leaves the hand.")]
        [Min(0f)] public float ReleaseTime = 0.47f;
        [Tooltip("Clip time (s) where the throw overlay starts fading out.")]
        [Min(0f)] public float ThrowEndTime = 0.75f;

        [Header("Projectile")]
        [Min(1f)] public float ThrowSpeed = 45f;
        [Min(1f)] public float MaxDistance = 70f;
        [Min(0.01f)] public float SweepRadius = 0.2f;
        [Tooltip("Enemies inside this radius of the flight path are tracked slightly.")]
        [Min(0f)] public float HomingRadius = 4f;
        [Range(0f, 90f)] public float HomingConeDegrees = 25f;
        [Tooltip("Maximum homing turn rate (deg/s). Low on purpose: no exaggerated curves.")]
        [Range(0f, 720f)] public float HomingTurnRate = 120f;
        [Tooltip("Seconds the sword may stay away (flight + anchored) before returning by itself.")]
        [Min(0.5f)] public float MaxOutTime = 8f;
        [Tooltip("Pause at the end point/wall before the automatic return (visual readability).")]
        [Min(0f)] public float AutoReturnDelay = 0.2f;
        public LayerMask HitMask = ~0;
        [Tooltip("The sword sticks into walls/solid surfaces (instead of returning) and the dragon can dash to it.")]
        public bool StickToSurfaces = true;
        [Min(0f)] public float StickDepth = 0.12f;
        [Min(0f)] public float ThrowDamage = 15f;

        [Header("Recall (hold Z)")]
        [Min(0f)] public float RecallClipStart = 0.05f;
        [Min(0.05f)] public float RecallDuration = 0.3f;

        [Header("Teleport (second tap, 02-12-2026: replaces the dragon; provisional)")]
        [Tooltip("Tap Z with the sword stuck: the player dissolves into shadow and reappears directly at the sword (no dragon flight). Off = the old dragon dash.")]
        public bool TeleportInsteadOfDragon = true;
        [Tooltip("Seconds the player stays invisible between vanishing and reappearing at the sword.")]
        [Range(0f, 0.4f)] public float TeleportVanishTime = 0.1f;
        [Tooltip("Radius used to find free space for the arrival (m).")]
        [Min(0.1f)] public float TeleportClearance = 0.35f;

        [Header("Dragon dash (second tap)")]
        [Min(1f)] public float DragonSpeed = 28f;
        [Tooltip("Seconds to reach DragonSpeed from DashStartSpeedFactor (readable take-off).")]
        [Min(0f)] public float DashAccelTime = 0.25f;
        [Range(0.05f, 1f)] public float DashStartSpeedFactor = 0.35f;
        [Tooltip("Horizontal distance kept in front of the target where the final attack starts.")]
        [Min(0.3f)] public float StopDistance = 1.4f;
        [Min(0.1f)] public float MaxDashTime = 3.5f;
        [Tooltip("Sword stuck in a surface: distance kept from it along its normal.")]
        [Min(0.2f)] public float SurfaceStandOff = 0.7f;
        [Tooltip("Sword stuck in a surface: height of the sword above the player's feet on arrival.")]
        public float SurfaceChestHeight = 1.0f;
        [Tooltip("Flight path: a smooth arc over uneven ground/obstacles. Lift (m) = base + per metre of distance.")]
        [Min(0f)] public float DashArcLift = 1.2f;
        [Min(0f)] public float DashArcLiftPerMeter = 0.08f;
        [Tooltip("Highest arc tried to clear obstacles on take-off (m).")]
        [Min(0f)] public float DashArcMaxLift = 6f;
        [Tooltip("Radius of the clearance/collision sweep along the flight (m).")]
        [Min(0.05f)] public float DashClearanceRadius = 0.4f;
        [Tooltip("Camera turn around the player during the dragon flight (degrees, 0 = off). Ends on the starting view.")]
        public float DashCameraSpin = 360f;
        [Tooltip("Legacy (unused): the spin now lasts the whole flight, following its progress.")]
        [Min(0.2f)] public float DashCameraSpinTime = 1.0f;
        [Tooltip("Flights shorter than this (m, arc length) get no camera spin (provisional).")]
        [Min(0f)] public float DashCameraSpinMinDistance = 5f;
        [Tooltip("If the flight ends early (blocked/target lost) the remaining turn finishes in this many seconds.")]
        [Min(0.05f)] public float DashCameraSpinFinishTime = 0.2f;
        [Min(0.01f)] public float DragonScale = 3.5f;
        [Tooltip("Rotation applied to the dragon model so its head points along the dash.")]
        public Vector3 DragonRotationOffset = new Vector3(0f, 90f, 0f);
        [Tooltip("Height of the dragon pivot above the player's feet.")]
        public float DragonHeight = 0.9f;
        [Tooltip("Camera follow sharpness at the start of the dash (0 = do not touch the camera). Low = the camera lags behind the dragon.")]
        [Min(0f)] public float DashCameraSharpness = 22f;
        [Tooltip("Camera follow sharpness reached when the dragon arrives (the camera catches up for the final attack). 0 = same as DashCameraSharpness.")]
        [Min(0f)] public float DashCameraArrivalSharpness = 0f;
        [Tooltip("Remaining metres where the camera starts catching up.")]
        [Min(0.1f)] public float DashCameraCatchUpDistance = 4f;

        [Header("Final two-handed attack")]
        [Min(0.1f)] public float FinalPlaybackSpeed = 1f;
        [Tooltip("Clip time (s) where the sword returns to the hand.")]
        [Min(0f)] public float GrabTime = 0.02f;
        [Min(0f)] public float ImpactTime = 0.4f;
        [Tooltip("Clip time (s) where control returns to locomotion (overlay fades out).")]
        [Min(0f)] public float RecoveryStart = 0.55f;
        [Tooltip("Clip time (s) where the feet of the jump attack touch the ground. Arriving in the air, the body descends to land at this time.")]
        [Min(0f)] public float FinalLandTime = 0.33f;
        [Tooltip("Max height (m) the landing sync covers; higher arrivals fall with normal gravity.")]
        [Min(0f)] public float FinalMaxSyncDrop = 6f;
        [Tooltip("Seconds the final clip freezes at the impact (presentation hit-stop; damage is applied once, at the impact).")]
        [Min(0f)] public float FinalHitStop = 0f;
        [Tooltip("Fade-out of the final attack overlay (deep crouch -> locomotion). 0 = BlendOut.")]
        [Min(0f)] public float FinalBlendOut = 0f;
        [Min(0f)] public float FinalDamage = 40f;
        [Header("Final attack on a wall (sword stuck in a wall)")]
        [Tooltip("The final attack is performed ON the wall: the character is rotated so the wall is its floor.")]
        public bool FinalOnWalls = true;
        [Tooltip("A stuck surface counts as a wall when |normal.y| is below this.")]
        [Range(0f, 1f)] public float WallMaxNormalY = 0.5f;
        [Tooltip("Seconds to stand up off the wall after the blow (then: wall run if pushing toward it, otherwise fall).")]
        [Min(0f)] public float WallUprightTime = 0.18f;
        [Tooltip("Gap (m) kept between the capsule and the wall when control is handed back.")]
        [Min(0f)] public float WallReleaseClearance = 0.08f;
        [Min(0.1f)] public float FinalRadius = 1.8f;
        public float FinalForwardOffset = 1.0f;

        [Header("Transitions")]
        [Min(0f)] public float BlendIn = 0.08f;
        [Min(0f)] public float BlendOut = 0.22f;
        [Tooltip("Safety: any state lasting longer than this is aborted and everything restored.")]
        [Min(1f)] public float StateTimeout = 8f;
    }
}
