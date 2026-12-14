using UnityEngine;

namespace LegendsAscend.Combat
{
    // Presentation only: keep the ankle, heel and toe envelope on the free side of real walls.
    // Solves the two-bone leg after all other pose writers; never moves the physical root.
    public sealed class ReactionFootSupport
    {
        sealed class Leg { public Transform Hip, Knee, Foot, Toe; }
        readonly Leg[] legs = new Leg[2];
        readonly RaycastHit[] hits = new RaycastHit[24];
        readonly CharacterController body;
        readonly Transform root;

        public ReactionFootSupport(Animator animator, CharacterController controller, Transform actor)
        {
            body = controller; root = actor;
            var bones = animator.GetComponentsInChildren<Transform>();
            for (int side = 0; side < 2; side++)
            {
                string prefix = side == 0 ? "Left_" : "Right_";
                var foot = animator.isHuman ? animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot) : null;
                var toe = animator.isHuman ? animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes) : null;
                if (!foot) foot = System.Array.Find(bones, t => t.name == prefix + "Foot");
                if (!toe) toe = System.Array.Find(bones, t => t.name == prefix + "Toes");
                if (foot && foot.parent && foot.parent.parent)
                    legs[side] = new Leg { Hip = foot.parent.parent, Knee = foot.parent, Foot = foot, Toe = toe };
            }
        }

        public void Apply(float referenceRadius)
        {
            if (!body || !body.enabled) return;
            float radius = Mathf.Clamp(referenceRadius * body.height * Mathf.Abs(root.lossyScale.y), .015f, .15f);
            foreach (var leg in legs)
            {
                if (leg == null || !leg.Foot) continue;
                Vector3 original = leg.Foot.position, goal = original;
                Vector3 toeOffset = leg.Toe ? leg.Toe.position - original : root.forward * radius;
                Vector3 forward = Vector3.ProjectOnPlane(toeOffset, Vector3.up);
                if (forward.sqrMagnitude < .000001f) forward = root.forward;
                forward.Normalize();
                float heel = Mathf.Max(radius, toeOffset.magnitude * .55f);
                // A second pass resolves corners without projecting against an infinite, stale contact plane.
                for (int pass = 0; pass < 2; pass++)
                {
                    goal += Correction(goal, radius);
                    goal += Correction(goal + toeOffset, radius);
                    goal += Correction(goal - forward * heel, radius);
                }
                if ((goal - original).sqrMagnitude > .00000001f) Solve(leg, goal);
            }
        }

        Vector3 Correction(Vector3 point, float radius)
        {
            Vector3 start = body.bounds.center; start.y = point.y;
            Vector3 delta = point - start; float length = delta.magnitude;
            if (length < .0001f) return Vector3.zero;
            int count = Physics.SphereCastNonAlloc(start, radius, delta / length, hits, length + .012f, ~0, QueryTriggerInteraction.Ignore);
            // Dense geometry must not silently drop the actual wall from a full nonalloc buffer.
            var results = count == hits.Length ? Physics.SphereCastAll(start, radius, delta / length, length + .012f, ~0, QueryTriggerInteraction.Ignore) : hits;
            if (results != hits) count = results.Length;
            Vector3 correction = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                var h = results[i];
                if (!h.collider || h.distance <= .0001f || h.transform.IsChildOf(root) || Mathf.Abs(h.normal.y) > .35f) continue;
                if (Physics.GetIgnoreLayerCollision(root.gameObject.layer, h.collider.gameObject.layer) || Physics.GetIgnoreCollision(body, h.collider)) continue;
                if (h.collider.GetComponentInParent<Health>()) continue; // another character is not a wall support
                Vector3 normal = Vector3.ProjectOnPlane(h.normal, Vector3.up).normalized;
                float under = radius + .012f - Vector3.Dot(point + correction - h.point, normal);
                if (under > 0f) correction += normal * under;
            }
            return correction;
        }

        static void Solve(Leg leg, Vector3 target)
        {
            var hip = leg.Hip; var knee = leg.Knee; var foot = leg.Foot;
            Quaternion footRotation = foot.rotation;
            SolveLimb(hip, knee, foot, target, knee.position - hip.position);
            foot.rotation = footRotation;
        }

        internal static void SolveLimb(Transform hip, Transform knee, Transform foot, Vector3 target, Vector3 bendPole)
        {
            float a = Vector3.Distance(hip.position, knee.position), b = Vector3.Distance(knee.position, foot.position);
            if (a < .0001f || b < .0001f) return;
            Vector3 direction = target - hip.position;
            float distance = Mathf.Clamp(direction.magnitude, Mathf.Abs(a - b) + .0001f, (a + b) * .9999f);
            direction.Normalize();
            Vector3 pole = Vector3.ProjectOnPlane(bendPole, direction);
            if (pole.sqrMagnitude < .000001f) pole = Vector3.ProjectOnPlane(hip.forward, direction);
            if (pole.sqrMagnitude < .000001f) pole = Vector3.ProjectOnPlane(Vector3.forward, direction);
            pole.Normalize();
            float along = (a * a + distance * distance - b * b) / (2f * distance);
            Vector3 bend = hip.position + direction * along + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            hip.rotation = Quaternion.FromToRotation(knee.position - hip.position, bend - hip.position) * hip.rotation;
            knee.rotation = Quaternion.FromToRotation(foot.position - knee.position, target - knee.position) * knee.rotation;
        }
    }
}
