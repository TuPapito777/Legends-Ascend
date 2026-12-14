using LegendsAscend.Combat;
using LegendsAscend.Enemies;
using UnityEngine;

namespace LegendsAscend.Progression
{
    /// <summary>
    /// Igneous Curse resonance (provisional): for IgniteSeconds the enemy moves slower (IgniteSlow) and deals less
    /// damage (IgniteDamageReduction); on bosses both are scaled by IgniteBossScale. A new hit refreshes the timer and
    /// never stacks. Lives on the enemy root so that its own attacks find it as an outgoing modifier.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IgneousCurse : MonoBehaviour, IOutgoingDamageModifier
    {
        float until, slow, weaken;
        ForestCreatureMotor[] motors;
        Renderer[] renderers; MaterialPropertyBlock block;

        public bool Active => Time.time < until;
        public float OutgoingDamageMultiplier => Active ? 1f - weaken : 1f;

        public static IgneousCurse Apply(Health target, ProgressionTuning tuning, bool boss)
        {
            if (!target || tuning == null || tuning.IgniteSeconds <= 0f) return null;
            var owner = target.GetComponentInParent<KillReward>() is KillReward kr && kr ? kr.gameObject : target.gameObject;
            if (!owner.TryGetComponent(out IgneousCurse c)) c = owner.AddComponent<IgneousCurse>();
            float k = boss ? tuning.IgniteBossScale : 1f;
            c.slow = Mathf.Clamp01(tuning.IgniteSlow * k);
            c.weaken = Mathf.Clamp01(tuning.IgniteDamageReduction * k);
            c.until = Time.time + tuning.IgniteSeconds;
            c.enabled = true;
            return c;
        }

        void OnEnable()
        {
            motors = GetComponentsInChildren<ForestCreatureMotor>(true);
            renderers = GetComponentsInChildren<Renderer>(true);
            block ??= new MaterialPropertyBlock();
        }

        void Update()
        {
            bool on = Active;
            foreach (var m in motors) if (m) m.SpeedScale = on ? 1f - slow : 1f;
            // faint ember pulse as feedback (emission only, keeps the biome tint in _BaseColor)
            float glow = on ? 0.6f + 0.4f * Mathf.Sin(Time.time * 9f) : 0f;
            foreach (var r in renderers)
            {
                if (!r || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                r.GetPropertyBlock(block); block.SetColor("_EmissionColor", new Color(1f, 0.32f, 0.05f) * glow); r.SetPropertyBlock(block);
            }
            if (!on) enabled = false;
        }

        void OnDisable() { if (motors != null) foreach (var m in motors) if (m) m.SpeedScale = 1f; }
    }
}
