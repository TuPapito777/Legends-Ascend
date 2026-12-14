using LegendsAscend.SwordThrow;
using UnityEngine;

namespace LegendsAscend.Vfx.ReferenceEfectos
{
    // Presentation of the Z teleport and of its final strike (03-12, user: no lightning, energy impact, the body becomes
    // a very fast energy shadow and, right before it appears, it is energy first and then the body; play with the camera):
    //  departure = the pose turns into energy and evaporates, energy copies streak along the path + a soft light thread;
    //  arrival   = an energy overlay on the real body that burns away and reveals it, small flare and ring;
    //  impact    = energy sphere, flare, horizontal force wave, rings, crescent, sparks, rising glitter, smoke, light;
    //  camera    = additive deltas on the orbit camera (pull back + tilt on departure, closer on arrival, kick on the
    //              impact, back to 0); always removed on abort/disable.
    // Listens to SwordThrowAbility events only; never touches damage, movement or the ability's own camera logic.
    [DisallowMultipleComponent]
    public sealed class RefZTeleportFx : MonoBehaviour
    {
        public SwordThrowAbility Ability;
        [Tooltip("Legacy ink trail (no longer used by Z: the energy body replaces the black silhouette).")]
        public RefShadowTrail Shadow;
        [Range(0f, 3f)] public float Intensity = 1f;
        [Tooltip("Energy burst on the final strike.")]
        public bool ImpactBurst = true;
        [Tooltip("Legacy (off): the shared screen warp drew a blue ring.")]
        public bool ScreenRipple = true;

        [Header("Energy body (provisional)")]
        [Range(0, 6)] public int PathCopies = 3;
        [Min(.05f)] public float CopyLife = .25f;
        [Min(0f)] public float ArrivalHold = .07f;
        [Min(.04f)] public float ArrivalBurn = .28f;

        [Header("Camera (additive, provisional)")]
        public bool CameraMoves = true;
        public float DepartDistance = 1.2f, DepartPitch = 7f;
        public float ArriveDistance = .4f, ArrivePitch = 3f;
        public float ImpactDistance = 1.4f, ImpactPitch = 4f;
        [Min(.05f)] public float CameraReturn = .6f;
        [Tooltip("Seconds after the arrival with no final strike before the camera returns.")]
        [Min(.1f)] public float ArriveHoldMax = 1.2f;

        RefEnergyBody energy;
        Vector3 departFrom;
        float camDist, camPitch, appliedDist, appliedPitch, targetDist, targetPitch, camSpeed, returnAt = -1f;

        float K => Intensity;

        void Awake()
        {
            if (!Ability) Ability = GetComponent<SwordThrowAbility>();
            if (!Shadow) Shadow = GetComponent<RefShadowTrail>();
        }

        void OnEnable()
        {
            if (!Ability) return;
            Ability.TeleportDeparted += Depart; Ability.TeleportArrived += Arrive; Ability.FinalImpact += Impact; Ability.Aborted += Abort;
        }

        void OnDisable()
        {
            if (Ability) { Ability.TeleportDeparted -= Depart; Ability.TeleportArrived -= Arrive; Ability.FinalImpact -= Impact; Ability.Aborted -= Abort; }
            ResetCamera();
            if (energy) energy.Clear();
        }

        RefEnergyBody Energy => energy ? energy : (energy = RefEnergyBody.On(this));

        void Depart(Vector3 from, Vector3 to)
        {
            departFrom = from;
            Vector3 chest = from + Vector3.up * .95f, toChest = to + Vector3.up * .95f, dir = Vector3.ProjectOnPlane(to - from, Vector3.up);
            if (dir.sqrMagnitude < 1e-3f) dir = transform.forward; dir.Normalize();
            float vanish = Ability && Ability.Settings ? Ability.Settings.TeleportVanishTime : .1f;
            var e = Energy;
            if (e)
            {   // the pose becomes energy where it stood, then fast copies streak toward the arrival
                e.Ghost(Vector3.zero, dir, .3f, .95f, .2f, 0f, .1f);
                for (int i = 1; i <= PathCopies; i++)
                {
                    float f = i / (PathCopies + 1f);
                    e.Ghost(Vector3.Lerp(from, to, f) - from, dir, CopyLife, Mathf.Lerp(.75f, .45f, f), .4f, f * vanish, .05f);
                }
            }
            RefFx.Beam(chest, toChest, .16f, .1f * K, .9f * K);
            RefFx.Glitter(Vector3.Lerp(chest, toChest, .5f), Mathf.Max(.6f, (to - from).magnitude * .4f), 26, .5f);
            RefFx.Glow(chest, .5f, 1.6f, .16f, .8f * K, null, true);
            RefFx.Ring(from + Vector3.up * .05f, Vector3.up, .3f, 1.4f, .28f, false, .55f * K, true);
            RefFx.Flash(chest, 5f * K, 6f, .2f, true);
            SetCamera(DepartDistance, DepartPitch, 18f);
        }

        void Arrive(Vector3 at)
        {
            Vector3 chest = at + Vector3.up * .95f;
            Vector3 dir = Vector3.ProjectOnPlane(at - departFrom, Vector3.up); if (dir.sqrMagnitude < 1e-3f) dir = transform.forward; dir.Normalize();
            var e = Energy;
            if (e) e.Overlay(ArrivalHold, ArrivalBurn, dir, .3f);   // energy first, then the body is revealed
            RefFx.Flare(chest, 1.6f * K, .14f, 1f * K);
            RefFx.Glow(chest, 1f, .3f, .14f, .9f * K);
            RefFx.Glitter(chest, .7f, 22, .45f);
            RefFx.Sparks(chest, 12, 2f, 6f, .3f, dir * .5f, 1f, .035f);
            RefFx.Ring(at + Vector3.up * .05f, Vector3.up, .4f, 1.9f, .3f, true, .7f * K, true);
            RefFx.Flash(chest, 6f * K, 6f, .22f);
            SetCamera(ArriveDistance, ArrivePitch, 10f);
            returnAt = Time.time + ArriveHoldMax;
        }

        void Impact(Vector3 centre, int hits)
        {
            if (ImpactBurst)
            {
                Vector3 ground = new Vector3(centre.x, transform.position.y + .05f, centre.z);
                Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up); if (fwd.sqrMagnitude < 1e-3f) fwd = Vector3.forward; fwd.Normalize();
                float k = Intensity * (hits > 0 ? 1f : .7f);
                RefFx.GlowSustain(centre + Vector3.up * .3f, .7f, 1.1f, .14f, .8f * k);       // energy sphere
                RefFx.Glow(centre + Vector3.up * .3f, 1.2f, 2.6f, .24f, .6f * k, null, true);
                RefFx.Flare(centre + Vector3.up * .4f, 2.2f * k, .16f, 1.1f * k);
                RefFx.ForceWave(ground + Vector3.up * .25f, Quaternion.LookRotation(fwd, Vector3.up), .6f, 3.4f, .4f, fwd * 1.2f, 1.3f * k, true);
                RefFx.Slash(centre + Vector3.up * .2f, Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, -35f), .5f, 2.2f, .26f, fwd * .4f, 1.4f * k);
                RefFx.Ring(ground, Vector3.up, .4f, 3.8f, .45f, true, 1f * k, true);
                RefFx.Ring(ground, Vector3.up, .3f, 2.4f, .32f, false, 1.2f * k, false, .05f);
                RefFx.Sparks(centre, 50, 4f, 13f, .45f, Vector3.up * .4f, 1f, .05f);
                RefFx.Glitter(centre + Vector3.up * .8f, 1.6f, 50, 1.1f);
                RefFx.Smoke(ground, 10, 1.3f, 1f, Vector3.up * .6f, 1.1f);
                RefFx.Flash(centre + Vector3.up * .5f, 14f * k, 10f, .4f);
                RefFx.Shake(.03f);
            }
            SetCamera(ImpactDistance, ImpactPitch, 30f);
            returnAt = Time.time + .08f;
        }

        void Abort() { ResetCamera(); if (energy) energy.Clear(); }

        void SetCamera(float dist, float pitch, float speed)
        {
            if (!CameraMoves) return;
            targetDist = dist; targetPitch = pitch; camSpeed = speed; returnAt = -1f;
        }

        void LateUpdate()
        {
            var cam = Ability ? Ability.OrbitCamera : null;
            if (!cam) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            if (returnAt >= 0f && Time.time >= returnAt) { targetDist = 0f; targetPitch = 0f; camSpeed = 1f / CameraReturn * 3f; returnAt = -1f; }
            float k = 1f - Mathf.Exp(-camSpeed * dt);
            camDist = Mathf.Lerp(camDist, targetDist, k); camPitch = Mathf.Lerp(camPitch, targetPitch, k);
            if (Mathf.Abs(camDist) < 1e-3f && targetDist == 0f) camDist = 0f;
            if (Mathf.Abs(camPitch) < 1e-2f && targetPitch == 0f) camPitch = 0f;
            // additive: only our own delta is added/removed, other systems (C storm camera) keep theirs
            cam.extraDistance += camDist - appliedDist; appliedDist = camDist;
            cam.PitchOffset += camPitch - appliedPitch; appliedPitch = camPitch;
        }

        void ResetCamera()
        {
            var cam = Ability ? Ability.OrbitCamera : null;
            if (cam) { cam.extraDistance -= appliedDist; cam.PitchOffset -= appliedPitch; }
            appliedDist = appliedPitch = camDist = camPitch = targetDist = targetPitch = 0f; returnAt = -1f;
        }
    }
}
