using LegendsAscend.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Vfx.ReferenceEfectos
{
    // Ink-shadow afterimages of the "efectos" reference: black silhouettes that smear against the motion and burn away
    // from a ragged cold edge. Presentation only: it reads the dash state (PlayerMotor/DashController when present)
    // or is driven explicitly (Z teleport, C vanish). Never moves the player, never changes cooldowns or jumps.
    [DefaultExecutionOrder(10002), DisallowMultipleComponent]
    public sealed class RefShadowTrail : MonoBehaviour
    {
        [Tooltip("Body renderers to copy (empty = every enabled SkinnedMeshRenderer under this object, weapons excluded).")]
        public SkinnedMeshRenderer[] Renderers;
        [Tooltip("Optional: the Q dash of the PlayerMotor rig (CombatLab). Story scenes drive the trail through abilities.")]
        public PlayerMotor Motor;
        [Range(2, 16)] public int Capacity = 9;
        [Tooltip("Seconds between silhouettes while a dash is running (provisional).")]
        [Min(.01f)] public float Interval = .028f;
        [Tooltip("Lifetime of each silhouette (s, provisional).")]
        [Min(.05f)] public float Lifetime = .34f;
        [Tooltip("How far the silhouette smears back along the motion (m).")]
        [Range(0f, 1.5f)] public float Smear = .55f;
        [Tooltip("Ink splash particles at the start/end of a dash.")]
        public bool InkSplash = true;

        sealed class Ghost { public Transform Root; public Mesh[] Meshes; public MeshRenderer[] Draw; public float Age, Life; public Vector3 Dir; public float Seed; }
        Ghost[] pool; Transform poolRoot; int cursor; Material ink; MaterialPropertyBlock mpb;
        bool emitting; float timer; Vector3 dir; Vector3 lastPos; uint motorSeq;
        static readonly int FadeId = Shader.PropertyToID("_Fade"), StretchId = Shader.PropertyToID("_Stretch"), SeedId = Shader.PropertyToID("_Seed");

        public bool Emitting => emitting;

        void Awake()
        {
            if (!Motor) Motor = GetComponent<PlayerMotor>();
            if (Motor) motorSeq = Motor.DashSequence;
        }

        bool Ensure()
        {
            if (pool != null) return true;
            var lib = RefFx.Library; if (!lib || !lib.Shadow) return false;
            if (Renderers == null || Renderers.Length == 0)
            {
                var all = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var keep = new System.Collections.Generic.List<SkinnedMeshRenderer>();
                foreach (var r in all) if (r && r.sharedMesh && !r.name.ToLowerInvariant().Contains("sword") && !r.name.ToLowerInvariant().Contains("espada")) keep.Add(r);
                Renderers = keep.ToArray();
            }
            if (Renderers.Length == 0) return false;
            ink = new Material(lib.Shadow) { name = "RefFx Ink Ghost", hideFlags = HideFlags.DontSave };
            ink.SetColor("_Ink", lib.Ink); ink.SetColor("_Edge", lib.Deep);
            mpb = new MaterialPropertyBlock();
            poolRoot = new GameObject("Ink ghost pool") { hideFlags = HideFlags.DontSave }.transform;
            pool = new Ghost[Mathf.Clamp(Capacity, 2, 16)];
            for (int i = 0; i < pool.Length; i++)
            {
                var g = new Ghost { Root = new GameObject("Ghost " + i).transform, Meshes = new Mesh[Renderers.Length], Draw = new MeshRenderer[Renderers.Length] };
                g.Root.SetParent(poolRoot, false);
                for (int j = 0; j < Renderers.Length; j++)
                {
                    if (!Renderers[j] || !Renderers[j].sharedMesh) continue;
                    var go = new GameObject("Part"); go.transform.SetParent(g.Root, false);
                    g.Meshes[j] = new Mesh { name = "Ink ghost", hideFlags = HideFlags.DontSave }; g.Meshes[j].MarkDynamic();
                    go.AddComponent<MeshFilter>().sharedMesh = g.Meshes[j];
                    var mr = go.AddComponent<MeshRenderer>(); g.Draw[j] = mr;
                    var mats = new Material[Renderers[j].sharedMesh.subMeshCount]; for (int k = 0; k < mats.Length; k++) mats[k] = ink;
                    mr.sharedMaterials = mats; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                    mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                g.Root.gameObject.SetActive(false);
                pool[i] = g;
            }
            return true;
        }

        /// <summary>Start leaving silhouettes along a motion (dash start).</summary>
        public void Begin(Vector3 direction)
        {
            if (!Ensure()) return;
            dir = Vector3.ProjectOnPlane(direction, Vector3.up).sqrMagnitude > 1e-4f ? direction.normalized : transform.forward;
            emitting = true; timer = 0f; lastPos = transform.position;
            Snapshot(1.25f);
            if (InkSplash) Splash(transform.position + Vector3.up * .9f, -dir, 1f);
        }

        public void End(bool splash = true)
        {
            if (!emitting) return;
            emitting = false;
            if (splash && InkSplash) Splash(transform.position + Vector3.up * .9f, dir, .6f);
        }

        /// <summary>A single silhouette where the body is now (teleport departure/arrival).</summary>
        public void Snapshot(float lifeScale = 1f)
        {
            if (!Ensure()) return;
            var g = pool[cursor]; cursor = (cursor + 1) % pool.Length;
            g.Age = 0f; g.Life = Lifetime * lifeScale; g.Dir = dir.sqrMagnitude > 1e-4f ? dir : transform.forward; g.Seed = Random.value * 50f;
            g.Root.gameObject.SetActive(true);
            for (int j = 0; j < Renderers.Length; j++)
            {
                var s = Renderers[j]; var mr = g.Draw[j]; if (!s || !mr) continue;
                // a hidden body (teleport) still bakes: what matters is the pose
                mr.enabled = s.gameObject.activeInHierarchy;
                if (!mr.enabled) continue;
                s.BakeMesh(g.Meshes[j], false);
                mr.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
                mr.transform.localScale = Vector3.one;   // 03-12: BakeMesh(false) is already world-size; lossyScale (x100 rig) made the giant "stain"
            }
            Apply(g, 0f);
        }

        /// <summary>Burst of ink droplets / wisps (the black splash of the reference).</summary>
        public static void Splash(Vector3 p, Vector3 direction, float strength)
        {
            RefFx.Ink(p, Mathf.RoundToInt(18 * strength), 1.5f, 6f * strength, .32f, direction);
            RefFx.Smoke(p, Mathf.RoundToInt(5 * strength), .9f, .7f, direction * .4f, .35f);
        }

        void Apply(Ghost g, float t)
        {
            float fade = 1f - Mathf.SmoothStep(0f, 1f, t);
            mpb.Clear();
            mpb.SetFloat(FadeId, Mathf.Lerp(.15f, 1f, fade));
            mpb.SetVector(StretchId, new Vector4(g.Dir.x, g.Dir.y, g.Dir.z, Smear * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 3f))));
            mpb.SetFloat(SeedId, g.Seed);
            foreach (var mr in g.Draw) if (mr && mr.enabled) mr.SetPropertyBlock(mpb);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            // Q dash of the PlayerMotor rig (when this component lives on that rig)
            if (Motor)
            {
                if (motorSeq != Motor.DashSequence) { motorSeq = Motor.DashSequence; Begin(Motor.DashDirection); }
                else if (emitting && !Motor.DashingThisFrame) End();
            }
            if (pool != null)
                for (int i = 0; i < pool.Length; i++)
                {
                    var g = pool[i]; if (!g.Root.gameObject.activeSelf) continue;
                    g.Age += dt; float t = g.Age / Mathf.Max(.01f, g.Life);
                    if (t >= 1f) { g.Root.gameObject.SetActive(false); continue; }
                    Apply(g, t);
                }
            if (!emitting) return;
            Vector3 moved = transform.position - lastPos;
            if (moved.sqrMagnitude > 1e-4f) dir = moved.normalized;
            lastPos = transform.position;
            timer -= dt;
            if (timer <= 0f) { timer = Interval; Snapshot(); }
        }

        void OnDisable() { emitting = false; if (pool != null) foreach (var g in pool) g.Root.gameObject.SetActive(false); }

        void OnDestroy()
        {
            if (pool != null) foreach (var g in pool) foreach (var m in g.Meshes) if (m) Destroy(m);
            if (poolRoot) Destroy(poolRoot.gameObject);
            if (ink) Destroy(ink);
        }
    }
}
