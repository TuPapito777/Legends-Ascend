using LegendsAscend.Presentation.SwordInvocation;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.SwordCharge
{
    // Presentation of the X charge, only listening to SwordChargeState. Builds once, as a child of the sword,
    // "SwordEnergy_X": two crossed strips (Sword Energy Blade shader) longer than the real blade, sparks, embers,
    // energy smoke, a pulsing light and a subtle tip trail while the sword moves. Ignition is instant with a flare.
    // Follows the same weapon instance everywhere (hand, Z throw); hidden whenever the sword itself is hidden.
    [DefaultExecutionOrder(11700), DisallowMultipleComponent]
    public sealed class SwordChargeVisual : MonoBehaviour
    {
        public SwordChargeState State;
        public SwordInvocationController Invocation;
        [Tooltip("Blade base and tip in the sword root's local space (same convention as BladeRibbon).")]
        public Vector3 Hilt = new Vector3(0, .1f, 0), Tip = new Vector3(0, 1.1f, 0);
        [Tooltip("Energy length as a multiple of the real blade (>1 = extends past the tip).")]
        [Range(1f, 2.5f)] public float Extend = 1.55f;
        [Tooltip("Half width of each energy strip (sword local units).")]
        [Min(.01f)] public float HalfWidth = .3f;
        public Material EnergyMaterial, SparkMaterial, SmokeMaterial, TrailMaterial;
        [Tooltip("LegendsAscend/Sword Energy Core: the volumetric beam inside the spikes. Empty = no tube.")]
        public Material CoreMaterial;
        [Tooltip("Number of spike planes around the blade (more = fuller volume).")]
        [Range(2, 8)] public int SpikePlanes = 4;
        [Tooltip("Core tube radius as a fraction of HalfWidth.")]
        [Range(.05f, .6f)] public float CoreRadius = .22f;
        [ColorUsage(false, true)] public Color LightColor = new Color(.6f, .15f, 1f);
        [Min(0f)] public float LightIntensity = 3.5f;
        [Min(.1f)] public float LightRange = 3.5f;
        [Tooltip("Seconds of the ignition flare (extra brightness/size) when X charges.")]
        [Min(.01f)] public float IgniteTime = .28f;
        [Tooltip("Tip speed (m/s) above which the subtle trail is emitted.")]
        [Min(0f)] public float TrailMinSpeed = 2.5f;

        SwordChargeAura aura;
        Transform root, tipPoint; Material energy, trailMat, coreMat; Mesh tube;
        ParticleSystem sparks, embers, smoke; Light glow; TrailRenderer trail;
        Mesh mesh; float ignite = -1f, collapse = -1f; Vector3 lastTip; bool on;
        static readonly int ChargeId = Shader.PropertyToID("_Charge"), EnergyId = Shader.PropertyToID("_Energy"),
            CoreId = Shader.PropertyToID("_Core"), DarkId = Shader.PropertyToID("_Dark"), IntensityId = Shader.PropertyToID("_Intensity");
        public bool VisualActive => on && root && root.gameObject.activeSelf;
        public Transform EnergyRoot => root;
        /// <summary>World point near the energy tip (for other presentation: strands, wall contact).</summary>
        public Transform EnergyTip => tipPoint;

        void Awake()
        {
            if (!State || !Invocation || !Invocation.Weapon || !EnergyMaterial) { Debug.LogError("SwordChargeVisual: missing references", this); enabled = false; return; }
            Build();
            root.gameObject.SetActive(false);
        }

        void OnEnable() { if (State) { State.Charged += OnCharged; State.Discharged += OnDischarged; if (State.IsXCharged) OnCharged(); } }
        void OnDisable() { if (State) { State.Charged -= OnCharged; State.Discharged -= OnDischarged; } SetOn(false); }
        void OnDestroy() { if (mesh) Destroy(mesh); if (tube) Destroy(tube); if (coreMat) Destroy(coreMat); if (energy) Destroy(energy); if (trailMat) Destroy(trailMat); if (root) Destroy(root.gameObject); }

        void Build()
        {
            var weapon = Invocation.Weapon.transform;
            root = new GameObject("SwordEnergy_X").transform; root.SetParent(weapon, false);
            Vector3 axis = Tip - Hilt; float len = axis.magnitude * Extend; Vector3 up = axis.normalized;
            root.localPosition = Hilt; root.localRotation = Quaternion.FromToRotation(Vector3.up, up);
            mesh = BuildRadialMesh(len, HalfWidth, 28, Mathf.Max(2, SpikePlanes));
            var mf = root.gameObject.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
            var mr = root.gameObject.AddComponent<MeshRenderer>();
            energy = new Material(EnergyMaterial) { name = EnergyMaterial.name + " (runtime)" };
            mr.sharedMaterial = energy; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            if (CoreMaterial)
            {   // volumetric core: its own object so it renders as a solid glowing beam inside the spikes
                var coreGo = new GameObject("Energy core (tube)"); coreGo.transform.SetParent(root, false);
                tube = BuildTube(len, HalfWidth * CoreRadius, 28, 14);
                coreGo.AddComponent<MeshFilter>().sharedMesh = tube;
                var cr = coreGo.AddComponent<MeshRenderer>();
                coreMat = new Material(CoreMaterial) { name = CoreMaterial.name + " (runtime)" };
                cr.sharedMaterial = coreMat; cr.shadowCastingMode = ShadowCastingMode.Off; cr.receiveShadows = false;
            }
            var bodyAura = GetComponent<Vfx.Ascension.AscensionBodyAura>();
            if (bodyAura && bodyAura.Profile)
                aura = new SwordChargeAura(this, bodyAura.Profile, len);
            Vector3 mid = Vector3.up * (len * .45f);
            sparks = Particles("Energy sparks", SparkMaterial, mid, len, true);
            embers = Particles("Energy embers", SparkMaterial, mid, len, false);
            smoke = Particles("Energy smoke", SmokeMaterial, mid, len, false);
            ConfigureSparks(); ConfigureEmbers(); ConfigureSmoke();
            glow = new GameObject("Energy light").AddComponent<Light>(); glow.transform.SetParent(root, false); glow.transform.localPosition = mid;
            glow.type = LightType.Point; glow.shadows = LightShadows.None; glow.color = LightColor; glow.range = LightRange;
            tipPoint = new GameObject("Energy tip").transform; tipPoint.SetParent(root, false); tipPoint.localPosition = Vector3.up * (len * .92f);
            if (TrailMaterial)
            {
                trail = tipPoint.gameObject.AddComponent<TrailRenderer>();
                trailMat = new Material(TrailMaterial) { name = "Sword charge trail (runtime)" };
                trailMat.DisableKeyword("_BLADE_WIND");
                trailMat.SetColor(EnergyId, new Color(1.3f, .12f, 3.4f, 1)); trailMat.SetColor(CoreId, new Color(3f, .35f, 8f, 1));
                trailMat.SetColor(DarkId, new Color(0f, 0f, 0f, .8f));   // edges fade to black trailMat.SetFloat(IntensityId, 1f);
                trail.sharedMaterial = trailMat; trail.time = .22f; trail.widthMultiplier = .22f; /* stronger sword trail while moving */ trail.minVertexDistance = .03f;
                trail.widthCurve = AnimationCurve.EaseInOut(0, 1, 1, 0); trail.shadowCastingMode = ShadowCastingMode.Off; trail.emitting = false;
            }
        }

        // Several strips around the blade axis (every 180/planes degrees), each with its own spike phase (vertex
        // colour G) and a real normal: the shader fades a strip as it turns edge-on, so the spikes read as a bushy
        // volume from any angle instead of flat cards.
        static Mesh BuildRadialMesh(float len, float half, int seg, int planes)
        {
            var m = new Mesh { name = "SwordEnergy_X radial" };
            int rows = seg + 1, n = rows * 2 * planes; var v = new Vector3[n]; var nn = new Vector3[n]; var uv = new Vector2[n]; var c = new Color[n];
            var tri = new int[seg * 6 * planes];
            for (int s = 0; s < planes; s++)
            {
                Quaternion q = Quaternion.AngleAxis(s * 180f / planes, Vector3.up);
                Vector3 side = q * Vector3.right, normal = q * Vector3.forward;
                float phase = s / (float)planes;
                for (int r = 0; r < rows; r++)
                {
                    float y = r / (float)seg; int i = s * rows * 2 + r * 2;
                    v[i] = Vector3.up * (y * len) - side * half; v[i + 1] = Vector3.up * (y * len) + side * half;
                    nn[i] = nn[i + 1] = normal;
                    uv[i] = new Vector2(0, y); uv[i + 1] = new Vector2(1, y); c[i] = c[i + 1] = new Color(1, phase, 1, 1);
                    if (r == seg) continue;
                    int t = (s * seg + r) * 6;
                    tri[t] = i; tri[t + 1] = i + 2; tri[t + 2] = i + 1; tri[t + 3] = i + 1; tri[t + 4] = i + 2; tri[t + 5] = i + 3;
                }
            }
            m.vertices = v; m.normals = nn; m.uv = uv; m.colors = c; m.triangles = tri;
            m.bounds = new Bounds(Vector3.up * len * .5f, new Vector3(half * 2.5f, len * 1.2f, half * 2.5f));
            return m;
        }

        // Tapered tube around the axis for the core: real thickness, shaded as a glowing beam (Sword Energy Core).
        // Starts as a point at the hilt and fans out like the spikes (same 0.32 gather length as the blade shader).
        static Mesh BuildTube(float len, float radius, int seg, int sides)
        {
            var m = new Mesh { name = "SwordEnergy_X core tube" };
            int rows = seg + 1, cols = sides + 1; var v = new Vector3[rows * cols]; var nn = new Vector3[v.Length]; var uv = new Vector2[v.Length];
            var tri = new int[seg * sides * 6];
            for (int r = 0; r < rows; r++)
            {
                float y = r / (float)seg;
                float rad = radius * Mathf.Pow(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(y / .32f)), .75f) * Mathf.Pow(Mathf.Clamp01(1f - y), .7f) * (.75f + .25f * Mathf.Sin(y * Mathf.PI));
                for (int k = 0; k < cols; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f; Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    int i = r * cols + k; v[i] = Vector3.up * (y * len) + dir * rad; nn[i] = dir; uv[i] = new Vector2(k / (float)sides, y);
                    if (r == seg || k == sides) continue;
                    int t = (r * sides + k) * 6;
                    tri[t] = i; tri[t + 1] = i + cols; tri[t + 2] = i + 1; tri[t + 3] = i + 1; tri[t + 4] = i + cols; tri[t + 5] = i + cols + 1;
                }
            }
            m.vertices = v; m.normals = nn; m.uv = uv; m.triangles = tri; m.RecalculateBounds();
            return m;
        }

        ParticleSystem Particles(string label, Material mat, Vector3 mid, float len, bool stretched)
        {
            var ps = new GameObject(label).AddComponent<ParticleSystem>(); ps.transform.SetParent(root, false); ps.transform.localPosition = mid;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(HalfWidth * .5f, len * .85f, HalfWidth * .5f);
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.renderMode = stretched ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretched) { r.velocityScale = .06f; r.lengthScale = 1.2f; }
            return ps;
        }

        static Gradient Fade(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .1f), new GradientAlphaKey(0, 1) });
            return g;
        }

        void ConfigureSparks()
        {
            var m = sparks.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.18f, .4f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            m.startSize = new ParticleSystem.MinMaxCurve(.015f, .04f); m.maxParticles = 120; m.gravityModifier = -.15f;
            var e = sparks.emission; e.rateOverTime = 55f;
            var col = sparks.colorOverLifetime; col.enabled = true; col.color = Fade(new Color(.75f, .45f, 1f), Color.black);   // purple -> black
            var vel = sparks.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local; vel.y = new ParticleSystem.MinMaxCurve(1.2f, 2.5f);
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }

        void ConfigureEmbers()
        {
            var m = embers.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1f); m.startSpeed = new ParticleSystem.MinMaxCurve(.1f, .6f);
            m.startSize = new ParticleSystem.MinMaxCurve(.03f, .08f); m.maxParticles = 80; m.gravityModifier = -.08f;
            var e = embers.emission; e.rateOverTime = 22f;
            var col = embers.colorOverLifetime; col.enabled = true; col.color = Fade(new Color(.6f, .25f, 1f), Color.black);
            var n = embers.noise; n.enabled = true; n.strength = .5f; n.frequency = 1.6f; n.scrollSpeed = 1f;
            var size = embers.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, .1f));
        }

        void ConfigureSmoke()
        {
            if (!SmokeMaterial) { smoke.GetComponent<ParticleSystemRenderer>().enabled = false; return; }
            var m = smoke.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.4f, .75f); m.startSpeed = new ParticleSystem.MinMaxCurve(.05f, .3f);
            m.startSize = new ParticleSystem.MinMaxCurve(.2f, .45f); m.maxParticles = 40; m.gravityModifier = -.05f;
            m.startColor = new Color(.04f, 0f, .07f, .65f);   // near-black purple smoke
            var e = smoke.emission; e.rateOverTime = 12f;
            var col = smoke.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, Color.white);
            var size = smoke.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .6f, 1, 1.5f));
        }

        void OnCharged()
        {
            SetOn(true);
            ignite = 0f; collapse = -1f;
            sparks.Emit(45); embers.Emit(14);
            if (trail) trail.Clear();
            lastTip = tipPoint.position;
        }

        void OnDischarged(bool consumed) { if (on) collapse = 0f; }

        void SetParticles(bool value)
        {
            if (value)
            {
                sparks.Play();
                embers.Play();
                smoke.Play();
            }
            else
            {
                sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                embers.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                smoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        void SetOn(bool value)
        {
            on = value;
            if (!root) return;
            if (!value) aura?.Visible(false);
            root.gameObject.SetActive(value);
            if (value) aura?.Visible(true);
            SetParticles(value);
            if (!value) { ignite = collapse = -1f; root.localScale = Vector3.one; }
        }

        void LateUpdate()
        {
            if (!on) return;
            var weapon = Invocation.Weapon;
            bool visible = weapon && weapon.IsVisible;
            if (root.gameObject.activeSelf != visible)
            {   // sword hidden: energy hidden, state kept; systems restart when it shows again
                if (!visible) aura?.Visible(false);
                root.gameObject.SetActive(visible);
                if (visible) aura?.Visible(true);
                if (visible) { SetParticles(true); if (trail) trail.Clear(); lastTip = tipPoint.position; }
            }
            if (!visible) return;
            float dt = Time.deltaTime, charge = 1f, scale = 1f;
            if (ignite >= 0f)
            {   // instant ignition: flare + slight overshoot, settling to the stable blade
                ignite += dt; float u = Mathf.Clamp01(ignite / IgniteTime);
                charge = 1f + 1.6f * (1f - u) * (1f - u); scale = 1f + .25f * Mathf.Sin(u * Mathf.PI) * (1f - u);
                if (u >= 1f) ignite = -1f;
            }
            if (collapse >= 0f)
            {
                collapse += dt; float u = Mathf.Clamp01(collapse / .14f);
                charge = 1f - u; scale = 1f - .6f * u;
                if (u >= 1f) { SetOn(false); return; }
            }
            root.localScale = new Vector3(scale, 1f + (scale - 1f) * .5f, scale);
            aura?.Tick(dt, charge);
            energy.SetFloat(ChargeId, charge); if (coreMat) coreMat.SetFloat(ChargeId, charge);
            float t = Time.time;
            glow.intensity = LightIntensity * charge * (1f + .2f * Mathf.Sin(t * 13f) + .1f * Mathf.Sin(t * 31f));
            if (trail)
            {
                Vector3 p = tipPoint.position; float speed = dt > 0f ? (p - lastTip).magnitude / dt : 0f; lastTip = p;
                trail.emitting = speed > TrailMinSpeed;
            }
        }
    }
}
