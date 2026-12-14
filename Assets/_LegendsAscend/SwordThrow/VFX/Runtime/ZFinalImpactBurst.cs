using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.SwordThrow.Vfx
{
    // Presentation only. The sword-invocation look (Vefects Easy Impact Frames + violet wave strands + hand light),
    // amplified for the Z final blow and fired on SwordThrowAbility.FinalImpact, i.e. the same frame the damage is
    // applied (Settings.ImpactTime, tuned to the blade contact). Two impact-frame pulses (anime double hit), rising
    // strands from the ground and a short strong light. Reuses one instance; never changes rules.
    [DefaultExecutionOrder(12600), DisallowMultipleComponent]
    public sealed class ZFinalImpactBurst : MonoBehaviour
    {
        public SwordThrowAbility Ability;
        [Tooltip("Same prefab as the invocation: Vefects/Easy Impact Frames/VFX_Impact_Frame_01.")]
        public GameObject EasyImpactPrefab;
        [Tooltip("Invocation wave material (LegendsAscend/Invocation Wave).")]
        public Material WaveMaterial;
        [ColorUsage(true, true)] public Color Violet = new Color(2.2f, .18f, 5.5f, 1);
        [ColorUsage(true, true)] public Color Core = new Color(3.2f, 2.1f, 4.4f, 1);
        [Header("Impact frames (provisional)")]
        [Tooltip("Multiplier of the original _Boost of the impact-frame material.")]
        [Min(0f)] public float FrameBoost = 1.6f;
        [Tooltip("Multiplier of the original radial distortion.")]
        [Min(0f)] public float FrameDistortion = 2.2f;
        [Tooltip("Lifetime of each impact frame (s). Invocation original: 0.3.")]
        [Range(.03f, .5f)] public float FrameLifetime = .22f;
        [Tooltip("Delay of the second pulse (s); 0 = single pulse.")]
        [Range(0f, .3f)] public float SecondPulseDelay = .11f;
        [Header("Strands and light")]
        [Range(3, 12)] public int StrandCount = 8;
        [Min(.1f)] public float Duration = .62f;
        [Min(.1f)] public float Radius = 2.2f;
        [Min(.1f)] public float Height = 2.6f;
        [Range(.002f, .08f)] public float CoreWidth = .02f;
        [Min(0f)] public float LightIntensity = 9f;
        [Min(.1f)] public float LightRange = 8f;

        const int Points = 40;
        GameObject frame; ParticleSystem[] frameParticles; Material frameMaterial;
        LineRenderer[] halos, cores; Light flash;
        readonly Vector3[] points = new Vector3[Points];
        readonly RaycastHit[] groundHits = new RaycastHit[16];
        Vector3 origin, axis = Vector3.up, basisA = Vector3.right, basisB = Vector3.forward; float age = -1f, secondAt = -1f;
        public int BurstCount { get; private set; }
        public bool IsPlaying => age >= 0f;
        static readonly int BoostId = Shader.PropertyToID("_Boost"), DistortId = Shader.PropertyToID("_RadialDistortionAmount");

        void Awake()
        {
            if (!Ability || !WaveMaterial) { Debug.LogError("ZFinalImpactBurst: missing references", this); enabled = false; return; }
            var pool = new GameObject("Z final impact burst (reused)").transform; pool.SetParent(transform, false);
            if (EasyImpactPrefab)
            {
                frame = Instantiate(EasyImpactPrefab, pool); frame.name = "Easy Impact Frames / Z final (reused)";
                frameParticles = frame.GetComponentsInChildren<ParticleSystem>(true);
                foreach (var ps in frameParticles)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = ps.main; main.playOnAwake = false; main.loop = false; main.stopAction = ParticleSystemStopAction.None;
                    main.startLifetime = FrameLifetime; main.simulationSpace = ParticleSystemSimulationSpace.World;
                    var r = ps.GetComponent<ParticleSystemRenderer>();
                    if (r && r.sharedMaterial)
                    {
                        if (!frameMaterial)
                        {
                            frameMaterial = new Material(r.sharedMaterial) { name = r.sharedMaterial.name + " (Z final)" };
                            if (frameMaterial.HasProperty(BoostId)) frameMaterial.SetFloat(BoostId, frameMaterial.GetFloat(BoostId) * FrameBoost);
                            if (frameMaterial.HasProperty(DistortId)) frameMaterial.SetFloat(DistortId, frameMaterial.GetFloat(DistortId) * FrameDistortion);
                        }
                        r.sharedMaterial = frameMaterial;
                    }
                }
            }
            halos = new LineRenderer[StrandCount]; cores = new LineRenderer[StrandCount];
            for (int i = 0; i < StrandCount; i++) { halos[i] = MakeLine(pool, "Z impact halo " + i); cores[i] = MakeLine(pool, "Z impact core " + i); }
            flash = new GameObject("Z impact flash").AddComponent<Light>(); flash.transform.SetParent(pool, false);
            flash.type = LightType.Point; flash.shadows = LightShadows.None; flash.color = new Color(.62f, .16f, 1f); flash.enabled = false;
            Clear();
        }

        LineRenderer MakeLine(Transform parent, string label)
        {
            var go = new GameObject(label); go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>(); line.sharedMaterial = WaveMaterial; line.positionCount = Points;
            line.useWorldSpace = true; line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
            line.numCapVertices = 3; line.numCornerVertices = 2; line.enabled = false;
            line.widthCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(.15f, 1), new Keyframe(.72f, .8f), new Keyframe(1, 0));
            return line;
        }

        void OnEnable() { if (Ability) { Ability.FinalImpact += OnImpact; Ability.Aborted += Clear; } }
        void OnDisable() { if (Ability) { Ability.FinalImpact -= OnImpact; Ability.Aborted -= Clear; } Clear(); }

        void OnImpact(Vector3 point, int hits)
        {
            // 02-12-2026: con el teletransporte (TeleportInsteadOfDragon) el impacto lo presenta RefZTeleportFx; este doble
            // pulso de Easy Impact Frames + hebras se apilaba encima (bola blanca de puas y formas negras). Solo presentacion.
            if (Ability && Ability.Settings && Ability.Settings.TeleportInsteadOfDragon) return;
            // the impact surface: the floor, or the wall when the final attack happens on it
            axis = Ability.LastImpactNormal.sqrMagnitude > .5f ? Ability.LastImpactNormal.normalized : Vector3.up;
            basisA = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.forward : Vector3.up).normalized; basisB = Vector3.Cross(axis, basisA);
            origin = point - axis * .9f;
            int n = Physics.RaycastNonAlloc(point + axis * .2f, -axis, groundHits, 3f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = groundHits[i];
                if (Vector3.Dot(h.normal, axis) < .5f || h.distance >= best || h.transform.IsChildOf(Ability.transform)) continue;
                if (h.collider.GetComponentInParent<LegendsAscend.Combat.IDamageable>() != null) continue;
                best = h.distance; origin = h.point + h.normal * .02f;
            }
            age = 0f; BurstCount++;
            PulseFrame(point);
            secondAt = SecondPulseDelay > 0f ? SecondPulseDelay : -1f;
            flash.transform.position = point; flash.range = LightRange; flash.enabled = true;
        }

        void PulseFrame(Vector3 at)
        {
            if (!frame) return;
            frame.transform.position = at;
            foreach (var ps in frameParticles) { ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear); ps.Play(false); }
        }

        void LateUpdate()
        {
            if (age < 0f) return;
            age += Time.deltaTime;
            if (secondAt > 0f && age >= secondAt) { secondAt = -1f; PulseFrame(flash.transform.position); }
            float u = Mathf.Clamp01(age / Duration);
            float fade = Mathf.Pow(1f - u, 1.6f), burst = Mathf.Exp(-age * 16f);
            flash.intensity = LightIntensity * (burst + .25f * fade);
            for (int i = 0; i < StrandCount; i++)
            {
                // open, asymmetric wavelets rising and widening from the impact, like the invocation residue but larger
                float phase = i * 2.399963f;
                float strength = fade * (.65f + .35f * Mathf.Sin(age * (11f + i * .7f) + phase));
                bool on = strength > .01f; halos[i].enabled = cores[i].enabled = on; if (!on) continue;
                float reach = Height * Mathf.SmoothStep(.15f, 1f, Mathf.Clamp01(age / (Duration * .45f)));
                float spread = Radius * (1f - (1f - u) * (1f - u));
                for (int j = 0; j < Points; j++)
                {
                    float t = j / (float)(Points - 1);
                    float a = phase + t * (3.1f + i * .19f) - age * (5.5f + i * .37f);
                    float taper = Mathf.Sin(t * Mathf.PI);
                    float r = Mathf.Lerp(.25f, spread, t) * (.55f + .45f * taper) + Mathf.Sin(t * 15f - age * 14f + phase) * .05f * taper;
                    float y = reach * t * (.7f + .3f * Mathf.Sin(phase)) + Mathf.Sin(a * 1.7f) * .08f * taper;
                    points[j] = origin + axis * y + basisA * (Mathf.Cos(a) * r) + basisB * (Mathf.Sin(a) * r);
                }
                halos[i].SetPositions(points); cores[i].SetPositions(points);
                float width = CoreWidth * (.7f + .5f * strength) * (1f + burst * 2f);
                halos[i].widthMultiplier = width * 4.5f; cores[i].widthMultiplier = width;
                Color halo = Violet; halo.a = strength * .32f;
                Color core = Color.Lerp(Violet, Core, .7f + burst * .3f); core.a = strength;
                halos[i].startColor = halos[i].endColor = halo; cores[i].startColor = cores[i].endColor = core;
            }
            if (age >= Duration) Clear();
        }

        void Clear()
        {
            age = -1f; secondAt = -1f;
            if (halos != null) for (int i = 0; i < halos.Length; i++) { if (halos[i]) halos[i].enabled = false; if (cores[i]) cores[i].enabled = false; }
            if (flash) { flash.intensity = 0f; flash.enabled = false; }
            if (frameParticles != null) foreach (var ps in frameParticles) if (ps) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void OnDestroy() { if (frameMaterial) Destroy(frameMaterial); }
    }
}
