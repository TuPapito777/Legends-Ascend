using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LegendsAscend.SwordThrow
{
    // Presentation only: plays the dragon's original flight loop through a private PlayableGraph (no controller asset,
    // no root motion) while the object is active. Has no colliders and moves nothing but its own transform.
    [DisallowMultipleComponent]
    public sealed class DragonDashVisual : MonoBehaviour
    {
        public Animator Animator;
        public AnimationClip FlightClip;
        [Min(0.1f)] public float PlaybackSpeed = 1.6f;
        [Tooltip("Template material (LegendsAscend/Dragon Energy URP). Each part keeps its own texture. Empty = original materials.")]
        public Material EnergyMaterial;
        [Tooltip("Seconds of the dissolve-in when the dragon appears.")]
        [Min(0f)] public float AppearTime = 0.18f;

        [Header("Procedural serpentine body (presentation only)")]
        [Tooltip("Chain from head to tail. Empty: every child named Dragon_Flow_* in hierarchy order.")]
        public Transform[] BodyChain;
        [Tooltip("Lateral sway per bone (degrees, accumulates down the chain).")]
        [Range(0f, 20f)] public float SwayDegrees = 6f;
        [Tooltip("Vertical undulation per bone (degrees).")]
        [Range(0f, 20f)] public float UndulationDegrees = 3.5f;
        [Tooltip("Wave speed (rad/s) travelling from head to tail.")]
        [Min(0f)] public float WaveSpeed = 9f;
        [Tooltip("Phase shift between consecutive bones (rad).")]
        [Min(0f)] public float WavePhasePerBone = 0.55f;
        [Tooltip("Whole-body vertical bob (m, before the object's scale).")]
        [Min(0f)] public float Bob = 0.035f;
        [Tooltip("Maximum roll when the flight turns (degrees) plus a gentle idle roll.")]
        [Range(0f, 45f)] public float BankDegrees = 18f;
        Quaternion[] chainBase, chainWritten;
        Vector3 lastPos, travel; float clock, bank; bool hasLast;
        public Vector3 TravelDirection => travel;
        PlayableGraph graph;
        Material[] energyInstances;   // one per original material, created once (no per-dash allocation)
        float appear;
        static readonly int AppearId = Shader.PropertyToID("_Appear");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        void Awake() { ApplyEnergyMaterials(); CollectChain(); }

        void CollectChain()
        {
            if (BodyChain == null || BodyChain.Length == 0)
            {
                var list = new System.Collections.Generic.List<Transform>();
                foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Dragon_Flow_")) list.Add(t);
                BodyChain = list.ToArray();
            }
            chainBase = new Quaternion[BodyChain.Length]; chainWritten = new Quaternion[BodyChain.Length];
            for (int i = 0; i < BodyChain.Length; i++) if (BodyChain[i]) chainBase[i] = chainWritten[i] = BodyChain[i].localRotation;
        }

        // After the flight clip (animation runs between Update and LateUpdate): a travelling wave head -> tail,
        // bob and bank on top. The ability re-places the root every Update, so the root offset never accumulates;
        // bones the clip does not rewrite are put back to their rest pose first.
        void LateUpdate()
        {
            if (BodyChain == null || chainBase == null) return;
            float dt = Time.deltaTime; clock += dt;
            Vector3 p = transform.position;
            if (hasLast && dt > 1e-5f)
            {
                Vector3 v = Vector3.ProjectOnPlane(p - lastPos, Vector3.up);
                if (v.sqrMagnitude > 1e-6f)
                {
                    Vector3 dir = v.normalized;
                    float turn = travel.sqrMagnitude > 0.5f ? Vector3.SignedAngle(travel, dir, Vector3.up) / dt : 0f;
                    travel = Vector3.Slerp(travel.sqrMagnitude > 0.5f ? travel : dir, dir, 1f - Mathf.Exp(-14f * dt)).normalized;
                    bank = Mathf.Lerp(bank, Mathf.Clamp(-turn * 0.08f, -BankDegrees, BankDegrees), 1f - Mathf.Exp(-6f * dt));
                }
            }
            lastPos = p; hasLast = true;
            if (travel.sqrMagnitude < 0.5f) travel = Vector3.ProjectOnPlane(-transform.right, Vector3.up).normalized;
            Vector3 up = Vector3.up, side = Vector3.Cross(up, travel).normalized;

            float roll = bank + Mathf.Sin(clock * 2.3f) * BankDegrees * 0.2f;
            transform.position = p + up * (Mathf.Sin(clock * 4.6f) * Bob * transform.lossyScale.y);
            transform.rotation = Quaternion.AngleAxis(roll, travel) * transform.rotation;

            int n = BodyChain.Length;
            for (int i = 0; i < n; i++)
            {
                var b = BodyChain[i]; if (!b) continue;
                if (b.localRotation == chainWritten[i]) b.localRotation = chainBase[i];   // not animated: no accumulation
                float ramp = 0.35f + 0.65f * (n > 1 ? i / (float)(n - 1) : 1f);         // the tail moves more than the neck
                float ph = clock * WaveSpeed - i * WavePhasePerBone;
                b.rotation = Quaternion.AngleAxis(Mathf.Sin(ph) * SwayDegrees * ramp, up) *
                             Quaternion.AngleAxis(Mathf.Sin(ph * 0.83f + 1.1f) * UndulationDegrees * ramp, side) * b.rotation;
                chainWritten[i] = b.localRotation;
            }
        }

        void ApplyEnergyMaterials()
        {
            if (!EnergyMaterial || energyInstances != null) return;
            var made = new System.Collections.Generic.Dictionary<Material, Material>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (!src || src.shader == EnergyMaterial.shader) continue;
                    if (!made.TryGetValue(src, out var m))
                    {
                        m = new Material(EnergyMaterial) { name = src.name + " (Energy)" };
                        if (src.mainTexture) m.SetTexture(BaseMapId, src.mainTexture);
                        made[src] = m;
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
            energyInstances = new Material[made.Count]; made.Values.CopyTo(energyInstances, 0);
        }

        void SetAppear(float v)
        {
            if (energyInstances == null) return;
            foreach (var m in energyInstances) if (m) m.SetFloat(AppearId, v);
        }

        void OnEnable()
        {
            ApplyEnergyMaterials();
            hasLast = false; travel = Vector3.zero; bank = 0f; clock = Random.value * 10f;
            appear = AppearTime > 0f ? 0f : 1f; SetAppear(appear);
            if (!Animator) Animator = GetComponentInChildren<Animator>(true);
            if (!Animator || !FlightClip) return;
            Animator.applyRootMotion = false;
            // Built once and reused: creating/destroying the graph on every dash cost a visible hitch at Z start.
            if (!graph.IsValid())
            {
                graph = PlayableGraph.Create("DragonDashFlight");
                graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                var clip = AnimationClipPlayable.Create(graph, FlightClip);
                clip.SetApplyFootIK(false);
                AnimationPlayableOutput.Create(graph, "Dragon", Animator).SetSourcePlayable(clip);
            }
            var source = graph.GetOutput(0).GetSourcePlayable();
            source.SetSpeed(PlaybackSpeed); source.SetTime(0);   // every dash starts the loop from the beginning, as before
            graph.Play();
        }

        [Tooltip("Breathing of the silhouette halo (fraction of the material's _HaloStrength).")]
        [Range(0f, 1f)] public float HaloPulse = 0.35f;
        [Min(0f)] public float HaloPulseSpeed = 7f;
        static readonly int HaloId = Shader.PropertyToID("_HaloStrength");

        void Update()
        {
            if (appear < 1f) { appear = Mathf.Min(1f, appear + Time.deltaTime / Mathf.Max(AppearTime, 1e-3f)); SetAppear(appear); }
            if (energyInstances != null && EnergyMaterial && HaloPulse > 0f && EnergyMaterial.HasProperty(HaloId))
            {
                // appearance flare (x2 while materializing) + breathing; per-instance material values, no property block
                float halo = EnergyMaterial.GetFloat(HaloId) * (1f + HaloPulse * Mathf.Sin(clock * HaloPulseSpeed)) * (1f + (1f - appear));
                foreach (var m in energyInstances) if (m) m.SetFloat(HaloId, halo);
            }
            // loop regardless of the clip's import loop flag
            if (!graph.IsValid() || !FlightClip) return;
            var p = graph.GetOutput(0).GetSourcePlayable();
            if (p.GetTime() >= FlightClip.length) p.SetTime(p.GetTime() % FlightClip.length);
        }

        void OnDisable() { if (graph.IsValid()) graph.Stop(); }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
            if (energyInstances != null) foreach (var m in energyInstances) if (m) Destroy(m);
        }
    }
}
