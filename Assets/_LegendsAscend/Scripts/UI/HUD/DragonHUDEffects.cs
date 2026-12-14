using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.UI.HUD
{
    /// <summary>
    /// Dragon charge presentation and global effect settings. The shown charge advances toward the real one at
    /// chargeFillRate (the lighting of the scales can be watched step by step); reaching 100 % plays an activation
    /// burst, then a continuous glow (pulse + particles) until the charge is changed from outside.
    /// Materials are instanced at runtime: the shared assets are never modified.
    /// </summary>
    public sealed class DragonHUDEffects : MonoBehaviour
    {
        [Header("Datos")]
        public DragonCharge charge;

        [Header("Capas (Image con sus materiales)")]
        public Image scales;        // HUDDragonScales
        public Image dragonGlow;    // HUDDragonGlow (additive, in FRONT: veins, eyes)
        public Image dragonAura;    // HUDDragonAura (additive, BEHIND the frame: aura / backlight)
        public DragonHUDView view;   // its bar materials receive the global _Speed / _Intensity
        public UIParticleField particles;

        [Header("Ajustes globales")]
        [Tooltip("Multiplicador de la velocidad de todas las animaciones de energía.")]
        [Range(0f, 3f)] public float animationSpeed = 1f;
        [Tooltip("Multiplicador de la intensidad de brillo de todas las capas.")]
        [Range(0f, 2f)] public float glowIntensity = 1f;
        [Tooltip("Multiplicador de las partículas del estado de carga completa.")]
        [Range(0f, 2f)] public float particleIntensity = 1f;

        [Header("Carga")]
        [Tooltip("Velocidad a la que se encienden las escamas (fracción de la carga por segundo).")]
        public float chargeFillRate = 0.6f;
        [Tooltip("Velocidad al vaciarse (reinicio).")]
        public float chargeDrainRate = 1.5f;
        [Tooltip("Duración de la animación especial de activación al 100 % (s).")]
        public float activationDuration = 1.4f;
        [Tooltip("Brillo del dragón con la carga a 0 (detalles violetas tenues).")]
        [Range(0f, 1f)] public float idleGlow = 0.12f;
        [Range(0f, 1f)] public float idleEyeGlow = 0.3f;

        private Material scalesMat, glowMat, auraMat;
        private float shown, activation = -1f, full;
        private bool wasFull;
        private readonly (Material mat, float speed, float intensity)[] tuned = new (Material, float, float)[5];

        private static readonly int ChargeId = Shader.PropertyToID("_Charge"), ActivationId = Shader.PropertyToID("_Activation"),
            FullId = Shader.PropertyToID("_Full"), GlowId = Shader.PropertyToID("_Glow"), EyeId = Shader.PropertyToID("_EyeGlow"),
            PulseId = Shader.PropertyToID("_Pulse"), SpeedId = Shader.PropertyToID("_Speed"), IntensityId = Shader.PropertyToID("_Intensity");

        public float ShownCharge01 => shown;
        public bool IsActivating => activation >= 0f;
        public float FullState => full;

        private void Awake()
        {
            scalesMat = Instance(scales);
            glowMat = Instance(dragonGlow);
            auraMat = Instance(dragonAura);
            tuned[0] = Tune(scalesMat); tuned[1] = Tune(glowMat); tuned[4] = Tune(auraMat);
            if (view != null) { tuned[2] = Tune(view.HealthMaterial); tuned[3] = Tune(view.ManaMaterial); }   // view runs first (execution order)
        }

        private static Material Instance(Image img)
        {
            if (img == null || img.material == null) return null;
            var m = new Material(img.material) { name = img.material.name + " (HUD)" };
            img.material = m;
            return m;
        }
        private static (Material, float, float) Tune(Material m) =>
            m == null ? (null, 0f, 0f) : (m, m.HasProperty(SpeedId) ? m.GetFloat(SpeedId) : 0f, m.HasProperty(IntensityId) ? m.GetFloat(IntensityId) : 0f);

        private void OnEnable()
        {
            shown = charge != null ? charge.Charge01 : 0f;
            wasFull = shown >= 0.999f; full = wasFull ? 1f : 0f; activation = -1f;
        }

        private void OnDisable()
        {
            if (particles != null) particles.emission = 0f;   // existing motes finish their life; no new ones
        }

        // writes the animated value on the instance and, if a Mask replaced it for rendering (stencil copy), on that too
        internal static void Set(Graphic g, Material m, int id, float v)
        {
            m.SetFloat(id, v);
            if (g == null) return;
            var r = g.materialForRendering;
            if (r != null && r != m && r.HasProperty(id)) r.SetFloat(id, v);
        }

        private void OnDestroy()
        {
            if (scalesMat != null) Destroy(scalesMat);
            if (glowMat != null) Destroy(glowMat);
            if (auraMat != null) Destroy(auraMat);
        }

        private float lastSpeed = -1f, lastIntensity = -1f;

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            float target = charge != null ? charge.Charge01 : 0f;
            float rate = Mathf.Max(0.01f, target > shown ? chargeFillRate : chargeDrainRate);   // never negative: always converges
            shown = Mathf.MoveTowards(shown, target, rate * dt);

            // 100 %: activation burst once, then continuous glow; leaving 100 % ends both
            // the activation needs the REAL 100 % (DragonCharge.IsFull); the tolerance only applies to the shown value
            bool isFull = charge != null && charge.IsFull && shown >= 0.999f;
            if (isFull && !wasFull) activation = 0f;
            if (!isFull) activation = -1f;
            wasFull = isFull;
            float act = 0f;
            if (activation >= 0f)
            {
                activation += dt / Mathf.Max(0.05f, activationDuration);
                act = Mathf.Sin(Mathf.Clamp01(activation) * Mathf.PI);           // bell 0 -> 1 -> 0
                if (activation >= 1f) activation = -1f;
            }
            float fullTarget = isFull ? (activation >= 0f ? Mathf.Clamp01(activation * 2f - 0.6f) : 1f) : 0f;
            full = Mathf.MoveTowards(full, fullTarget, dt * 2.5f);

            if (scalesMat != null)
            {
                Set(scales, scalesMat, ChargeId, shown);
                Set(scales, scalesMat, ActivationId, act);
                Set(scales, scalesMat, FullId, full);
            }
            if (glowMat != null)
            {
                float c = shown * shown * (3f - 2f * shown);
                Set(dragonGlow, glowMat, GlowId, Mathf.Clamp01(Mathf.Lerp(idleGlow, 0.75f, c) + 0.25f * full + 0.35f * act));
                Set(dragonGlow, glowMat, EyeId, Mathf.Clamp01(Mathf.Lerp(idleEyeGlow, 0.85f, c) + 0.15f * full + 0.3f * act));
                Set(dragonGlow, glowMat, PulseId, Mathf.Max(full, act));
            }
            if (auraMat != null)
            {   // aura behind the frame: grows with the charge, breathes at 100 %
                float c2 = shown * shown * (3f - 2f * shown);
                Set(dragonAura, auraMat, GlowId, Mathf.Clamp01(c2 + 0.35f * act));
                Set(dragonAura, auraMat, PulseId, Mathf.Max(full, act));
            }
            if (particles != null) particles.emission = particleIntensity * Mathf.Clamp01(full + act * 1.5f);

            ApplyGlobals();
        }

        // global speed / intensity multipliers on every layer (only written when they change)
        private void ApplyGlobals()
        {
            if (Mathf.Approximately(lastSpeed, animationSpeed) && Mathf.Approximately(lastIntensity, glowIntensity)) return;
            lastSpeed = animationSpeed; lastIntensity = glowIntensity;
            foreach (var t in tuned)
            {
                if (t.mat == null) continue;
                if (t.mat.HasProperty(SpeedId)) t.mat.SetFloat(SpeedId, t.speed * animationSpeed);
                if (t.mat.HasProperty(IntensityId)) t.mat.SetFloat(IntensityId, t.intensity * glowIntensity);
            }
            if (particles != null) particles.speedMultiplier = animationSpeed;
        }
    }
}
