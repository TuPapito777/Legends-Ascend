using UnityEngine;

namespace LegendsAscend.Player
{
    // Queries only. Callers retain movement authority; no Transform, controller settings or gameplay state is written.
    public static class CharacterPlacement
    {
        public static void Capsule(CharacterController body, Vector3 position, Quaternion rotation,
            out Vector3 a, out Vector3 b, out float radius)
        {
            Vector3 s = body.transform.lossyScale;
            s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            radius = body.radius * Mathf.Max(s.x, s.z);
            Vector3 center = position + rotation * Vector3.Scale(body.center, s);
            Vector3 half = rotation * Vector3.up * Mathf.Max(0f, body.height * s.y * 0.5f - radius);
            a = center - half; b = center + half;
        }

        public static bool IsFree(CharacterController body, Vector3 position, Quaternion rotation, int mask, Transform extraIgnore = null)
        {
            Capsule(body, position, rotation, out Vector3 a, out Vector3 b, out float r);
            // Permit the contact skin, while testing the actual feet rather than an artificially raised capsule.
            r = Mathf.Max(0.01f, r - Mathf.Min(0.02f, body.skinWidth * 0.5f));
            foreach (var c in Physics.OverlapCapsule(a, b, r, mask, QueryTriggerInteraction.Ignore))
                if (!Ignored(c, body, extraIgnore)) return false;
            return true;
        }

        static bool Ignored(Collider c, CharacterController body, Transform extraIgnore)
        {
            return !c || c.transform.IsChildOf(body.transform) || (extraIgnore && c.transform.IsChildOf(extraIgnore)) ||
                Physics.GetIgnoreCollision(body, c);
        }

        // Cancelar una trayectoria con la cápsula apagada. Buscar apoyo bajo la posición
        // actual, retrocediendo hacia el último punto seguro si la cápsula no cabe.
        internal static Vector3 ExitOnFloor(CharacterController body, Vector3 from, Vector3 safe,
            Quaternion upright, int mask, Transform ignore = null)
        {
            float slope = Mathf.Max(.65f, Mathf.Cos(body.slopeLimit * Mathf.Deg2Rad));
            for (int i = 0; i < 7; i++)
            {
                var p = Vector3.Lerp(from, safe, i / 7f);
                float depth = Mathf.Clamp(p.y - safe.y + 2f, 1f, 18f);
                if (!Physics.Raycast(p + Vector3.up * .3f, Vector3.down, out var h, depth, mask,
                    QueryTriggerInteraction.Ignore)) continue;
                if (h.normal.y < slope || Ignored(h.collider, body, ignore) ||
                    h.collider.GetComponentInParent<Combat.IDamageable>() != null) continue;
                Vector3 feet = h.point + Vector3.up * .012f;
                if (IsFree(body, feet, upright, mask, ignore)) return feet;
            }
            return safe;
        }

        // Lift a candidate whose feet would be below a nearby walkable surface. Never lower it or snap a high arrival
        // down to a remote floor. The final capsule query also rejects ceilings and walls at the corrected position.
        public static bool TryUpright(CharacterController body, Vector3 desired, Quaternion rotation, int mask,
            float maxLift, out Vector3 result, Transform extraIgnore = null)
        {
            result = desired;
            if (IsFree(body, desired, rotation, mask, extraIgnore)) return true;
            Capsule(body, desired, rotation, out Vector3 a, out Vector3 b, out float r);
            float bottom = Mathf.Min(a.y, b.y) - r;
            Vector3 foot = (a.y <= b.y ? a : b); foot.y = bottom;
            float centerY = (a.y + b.y) * 0.5f;
            float lift = 0f;
            foreach (var h in Physics.RaycastAll(foot + Vector3.up * (maxLift + 0.05f), Vector3.down,
                maxLift + 0.1f, mask, QueryTriggerInteraction.Ignore))
            {
                if (Ignored(h.collider, body, extraIgnore) || h.normal.y < 0.65f) continue;
                // A surface above the body centre is a ceiling/overhang, not a floor correction. Pull the arrival
                // back instead of lifting the player through it onto its roof.
                if (h.point.y > centerY) continue;
                float correction = h.point.y + 0.01f - bottom;
                if (correction > 0f && correction <= maxLift) lift = Mathf.Max(lift, correction);
            }
            result.y += lift;
            return IsFree(body, result, rotation, mask, extraIgnore);
        }
    }
}
