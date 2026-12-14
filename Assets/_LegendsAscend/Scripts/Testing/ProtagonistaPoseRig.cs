using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Testing
{
    // Test-only: applies demanding static poses to a Humanoid character by rotating its bones about their own
    // pivots in character-relative axes. Mirrors the Blender deformation test poses (Blender axes: +X = character
    // left, -Y = forward, +Z = up). Used with the Animator disabled; it never touches gameplay or physics.
    public sealed class ProtagonistaPoseRig
    {
        public static readonly string[] PoseNames =
        {
            "squat", "legraise", "kneeflex", "twist", "arms_up", "arms_cross", "arms_back", "highkick", "lunge", "punch", "splits"
        };

        private readonly Animator animator;
        private readonly Dictionary<HumanBodyBones, Transform> bones = new Dictionary<HumanBodyBones, Transform>();
        private readonly List<Transform> all = new List<Transform>();
        private readonly List<Vector3> bindPos = new List<Vector3>();
        private readonly List<Quaternion> bindRot = new List<Quaternion>();
        private Vector3 left, forward, up;
        private float handedness = 1f;

        public ProtagonistaPoseRig(Animator animator)
        {
            this.animator = animator;
            foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            {
                all.Add(t); bindPos.Add(t.localPosition); bindRot.Add(t.localRotation);
            }
            foreach (HumanBodyBones b in System.Enum.GetValues(typeof(HumanBodyBones)))
            {
                if (b == HumanBodyBones.LastBone) continue;
                Transform t = animator.GetBoneTransform(b);
                if (t != null) bones[b] = t;
            }
            ComputeAxes();
        }

        public void CaptureAxes() { ComputeAxes(); }

        private void ComputeAxes()
        {
            up = Vector3.up;
            Vector3 l = Bone(HumanBodyBones.LeftUpperArm).position - Bone(HumanBodyBones.RightUpperArm).position;
            l.y = 0f; left = l.normalized;
            Vector3 f = Bone(HumanBodyBones.LeftToes).position - Bone(HumanBodyBones.LeftFoot).position;
            f.y = 0f;
            // Feet may be splayed: derive forward from body axes; toes only choose the sign.
            Vector3 fwd = Vector3.Cross(left, up).normalized;
            if (Vector3.Dot(fwd, f) < 0f) fwd = -fwd;
            forward = fwd;
            // Blender basis (X,Y,Z) -> (left, -forward, up); handedness sign keeps rotation direction identical.
            handedness = Mathf.Sign(Vector3.Dot(left, Vector3.Cross(-forward, up)));
        }

        // Diagnostic: elevation (degrees) of the left upper arm; ~0 in a T-pose, strongly negative when hanging down.
        public string Diagnose()
        {
            Vector3 d = Bone(HumanBodyBones.LeftLowerArm).position - Bone(HumanBodyBones.LeftUpperArm).position;
            Vector3 hipsFwd = Bone(HumanBodyBones.Hips).forward;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "armElev={0:0.0} left=({1:0.00},{2:0.00},{3:0.00}) fwd=({4:0.00},{5:0.00},{6:0.00}) handed={7} transforms={8}",
                Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg, left.x, left.y, left.z, forward.x, forward.y, forward.z, handedness, all.Count);
        }

        public Vector3 Left => left;
        public Vector3 Forward => forward;

        private Transform Bone(HumanBodyBones b) => bones[b];
        private Vector3 V(Vector3 blender) => blender.x * left + (-blender.y) * forward + blender.z * up;

        public void ResetToBind()
        {
            for (int i = 0; i < all.Count; i++) { all[i].localPosition = bindPos[i]; all[i].localRotation = bindRot[i]; }
        }

        private void Rot(HumanBodyBones b, char axis, float deg)
        {
            Vector3 a = axis == 'X' ? Vector3.right : axis == 'Y' ? Vector3.up : Vector3.forward; // Blender axes
            Transform t = Bone(b);
            t.rotation = Quaternion.AngleAxis(deg * handedness, V(a).normalized) * t.rotation;
        }

        private void Move(HumanBodyBones b, float x, float y, float z) { Bone(b).position += V(new Vector3(x, y, z)); }

        private const HumanBodyBones LUL = HumanBodyBones.LeftUpperLeg, RUL = HumanBodyBones.RightUpperLeg;
        private const HumanBodyBones LLL = HumanBodyBones.LeftLowerLeg, RLL = HumanBodyBones.RightLowerLeg;
        private const HumanBodyBones LF = HumanBodyBones.LeftFoot, RF = HumanBodyBones.RightFoot;
        private const HumanBodyBones LUA = HumanBodyBones.LeftUpperArm, RUA = HumanBodyBones.RightUpperArm;
        private const HumanBodyBones LLA = HumanBodyBones.LeftLowerArm, RLA = HumanBodyBones.RightLowerArm;
        private const HumanBodyBones LS = HumanBodyBones.LeftShoulder, RS = HumanBodyBones.RightShoulder;
        private const HumanBodyBones HIPS = HumanBodyBones.Hips, SPINE = HumanBodyBones.Spine, CHEST = HumanBodyBones.Chest, UCHEST = HumanBodyBones.UpperChest, NECK = HumanBodyBones.Neck;

        public void Apply(string pose)
        {
            ResetToBind();
            switch (pose)
            {
                case "squat":
                    Move(HIPS, 0, 0.02f, -0.27f);
                    Rot(LUL, 'X', -100); Rot(RUL, 'X', -100); Rot(LUL, 'Z', 12); Rot(RUL, 'Z', -12);
                    Rot(LLL, 'X', 125); Rot(RLL, 'X', 125); Rot(LF, 'X', -35); Rot(RF, 'X', -35);
                    Rot(SPINE, 'X', -15); Rot(CHEST, 'X', -10); break;
                case "legraise":
                    Rot(LUL, 'X', -115); Rot(LLL, 'X', 35); Rot(RUL, 'X', 20); Rot(RLL, 'X', 70); break;
                case "kneeflex":
                    Rot(LUL, 'X', -45); Rot(RUL, 'X', -45); Rot(LLL, 'X', 95); Rot(RLL, 'X', 95); break;
                case "twist":
                    Rot(SPINE, 'Z', 30); Rot(CHEST, 'Z', 30); Rot(UCHEST, 'Z', 25); Rot(NECK, 'Z', 15); Rot(HIPS, 'Z', -10); Rot(CHEST, 'X', -15); break;
                case "arms_up":
                    Rot(LS, 'Y', -15); Rot(RS, 'Y', 15); Rot(LUA, 'Y', -80); Rot(RUA, 'Y', 80); Rot(LLA, 'Y', -40); Rot(RLA, 'Y', 40); break;
                case "arms_cross":
                    Rot(LUA, 'Z', -85); Rot(RUA, 'Z', 85); Rot(LLA, 'Z', -140); Rot(RLA, 'Z', 140); break;
                case "arms_back":
                    Rot(LUA, 'Z', 80); Rot(RUA, 'Z', -80); Rot(LUA, 'Y', 60); Rot(RUA, 'Y', -60); break;
                case "highkick":
                    Rot(RUL, 'X', -135); Rot(RLL, 'X', 15); Rot(LUL, 'X', -20); Rot(LLL, 'X', 40); Rot(SPINE, 'X', 20); Rot(CHEST, 'Y', 10); break;
                case "lunge":
                    Move(HIPS, 0, -0.05f, -0.15f);
                    Rot(LUL, 'X', -75); Rot(LLL, 'X', 95); Rot(RUL, 'X', 30); Rot(RLL, 'X', 60); Rot(LF, 'X', -20); Rot(RF, 'X', -50); break;
                case "punch":
                    Rot(SPINE, 'Z', -25); Rot(CHEST, 'Z', -25); Rot(RS, 'Z', -15); Rot(RUA, 'Z', 80); Rot(RLA, 'Z', 10);
                    Rot(LUA, 'Z', -70); Rot(LLA, 'Z', -120); Rot(LUA, 'Y', -40); break;
                case "splits":
                    Rot(LUL, 'Y', 60); Rot(RUL, 'Y', -60); Move(HIPS, 0, 0, -0.12f); break;
                default: break; // "tpose" or unknown: bind pose
            }
        }
    }
}
