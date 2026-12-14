using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.Testing;
using LegendsAscend.Vfx.Cine;
using LegendsAscend.Vfx.Locomotion;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.SwordCharge
{
    // Presentation only. Where the blade passes through a surface it tears it: running with the blade dragging on the
    // ground, or wall running with the blade against the wall (either side). Rock shards like the Z impact
    // (CineGeometry.Rock mesh + the Cine rock material) are thrown out of the surface with gravity, grey dust and
    // small chips follow, and a dark gouge stays along the path. This also hides the blade clipping into the surface.
    // Blade = the X energy blade while charged, otherwise the real sword. Geometry is never modified.
    [DefaultExecutionOrder(12460), DisallowMultipleComponent]
    public sealed class SwordBladeDebris : MonoBehaviour
    {
        public SwordChargeState State;
        public SwordChargeVisual Visual;
        public SwordInvocationController Invocation;
        public ProtagonistaTestLocomotion Locomotion;
        public LocoVfxSpawner Spawner;
        [Tooltip("Material of the Z impact shards (CinematicHitVfx.RockMaterial).")]
        public Material RockMaterial;
        [Tooltip("Gouge trail material (Z Energy Trail).")]
        public Material GougeMaterial;
        public Color RockColor = new Color(.16f, .14f, .15f, 1f);
        public Color DustColor = new Color(.62f, .62f, .64f, .75f);
        [Tooltip("Blade sample above the ground (m) still counted as touching it.")]
        [Min(0f)] public float GroundTolerance = .04f;
        [Tooltip("Max distance (m) between the blade and the wall being run on.")]
        [Min(.02f)] public float WallContactDistance = .35f;
        [Tooltip("Minimum speed (m/s) of the blade contact along the surface to tear it.")]
        [Min(0f)] public float MinScrapeSpeed = 1.2f;
        [Range(3, 12)] public int BladeSamples = 7;
        [Min(.02f)] public float EmitInterval = .05f;
        public LayerMask SurfaceMask = ~0;

        ParticleSystem rocks; TrailRenderer gouge; Material gougeMat; Transform root;
        readonly RaycastHit[] hits = new RaycastHit[8];
        float nextEmit; bool contact; Vector3 lastPoint; bool hasLast;
        public bool InContact => contact;
        public bool OnWall { get; private set; }
        public int GroundContactFrames { get; private set; }
        public int WallContactFrames { get; private set; }
        public int WallNoContactFrames { get; private set; }
        public int Bursts { get; private set; }
        public float LastWallDistance { get; private set; } = -1f;

        void Awake()
        {
            if (!Invocation || !Invocation.Weapon || !Locomotion || !Spawner) { Debug.LogError("SwordBladeDebris: missing references", this); enabled = false; return; }
            root = new GameObject("Sword blade debris (reused)").transform;   // outside the player hierarchy
            if (RockMaterial)
            {
                rocks = CineGeometry.Emitter("Torn rock shards", root, RockMaterial, CineGeometry.Rock(), 160);
                var m = rocks.main; m.gravityModifier = 1.2f;
                var rot = rocks.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(-8f, 8f); rot.y = new ParticleSystem.MinMaxCurve(-8f, 8f); rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
                var col = rocks.colorOverLifetime; col.enabled = true;
                var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .75f), new GradientAlphaKey(0, 1) }); col.color = g;
                rocks.Play();
            }
            if (GougeMaterial)
            {
                gouge = new GameObject("Blade gouge").AddComponent<TrailRenderer>(); gouge.transform.SetParent(root, false);
                gougeMat = new Material(GougeMaterial) { name = "Blade gouge (runtime)" };
                gougeMat.DisableKeyword("_BLADE_WIND");
                gougeMat.SetColor("_Energy", new Color(.08f, .06f, .07f, 1)); gougeMat.SetColor("_Core", new Color(.02f, .015f, .02f, 1));
                gougeMat.SetColor("_Dark", new Color(0f, 0f, 0f, .85f)); gougeMat.SetFloat("_Intensity", 1f);
                gouge.sharedMaterial = gougeMat; gouge.time = 1.4f; gouge.widthMultiplier = .14f; gouge.minVertexDistance = .05f;
                gouge.alignment = LineAlignment.TransformZ;   // flat on the surface
                gouge.widthCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(.7f, .6f), new Keyframe(1, 0));
                gouge.shadowCastingMode = ShadowCastingMode.Off; gouge.receiveShadows = false; gouge.emitting = false;
            }
        }

        void OnDestroy() { if (gougeMat) Destroy(gougeMat); if (root) Destroy(root.gameObject); }
        void OnDisable() { contact = false; hasLast = false; if (gouge) gouge.emitting = false; }

        bool Blade(out Vector3 a, out Vector3 b)
        {
            a = b = Vector3.zero;
            var w = Invocation.Weapon;
            if (!Invocation.IsEquipped || !w || !w.IsHeld || !w.IsVisible) return false;
            if (State && State.IsXCharged && Visual && Visual.VisualActive && Visual.EnergyTip) { a = Visual.EnergyRoot.position; b = Visual.EnergyTip.position; return true; }
            if (!Visual) return false;
            a = w.transform.TransformPoint(Visual.Hilt); b = w.transform.TransformPoint(Visual.Tip); return true;
        }

        bool Ignore(Collider c) => !c || c.transform.IsChildOf(Locomotion.transform) || c.transform.IsChildOf(Invocation.Weapon.transform);

        // Deepest blade sample under (or on) the walkable ground.
        bool GroundContact(Vector3 a, Vector3 b, out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero; float best = float.MinValue;
            for (int s = 0; s < BladeSamples; s++)
            {
                Vector3 p = Vector3.Lerp(a, b, s / (float)(BladeSamples - 1));
                int n = Physics.RaycastNonAlloc(p + Vector3.up * .6f, Vector3.down, hits, .6f + GroundTolerance + .5f, SurfaceMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var h = hits[i]; if (Ignore(h.collider) || h.normal.y < .6f) continue;
                    float depth = h.point.y - p.y;                       // >0: the blade is inside the ground
                    if (depth >= -GroundTolerance && depth > best) { best = depth; point = h.point; normal = h.normal; }
                }
            }
            return best > float.MinValue;
        }

        bool WallContact(Vector3 a, Vector3 b, Vector3 wallNormal, out Vector3 point)
        {
            point = Vector3.zero; float best = float.MaxValue;
            for (int s = 0; s < BladeSamples; s++)
            {
                Vector3 p = Vector3.Lerp(a, b, s / (float)(BladeSamples - 1));
                int n = Physics.RaycastNonAlloc(p + wallNormal * .8f, -wallNormal, hits, .8f + WallContactDistance + .3f, SurfaceMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var h = hits[i]; if (Ignore(h.collider) || Vector3.Dot(h.normal, wallNormal) < .7f) continue;
                    float d = Vector3.Dot(p - h.point, wallNormal);
                    if (d < best) { best = d; point = h.point; }
                }
            }
            LastWallDistance = best < float.MaxValue ? best : -1f;
            return best <= WallContactDistance;
        }

        void LateUpdate()
        {
            bool now = false; Vector3 p = Vector3.zero, n = Vector3.up; OnWall = false;
            if (Locomotion.isActiveAndEnabled && Blade(out var a, out var b))
            {
                if (Locomotion.IsWallRunning)
                {
                    n = Locomotion.WallRunNormal; OnWall = true;
                    now = WallContact(a, b, n, out p);
                    if (now) WallContactFrames++; else WallNoContactFrames++;
                }
                else if (!Locomotion.IsAirborne && GroundContact(a, b, out p, out n)) { now = true; GroundContactFrames++; }
            }
            if (now)
            {
                float speed = hasLast && Time.deltaTime > 0f ? (p - lastPoint).magnitude / Time.deltaTime : 0f;
                Vector3 travel = hasLast ? p - lastPoint : Vector3.zero;
                lastPoint = p; hasLast = true;
                if (speed >= MinScrapeSpeed) Tear(p, n, travel.sqrMagnitude > 1e-6f ? travel.normalized : -Locomotion.transform.forward);
                if (gouge) { gouge.transform.SetPositionAndRotation(p + n * .015f, Quaternion.LookRotation(-n)); if (!contact) gouge.Clear(); }
            }
            else hasLast = false;
            if (gouge) gouge.emitting = now && hasLast;
            contact = now;
        }

        void Tear(Vector3 p, Vector3 n, Vector3 travel)
        {
            if (Time.time < nextEmit) return;
            nextEmit = Time.time + EmitInterval; Bursts++;
            Vector3 back = -travel;
            if (rocks)
                for (int i = 0; i < 3; i++)
                {   // shards torn out of the surface, like the Z impact debris
                    Vector3 side = Vector3.ProjectOnPlane(Random.onUnitSphere, n).normalized;
                    var e = new ParticleSystem.EmitParams
                    {
                        position = p + n * .03f + side * Random.Range(0f, .08f),
                        velocity = n * Random.Range(1.6f, 3.4f) + back * Random.Range(.4f, 1.8f) + side * Random.Range(.3f, 1.2f),
                        startColor = Color.Lerp(RockColor, RockColor * 1.6f, Random.value), startSize = Random.Range(.05f, .13f),
                        startLifetime = Random.Range(.8f, 1.2f), rotation3D = Random.insideUnitSphere * 180f
                    };
                    rocks.Emit(e, 1);
                }
            Spawner.Emit(LocoEffect.Rock, p + n * .03f, n, n * 1.4f + back * 1.2f, RockColor, 1f, 3, .045f, .7f);
            Spawner.Emit(LocoEffect.Dust, p + n * .05f, n, n * .8f + back * 1.3f + Vector3.up * .25f, DustColor, 1f, 4, .26f, .8f);
        }
    }
}
