using LegendsAscend.Combat;
using UnityEngine;

namespace LegendsAscend.SwordThrow
{
    // Kinematic flight of the SAME weapon transform (never a copy). Sphere sweeps every frame: no tunnelling,
    // walls stop it, the first valid IDamageable anchors it. Owner colliders are ignored.
    public sealed class ThrownSwordFlight
    {
        public enum Result { Flying, Anchored, Stuck, Blocked, Expired }

        RaycastHit[] hits = new RaycastHit[32];
        readonly Collider[] overlaps = new Collider[16];
        Transform sword, owner;
        SwordThrowSettings s;
        Vector3 dir;
        float travelled;

        public IDamageable Target { get; private set; }
        public Transform Surface { get; private set; }
        Vector3 surfaceNormalLocal;
        public Vector3 SurfaceNormal => Surface ? Surface.TransformDirection(surfaceNormalLocal).normalized : Vector3.up;
        public bool SurfaceValid => Surface && Surface.gameObject.activeInHierarchy;
        public bool HasAnchor => TargetValid || (Target == null && SurfaceValid);
        public Vector3 AnchorLocalPos { get; private set; }
        public Quaternion AnchorLocalRot { get; private set; }
        public Vector3 Direction => dir;
        public string LastHit { get; private set; }

        public void Launch(Transform swordTransform, Transform ownerRoot, SwordThrowSettings settings, Vector3 origin, Vector3 direction)
        {
            sword = swordTransform; owner = ownerRoot; s = settings;
            dir = direction.sqrMagnitude > 1e-6f ? direction.normalized : ownerRoot.forward;
            travelled = 0f; Target = null; Surface = null;
            sword.SetParent(null, true);
            sword.position = origin;
            Orient();
        }

        public Result Tick(float dt)
        {
            Steer(dt);
            float step = Mathf.Min(s.ThrowSpeed * dt, s.MaxDistance - travelled);
            int n = Physics.SphereCastNonAlloc(sword.position, s.SweepRadius, dir, hits, step, s.HitMask, QueryTriggerInteraction.Collide);
            if (n == hits.Length) { hits = Physics.SphereCastAll(sword.position, s.SweepRadius, dir, step, s.HitMask, QueryTriggerInteraction.Collide); n = hits.Length; }   // saturated: never miss the nearest wall
            float best = float.MaxValue; int bi = -1; IDamageable bestTarget = null;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (!c || Owns(c.transform) || c.transform.IsChildOf(sword)) continue;
                var d = c.GetComponentInParent<IDamageable>();
                bool solid = !c.isTrigger;
                if (d == null && !solid) continue;                 // foreign triggers never stop the blade
                if (d != null && (!d.IsAlive || Owns(d.DamageRoot))) { if (!solid) continue; d = null; }
                float dist = hits[i].distance <= 0f ? 0f : hits[i].distance;
                if (dist < best) { best = dist; bi = i; bestTarget = d; }
            }
            if (bi >= 0)
            {
                // hit.distance==0 means it started overlapping: stay where it is
                sword.position += dir * Mathf.Max(0f, best);
                LastHit = hits[bi].collider.name;
                if (bestTarget != null) { AnchorTo(bestTarget); return Result.Anchored; }
                if (s.StickToSurfaces && hits[bi].collider) { StickTo(hits[bi].collider.transform, hits[bi].normal); return Result.Stuck; }
                return Result.Blocked;
            }
            sword.position += dir * step; travelled += step;
            Orient();
            return travelled >= s.MaxDistance - 1e-4f ? Result.Expired : Result.Flying;
        }

        // Light tracking: only targets inside a narrow cone ahead and close to the path; turn rate is capped.
        void Steer(float dt)
        {
            if (s.HomingRadius <= 0f || s.HomingTurnRate <= 0f) return;
            int n = Physics.OverlapSphereNonAlloc(sword.position + dir * s.HomingRadius, s.HomingRadius, overlaps, s.HitMask, QueryTriggerInteraction.Collide);
            float bestAngle = s.HomingConeDegrees; Vector3 bestDir = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                var d = overlaps[i] ? overlaps[i].GetComponentInParent<IDamageable>() : null;
                if (d == null || !d.IsAlive || !d.DamageRoot || Owns(d.DamageRoot)) continue;
                Vector3 to = overlaps[i].bounds.center - sword.position;
                float a = Vector3.Angle(dir, to);
                if (a < bestAngle) { bestAngle = a; bestDir = to.normalized; }
            }
            if (bestDir != Vector3.zero)
                dir = Vector3.RotateTowards(dir, bestDir, s.HomingTurnRate * Mathf.Deg2Rad * dt, 0f).normalized;
        }

        void StickTo(Transform surface, Vector3 normal)
        {
            sword.position += dir * s.StickDepth;                  // bite into the surface a little
            Surface = surface;
            surfaceNormalLocal = surface.InverseTransformDirection(normal.sqrMagnitude > 1e-6f ? normal : -dir);
            AnchorLocalPos = surface.InverseTransformPoint(sword.position);
            AnchorLocalRot = Quaternion.Inverse(surface.rotation) * sword.rotation;
        }

        void AnchorTo(IDamageable d)
        {
            Target = d;
            var root = d.DamageRoot;
            AnchorLocalPos = root.InverseTransformPoint(sword.position);
            AnchorLocalRot = Quaternion.Inverse(root.rotation) * sword.rotation;
        }

        // Follows the anchored target without reparenting (the target may be destroyed at any moment).
        public bool FollowAnchor()
        {
            Transform root;
            if (Target != null) { if (!TargetValid) return false; root = Target.DamageRoot; }
            else if (SurfaceValid) root = Surface;
            else return false;
            sword.SetPositionAndRotation(root.TransformPoint(AnchorLocalPos), root.rotation * AnchorLocalRot);
            return true;
        }

        public bool TargetValid
        {
            get
            {
                if (Target == null) return false;
                var mb = Target as MonoBehaviour;
                if (mb == null || !mb || !mb.isActiveAndEnabled) return false;   // destroyed or disabled
                return Target.IsAlive && Target.DamageRoot && Target.DamageRoot.gameObject.activeInHierarchy;
            }
        }

        public void ClearTarget() { Target = null; Surface = null; }

        bool Owns(Transform t) => t && owner && (t == owner || t.IsChildOf(owner));

        // Weapon local +Y is the blade (see SwordComboAttack.LateUpdate): point the tip along the flight.
        void Orient() { sword.rotation = Quaternion.FromToRotation(Vector3.up, dir); }
    }
}
