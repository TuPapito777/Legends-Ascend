using UnityEngine;
using LegendsAscend.Combat;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SwordCharge;

namespace LegendsAscend.Vfx.Lighting
{
    [DefaultExecutionOrder(12000), DisallowMultipleComponent]
    public sealed class AttackLightingPresenter : MonoBehaviour
    {
        public AttackLightingSettings Settings;
        public SwordComboAttack Combo;
        public SwordInvocationController Invocation;
        public SwordChargeState Charge;
        public Health OwnerHealth;
        public Health[] Targets = new Health[0];
        public Light BladeLight;
        public AttackImpactLightPool Impacts;
        public AttackLightingEmission Emission;
        readonly RaycastHit[] wallHits = new RaycastHit[32];
        static readonly Vector3[] directions = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        Vector3 previousPoint;
        Transform previousWeapon;
        bool sampled;
        int empoweredAttack = -1;
        float intensity;

        void OnEnable()
        {
            foreach (var target in Targets) if (target) target.Damaged += OnDamage;
            if (Charge) Charge.Discharged += OnDischarged;
            sampled = false; empoweredAttack = -1;
        }
        void OnDisable()
        {
            foreach (var target in Targets) if (target) target.Damaged -= OnDamage;
            if (Charge) Charge.Discharged -= OnDischarged;
            intensity = 0; sampled = false;
            if (BladeLight) { BladeLight.intensity = 0; BladeLight.enabled = false; }
            if (Impacts) Impacts.Clear();
            if (Emission) Emission.Restore();
        }
        void OnDischarged(bool consumed)
        { empoweredAttack = consumed && Combo ? Combo.AttackCount : -1; }

        void LateUpdate()
        {
            if (!Settings || !BladeLight) return;
            var weapon = Invocation ? Invocation.Weapon : null;
            bool visible = weapon && weapon.IsVisible && weapon.gameObject.activeInHierarchy;
            bool alive = !OwnerHealth || OwnerHealth.IsAlive;
            float wanted = 0;
            if (visible && alive)
            {
                Vector3 point = weapon.transform.TransformPoint(Settings.BladePoint);
                float speed = sampled && previousWeapon == weapon.transform && Time.deltaTime > 0
                    ? Vector3.Distance(point, previousPoint) / Time.deltaTime : 0;
                previousPoint = point; previousWeapon = weapon.transform; sampled = true;
                // la hoja puede entrar en una pared con el avance del golpe: la luz se queda en el lado del jugador
                Vector3 lamp = KeepOutOfWalls(transform.position + Vector3.up * 1.1f, point);
                BladeLight.transform.position = lamp;
                BladeLight.range = SafeRange(lamp, Settings.BladeRange);
                if (Charge && Charge.IsXCharged) wanted = Settings.ChargedIntensity;
                if (Combo && Combo.isActiveAndEnabled && Combo.IsAttacking && !Combo.IsEnding)
                {
                    float phase = Mathf.Lerp(Settings.PhaseFloor, 1, Mathf.Clamp01(speed / Mathf.Max(.01f, Settings.BladeSpeedForPeak)));
                    float peak = empoweredAttack == Combo.AttackCount ? Settings.ChargedIntensity : Settings.BladeIntensity;
                    if (Combo.IsExternal && Combo.CurrentAttack == 3) peak *= Settings.ThirdCutMultiplier;
                    wanted = Mathf.Max(wanted, peak * phase * Combo.OutputWeight);
                }
            }
            else sampled = false;
            float seconds = wanted > intensity ? Settings.AttackRise : Settings.AttackFade;
            float rate = Mathf.Max(Settings.BladeIntensity, Settings.ChargedIntensity) * Mathf.Max(1, Settings.ThirdCutMultiplier);
            intensity = Mathf.MoveTowards(intensity, wanted, rate * Time.deltaTime / Mathf.Max(.01f, seconds));
            Color attackColor = Combo && Combo.IsAttacking && !Combo.IsExternal ? LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray : Settings.Violet;
            BladeLight.color = attackColor; BladeLight.intensity = Mathf.Max(0, intensity);
            BladeLight.enabled = intensity > 0;
            if (Emission) Emission.Apply(attackColor * (Settings.EmissionBoost * intensity / Mathf.Max(.01f, Settings.BladeIntensity)));
            if (!alive && Impacts) Impacts.Clear();
        }
        void OnDamage(DamageReport report)
        {
            if (!isActiveAndEnabled || !Settings || !Impacts || !report.Applied || report.Request.Source != gameObject) return;
            var r = report.Request;
            bool basic = r.AttackName == "Sword.Basic1" || r.AttackName == "Sword.Basic2" || r.AttackName == "Sword.Basic3";
            bool cut = r.AttackName == "SwordFlash.Cut1" || r.AttackName == "SwordFlash.Cut2" || r.AttackName == "SwordFlash.Cut3";
            bool z = r.AttackName == "SwordThrow" || r.AttackName == "SwordThrow.Final";
            if (!basic && !cut && !z) return;
            float peak = z ? Settings.ZIntensity : r.IsCritical ? Settings.CriticalIntensity : Settings.ImpactIntensity;
            if (r.AttackName == "SwordFlash.Cut3") peak *= Settings.ThirdCutMultiplier;
            // Small offset toward the source keeps the lamp outside a victim's surface.
            Vector3 toward = (transform.position + Vector3.up - r.Point).normalized;
            Vector3 point = KeepOutOfWalls(transform.position + Vector3.up * 1.1f, r.Point + toward * Settings.WallClearance);
            Impacts.Pulse(point, basic ? LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray : Settings.Violet, peak, SafeRange(point, Settings.ImpactRange), Settings.ImpactDuration, Settings.ImpactRise);
        }
        // Si hay geometría entre el jugador y el punto, la luz se coloca justo delante de ella (no la atraviesa).
        Vector3 KeepOutOfWalls(Vector3 origin, Vector3 point)
        {
            Vector3 to = point - origin; float dist = to.magnitude;
            if (dist < .01f) return point;
            Vector3 dir = to / dist; float best = dist; Vector3 normal = Vector3.zero;
            int count = Physics.RaycastNonAlloc(origin, dir, wallHits, dist, Settings.WallMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform hit = wallHits[i].transform;
                if (!hit || hit.IsChildOf(transform) || (Invocation && Invocation.Weapon && hit.IsChildOf(Invocation.Weapon.transform))) continue;
                bool actor = false;
                foreach (var target in Targets) if (target && hit.IsChildOf(target.transform)) { actor = true; break; }
                if (actor || wallHits[i].distance >= best) continue;
                best = wallHits[i].distance; normal = wallHits[i].normal;
            }
            return best < dist ? origin + dir * best + normal * Settings.WallOffset : point;
        }
        float SafeRange(Vector3 point, float requested)
        {
            float range = Mathf.Clamp(requested, .05f, 5f);
            foreach (var direction in directions)
            {
                int count = Physics.RaycastNonAlloc(point, direction, wallHits, range, Settings.WallMask, QueryTriggerInteraction.Ignore);
                if (count == wallHits.Length) return Settings.NearWallMinimumRange;
                for (int i = 0; i < count; i++)
                {
                    Transform hit = wallHits[i].transform;
                    if (!hit || hit.IsChildOf(transform) || (Invocation && Invocation.Weapon && hit.IsChildOf(Invocation.Weapon.transform))) continue;
                    bool actor = false;
                    foreach (var target in Targets) if (target && hit.IsChildOf(target.transform)) { actor = true; break; }
                    if (actor || Mathf.Abs(wallHits[i].normal.y) > .7f) continue;
                    // ilumina la pared (rango hasta ella + WallSpill) sin extenderse mucho al otro lado
                    range = Mathf.Min(range, Mathf.Max(Settings.NearWallMinimumRange, wallHits[i].distance + Settings.WallSpill));
                }
            }
            return range;
        }
    }
}
