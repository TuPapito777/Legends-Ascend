using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Vfx.ReferenceEfectos
{
    // 03-12-2026 (user feedback on C/Z: the black ink silhouette read as a "stain"). The body turned into living energy,
    // as in the "efectos" reference: violet glowing copies of the current pose (baked skinned meshes).
    //  - Ghost: a static energy copy left where the body was (or placed along a path, with a delay), smeared against
    //    the motion, evaporating through a bright dissolve front.
    //  - Overlay: energy drawn over the real body, re-baked every frame so it follows the animation; it holds as pure
    //    energy and then burns away, revealing the body (materialize after a blink / teleport).
    // Presentation only: never moves the player, never touches renderers, colliders, cooldowns or damage. Added at
    // runtime by the abilities' FX (RefEnergyBody.On) so no scene has to be saved.
    [DefaultExecutionOrder(10003), DisallowMultipleComponent]
    public sealed class RefEnergyBody : MonoBehaviour
    {
        public const string ShaderPath = "ReferenceEfectos/RefEnergyBody";
        [Tooltip("Body renderers to copy (empty = the RefShadowTrail list, else every SkinnedMeshRenderer under this object except weapons and aura shells).")]
        public SkinnedMeshRenderer[] Renderers;
        [Range(2, 16)] public int Capacity = 10;
        [Tooltip("Fill brightness relative to the library halo colour (provisional).")]
        [Range(0f, 2f)] public float FillScale = .32f;
        [Tooltip("Scales every smear request (QA C04: full smear turned the copies into white blocks).")]
        [Range(0f, 1f)] public float SmearScale = .5f;

        sealed class Copy
        {
            public Transform Root; public Mesh[] Meshes; public MeshRenderer[] Draw;
            public float Age, Delay, Life, Hold, Solid, Smear, Rise, Seed; public Vector3 Dir; public bool Follow, Neutral;
        }
        Copy[] pool; Transform poolRoot; int cursor; Material mat; MaterialPropertyBlock mpb;
        static readonly int FadeId = Shader.PropertyToID("_Fade"), SolidId = Shader.PropertyToID("_Solid"), DissolveId = Shader.PropertyToID("_Dissolve"),
            StretchId = Shader.PropertyToID("_Stretch"), SeedId = Shader.PropertyToID("_Seed");

        /// <summary>Copies currently visible (QA telemetry).</summary>
        public int ActiveCount { get; private set; }
        public int Ghosts { get; private set; }
        public int Overlays { get; private set; }

        public static RefEnergyBody On(Component owner)
        {
            if (!owner) return null;
            var e = owner.GetComponent<RefEnergyBody>();
            return e ? e : owner.gameObject.AddComponent<RefEnergyBody>();
        }

        bool Ensure()
        {
            if (pool != null) return true;
            var shader = Resources.Load<Shader>(ShaderPath);
            if (!shader || !shader.isSupported) return false;
            if (Renderers == null || Renderers.Length == 0)
            {
                var shadow = GetComponent<RefShadowTrail>();
                if (shadow && shadow.Renderers != null && shadow.Renderers.Length > 0) Renderers = shadow.Renderers;
                else
                {
                    var keep = new System.Collections.Generic.List<SkinnedMeshRenderer>();
                    foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (!r || !r.sharedMesh) continue;
                        string n = r.name.ToLowerInvariant();
                        if (n.Contains("sword") || n.Contains("espada") || n.Contains("aura")) continue;
                        keep.Add(r);
                    }
                    Renderers = keep.ToArray();
                }
            }
            // 03-12 QA C04: the shadow trail list also holds the effect shells (tattoo / vein / dark silhouette) and an
            // inactive legacy rig: every copy was drawn 4 times over (white) -> keep only real, active body meshes
            var bodies = new System.Collections.Generic.List<SkinnedMeshRenderer>();
            foreach (var r in Renderers)
            {
                if (!r || !r.sharedMesh || !r.gameObject.activeInHierarchy) continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("shell") || n.Contains("glow") || n.Contains("aura") || n.Contains("sword") || n.Contains("espada")) continue;
                bodies.Add(r);
            }
            if (bodies.Count > 0) Renderers = bodies.ToArray();
            if (Renderers.Length == 0) return false;
            var lib = RefFx.Library;
            mat = new Material(shader) { name = "RefFx Energy Body", hideFlags = HideFlags.DontSave };
            if (lib)
            {
                // 03-12 QA C04: core-heavy fill bloomed to white -> purple fill, small lilac core, purple burning edge
                mat.SetColor("_Tint", lib.Halo * FillScale);
                mat.SetColor("_Core", lib.Core * .14f);
                mat.SetColor("_Edge", lib.Halo * .8f + lib.Core * .15f);
            }
            mpb = new MaterialPropertyBlock();
            poolRoot = new GameObject("Energy body pool") { hideFlags = HideFlags.DontSave }.transform;
            pool = new Copy[Mathf.Clamp(Capacity, 2, 16)];
            for (int i = 0; i < pool.Length; i++)
            {
                var c = new Copy { Root = new GameObject("Energy " + i).transform, Meshes = new Mesh[Renderers.Length], Draw = new MeshRenderer[Renderers.Length] };
                c.Root.SetParent(poolRoot, false);
                for (int j = 0; j < Renderers.Length; j++)
                {
                    if (!Renderers[j] || !Renderers[j].sharedMesh) continue;
                    var go = new GameObject("Part"); go.transform.SetParent(c.Root, false);
                    c.Meshes[j] = new Mesh { name = "Energy body", hideFlags = HideFlags.DontSave }; c.Meshes[j].MarkDynamic();
                    go.AddComponent<MeshFilter>().sharedMesh = c.Meshes[j];
                    var mr = go.AddComponent<MeshRenderer>(); c.Draw[j] = mr;
                    var mats = new Material[Renderers[j].sharedMesh.subMeshCount]; for (int k = 0; k < mats.Length; k++) mats[k] = mat;
                    mr.sharedMaterials = mats; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                    mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                c.Root.gameObject.SetActive(false);
                pool[i] = c;
            }
            return true;
        }

        Copy Next()
        {
            // prefer a free slot; otherwise recycle the oldest
            for (int k = 0; k < pool.Length; k++)
            {
                var c = pool[(cursor + k) % pool.Length];
                if (!c.Root.gameObject.activeSelf) { cursor = (cursor + k + 1) % pool.Length; return c; }
            }
            var old = pool[cursor]; cursor = (cursor + 1) % pool.Length; return old;
        }

        void Bake(Copy c)
        {
            c.Root.position = Vector3.zero;
            for (int j = 0; j < Renderers.Length; j++)
            {
                var s = Renderers[j]; var mr = c.Draw[j]; if (!s || !mr) continue;
                // a hidden body (renderer disabled by a teleport) still bakes: what matters is the pose
                mr.enabled = s.gameObject.activeInHierarchy;
                if (!mr.enabled) continue;
                // 03-12 QA C04 (measured): BakeMesh(false) already returns world-size vertices for the x100 rig (0.8 m box);
                // multiplying by lossyScale (100) drew a 100x copy around the camera = the giant blobs. Unit scale here.
                s.BakeMesh(c.Meshes[j], false);
                mr.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
                mr.transform.localScale = Vector3.one;
            }
        }

        /// <summary>
        /// Energy copy of the current pose, moved by <paramref name="offset"/>, visible after <paramref name="delay"/>
        /// for <paramref name="life"/> s; smeared against <paramref name="dir"/> and evaporating (drifting up by rise m).
        /// </summary>
        public void Ghost(Vector3 offset, Vector3 dir, float life, float solid = .85f, float smear = .5f, float delay = 0f, float rise = .12f)
        {
            if (!Ensure()) return;
            var c = Next();
            c.Neutral = RefFx.NeutralPalette;
            Bake(c);
            c.Root.position = offset;
            c.Follow = false; c.Age = 0f; c.Delay = Mathf.Max(0f, delay); c.Life = Mathf.Max(.05f, life); c.Hold = 0f;
            c.Solid = solid; c.Smear = smear; c.Rise = rise; c.Seed = Random.value * 50f;
            c.Dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : transform.forward;
            c.Root.gameObject.SetActive(true);
            Apply(c, 0f);
            Ghosts++;
        }

        /// <summary>Energy over the real body: pure energy for <paramref name="hold"/> s, then it burns away in <paramref name="fade"/> s.</summary>
        public void Overlay(float hold, float fade, Vector3 dir = default, float smear = 0f)
        {
            if (!Ensure()) return;
            // only one follower at a time: restart it instead of stacking two
            Copy c = null;
            foreach (var p in pool) if (p.Follow && p.Root.gameObject.activeSelf) { c = p; break; }
            if (c == null) c = Next();
            c.Neutral = RefFx.NeutralPalette;
            Bake(c);
            c.Follow = true; c.Age = 0f; c.Delay = 0f; c.Hold = Mathf.Max(0f, hold); c.Life = c.Hold + Mathf.Max(.04f, fade);
            c.Solid = 1f; c.Smear = smear; c.Rise = 0f; c.Seed = Random.value * 50f;
            c.Dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : transform.forward;
            c.Root.gameObject.SetActive(true);
            Apply(c, 0f);
            Overlays++;
        }

        /// <summary>Removes every copy at once (ability aborted).</summary>
        public void Clear() { if (pool != null) foreach (var c in pool) c.Root.gameObject.SetActive(false); }

        void Apply(Copy c, float age)
        {
            mpb.Clear();
            if(c.Neutral){mpb.SetColor("_Tint",LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray*FillScale);mpb.SetColor("_Core",LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray*.3f);mpb.SetColor("_Edge",LegendsAscend.Combat.Basics.BasicSwordPresentation.Gray);}
            float fade, solid, dissolve, smear;
            if (age < c.Delay) { fade = 0f; solid = 0f; dissolve = 1f; smear = 0f; }
            else if (c.Follow)
            {
                float u = c.Life > c.Hold ? Mathf.Clamp01((age - c.Hold) / (c.Life - c.Hold)) : 1f;
                fade = 1f; solid = c.Solid * (1f - .35f * u);
                dissolve = Mathf.SmoothStep(0f, 1f, u);
                smear = c.Smear * (1f - u);
            }
            else
            {
                float t = Mathf.Clamp01((age - c.Delay) / c.Life);
                fade = 1f - Mathf.SmoothStep(.75f, 1f, t);
                solid = c.Solid * (1f - .45f * t);
                dissolve = Mathf.SmoothStep(.08f, 1f, t);
                smear = c.Smear * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 4f));
            }
            fade *= NearCamera(c);   // a copy left next to the moving camera must never fill the screen (QA C04)
            mpb.SetFloat(FadeId, fade); mpb.SetFloat(SolidId, solid); mpb.SetFloat(DissolveId, dissolve);
            mpb.SetVector(StretchId, new Vector4(c.Dir.x, c.Dir.y, c.Dir.z, smear * SmearScale));
            mpb.SetFloat(SeedId, c.Seed);
            foreach (var mr in c.Draw) if (mr && mr.enabled) mr.SetPropertyBlock(mpb);
        }

        [Tooltip("Copies closer than this to the camera are hidden (m); they fade back in over NearCameraFade.")]
        [Min(0f)] public float NearCameraHide = .4f, NearCameraFade = 1.4f;
        float NearCamera(Copy c)
        {
            var cam = Camera.main; if (!cam) return 1f;
            bool any = false; Bounds box = default;
            foreach (var mr in c.Draw) if (mr && mr.enabled) { if (!any) { box = mr.bounds; any = true; } else box.Encapsulate(mr.bounds); }
            float d = any ? Mathf.Sqrt(box.SqrDistance(cam.transform.position)) : Vector3.Distance(cam.transform.position, c.Root.position);
            return Mathf.SmoothStep(0f, 1f, (d - NearCameraHide) / Mathf.Max(.01f, NearCameraFade));
        }

        void LateUpdate()
        {
            ActiveCount = 0;
            if (pool == null) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < pool.Length; i++)
            {
                var c = pool[i]; if (!c.Root.gameObject.activeSelf) continue;
                c.Age += dt;
                if (c.Age >= c.Delay + c.Life) { c.Root.gameObject.SetActive(false); continue; }
                if (c.Follow) Bake(c);
                else if (c.Age > c.Delay && c.Rise != 0f) c.Root.position += Vector3.up * (c.Rise / c.Life * dt);
                Apply(c, c.Age);
                ActiveCount++;
            }
        }

        void OnDisable() => Clear();

        void OnDestroy()
        {
            if (pool != null) foreach (var c in pool) foreach (var m in c.Meshes) if (m) Destroy(m);
            if (poolRoot) Destroy(poolRoot.gameObject);
            if (mat) Destroy(mat);
        }
    }
}
