using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LegendsAscend.Combat
{
    public static class SkillTargets
    {
        public static Health[] Around(Vector3 center, float radius, GameObject owner)
        {
            return Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Collide)
                .Select(c => c.GetComponentInParent<Health>())
                .Where(h => h != null && h.IsAlive && !h.transform.IsChildOf(owner.transform) && h.gameObject.scene == owner.scene)
                .Distinct().OrderBy(h => (h.transform.position - center).sqrMagnitude).Take(12).ToArray();
        }
        public static bool Visible(Vector3 origin, Health target, GameObject owner)
        {
            var point = target.transform.position + Vector3.up;
            var delta = point - origin;
            foreach (var hit in Physics.RaycastAll(origin, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(owner.transform) && !hit.transform.IsChildOf(target.transform) && hit.distance < delta.magnitude - 0.05f) return false;
            return true;
        }
        public static Health[] Along(Vector3 from, Vector3 to, float radius, GameObject owner)
        {
            return Physics.OverlapCapsule(from + Vector3.up, to + Vector3.up, radius, ~0, QueryTriggerInteraction.Collide)
                .Select(c => c.GetComponentInParent<Health>())
                .Where(h => h != null && h.IsAlive && !h.transform.IsChildOf(owner.transform) && h.gameObject.scene == owner.scene)
                .Distinct().OrderBy(h => (h.transform.position - from).sqrMagnitude).Take(12).ToArray();
        }
        public static void Hit(Health target, GameObject owner, uint id, string name, float damage)
        {
            if (target != null && target.IsAlive)
                target.TakeDamage(new DamageRequest(owner, id, name, damage, target.transform.position + Vector3.up));
        }
    }
}
