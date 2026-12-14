using System;
using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Combat
{
    [DisallowMultipleComponent]
    public sealed class CombatHitDetector : MonoBehaviour
    {
        [SerializeField] private LayerMask targetMask = ~0;
        [SerializeField] private LayerMask obstructionMask = ~0;
        [SerializeField] private bool drawHitbox = true;
        private readonly HashSet<IDamageable> hitThisSwing = new HashSet<IDamageable>();
        public event System.Action<Collider, Vector3, Vector3, uint, int> EnvironmentOverlap;
        private AttackContext context;
        private bool hasContext;
        private Vector3 center, halfSize;
        private Quaternion orientation;
        public void BeginSwing(AttackContext value) { context = value; hasContext = true; hitThisSwing.Clear(); }
        public void EndSwing() { hasContext = false; hitThisSwing.Clear(); }

        public void Sample(Action<DamageReport> onImpact)
        {
            if (!hasContext || context.Source == null) return;
            Transform owner = context.Source.transform;
            Vector3 forward = Vector3.ProjectOnPlane(owner.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.001f) return;
            AttackSpec spec = context.Spec;
            Vector3 origin = owner.position + Vector3.up * spec.CenterHeight;
            orientation = Quaternion.LookRotation(forward, Vector3.up);
            halfSize = new Vector3(spec.Width, spec.Height, spec.Reach) * 0.5f;
            center = origin + forward * spec.Reach * 0.5f;
            // Allocating query avoids silently dropping targets from a saturated fixed-size buffer.
            Collider[] overlaps = Physics.OverlapBox(center, halfSize, orientation, targetMask, QueryTriggerInteraction.Collide);
            foreach (Collider collider in overlaps)
            {
                if (collider == null) continue;
                IDamageable receiver = collider.GetComponentInParent<IDamageable>();
                if (receiver == null)
                {
                    EnvironmentOverlap?.Invoke(collider, origin, forward, context.SwingId, obstructionMask);
                    continue;
                }
                if (!receiver.IsAlive || hitThisSwing.Contains(receiver)) continue;
                Transform target = receiver.DamageRoot;
                if (target == null || target.IsChildOf(owner) || owner.IsChildOf(target)) continue;
                Vector3 point = collider.ClosestPoint(origin);
                if (Occluded(origin, point, owner, target)) continue;
                // Mark before callbacks so multiple colliders or nested feedback cannot duplicate damage.
                hitThisSwing.Add(receiver);
                var request = new DamageRequest(context.Source, context.SwingId, context.StyleName + ": " + spec.Name, spec.Damage, point);
                DamageReport report = receiver.TakeDamage(request);
                if (report.Applied) onImpact?.Invoke(report);
            }
        }
        private bool Occluded(Vector3 origin, Vector3 point, Transform owner, Transform target)
        {
            Vector3 delta = point - origin;
            float distance = delta.magnitude;
            if (distance <= 0.001f) return false;
            foreach (RaycastHit hit in Physics.RaycastAll(origin, delta / distance, distance, obstructionMask, QueryTriggerInteraction.Ignore))
            {
                Transform obstacle = hit.collider.transform;
                if (obstacle.IsChildOf(owner) || obstacle.IsChildOf(target)) continue;
                // Other fighters are not solid cover: a swing reaches everyone inside its box.
                if (hit.distance < distance - 0.001f && hit.collider.GetComponentInParent<IDamageable>() == null) return true;
            }
            return false;
        }
        private void OnDrawGizmosSelected()
        {
            if (!drawHitbox || !hasContext) return;
            Gizmos.color = Color.yellow;
            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(center, orientation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, halfSize * 2);
            Gizmos.matrix = previous;
        }
    }
}

