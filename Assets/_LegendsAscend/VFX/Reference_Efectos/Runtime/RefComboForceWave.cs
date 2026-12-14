using LegendsAscend.Presentation.SwordCombo;
using UnityEngine;

namespace LegendsAscend.Vfx.ReferenceEfectos
{
    // Force / wind wave of the "efectos" reference on the basic sword combo: a crescent of wind lines that leaves the
    // blade along the swing, a thinner echo, air streaks and, on the third blow, a ground wave with a light screen ripple.
    // Reads SwordComboAttack (clip time); never changes damage, hit detection or timings.
    [DefaultExecutionOrder(10003), DisallowMultipleComponent]
    public sealed class RefComboForceWave : MonoBehaviour
    {
        public SwordComboAttack Combo;
        [Tooltip("Clip time (s) of the wave for blow 1..3 (same moments as the slash cues).")]
        public float[] CueTimes = { .21f, .17f, .43f };
        [Tooltip("Roll of the crescent per blow (deg): diagonal, opposite diagonal, flat ground wave.")]
        public float[] Roll = { -28f, 32f, 0f };
        [Range(0f, 3f)] public float Intensity = 1f;
        [Range(.5f, 3f)] public float Size = 1f;
        [Tooltip("Also during the external (ability) combo, e.g. legacy C.")]
        public bool DuringAbilities = false;
        [Tooltip("Legacy: the shared screen warp drew a blue ring on the third blow (03-12, user wants purple only). Kept off by WarpOnThird.")]
        public bool ScreenRippleOnThird = true;
        [Tooltip("Screen warp on the third blow (off: its refraction ring reads blue).")]
        public bool WarpOnThird = false;

        [Header("Slash arc of the reference (03-12, provisional)")]
        [Tooltip("Bright energy crescent hugging the body along each swing + star flare + light on the body (library palette: purple).")]
        public bool SlashArc = true;
        [Range(0f, 3f)] public float ArcIntensity = 1.3f;
        [Tooltip("Body light peak of each swing (RefFx light pool).")]
        [Min(0f)] public float BodyLight = 4f;
        [Tooltip("How much the slash plane turns toward the camera (0 = true swing plane, seen edge-on from a 3rd-person camera; 1 = facing the camera).")]
        [Range(0f, 1f)] public float FaceCamera = .5f;
        int seen = -1; bool fired;

        void Awake() { if (!Combo) Combo = GetComponent<SwordComboAttack>(); }

        void LateUpdate()
        {
            if (!Combo || !Combo.isActiveAndEnabled || !Combo.IsAttacking || Combo.IsEnding) { seen = -1; return; }
            if (Combo.IsExternal && !DuringAbilities) return;
            if (seen != Combo.AttackCount) { seen = Combo.AttackCount; fired = false; }
            int i = Mathf.Clamp(Combo.CurrentAttack - 1, 0, 2);
            float cue = CueTimes != null && i < CueTimes.Length ? CueTimes[i] : .2f;
            if (fired || Combo.AttackTime < cue) return;
            fired = true;
            Emit(i);
        }

        public void Emit(int blow)
        {
            using var palette = LegendsAscend.Combat.Basics.BasicSwordPresentation.Scope(Combo);
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized; if (fwd.sqrMagnitude < .1f) fwd = Vector3.forward;
            Vector3 chest = transform.position + Vector3.up * 1.0f;
            float s = Size, k = Intensity;
            if (SlashArc) Arc(blow, chest, fwd);
            if (blow < 2)
            {
                float roll = Roll != null && blow < Roll.Length ? Roll[blow] : 0f;
                // crescent plane = horizontal plane rolled around the forward axis (follows the diagonal of the swing)
                Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
                RefFx.ForceWave(chest + fwd * .35f, rot, .45f * s, 2.4f * s, .3f, fwd * 1.9f * s, 1.1f * k);
                RefFx.ForceWave(chest + fwd * .2f, rot * Quaternion.Euler(0f, 0f, roll * .25f), .35f * s, 1.7f * s, .24f, fwd * 1.3f * s, .55f * k, false, .035f);
                Streaks(chest, fwd, rot, 4, 2.6f * s, k);
                RefFx.Sparks(chest + fwd * .7f, 6, 3f, 7f, .25f, fwd * 1.2f, .6f, .035f);
            }
            else
            {
                Vector3 feet = transform.position + Vector3.up * .08f;
                Quaternion flat = Quaternion.LookRotation(fwd, Vector3.up);
                RefFx.ForceWave(feet + fwd * .4f, flat, .6f * s, 3.6f * s, .42f, fwd * 2.6f * s, 1.3f * k);
                RefFx.ForceWave(chest + fwd * .3f, flat * Quaternion.Euler(0f, 0f, 8f), .5f * s, 2.6f * s, .32f, fwd * 1.8f * s, .8f * k, false, .03f);
                RefFx.Ring(feet + fwd * .9f, Vector3.up, .4f * s, 2.8f * s, .38f, false, .7f * k, true);
                Streaks(chest - Vector3.up * .5f, fwd, flat, 6, 3.4f * s, k);
                RefFx.Smoke(feet + fwd * .8f, 4, .8f * s, .55f, fwd * 1.2f, .6f);
                RefFx.Sparks(feet + fwd, 10, 2f, 6f, .3f, fwd + Vector3.up * .3f, .8f, .035f);
                if (ScreenRippleOnThird && WarpOnThird) RefFx.Warp(feet + fwd * 1.2f, false);
                RefFx.Shake(.012f);
            }
        }

        // "golpes basicos" reference: a thick bright crescent wraps the body along the swing (~0.15 s), a thinner echo
        // lingers, a star flare pops on the blade path and the swing lights the character for an instant.
        void Arc(int blow, Vector3 chest, Vector3 fwd)
        {
            float s = Size, a = ArcIntensity;
            float roll = Roll != null && blow < Roll.Length ? Roll[blow] : 0f;
            Quaternion plane = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            var cam = Camera.main;
            if (cam && FaceCamera > 0f)
            {   // the reference is filmed from above; tilt the arc toward our camera so it reads as a full crescent
                Vector3 n = plane * Vector3.up, toCam = -cam.transform.forward;
                if (Vector3.Dot(n, toCam) < 0f) n = -n;
                plane = Quaternion.FromToRotation(n, Vector3.Slerp(n, toCam, FaceCamera)) * plane;
            }
            Vector3 c = blow < 2 ? chest : transform.position + Vector3.up * .55f;
            float r1 = (blow < 2 ? 1.5f : 2.1f) * s;
            RefFx.Slash(c + fwd * .1f, plane, .45f * s, r1, .22f, fwd * .3f * s, 1.6f * a);
            RefFx.Slash(c + fwd * .05f, plane * Quaternion.Euler(0f, 0f, 6f), .5f * s, r1 * .88f, .45f, fwd * .15f * s, .6f * a, .05f);
            Vector3 tip = c + (plane * Quaternion.Euler(0f, blow == 1 ? -55f : 55f, 0f) * Vector3.forward) * r1 * .8f;
            RefFx.Flare(tip, (blow < 2 ? .9f : 1.3f) * s, .12f, 1.1f * a);
            RefFx.Glow(c, .5f * s, 1.3f * s, .16f, .45f * a, transform);
            RefFx.Sparks(tip, blow < 2 ? 8 : 14, 2f, 6f, .3f, fwd * .4f, 1f, .03f);
            if (BodyLight > 0f) RefFx.Flash(c, BodyLight * a, 4f * s, .16f);
        }

        // thin straight air streaks shooting ahead inside the crescent plane (wind lines)
        static void Streaks(Vector3 origin, Vector3 fwd, Quaternion plane, int n, float length, float k)
        {
            Vector3 side = plane * Vector3.right;
            for (int j = 0; j < n; j++)
            {
                float off = (j / (float)Mathf.Max(1, n - 1) - .5f) * 1.4f + Random.Range(-.12f, .12f);
                Vector3 a = origin + side * off + fwd * Random.Range(.2f, .6f);
                Vector3 b = a + (fwd + side * off * .25f).normalized * length * Random.Range(.6f, 1f);
                RefFx.Beam(a, b, Random.Range(.12f, .2f), Random.Range(.018f, .035f), .55f * k, j * .012f);
            }
        }
    }
}
