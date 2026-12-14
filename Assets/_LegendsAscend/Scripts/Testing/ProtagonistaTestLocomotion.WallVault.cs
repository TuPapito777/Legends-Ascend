using UnityEngine;

namespace LegendsAscend.Testing
{
    // Wall vault (Test_Salto only; enableWallVault false by default): at the top of a vertical wall run, instead of the
    // short mantle the character springs over the lip and does the front flip with half twist of the Mixamo "Jumping"
    // clip (state Wall_Vault, Blender frames 5-35: take-off f5, flip f9-19, touchdown f20, crouch f20-25, run-out to f35).
    // The clip is exported IN PLACE horizontally and keeps its own vertical arc (the flip). The CharacterController is
    // still the only thing that moves the character (no root motion): its path is planned and swept once at take-off:
    //   - height: rises from the wall to the lip + vaultExtraLift by the clip apex (f12) and comes down onto the top at f20;
    //   - forward: the clip's own hip travel (measured in Blender, VaultClipTravel), scaled in the air (vaultAirTravelScale)
    //     and after touchdown (vaultGroundTravelScale) with a smooth blend, so the speed never jumps;
    //   - it never crosses the wall plane before the capsule bottom clears the lip (held back, then a capped catch-up).
    // If the landing, the corridor or the sweep fail (short, rounded or irregular tops), the same clip plays over a path
    // taken from the real geometry instead (TryStartLedgeVault); the short mantle remains only if even that path is blocked.
    public sealed partial class ProtagonistaTestLocomotion
    {
        [Header("Salida de muralla con voltereta (solo Test_Salto; desactivado por defecto). Valores provisionales")]
        public bool enableWallVault = false;
        public string vaultStateName = "Wall_Vault";
        [Tooltip("Mezcla de entrada al clip (s).")]
        public float vaultCrossFade = 0.1f;
        [Tooltip("Altura extra (m) sobre el borde que gana la cápsula en el ápice del clip (f12), además del arco propio de la animación.")]
        public float vaultExtraLift = 0.25f;
        [Tooltip("Margen (m) entre la base de la cápsula y el borde antes de poder cruzar el plano de la pared.")]
        public float vaultLipClearance = 0.05f;
        [Tooltip("Escala del avance horizontal del clip en el aire (f5-f20). El clip original avanza 1,27 m a la escala del protagonista.")]
        public float vaultAirTravelScale = 1.8f;
        [Tooltip("Escala del avance durante la recepción con el pie apoyado (f21-f25). 1 = el pie no desliza.")]
        public float vaultLandingTravelScale = 1f;
        [Tooltip("Escala del avance en la carrera de salida (desde f29). 1 = pies sin deslizar; >1 conserva más impulso.")]
        public float vaultGroundTravelScale = 1.5f;
        [Tooltip("Si el aterrizaje nominal no cabe, se prueban recorridos aéreos más cortos hasta esta fracción.")]
        [Range(0.5f, 1f)] public float vaultMinAirTravelFraction = 0.7f;
        [Tooltip("Velocidad extra máxima (m/s) para recuperar el avance retenido mientras la cápsula supera el borde.")]
        public float vaultCatchUpSpeed = 3f;
        [Tooltip("Altura (m) de la cápsula usada para comprobar la trayectoria: cubre la cabeza durante la voltereta.")]
        public float vaultClearanceHeight = 1.6f;
        [Tooltip("Desnivel máximo (m) entre el borde y el punto de aterrizaje.")]
        public float vaultMaxLandingStep = 0.3f;

        [Header("Control lateral durante la salida de muralla")]
        [Tooltip("Velocidad lateral máxima con A/D (m/s), relativa a la cámara.")]
        public float vaultLateralSpeed = 1.5f;
        [Tooltip("Aceleración lateral (m/s²): progresiva, sin cambios instantáneos.")]
        public float vaultLateralAcceleration = 6f;
        [Tooltip("Desplazamiento lateral máximo acumulado (m).")]
        public float vaultLateralMax = 0.6f;
        [Tooltip("Margen (m) alrededor de la cápsula para piernas y brazos durante la voltereta (medido: los pies llegan a 0,52 m de la raíz). " +
                 "Se usa al comprobar la trayectoria y para detener el desvío lateral antes de un obstáculo.")]
        public float vaultLimbReach = 0.36f;
        [Tooltip("Giro máximo de la raíz hacia la dirección real de desplazamiento (grados/s).")]
        public float vaultTurnRate = 270f;

        [Header("Final de la salida de muralla")]
        [Tooltip("Con WASD: fotograma (Blender) en el que empieza la mezcla a Run. El clip termina en f35.")]
        public float vaultRunExitFrame = 33f;
        public float vaultRunCrossFade = 0.2f;
        [Tooltip("Sin WASD al terminar: mezcla a Run_Stop (frenado normal hasta Idle).")]
        public float vaultStopCrossFade = 0.15f;
        [Tooltip("La inclinación de la pared y las extremidades vuelven a la animación en este tiempo (s).")]
        public float vaultVisualBlendOut = 0.12f;
        [Tooltip("Error máximo de avance respecto a la trayectoria planificada antes de abortar (m).")]
        public float vaultMaxPathError = 0.3f;

        public bool IsVaulting => vaulting;
        public int VaultCount { get; private set; }
        /// <summary>Why the last ledge did not use the vault (diagnostics for QA / Inspector).</summary>
        public string VaultBlock { get; private set; } = "";
        public float VaultTime => vaultTime;
        public float VaultLateral => vaultLat;

        // Hip travel of the source clip along its run direction, Blender frames 5..35 (source metres, measured in
        // Tools/Blender/Parkour/retarget_mixamo_restpose.py report). Converted with the hip-height ratio and the rig scale.
        static readonly float[] VaultClipTravel =
        {
            0f, 0.1838f, 0.3444f, 0.5154f, 0.6963f, 0.8786f, 1.0655f, 1.2343f, 1.3801f, 1.5197f, 1.6557f,
            1.7950f, 1.9562f, 2.1052f, 2.2600f, 2.4003f, 2.5390f, 2.6809f, 2.8456f, 3.0310f, 3.1928f,
            3.3197f, 3.4191f, 3.5180f, 3.6235f, 3.7364f, 3.8818f, 4.0389f, 4.2091f, 4.3895f, 4.5363f,
        };
        // Sideways hip drift of the source clip toward the character's RIGHT, frames 5..35 (source metres, relative to f5).
        // The export is in place on both axes, so this drift is root motion too: with it the planted feet do not slide
        // sideways (left foot f20-f24, right foot f25-f31; without it they slid ~10 cm).
        static readonly float[] VaultClipLateral =
        {
            0f, 0.0166f, 0.0282f, 0.0371f, 0.0436f, 0.0441f, 0.0544f, 0.0601f, 0.0468f, 0.0314f, 0.0229f,
            0.0183f, 0.0187f, 0.0053f, -0.0070f, -0.0163f, -0.0249f, -0.0370f, -0.0783f, -0.1374f, -0.1926f,
            -0.2364f, -0.2678f, -0.2925f, -0.3074f, -0.3127f, -0.3061f, -0.2900f, -0.2712f, -0.2580f, -0.2642f,
        };
        const float VaultFps = 30f, VaultFirstFrame = 5f, VaultApexFrame = 12f, VaultLandFrame = 20f;
        // travel scale blends: air until f15 (then a 5-frame slow-down into the landing), planted feet f20-f31 (left f20-24, right f25-31: vaultLandingTravelScale),
        // run-out scale from f33 (the left foot lands again at f33)
        const float VaultAirEndFrame = 15f, VaultPlantFrame = 20f, VaultPlantEndFrame = 31f, VaultRunOutFrame = 33f;
        const float VaultSourceToRig = 0.5301f;     // target hip height / source hip height (retarget report)
        const float VaultRigThigh = 0.2199f;        // Left_UpperLeg -> Left_LowerLeg in the exported rig (Blender units)
        const float PlanDt = 1f / 120f;

        static float VaultClipLength => (VaultClipTravel.Length - 1) / VaultFps;
        static float FrameTime(float blenderFrame) => (blenderFrame - VaultFirstFrame) / VaultFps;

        private bool vaulting, vaultFrameConsumed;
        private float vaultBaseLat, vaultWorldScale = 1f;   // automatic sideways shift chosen at take-off to keep the limbs off nearby obstacles
        private float vaultTime, vaultLat, vaultLatVel, vaultLatMinus, vaultLatPlus, vaultUnsupported, vaultSpeed;
        private Vector3 vaultStart, vaultDir, vaultRight;
        private float[] vaultPlanD, vaultPlanY;
        private int vaultStateHash, runStopStateHash, airLoopStateHash;

        private float RigWorldScale()
        {
            Transform a = Bone("Left_UpperLeg"), b = Bone("Left_LowerLeg");
            if (a == null || b == null) return 1f;
            float s = (b.position - a.position).magnitude / VaultRigThigh;
            return s > 1e-3f ? s : 1f;
        }

        static float ClipLateralSrc(float t)
        {
            float f = Mathf.Clamp(t * VaultFps, 0f, VaultClipLateral.Length - 1);
            int i = Mathf.Min((int)f, VaultClipLateral.Length - 2);
            return Mathf.Lerp(VaultClipLateral[i], VaultClipLateral[i + 1], f - i);
        }
        // world metres toward vaultRight; unscaled (only the forward travel is scaled)
        private float ClipLat(float t) => ClipLateralSrc(t) * VaultSourceToRig * vaultWorldScale;
        private float Side(float t) => BaseLat(t) + ClipLat(t);

        // Clip hip travel (source metres) at clip time t (s), linear between frames.
        static float ClipTravel(float t)
        {
            float f = Mathf.Clamp(t * VaultFps, 0f, VaultClipTravel.Length - 1);
            int i = Mathf.Min((int)f, VaultClipTravel.Length - 2);
            return Mathf.Lerp(VaultClipTravel[i], VaultClipTravel[i + 1], f - i);
        }

        static float Hermite(float p0, float m0, float p1, float m1, float u, float T)
        {
            float u2 = u * u, u3 = u2 * u;
            return (2 * u3 - 3 * u2 + 1) * p0 + (u3 - 2 * u2 + u) * T * m0 + (-2 * u3 + 3 * u2) * p1 + (u3 - u2) * T * m1;
        }

        private float VaultBottomOffset => controller.center.y - controller.height * 0.5f;

        // Travel scale of the clip per clip time: air -> landing (planted foot: 1 = no sliding) -> run-out, smooth blends.
        private float TravelScale(float t, float airScale)
        {
            float S(float a, float b) { float u = Mathf.Clamp01((t - FrameTime(a)) / (FrameTime(b) - FrameTime(a))); return u * u * (3f - 2f * u); }
            float k = Mathf.Lerp(airScale, vaultLandingTravelScale, S(VaultAirEndFrame, VaultPlantFrame));
            return Mathf.Lerp(k, vaultGroundTravelScale, S(VaultPlantEndFrame, VaultRunOutFrame));
        }

        // Builds the root path (forward distance and root height per PlanDt). Returns false when the capsule cannot clear
        // the lip early enough to be back on the clip's travel, smoothly, before the touchdown.
        private bool PlanVault(float airScale, float worldScale, float startVy, float lipY, float landY, float allowance)
        {
            int n = Mathf.CeilToInt(VaultClipLength / PlanDt) + 1;
            if (vaultPlanD == null || vaultPlanD.Length != n) { vaultPlanD = new float[n]; vaultPlanY = new float[n]; }
            float tApex = FrameTime(VaultApexFrame), tLand = FrameTime(VaultLandFrame);
            float off = VaultBottomOffset;
            float y0 = vaultStart.y, yA = Mathf.Max(lipY, landY) + vaultExtraLift - off, yL = landY - off + 0.005f;
            float rise = yA - y0;
            float m0 = rise > 0f ? Mathf.Clamp(startVy, 0f, 2.7f * rise / tApex) : 0f;   // monotone rise (Hermite slope <= 3*delta/T)
            float clearY = lipY + vaultLipClearance - off;
            // pass 1: height and the clip's (scaled) travel; tc = first time the capsule bottom is over the lip
            float target = 0f, prevClip = 0f, tc = -1f;
            for (int i = 0; i < n; i++)
            {
                float t = i * PlanDt;
                float clip = ClipTravel(t) * VaultSourceToRig * worldScale;
                target += (clip - prevClip) * TravelScale(t, airScale); prevClip = clip;
                float y = t <= tApex ? Hermite(y0, m0, yA, 0f, t / tApex, tApex)
                        : t <= tLand ? Hermite(yA, 0f, yL, 0f, (t - tApex) / (tLand - tApex), tLand - tApex) : yL;
                if (tc < 0f && y >= clearY) tc = t;
                vaultPlanD[i] = target; vaultPlanY[i] = y;
            }
            if (tc < 0f) return false;
            // pass 2: before tc the capsule only eases up to the wall plane (allowance, ending at zero speed). From tc the LAG
            // behind the clip travel, e = target - d, decays to 0 by f15 (before the landing slow-down) with a cubic Hermite:
            // e(tc) = lag, e'(tc) = clip speed (so d starts at zero speed, continuous), e = e' = 0 at the end. The horizontal
            // speed therefore ramps up from 0 and joins the clip's speed without a peak; extra speed is capped (vaultCatchUpSpeed).
            int ic = Mathf.Clamp(Mathf.RoundToInt(tc / PlanDt), 1, n - 2);
            float lag0 = Mathf.Max(0f, vaultPlanD[ic] - allowance);
            float v0 = Mathf.Max(0f, (vaultPlanD[ic + 1] - vaultPlanD[ic - 1]) / (2f * PlanDt));
            float tau = FrameTime(VaultAirEndFrame) - tc;   // the catch-up is over when the landing slow-down starts
            if (tau < 0.12f) return false;
            float prevD = 0f, prevTr = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i * PlanDt, tr = vaultPlanD[i];   // vaultPlanD[i] still holds the target here (overwritten below)
                float a = Mathf.Min(allowance, tr), d;
                if (t < tc) { float u = tc > 1e-4f ? t / tc : 1f; d = a * u * u * (3f - 2f * u); }
                else { float u = Mathf.Clamp01((t - tc) / tau); d = tr - (u < 1f ? Hermite(lag0, v0, 0f, 0f, u, tau) : 0f); }
                d = Mathf.Max(d, prevD);   // never backwards
                if (i > 0 && t >= tc && ((d - prevD) - (tr - prevTr)) / PlanDt > vaultCatchUpSpeed + 1e-3f)
                    return false;   // the catch-up would need more extra speed than allowed
                vaultPlanD[i] = d; prevD = d; prevTr = tr;
            }
            return true;
        }

        static readonly float[] VaultShifts = { 0f, -0.15f, 0.15f, -0.3f, 0.3f };
        // the automatic shift is reached gradually by f16 (before the legs come down): no sideways jump
        private float BaseLat(float t) { float u = Mathf.Clamp01(t / FrameTime(16f)); return vaultBaseLat * u * u * (3f - 2f * u); }

        private void SamplePlan(float t, out float d, out float y)
        {
            float f = Mathf.Clamp(t / PlanDt, 0f, vaultPlanD.Length - 1);
            int i = Mathf.Min((int)f, vaultPlanD.Length - 2);
            d = Mathf.Lerp(vaultPlanD[i], vaultPlanD[i + 1], f - i);
            y = Mathf.Lerp(vaultPlanY[i], vaultPlanY[i + 1], f - i);
        }

        private bool SweepBlocked(Vector3 rootFrom, Vector3 rootTo, bool tall, bool limbs = false)
        {
            // limbs: the flip swings the feet up to ~0.52 m sideways from the root (measured in Play Mode): wider capsule,
            // 10 cm above the feet; body: the capsule itself, 3 cm above the feet (do not scrape the floor)
            float r = limbs ? controller.radius + vaultLimbReach : controller.radius * 0.95f;
            float off = VaultBottomOffset + (limbs ? 0.1f : 0.03f);
            Vector3 a = rootFrom + Vector3.up * (off + r), b = rootFrom + Vector3.up * (off + (tall ? Mathf.Max(vaultClearanceHeight, controller.height) : controller.height - 0.03f) - r);
            int o = Physics.OverlapCapsuleNonAlloc(a, b, r, limbHits, wallRunLayers, QueryTriggerInteraction.Ignore);   // already inside something
            for (int i = 0; i < o; i++) if (!limbHits[i].transform.IsChildOf(transform)) return true;
            Vector3 move = rootTo - rootFrom;
            float dist = move.magnitude;
            if (dist < 1e-4f) return false;
            foreach (var h in Physics.CapsuleCastAll(a, b, r, move / dist, dist, wallRunLayers, QueryTriggerInteraction.Ignore))
                if (h.collider != null && !h.collider.transform.IsChildOf(transform)) return true;
            return false;
        }

        // Walkable ground at p at the same height as the landing (+-5 cm): the plan's vertical profile stays valid.
        private bool SameGround(Vector3 p, float lipY, float landY)
        {
            float y;
            return GroundAt(p, lipY, out y) && Mathf.Abs(y - landY) <= 0.05f;
        }

        private bool Supported()
        {
            if (controller.isGrounded) return true;
            return Physics.Raycast(transform.position + Vector3.up * 0.05f, Vector3.down, 0.15f, wallRunLayers, QueryTriggerInteraction.Ignore);
        }

        private readonly Collider[] limbHits = new Collider[8];
        private bool LimbsBlocked(Vector3 root, Vector3 ahead)
        {
            float r = controller.radius + vaultLimbReach, bottom = VaultBottomOffset + 0.1f;   // above the top surface
            Vector3 a = root + Vector3.up * (bottom + r), b = root + Vector3.up * (VaultBottomOffset + Mathf.Max(vaultClearanceHeight, controller.height) - r);
            int n = Physics.OverlapCapsuleNonAlloc(a, b, r, limbHits, wallRunLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!limbHits[i].transform.IsChildOf(transform)) return true;
            float dist = ahead.magnitude;
            if (dist < 1e-3f) return false;
            foreach (var h in Physics.CapsuleCastAll(a, b, r, ahead / dist, dist, wallRunLayers, QueryTriggerInteraction.Ignore))
                if (h.collider != null && !h.collider.transform.IsChildOf(transform)) return true;
            return false;
        }

        private bool GroundAt(Vector3 p, float refY, out float y)
        {
            y = 0f;
            RaycastHit top = default; float nearest = float.MaxValue;
            foreach (var hit in Physics.RaycastAll(new Vector3(p.x, refY + 1f, p.z), Vector3.down,
                1f + vaultMaxLandingStep + 0.05f, wallRunLayers, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider || hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest) continue;
                nearest = hit.distance; top = hit;
            }
            if (!top.collider || top.normal.y < 0.7f || Mathf.Abs(top.point.y - refY) > vaultMaxLandingStep) return false;
            y = top.point.y; return true;
        }

        // Called by the ledge detection (same place as the mantle). lipY = walkable top at the edge.
        private bool TryStartVault(float dt, float lipY)
        {
            VaultBlock = "";
            if (!enableWallVault) { VaultBlock = "disabled"; return false; }
            if (animator == null || !animator.HasState(0, vaultStateHash)) { VaultBlock = "no_state"; return false; }
            float angle = Mathf.Clamp(wallAngle * 0.5f, -25f, 25f);
            if (TryStartVaultHeading(dt, lipY, angle)) return true;
            // A diagonal run can send the clip's landing past the side of a narrow top. Retry facing over the lip
            // before using the short mantle; all the same support, limb and swept-path checks remain required.
            return Mathf.Abs(angle) > 1f && TryStartVaultHeading(dt, lipY, 0f);
        }

        private bool TryStartVaultHeading(float dt, float lipY, float angle)
        {
            Vector3 p = transform.position;
            // the impulse direction: over the wall, keeping part of a diagonal run (never more than 25 deg off the normal)
            Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * -wallNormal;
            dir.y = 0f; dir.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            float gapAlong = Mathf.Max(0f, Vector3.Dot(p - wallPoint, wallNormal)) / Mathf.Max(0.5f, Vector3.Dot(dir, -wallNormal));
            float allowance = Mathf.Max(0f, gapAlong - controller.radius - 0.01f);
            float worldScale = RigWorldScale();
            float startVy = Mathf.Max(0f, WallHeading.y * speed);
            vaultStart = p; vaultDir = dir; vaultRight = right; vaultWorldScale = worldScale;

            float minLand = gapAlong + controller.radius + 0.15f;   // the landing must be clearly on the top, not on the lip
            for (float frac = 1f; frac >= vaultMinAirTravelFraction - 1e-3f; frac -= 0.15f)
            {
                float air = vaultAirTravelScale * frac;
                int landIdx = Mathf.RoundToInt(FrameTime(VaultLandFrame) / PlanDt);
                // the landing point is the one the plan really reaches at f20 (plan first at the lip height, then at the
                // measured landing height)
                if (!PlanVault(air, worldScale, startVy, lipY, lipY, allowance)) { VaultBlock = "cannot_clear_lip"; continue; }
                float landD = vaultPlanD[landIdx];
                if (landD < minLand) { VaultBlock = "too_short"; break; }
                Vector3 land = p + dir * landD;
                float landY;
                if (!GroundAt(land, lipY, out landY)) { VaultBlock = "no_landing"; continue; }
                if (Mathf.Abs(landY - lipY) > 1e-3f && !PlanVault(air, worldScale, startVy, lipY, landY, allowance)) { VaultBlock = "cannot_clear_lip"; continue; }
                int exitIdx = vaultPlanD.Length - 1;   // the whole run-out (without WASD the clip plays to f35)
                float clearY = lipY + vaultLipClearance - VaultBottomOffset;
                // straight first; if the limbs would touch something, a controlled sideways shift (never more than 0.3 m)
                foreach (float shift in VaultShifts)
                {
                    vaultBaseLat = shift;
                    Vector3 land2 = land + right * (shift + ClipLat(FrameTime(VaultLandFrame)));
                    if (!SameGround(land2, lipY, landY)) { VaultBlock = "no_landing"; continue; }
                    // the run-out after the touchdown needs ground until the hand-over (never finish over the void)
                    bool runOut = true;
                    for (int i = landIdx; i <= exitIdx + 5 && runOut; i += 6)   // includes the last sample (f35)
                        runOut = SameGround(p + dir * vaultPlanD[Mathf.Min(i, exitIdx)] + right * (shift + ClipLat(Mathf.Min(i, exitIdx) * PlanDt)), lipY, landY);
                    if (!runOut) { VaultBlock = "no_runout_ground"; continue; }
                    // sweep the whole planned path: tall capsule until the touchdown (the head goes up with the flip), normal
                    // one after; plus the limbs' reach from the moment the capsule is over the lip until the touchdown
                    bool blocked = false;
                    Vector3 prev = p;
                    bool limbStarted = false;
                    for (int i = 4; i < vaultPlanD.Length + 3 && !blocked; i += 4)
                    {
                        int j = Mathf.Min(i, vaultPlanD.Length - 1);
                        Vector3 q = p + dir * vaultPlanD[j] + right * Side(j * PlanDt); q.y = vaultPlanY[j];
                        blocked = SweepBlocked(prev, q, i <= landIdx + 4);
                        if (!blocked && i <= landIdx && vaultPlanY[j] >= clearY)
                        {   // first sample over the lip: the limb volume must already be free there (overlap), then swept
                            blocked = limbStarted ? SweepBlocked(prev, q, true, true) : SweepBlocked(q, q, true, true);
                            limbStarted = true;
                        }
                        prev = q;
                    }
                    if (blocked) { VaultBlock = "path_blocked"; continue; }
                    // the corridor: support for the player's lateral drift on each side (otherwise that side is limited)
                    vaultLatPlus = SameGround(land2 + right * vaultLateralMax, lipY, landY) ? vaultLateralMax
                                 : SameGround(land2 + right * vaultLateralMax * 0.5f, lipY, landY) ? vaultLateralMax * 0.5f : 0f;
                    vaultLatMinus = SameGround(land2 - right * vaultLateralMax, lipY, landY) ? vaultLateralMax
                                  : SameGround(land2 - right * vaultLateralMax * 0.5f, lipY, landY) ? vaultLateralMax * 0.5f : 0f;
                    VaultBlock = shift == 0f ? "" : "shifted(" + shift.ToString("F2") + ")";
                    StartVault();
                    // a diagonal run keeps its sideways momentum (capped like the A/D drift; the drift still ends by f17)
                    Vector3 wallVel = WallHeading * speed;
                    vaultLatVel = Mathf.Clamp(Vector3.Dot(new Vector3(wallVel.x, 0f, wallVel.z), right), -vaultLateralSpeed, vaultLateralSpeed);
                    UpdateVault(dt, Vector2.zero, true);
                    return true;
                }
            }
            return false;
        }

        private void StartVault()
        {
            wallRunning = false; mantling = false; vaulting = true; VaultCount++; LastWallRunExit = "vault";
            ledgeVault = false;
            vaultTime = 0f; vaultLat = 0f; vaultLatVel = 0f; vaultUnsupported = 0f;
            if (wallCollider != null) usedWalls.Add(wallCollider);
            grabActive = false;
            turnExitAccelerating = false; staticAirJump = false; braking = false; landingBraking = false; landingLock = 0f; rolling = false;
            TestJumpPressed = false; sinceJumpPressed = 99f;
            if (animator != null)
            {
                animator.ResetTrigger(JumpHash); animator.ResetTrigger(Turn180Hash);   // AnyState -> Jump_Start must not steal the flip
                animator.CrossFadeInFixedTime(vaultStateHash, vaultCrossFade, 0, 0f);
            }
        }

        // Normalized-time clock of the Wall_Vault state (current or blending in); -1 when not playing.
        private float ReadVaultClipTime()
        {
            if (animator == null) return -1f;
            if (animator.IsInTransition(0))
            {
                var next = animator.GetNextAnimatorStateInfo(0);
                if (next.shortNameHash == vaultStateHash) return next.normalizedTime * VaultClipLength;
            }
            var cur = animator.GetCurrentAnimatorStateInfo(0);
            return cur.shortNameHash == vaultStateHash ? cur.normalizedTime * VaultClipLength : -1f;
        }

        // Moves the character along the planned path. Always consumes the frame (no second move by the normal flow).
        private void UpdateVault(float dt, Vector2 input, bool firstFrame = false)
        {
            if (ledgeVault) { UpdateLedgeVault(dt); return; }
            TestJumpPressed = false;
            vaultFrameConsumed = true;   // also when the vault ends or aborts in this frame: the normal flow must not move again
            if (firstFrame) vaultTime = dt;   // moves on the take-off frame (no frozen frame)
            else
            {
                // one clock: the Animator's (read before its update this frame) + dt; own timer if the state is not playing
                float anim = ReadVaultClipTime();
                vaultTime += dt;
                if (anim >= 0f && Mathf.Abs(anim + dt - vaultTime) > 0.05f) vaultTime = anim + dt;
            }
            float t = vaultTime, tLand = FrameTime(VaultLandFrame);
            bool inAir = t < tLand;

            // lateral: camera-relative A/D projected on the vault's side axis; progressive, capped; fades after touchdown
            Vector3 desired = DesiredFromInput(input);
            float side = desired == Vector3.zero ? 0f : Vector3.Dot(desired, vaultRight);
            // the sideways drift is over by the touchdown (from f17 it eases to 0): a planted foot must not slide sideways
            float tLatEnd = FrameTime(17f);
            float targetLatVel = t < tLatEnd ? Mathf.Clamp(side, -1f, 1f) * vaultLateralSpeed : 0f;
            float latAccel = t < tLatEnd ? vaultLateralAcceleration
                           : Mathf.Max(vaultLateralAcceleration, Mathf.Abs(vaultLatVel) / Mathf.Max(dt, tLand - 0.02f - t));
            vaultLatVel = Mathf.MoveTowards(vaultLatVel, targetLatVel, latAccel * dt);
            float lat = Mathf.Clamp(vaultLat + vaultLatVel * dt, -vaultLatMinus, vaultLatPlus);
            if (Mathf.Abs(lat - (vaultLat + vaultLatVel * dt)) > 1e-5f) vaultLatVel = 0f;
            // the flipping legs and arms reach beyond the capsule (the take-off sweep only validated the planned corridor):
            // any player offset is checked every frame with the limb volume, looking 0.25 s ahead along the travel.
            // Blocked: do not drift further; if even the current offset is blocked ahead, ease back toward the validated path.
            if (Mathf.Abs(lat) > 0.01f || Mathf.Abs(vaultLat) > 0.01f)
            {
                float dNow, dAhead, yNow, yAhead;
                SamplePlan(vaultTime, out dNow, out yNow); SamplePlan(vaultTime + 0.25f, out dAhead, out yAhead);
                Vector3 ahead = vaultDir * Mathf.Max(0f, dAhead - dNow);
                if (LimbsBlocked(transform.position + vaultRight * (lat - vaultLat), ahead))
                {
                    vaultLatVel = 0f;
                    lat = Mathf.Abs(lat) > Mathf.Abs(vaultLat) ? vaultLat : lat;
                    if (LimbsBlocked(transform.position + vaultRight * (lat - vaultLat), ahead))
                        lat = Mathf.MoveTowards(vaultLat, 0f, vaultLateralSpeed * dt);
                }
            }
            float latPrev = vaultLat;
            vaultLat = lat;

            float d, y, dPrev, yPrev;
            SamplePlan(t, out d, out y);
            SamplePlan(Mathf.Max(0f, t - dt), out dPrev, out yPrev);
            // sub-stepped along the plan (<= 1/60 s each): a long frame must not cut the corner of the lip with one straight move
            CollisionFlags flags = CollisionFlags.None;
            int steps = dt > 0f ? Mathf.Clamp(Mathf.CeilToInt(dt * 60f), 1, 20) : 0;
            for (int k = 1; k <= steps; k++)
            {
                float u = (float)k / steps, tk = t - dt + dt * u, dk, yk;
                SamplePlan(tk, out dk, out yk);
                Vector3 targetK = vaultStart + vaultDir * dk + vaultRight * (Side(tk) + Mathf.Lerp(latPrev, vaultLat, u));
                Vector3 deltaK = targetK - transform.position;
                if (tk < tLand) deltaK.y = yk - transform.position.y;
                else deltaK.y = -2f * dt / steps;   // on the top: stick to it like the normal grounded flow (steps use stepOffset)
                flags |= controller.Move(deltaK);
            }

            // orientation follows the intended travel direction (impulse + A/D + automatic shift), rate-limited. The clip's own
            // sideways hip sway is root motion of the animation, not a change of heading: turning toward it rotated the model
            // ~10 deg around the root while a foot was planted and dragged that foot. After f17 the heading does not change.
            float dFwd = dt > 0f ? (d - dPrev) / dt : 0f;
            float steerLatVel = vaultLatVel + (dt > 0f ? (BaseLat(t) - BaseLat(Mathf.Max(0f, t - dt))) / dt : 0f);
            float clipLatVel = dt > 0f ? (ClipLat(t) - ClipLat(Mathf.Max(0f, t - dt))) / dt : 0f;
            Vector3 heading = vaultDir * dFwd + vaultRight * steerLatVel;
            Vector3 vel = heading + vaultRight * clipLatVel;
            vaultSpeed = new Vector3(vel.x, 0f, vel.z).magnitude;
            if (heading.sqrMagnitude > 0.09f)
            {
                moveDir = heading.normalized;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(moveDir, Vector3.up), vaultTurnRate * dt);
            }
            else if (firstFrame) moveDir = vaultDir;
            speed = vaultSpeed;
            verticalVelocity = dt > 0f && inAir ? (y - yPrev) / dt : 0f;
            WriteVaultAnimator();
            if (dt <= 0f) return;

            // safety: blocked against the planned path, ceiling, or no ground after the touchdown
            Vector3 rel = transform.position - vaultStart;
            float actualLat = Vector3.Dot(rel, vaultRight) - Side(t);
            if (Mathf.Abs(actualLat - vaultLat) > 0.02f) { vaultLat = Mathf.Clamp(actualLat, -vaultLatMinus, vaultLatPlus); vaultLatVel = 0f; }   // slid along an obstacle
            float behind = d - Vector3.Dot(rel, vaultDir);
            if ((flags & CollisionFlags.Above) != 0) { AbortVault("vault_ceiling"); return; }
            if (behind > vaultMaxPathError) { AbortVault(inAir ? "vault_blocked" : "vault_blocked_ground"); return; }
            if (!inAir)
            {
                vaultUnsupported = controller.isGrounded ? 0f : vaultUnsupported + dt;
                if (vaultUnsupported > 0.12f) { AbortVault("vault_no_ground"); return; }
            }
            bool end = t > VaultClipLength + 0.3f || (!inAir && HasMoveInput && t >= FrameTime(vaultRunExitFrame)) || t >= VaultClipLength;
            if (!end) return;
            // hand over only with real support under the feet; otherwise as a fall (never "grounded" over the void)
            if (!Supported()) { AbortVault("vault_no_ground"); return; }
            if (t > VaultClipLength + 0.3f) FinishVault(false, "vault_timeout");
            // with WASD blend into Run before the last frames (the half twist is complete), otherwise brake (Run_Stop)
            else FinishVault(HasMoveInput, HasMoveInput ? "vault_run" : "vault_stop");
        }

        private void WriteVaultAnimator()
        {
            if (animator == null) return;
            animator.SetBool(MovingHash, true);       // the vault state has no parameter-driven exits; keeps Run ready
            animator.SetBool(AirborneHash, false);
            animator.SetFloat(SpeedHash, speed);
            animator.SetFloat(VerticalSpeedHash, 0f);
        }

        private void FinishVault(bool run, string reason)
        {
            vaulting = false; LastWallRunExit = reason;
            airborne = false; sinceGrounded = 0f; verticalVelocity = -2f; sinceJumpPressed = 99f;
            landingLock = 0f; landingBraking = false; rolling = false; turnExitAccelerating = false;
            wallReattachTimer = wallRunReattachDelay;
            speed = Mathf.Min(vaultSpeed, runSpeed);
            buildUp = BuildUpFromSpeed(speed);
            if (animator == null) return;
            if (run)
            {
                braking = false;
                animator.SetBool(MovingHash, true);
                if (animator.HasState(0, runStateHash)) animator.CrossFadeInFixedTime(runStateHash, vaultRunCrossFade, 0);
            }
            else
            {   // the normal flow brakes along the Run_Stop timeline and ends in Idle
                braking = speed > 0.1f; brakeWait = 0f; brakeStartSpeed = speed; buildUp = 0f;
                animator.SetBool(MovingHash, false);
                if (animator.HasState(0, runStopStateHash)) animator.CrossFadeInFixedTime(runStopStateHash, vaultStopCrossFade, 0);
            }
            animator.SetFloat(SpeedHash, speed);
        }

        // Geometry did not allow the planned motion: hand the character to the normal flow as a fall (never stuck).
        private void AbortVault(string reason)
        {
            vaulting = false; LastWallRunExit = reason;
            Vector3 v = controller.velocity; v.y = 0f;
            speed = Mathf.Min(v.magnitude, vaultSpeed);
            if (speed > 1e-3f) moveDir = v.normalized;
            airForward = moveDir; staticAirJump = false;
            airborne = true; sinceGrounded = 99f; sinceJumpPressed = 99f;
            verticalVelocity = Mathf.Min(verticalVelocity, 0f);
            wallReattachTimer = wallRunReattachDelay;
            if (animator == null) return;
            animator.SetBool(AirborneHash, true);
            animator.SetFloat(VerticalSpeedHash, verticalVelocity);
            if (animator.HasState(0, airLoopStateHash)) animator.CrossFadeInFixedTime(airLoopStateHash, 0.15f, 0);
        }

        // ---- rounded, narrow or irregular edges: same clip, path taken from the real geometry ----

        /// <summary>How many of the vaults followed the geometry instead of the planned jump (diagnostics).</summary>
        public int LedgeVaultCount { get; private set; }
        private bool ledgeVault;
        private readonly Vector3[] ledgePath = new Vector3[5];
        private float ledgeDuration, ledgeLost;
        private static readonly float[] LedgeOut = { 0f, 0.2f, 0.4f, 0.65f, 0.95f };
        private static readonly float[] LedgeLift = { 0.12f, 0.3f, 0.55f, 0.85f };

        private bool LedgePathFree(Vector3 from, Vector3 to)
        {
            Vector3 move = to - from;
            float dist = move.magnitude;
            if (dist < 1e-3f) return true;
            LegendsAscend.Player.CharacterPlacement.Capsule(controller, from, transform.rotation, out Vector3 a, out Vector3 b, out float r);
            foreach (var h in Physics.CapsuleCastAll(a, b, r * 0.8f, move / dist, dist, wallRunLayers, QueryTriggerInteraction.Ignore))
                if (h.collider != null && !h.collider.transform.IsChildOf(transform) && h.distance > 0f) return false;
            return true;
        }

        // target = root position standing on the top; outward = how far from the face the way up has to pass (a lip).
        private bool TryStartLedgeVault(Vector3 target, float outward, float dt)
        {
            if (!enableWallVault || animator == null || !animator.HasState(0, vaultStateHash)) return false;
            Vector3 p = transform.position, away = wallNormal;
            foreach (float extra in LedgeOut)
            foreach (float lift in LedgeLift)
            {
                float top = Mathf.Max(p.y, target.y) + lift;
                Vector3 a = p + away * (outward + extra);
                Vector3 b = new Vector3(a.x, top, a.z), c = new Vector3(target.x, top, target.z);
                if (!LedgePathFree(p, a) || !LedgePathFree(a, b) || !LedgePathFree(b, c) || !LedgePathFree(c, target)) continue;
                ledgePath[0] = p; ledgePath[1] = a; ledgePath[2] = b; ledgePath[3] = c; ledgePath[4] = target;
                float length = 0f;
                for (int i = 1; i < ledgePath.Length; i++) length += Vector3.Distance(ledgePath[i - 1], ledgePath[i]);
                ledgeDuration = Mathf.Clamp(length / 5f, FrameTime(VaultLandFrame), 0.85f);
                StartVault();
                ledgeVault = true; ledgeLost = 0f; LedgeVaultCount++;
                moveDir = -wallNormal;
                UpdateLedgeVault(dt);
                return true;
            }
            return false;
        }

        private Vector3 LedgePoint(float u)
        {
            float length = 0f;
            for (int i = 1; i < ledgePath.Length; i++) length += Vector3.Distance(ledgePath[i - 1], ledgePath[i]);
            float left = length * (u * u * (3f - 2f * u));
            for (int i = 1; i < ledgePath.Length; i++)
            {
                float seg = Vector3.Distance(ledgePath[i - 1], ledgePath[i]);
                if (left <= seg && seg > 1e-4f) return Vector3.Lerp(ledgePath[i - 1], ledgePath[i], left / seg);
                left -= seg;
            }
            return ledgePath[4];
        }

        private void UpdateLedgeVault(float dt)
        {
            TestJumpPressed = false;
            vaultFrameConsumed = true;
            float before = vaultTime;
            vaultTime += dt;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(-wallNormal, Vector3.up), 720f * dt);
            moveDir = -wallNormal;
            verticalVelocity = 0f;
            if (before < ledgeDuration)
            {   // sub-stepped along the path: a long frame must not cut the corner of the lip with one straight move
                Vector3 start = transform.position;
                for (int k = 1; k <= 4; k++)
                    controller.Move(LedgePoint(Mathf.Clamp01(Mathf.Lerp(before, vaultTime, k / 4f) / ledgeDuration)) - transform.position);
                speed = dt > 0f ? new Vector2(transform.position.x - start.x, transform.position.z - start.z).magnitude / dt : 0f;
                ledgeLost = (transform.position - LedgePoint(Mathf.Clamp01(vaultTime / ledgeDuration))).sqrMagnitude > 0.16f ? ledgeLost + dt : 0f;
                vaultSpeed = HasMoveInput ? launchSpeed : 0f;
                WriteVaultAnimator();
                if (ledgeLost > 0.15f) AbortVault("ledge_blocked");
                return;
            }
            // on top: run out a little only while there is ground ahead
            Vector3 ahead = transform.position + moveDir * 0.3f;
            bool ground = Physics.Raycast(ahead + Vector3.up * 0.3f, Vector3.down, 0.55f, wallRunLayers, QueryTriggerInteraction.Ignore);
            speed = HasMoveInput && ground ? launchSpeed : 0f;
            vaultSpeed = speed;
            controller.Move((moveDir * speed + Vector3.down * 2f) * dt);
            WriteVaultAnimator();
            bool end = vaultTime >= VaultClipLength || (HasMoveInput && vaultTime >= FrameTime(vaultRunExitFrame));
            if (!end) return;
            if (!Supported()) { AbortVault("vault_no_ground"); return; }
            FinishVault(HasMoveInput, "ledge_vault");
        }

        private void InitVaultHashes()
        {
            vaultStateHash = Animator.StringToHash(vaultStateName);
            runStopStateHash = Animator.StringToHash(stopStateName);
            airLoopStateHash = Animator.StringToHash("Air_Loop");
        }
    }
}
