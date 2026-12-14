using UnityEngine;

namespace LegendsAscend.Testing
{
    // Climbing for rough terrain (disabled by default: only scenes that ask for it, e.g. the ice biome, turn it on).
    // Takes what the wall run does not, on any orientation: walls, columns, bellies, rounded edges and ceilings (the grip
    // follows the surface). W keeps climbing along the surface, A/D moves sideways, S goes back, no input releases, Space
    // leaps off (it counts like a wall jump; from a ceiling it drops). A ceiling can also be grabbed in the air by holding
    // Space as the head touches it. Every top is reached with the vault animation (ProtagonistaTestLocomotion.WallVault.cs).
    // Same CharacterController, no root motion; the Run state is reused and only the model is turned onto the surface.
    public sealed partial class ProtagonistaTestLocomotion
    {
        [Header("Trepar terreno (desactivado por defecto). Valores provisionales")]
        public bool enableClimb = false;
        [Tooltip("Capas que se pueden trepar.")]
        public LayerMask climbLayers = ~0;
        [Tooltip("Velocidad subiendo (m/s).")]
        public float climbSpeed = 3.4f;
        [Tooltip("Velocidad de lado y bajando (m/s).")]
        public float climbSideSpeed = 2.4f;
        [Tooltip("Distancia por delante del capsule a la que se agarra (m).")]
        public float climbReach = 0.35f;
        [Tooltip("Segundos empujando desde el suelo antes de agarrarse (evita enganchar al rozar).")]
        public float climbGroundDelay = 0.08f;
        [Tooltip("Tiempo tras soltarse antes de volver a agarrar (s).")]
        public float climbReattachDelay = 0.3f;
        [Tooltip("Inclinación del cuerpo hacia la superficie (0 = vertical, 90 = pies sobre ella).")]
        [Range(0f, 90f)] public float climbBodyTilt = 55f;

        [Header("Inclinación según el suelo (solo visual; desactivada por defecto)")]
        public bool enableSlopeLean = false;
        [Tooltip("Parte de la pendiente que sigue el cuerpo.")]
        [Range(0f, 1f)] public float slopeLeanAmount = 0.6f;
        [Range(0f, 45f)] public float slopeLeanMaxAngle = 28f;

        public bool IsClimbing => climbing;
        public int ClimbCount { get; private set; }
        public string LastClimbExit { get; private set; } = "";

        [Min(.2f), Tooltip("Tiempo continuo de impulso en pared, incluida la transición a roca.")]
        public float wallEffortSeconds = 1.15f;
        float wallEffort;
        bool gripSpent;
        Vector3 releasePoint, releaseNormal;

        void TrackWallEffort(float dt, Vector2 input)
        {
            if (wallRunning || climbing) { wallEffort += dt; return; }
            if (!airborne && !mantling && !vaulting)
            {
                wallEffort = 0;
                if (gripSpent && (input.sqrMagnitude < .04f ||
                    Vector3.Dot(DesiredFromInput(input), -releaseNormal) < .3f ||
                    Flat(transform.position - releasePoint).sqrMagnitude > 4f)) gripSpent = false;
            }
        }

        void SpendGrip()
        {
            gripSpent = true;
            releasePoint = transform.position;
            releaseNormal = wallNormal;
        }

        private bool climbing;
        private Vector3 climbNormal = Vector3.back;
        private Vector3 climbHeading = Vector3.up;   // tangent "forward" of the climb, carried along the surface
        private Vector3 climbAnchor;
        private float climbPush, climbBlock, climbNoGain, overRetry;
        private Quaternion slopeLean = Quaternion.identity;

        /// <summary>Lets go at once (the scene that allowed climbing is being switched off).</summary>
        public void StopClimbing() { if (climbing) ExitClimb("disabled"); }

        private float WalkableY => Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad);

        // The nearest solid hit that is not the player, another character or a loose body.
        private bool ClimbRay(Vector3 origin, Vector3 dir, float distance, out RaycastHit hit)
        {
            if (!Physics.Raycast(origin, dir, out hit, distance, climbLayers, QueryTriggerInteraction.Ignore)) return false;
            var c = hit.collider;
            if (c == null || BlocksWallGrip(c) || c.transform.IsChildOf(transform) || c is CharacterController) return false;
            if (c.GetComponentInParent<LegendsAscend.Combat.IDamageable>() != null) return false;   // what can be hit is not climbed
            return c.attachedRigidbody == null || c.attachedRigidbody.isKinematic;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // Called when neither the wall run nor the mantle took the frame.
        private bool ClimbStep(float dt, Vector2 input)
        {
            if (climbBlock > 0f) climbBlock -= dt;
            if (climbing) { UpdateClimb(dt, DesiredFromInput(input)); return climbing || mantling || vaulting; }
            Vector3 desired = DesiredFromInput(input);
            if (gripSpent || wallEffort >= wallEffortSeconds || climbBlock > 0f || turning || rolling || landingLock > 0f || verticalVelocity < -22f) { climbPush = 0f; return false; }
            if (desired != Vector3.zero && TryGrabCeiling()) { UpdateClimb(dt, desired); return climbing || vaulting; }
            if (desired == Vector3.zero || !FindClimbSurface(desired, out RaycastHit hit)) { climbPush = 0f; return false; }
            climbPush += dt;
            if (!airborne && climbPush < Mathf.Max(.16f,climbGroundDelay)) return false;
            StartClimb(hit);
            UpdateClimb(dt, desired);
            return climbing || mantling || vaulting;
        }

        // Jumping into a ceiling with Space still held: hold on to it.
        private bool TryGrabCeiling()
        {
            if (!airborne || verticalVelocity < -3f || !jump.IsPressed()) return false;
            if (!ClimbRay(Centre, Vector3.up, Support(Vector3.up) + 0.15f, out RaycastHit hit) || hit.normal.y > -0.5f) return false;
            StartClimb(hit);
            return true;
        }

        private Vector3 Centre => transform.position + Vector3.up * controller.center.y;
        // how far the upright capsule's centre stays from a surface with this normal (wall: radius, ceiling: half height)
        private float Support(Vector3 normal)
            => controller.radius + Mathf.Max(0f, controller.height * 0.5f - controller.radius) * Mathf.Abs(normal.y);

        private bool FindClimbSurface(Vector3 desired, out RaycastHit hit)
        {
            float reach = controller.radius + climbReach;
            Vector3 p = transform.position;
            for (int i = 0; i < 3; i++)
            {
                if (!ClimbRay(p + Vector3.up * (i == 0 ? 0.65f : i == 1 ? 0.3f : 0.95f), desired, reach, out hit)) continue;
                if (hit.normal.y >= WalkableY - 0.03f) continue;
                Vector3 n = Flat(hit.normal);
                if (n.sqrMagnitude < 0.04f || Vector3.Angle(desired, -n) > 60f) continue;
                return true;
            }
            hit = default;
            return false;
        }

        private void StartClimb(RaycastHit hit)
        {
            climbing = true; ClimbCount++; climbPush = 0f; climbNoGain = 0f; overRetry = 0f; climbAnchor = transform.position;
            climbNormal = hit.normal;
            climbHeading = Vector3.ProjectOnPlane(Vector3.up, climbNormal);
            if (climbHeading.sqrMagnitude < 0.05f) climbHeading = Vector3.ProjectOnPlane(transform.forward, climbNormal);
            climbHeading.Normalize();
            Vector3 flat = Flat(hit.normal);
            wallNormal = flat.sqrMagnitude > 0.04f ? flat.normalized : -Flat(transform.forward).normalized;
            wallPoint = hit.point; wallCollider = hit.collider; wallAngle = 0f;
            turnExitAccelerating = false; staticAirJump = false; braking = false; landingBraking = false; landingLock = 0f;
            verticalVelocity = 0f;
            airborne = false;                 // the Animator keeps Run; exits set it back
            grabActive = false;
            if (animator != null)
            {
                var cur = animator.GetCurrentAnimatorStateInfo(0);
                if (cur.shortNameHash != runStateHash && animator.HasState(0, runStateHash)) animator.CrossFadeInFixedTime(runStateHash, wallRunRunCrossFade, 0);
            }
            UpdateClimbVisualTarget();
        }

        // A wall run that ends while the player still pushes into the surface becomes a climb instead of a fall.
        private bool TryClimbFromWall(string reason, Vector3 desired)
        {
            if (!enableClimb || reason != "wall_lost" || wallEffort >= wallEffortSeconds) return false;
            if (desired == Vector3.zero || Vector3.Dot(desired, -wallNormal) < -0.2f) return false;
            Vector3 p = transform.position;
            RaycastHit hit;
            if (!ClimbRay(p + Vector3.up * 0.6f, -wallNormal, controller.radius + 0.7f, out hit)
                && !ClimbRay(p + Vector3.up * 0.1f, -wallNormal, controller.radius + 0.7f, out hit)) return false;
            if (hit.normal.y >= WalkableY) return false;
            wallRunning = false; LastWallRunExit = "climb";
            StartClimb(hit);
            return true;
        }

        // The surface held on to: normal averaged over feelers around it (jagged rock changes facet every few centimetres)
        // and the distance to it from the capsule's centre. Walkable floor under the climber is never part of the grip.
        private bool TrackSurface(out RaycastHit hit, out Vector3 normal, out float gap)
        {
            Vector3 c = Centre, n = climbNormal, h = climbHeading, side = Vector3.Cross(n, h).normalized;
            float reach = Support(n) + 0.6f;
            hit = default; normal = Vector3.zero; gap = Support(n);
            bool found = false, straight = false;
            float best = float.MaxValue;
            for (int i = 0; i < 5; i++)
            {
                Vector3 dir = i == 0 ? -n : (-n + (i == 1 ? h : i == 2 ? -h : i == 3 ? side : -side) * 0.8f).normalized;
                if (!ClimbRay(c, dir, reach, out RaycastHit r)) continue;
                if (r.normal.y >= WalkableY && r.point.y < c.y - 0.2f) continue;
                if (Vector3.Angle(r.normal, n) > 100f) continue;
                normal += r.normal * ((i == 0 ? 2f : 1f) / (0.1f + r.distance * r.distance));
                if (i == 0) { hit = r; gap = r.distance; straight = true; }
                else if (!straight && r.distance < best) { best = r.distance; hit = r; gap = Mathf.Max(0f, Vector3.Dot(c - r.point, r.normal)); }
                found = true;
            }
            if (!straight)
            {   // convex edge: the surface turned away ahead; look back at it from beyond the corner
                Vector3 origin = c + h * (controller.radius + 0.2f) - n * (Support(n) + 0.25f);
                if (ClimbRay(origin, -h, controller.radius + 0.6f, out RaycastHit r) && !(r.normal.y >= WalkableY && r.point.y < c.y - 0.2f))
                { normal = r.normal; hit = r; gap = Mathf.Max(0f, Vector3.Dot(c - r.point, r.normal)); found = true; }
            }
            if (found) normal = normal.sqrMagnitude > 1e-4f ? normal.normalized : hit.normal;
            return found;
        }

        private void TurnGripTo(Vector3 normal)
        {
            climbHeading = Quaternion.FromToRotation(climbNormal, normal) * climbHeading;
            climbNormal = normal;
        }

        private void UpdateClimb(float dt, Vector3 desired)
        {
            bool jumpPressed = TestJumpPressed || jump.WasPressedThisFrame();
            TestJumpPressed = false;
            if (jumpPressed && WallJumpAllowedByCap()) { ExitClimb("jump"); return; }
            if (desired == Vector3.zero) { ExitClimb("released"); return; }
            if (wallEffort >= wallEffortSeconds) { SpendGrip(); ExitClimb("timeout"); return; }
            if (overRetry > 0f) overRetry -= dt;
            float vert = lastMoveInput.y, side = lastMoveInput.x;
            // pushing into the surface with a turned camera also climbs
            if (Mathf.Abs(vert) < 0.2f && desired != Vector3.zero && Vector3.Dot(desired, -wallNormal) > 0.7f) { vert = 1f; side = 0f; }
            bool up = vert > 0.3f;
            if (!TrackSurface(out RaycastHit hit, out Vector3 surface, out float gap))
            {
                if (up && TryLedge(dt)) return;
                ExitClimb("lost"); return;
            }
            TurnGripTo(Vector3.Slerp(climbNormal, surface, 1f - Mathf.Exp(-14f * dt)).normalized);
            // on walls "forward" is simply uphill; under a ceiling (or leaving one) it keeps the way it came in, so a dome
            // is crossed instead of turning back at its highest point
            Vector3 uphill = Vector3.ProjectOnPlane(Vector3.up, climbNormal).normalized;
            Vector3 carried = Vector3.ProjectOnPlane(climbHeading, climbNormal).normalized;
            bool follow = climbNormal.y < -0.85f || (climbNormal.y < -0.4f && Vector3.Dot(uphill, carried) < -0.2f);
            climbHeading = follow && carried != Vector3.zero ? carried : uphill != Vector3.zero ? uphill : carried;

            Vector3 right = Vector3.Cross(climbNormal, climbHeading).normalized;
            if (climbNormal.y < -0.6f)
            {   // upside down: A/D follow the screen
                Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
                if (cam != null && Vector3.Dot(right, Flat(cam.right)) < 0f) side = -side;
            }
            Vector3 along = climbHeading * (vert * (vert > 0f ? climbSpeed : climbSideSpeed)) + right * (side * climbSideSpeed);
            along = Vector3.ClampMagnitude(along, climbSpeed) * Mathf.Max(0.01f, BoostMultiplier);

            // inner corner (the wall meets an overhang, a ceiling or another face): move the grip onto it
            if (along.sqrMagnitude > 0.01f)
            {
                Vector3 m = along.normalized;
                if (ClimbRay(Centre, m, Support(m) + 0.15f, out RaycastHit block) && Vector3.Angle(block.normal, climbNormal) > 25f)
                {
                    if (block.normal.y >= WalkableY)
                    {   // a floor in the way: coming down onto it, or a step up to climb onto
                        if (vert < -0.3f) { ExitClimbToGround(); return; }
                    }
                    else
                    {
                        TurnGripTo(Vector3.Slerp(climbNormal, block.normal, 1f - Mathf.Exp(-22f * dt)).normalized);
                        hit = block; gap = Mathf.Max(0f, Vector3.Dot(Centre - block.point, block.normal));
                    }
                }
            }

            Vector3 flat = Flat(climbNormal);
            if (Mathf.Abs(climbNormal.y) < 0.85f && flat.sqrMagnitude > 0.04f) wallNormal = flat.normalized;
            else if (Flat(climbHeading).sqrMagnitude > 0.04f) wallNormal = -Flat(climbHeading).normalized;
            wallPoint = hit.point; wallCollider = hit.collider; wallAngle = 0f;

            Vector3 hold = climbNormal * Mathf.Clamp((Support(climbNormal) + 0.04f - gap) * 10f, -3f, 3f);

            // Una oportunidad de salvar el borde. Nunca forzar desplazamientos laterales.
            bool pushing = along.sqrMagnitude > 0.25f;
            if (!pushing || (transform.position - climbAnchor).sqrMagnitude > 0.3f * 0.3f) { climbAnchor = transform.position; climbNoGain = 0f; }
            else climbNoGain += dt;
            if (up && overRetry <= 0f && climbNoGain > 0.25f && TryStartClimbOver(dt)) return;
            if (pushing && climbNoGain > .34f) { SpendGrip(); ExitClimb("blocked"); return; }
            controller.Move((along + hold) * dt);

            speed = along.magnitude;
            verticalVelocity = 0f;
            moveDir = -wallNormal;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(-wallNormal, Vector3.up), mantleTurnSpeed * dt);
            if (vert < -0.3f && (controller.collisionFlags & CollisionFlags.Below) != 0) { ExitClimbToGround(); return; }
            // the top: the surface became walkable (rounded edge), or there is no more wall in front of the head (sharp edge)
            if (up && overRetry <= 0f && climbNormal.y > -0.25f
                && (climbNormal.y >= WalkableY - 0.12f
                    || !ClimbRay(transform.position + Vector3.up * (controller.height * 0.85f), -wallNormal, controller.radius + 0.4f, out _))
                && TryLedge(dt)) return;
            UpdateClimbVisualTarget();
            WriteClimbAnimator(speed);
        }

        // Walkable ground just over or ahead of the climber, with room to stand: climb onto it with the vault animation.
        private bool TryLedge(float dt)
        {
            Vector3 p = transform.position, inward = -wallNormal;
            float bottom = controller.center.y - controller.height * 0.5f;
            foreach (float d in LedgeReach)
            {
                Vector3 origin = p + inward * (controller.radius + d) + Vector3.up * (controller.height + 0.55f);
                if (!ClimbRay(origin, Vector3.down, controller.height + 0.8f, out RaycastHit top)) continue;
                if (top.normal.y < WalkableY - 0.02f || top.point.y < p.y - 0.2f) continue;
                Vector3 target = top.point + Vector3.up * (controller.skinWidth + 0.03f - bottom);
                if (!LegendsAscend.Player.CharacterPlacement.IsFree(controller, target, transform.rotation, climbLayers)) continue;
                // a narrow shelf with the wall going on above it is not the top: keep climbing past it
                if (ClimbRay(target + Vector3.up * 0.6f, inward, controller.radius + 0.55f, out RaycastHit above) && above.normal.y < WalkableY) continue;
                if (StartClimbVault(target, 0f, dt)) return true;
            }
            return false;
        }

        private static readonly float[] LedgeReach = { 0.2f, 0.45f, 0.75f, 1.1f };

        // A walkable top above the feet, possibly jutting out over the climber: found from above, from the face outwards.
        private bool TryStartClimbOver(float dt)
        {
            const float search = 2.6f;
            overRetry = 0.4f;
            Vector3 p = transform.position, inward = -wallNormal;
            bool found = false;
            RaycastHit top = default;
            float lip = 0f;
            for (float d = 0.9f; d >= -1.5f; d -= 0.2f)
            {
                Vector3 origin = p + inward * (controller.radius + d) + Vector3.up * search;
                bool ok = ClimbRay(origin, Vector3.down, search - 0.35f, out RaycastHit h) && h.normal.y >= WalkableY - 0.1f;
                if (ok && (!found || Mathf.Abs(h.point.y - top.point.y) < 0.6f)) { if (!found) top = h; found = true; lip = d; }
                else if (found) break;
            }
            if (!found) return false;
            float bottom = controller.center.y - controller.height * 0.5f;
            Vector3 target = top.point + Vector3.up * (controller.skinWidth + 0.03f - bottom);
            if (!LegendsAscend.Player.CharacterPlacement.IsFree(controller, target, transform.rotation, climbLayers)) return false;
            return StartClimbVault(target, Mathf.Max(0f, -(controller.radius + lip)) + controller.radius + 0.1f, dt);
        }

        private bool StartClimbVault(Vector3 target, float outward, float dt)
        {
            if (!TryStartLedgeVault(target, outward, dt)) return false;
            climbing = false; LastClimbExit = "vault"; climbBlock = 0.15f;
            return true;
        }

        private void ExitClimbToGround()
        {
            Vector3 flat = wallNormal;
            climbing = false; LastClimbExit = "ground"; climbBlock = 0.15f;
            controller.Move(Vector3.up * 0.08f - flat * 0.18f);
            bool supported = (controller.Move(Vector3.down * 0.45f) & CollisionFlags.Below) != 0;
            airborne = !supported; sinceGrounded = supported ? 0f : 99f; verticalVelocity = supported ? -2f : 0f;
            airForward = -flat; moveDir = -flat;
            speed = HasMoveInput ? launchSpeed : 0f; buildUp = 0f;
            WriteWallRunAnimator(airborne);
        }

        private void ExitClimb(string reason)
        {
            climbing = false; LastClimbExit = reason; climbBlock = climbReattachDelay;
            wallReattachTimer = wallRunReattachDelay;
            Vector3 horizontal;
            if (reason == "jump")
            {
                WallJumpCount++;
                verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(jumpRiseGravity) * Mathf.Max(0.01f, wallJumpHeight));
                horizontal = wallNormal * wallJumpAwaySpeed;
                if (animator != null) animator.SetTrigger(JumpHash);
                Jumped?.Invoke(2);
            }
            else { verticalVelocity = 0f; horizontal = wallNormal * wallReleaseAwaySpeed; }
            if (climbNormal.y < -0.5f) { verticalVelocity = 0f; horizontal = Vector3.zero; }   // off a ceiling: just drop
            speed = horizontal.magnitude;
            moveDir = speed > 1e-3f ? horizontal / speed : -wallNormal;
            airForward = moveDir; staticAirJump = false;
            airborne = true; airPeakY = transform.position.y;
            sinceGrounded = 99f; sinceJumpPressed = 99f;
            WriteWallRunAnimator(true);
        }

        private void WriteClimbAnimator(float climbing_)
        {
            if (animator == null) return;
            animator.SetBool(MovingHash, true);
            animator.SetFloat(SpeedHash, Mathf.Max(climbing_, 0.1f));
            RunPlayback = Mathf.MoveTowards(RunPlayback, climbing_ > 0.2f ? Mathf.Clamp(climbing_ / 4f, 0.5f, 1f) : 0f, Time.deltaTime * 6f);   // holding on: the pose freezes
            animator.SetFloat(RunPlaybackHash, RunPlayback);
            animator.SetBool(AirborneHash, false);
            animator.SetFloat(VerticalSpeedHash, 0f);
        }

        // Same presentation as the wall run (LateUpdate): the model leans onto the surface, pivoting at the feet. Under a
        // ceiling it turns over completely, feet on the rock.
        private void UpdateClimbVisualTarget()
        {
            Quaternion onSurface = Quaternion.LookRotation(climbHeading, climbNormal);
            Quaternion upright = Quaternion.LookRotation(-wallNormal, Vector3.up);
            float under = Mathf.InverseLerp(-0.05f, -0.75f, climbNormal.y);
            float lean = Mathf.Lerp(Mathf.Clamp01(climbBodyTilt / 90f), 1f, under);
            wallVisualRotation = Quaternion.Slerp(upright, onSurface, lean);
            float gap = Mathf.Max(0f, Vector3.Dot(transform.position - wallPoint, climbNormal));
            Vector3 onWall = -climbNormal * Mathf.Max(0f, gap - wallRunVisualWallOffset);
            Vector3 onCeiling = Centre - climbNormal * Mathf.Max(0f, Vector3.Dot(Centre - wallPoint, climbNormal) - wallRunVisualWallOffset) - transform.position;
            wallVisualPivotOffset = Vector3.Lerp(onWall, onCeiling, under);
        }

        // Visual only: how much the standing body leans with the ground it walks on.
        private Quaternion SlopeLeanTarget()
        {
            if (!enableSlopeLean || airborne || climbing || wallRunning || mantling || vaulting || rolling) return Quaternion.identity;
            if (!ClimbRay(transform.position + Vector3.up * 0.4f, Vector3.down, 0.9f, out RaycastHit hit) || hit.normal.y < 0.5f) return Quaternion.identity;
            Quaternion full = Quaternion.FromToRotation(Vector3.up, hit.normal);
            float angle = Quaternion.Angle(Quaternion.identity, full);
            if (angle < 3f) return Quaternion.identity;
            return Quaternion.Slerp(Quaternion.identity, full, Mathf.Min(angle * slopeLeanAmount, slopeLeanMaxAngle) / angle);
        }
    }
}
