using UnityEngine;
using LegendsAscend.Presentation.SwordCombo;

namespace LegendsAscend.Vfx
{
    // Presentation only (requested 22-11-2026). Each combo swing lifts a little dust from the ground at its cue; the
    // dust hangs in the air. The last swing releases a wind wave: every dust particle still alive is blown outward
    // from the player and fades, and a ring of dust marks the wave front. No light, distortion or rules involved.
    // One reused world-space particle system outside the player; no allocations per swing.
    [DefaultExecutionOrder(11250), DisallowMultipleComponent]
    public sealed class SwordComboDust : MonoBehaviour
    {
        public SwordComboAttack Combo;
        [Tooltip("Cue times per swing are read from here (ImpactTimes) so dust, light and swing stay in sync.")]
        public SwordComboVfx Timing;
        public Material DustMaterial;
        public LayerMask GroundMask = ~0;
        public Color DustColor = new Color(.7f, .7f, .72f, .72f);
        [Header("Per swing (provisional)")]
        [Tooltip("Dust particles lifted by each swing (index = combo hit).")]
        public int[] PuffCount = { 26, 30, 24 };
        [Min(.1f)] public float DustLifetime = 2.4f;
        [Min(.1f)] public float SizeScale = 1f;
        [Tooltip("Metres in front of the player where the swing kicks the dust.")]
        public float ForwardOffset = .7f;
        [Header("Wind wave of the last swing")]
        [Tooltip("Combo hit (1-based) that releases the wind wave.")]
        [Min(1)] public int WaveAttack = 3;
        [Min(0f)] public float WaveDelay = .04f;
        [Min(0f)] public float DisperseSpeed = 7f;
        [Min(.1f)] public float WaveRadius = 9f;
        [Range(0, 120)] public int RingCount = 70;
        [Min(0f)] public float RingSpeed = 9f;

        ParticleSystem dust; ParticleSystem.Particle[] buffer;
        int seen = -1, attack; float started, waveAt = -1f; bool fired;
        Vector3 waveCenter;
        readonly RaycastHit[] hits = new RaycastHit[12];
        public int PuffsPlayed { get; private set; }
        public int WavesPlayed { get; private set; }
        public int LastDispersed { get; private set; }
        public int AliveDust => dust ? dust.particleCount : 0;

        void Awake()
        {
            if (!Combo || !DustMaterial) { Debug.LogError("SwordComboDust: missing references", this); enabled = false; return; }
            dust = new GameObject("Sword combo dust (reused)").AddComponent<ParticleSystem>();   // outside the player
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main; main.loop = true; main.playOnAwake = false; main.maxParticles = 600;   // keeps simulating; emission is manual
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = -.015f;   // hangs, rises a touch
            var em = dust.emission; em.enabled = false;
            var sh = dust.shape; sh.enabled = false;
            var drag = dust.limitVelocityOverLifetime; drag.enabled = true; drag.limit = 50f; drag.drag = 1.6f; drag.multiplyDragByParticleSize = false;
            var size = dust.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, .55f, 1, 1.6f));
            var col = dust.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .08f), new GradientAlphaKey(.75f, .6f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var rot = dust.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-.6f, .6f);
            var noise = dust.noise; noise.enabled = true; noise.strength = .25f; noise.frequency = .6f; noise.scrollSpeed = .3f;
            var r = dust.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = DustMaterial; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.sortMode = ParticleSystemSortMode.Distance;
            buffer = new ParticleSystem.Particle[main.maxParticles];
            dust.Play();
        }

        void OnDestroy() { if (dust) Destroy(dust.gameObject); }

        void LateUpdate()
        {
            if (waveAt >= 0f && Time.time >= waveAt) { waveAt = -1f; Wave(waveCenter); }
            if (!Combo || !Combo.isActiveAndEnabled || !Combo.IsAttacking || Combo.IsEnding) { seen = -1; return; }
            if (seen != Combo.AttackCount) { seen = Combo.AttackCount; attack = Mathf.Clamp(Combo.CurrentAttack - 1, 0, 2); started = Time.time; fired = false; }
            float recovery = Combo.RecoveryStart != null && attack < Combo.RecoveryStart.Length ? Combo.RecoveryStart[attack] : .5f;
            float cue = Timing && Timing.ImpactTimes != null && attack < Timing.ImpactTimes.Length ? Timing.ImpactTimes[attack] : recovery * .7f;
            if (fired || Time.time - started < Mathf.Clamp(cue, 0f, recovery)) return;
            fired = true;
            if (!Ground(transform.position + transform.forward * ForwardOffset, out Vector3 point)) return;
            Puff(point, PuffCount != null && attack < PuffCount.Length ? PuffCount[attack] : 10);
            if (attack + 1 == WaveAttack) { waveCenter = point; waveAt = Time.time + WaveDelay; }
        }

        bool Ground(Vector3 at, out Vector3 point)
        {
            point = at;
            int n = Physics.RaycastNonAlloc(at + Vector3.up * .8f, Vector3.down, hits, 2.5f, GroundMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.normal.y < .5f || h.distance >= best || h.transform.IsChildOf(transform)) continue;
                best = h.distance; point = h.point + h.normal * .05f;
            }
            return best < float.MaxValue;
        }

        void Puff(Vector3 point, int count)
        {
            if (count <= 0) return;
            PuffsPlayed++;
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var p = new ParticleSystem.EmitParams
                {
                    position = point + radial * Random.Range(.1f, .55f),
                    velocity = radial * Random.Range(.4f, 1.4f) + fwd * Random.Range(.2f, 1f) + Vector3.up * Random.Range(.25f, .9f),
                    startSize = Random.Range(.5f, 1.15f) * SizeScale, startLifetime = DustLifetime * Random.Range(.75f, 1.15f),
                    startColor = DustColor, rotation = Random.value * 360f
                };
                dust.Emit(p, 1);
            }
        }

        // Wind wave: blow every hanging dust particle outward (stronger close to the blow) and let it fade; a ring of
        // dust travels with the wave front.
        void Wave(Vector3 center)
        {
            WavesPlayed++;
            int n = dust.GetParticles(buffer); int moved = 0;
            for (int i = 0; i < n; i++)
            {
                Vector3 d = buffer[i].position - center; d.y = 0f;
                float dist = d.magnitude;
                if (dist > WaveRadius) continue;
                Vector3 dir = dist > .05f ? d / dist : Random.insideUnitSphere.normalized;
                float push = DisperseSpeed * Mathf.Lerp(1f, .45f, dist / WaveRadius);
                buffer[i].velocity = dir * push + Vector3.up * Random.Range(.3f, 1.1f);
                buffer[i].remainingLifetime = Mathf.Min(buffer[i].remainingLifetime, Random.Range(.55f, .95f));
                moved++;
            }
            dust.SetParticles(buffer, n);
            LastDispersed = moved;
            for (int i = 0; i < RingCount; i++)
            {
                float a = (i + Random.value * .5f) * Mathf.PI * 2f / Mathf.Max(1, RingCount);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var p = new ParticleSystem.EmitParams
                {
                    position = center + radial * Random.Range(.25f, .5f) + Vector3.up * Random.Range(0f, .15f),
                    velocity = radial * RingSpeed * Random.Range(.8f, 1.15f) + Vector3.up * Random.Range(.1f, .5f),
                    startSize = Random.Range(.6f, 1.2f) * SizeScale, startLifetime = Random.Range(.6f, .9f),
                    startColor = DustColor, rotation = Random.value * 360f
                };
                dust.Emit(p, 1);
            }
        }
    }
}
