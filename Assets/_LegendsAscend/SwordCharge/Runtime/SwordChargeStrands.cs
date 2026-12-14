using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.SwordCharge
{
    // Presentation only. The sword invocation look (SwordInvocationWaves: open violet wavelets around the blade, same
    // "LegendsAscend/Invocation Wave" material, halo + core lines) SUSTAINED for as long as X keeps the sword charged:
    // constant motion upward along the energy blade, unstable flicker and jitter, and a pulse that breathes with the
    // blade. Lines are rebuilt every frame from the energy root/tip, so they follow the sword in any action.
    [DefaultExecutionOrder(13100), DisallowMultipleComponent]
    public sealed class SwordChargeStrands : MonoBehaviour
    {
        public SwordChargeState State;
        public SwordChargeVisual Visual;
        [Tooltip("Invocation wave material (Assets/_LegendsAscend/SwordInvocation/Vfx/Wave.mat).")]
        public Material WaveMaterial;
        [ColorUsage(true, true)] public Color Violet = new Color(1.5f, .12f, 4.5f, 1);
        [ColorUsage(true, true)] public Color Core = new Color(2.6f, .7f, 6.5f, 1);
        [Range(2, 8)] public int Count = 5;
        [Tooltip("Spiral radius around the blade axis (world metres).")]
        [Range(.03f, .4f)] public float Radius = .14f;
        [Range(.002f, .03f)] public float CoreWidth = .007f;
        [Tooltip("Upward travel speed of the wavelets.")]
        [Min(0f)] public float Speed = 6f;
        [Tooltip("Unstable jitter of the lines (0 calm .. 1 violent).")]
        [Range(0f, 1f)] public float Instability = .6f;

        const int Points = 40;
        LineRenderer[] halos, cores; Transform pool;
        readonly Vector3[] pts = new Vector3[Points];
        float ignite = -1f, clock;
        public int VisibleStrands { get; private set; }

        void Awake()
        {
            if (!State || !Visual || !WaveMaterial) { Debug.LogError("SwordChargeStrands: missing references", this); enabled = false; return; }
            pool = new GameObject("Sword charge strands (reused)").transform;   // outside the player: Z hides player renderers
            halos = new LineRenderer[Count]; cores = new LineRenderer[Count];
            for (int i = 0; i < Count; i++) { halos[i] = Line("Charge halo " + i); cores[i] = Line("Charge core " + i); }
            Show(false);
        }

        LineRenderer Line(string label)
        {
            var l = new GameObject(label).AddComponent<LineRenderer>(); l.transform.SetParent(pool, false);
            l.sharedMaterial = WaveMaterial; l.positionCount = Points; l.useWorldSpace = true; l.textureMode = LineTextureMode.Stretch;
            l.shadowCastingMode = ShadowCastingMode.Off; l.receiveShadows = false; l.numCapVertices = 3; l.numCornerVertices = 2;
            l.widthCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(.15f, 1), new Keyframe(.72f, .8f), new Keyframe(1, 0));
            l.enabled = false; return l;
        }

        void OnEnable() { if (State) { State.Charged += OnCharged; State.Discharged += OnDischarged; } }
        void OnDisable() { if (State) { State.Charged -= OnCharged; State.Discharged -= OnDischarged; } Show(false); }
        void OnDestroy() { if (pool) Destroy(pool.gameObject); }
        void OnCharged() { ignite = 0f; }
        void OnDischarged(bool consumed) { Show(false); }

        void Show(bool on)
        {
            VisibleStrands = 0;
            if (halos == null) return;
            for (int i = 0; i < halos.Length; i++) { if (halos[i]) halos[i].enabled = on; if (cores[i]) cores[i].enabled = on; }
        }

        void LateUpdate()
        {
            if (halos == null) return;
            bool active = State.IsXCharged && Visual.VisualActive && Visual.EnergyRoot && Visual.EnergyTip;
            if (!active) { if (VisibleStrands > 0 || (halos[0] && halos[0].enabled)) Show(false); return; }
            float dt = Time.deltaTime; clock += dt;
            float flare = 0f;
            if (ignite >= 0f) { ignite += dt; flare = Mathf.Exp(-ignite * 9f) * 2.2f; if (ignite > 1f) ignite = -1f; }   // invocation-like burst on X
            Vector3 origin = Visual.EnergyRoot.position, tip = Visual.EnergyTip.position;
            Vector3 axis = tip - origin; float length = axis.magnitude; if (length < 1e-3f) return; axis /= length;
            Vector3 right = Vector3.Cross(axis, Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > .95f ? Vector3.forward : Vector3.up).normalized;
            Vector3 fwd = Vector3.Cross(axis, right);
            VisibleStrands = 0;
            for (int i = 0; i < Count; i++)
            {
                float phase = i * 2.399963f;                                   // same golden-angle spread as the invocation
                float pulse = .65f + .35f * Mathf.Sin(clock * (11f + i * .7f) + phase);
                float jitter = Instability * (Mathf.PerlinNoise(clock * 7f + i * 3.1f, i) - .5f) * 2f;
                halos[i].enabled = cores[i].enabled = true; VisibleStrands++;
                for (int j = 0; j < Points; j++)
                {
                    float u = j / (float)(Points - 1);
                    float a = phase + u * (4.2f + i * .23f) - clock * (Speed + i * .45f);   // travels upward along the blade
                    float taper = Mathf.Sin(u * Mathf.PI);
                    float gather = Mathf.Pow(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / .32f)), .75f);   // born from the hilt point, like the blade
                    float r = Radius * (.55f + .45f * taper) * gather * (1f + flare * .8f) * (1f + .25f * jitter);
                    float ripple = Mathf.Sin(u * 19f - clock * 17f + phase) * .02f * taper * gather * (1f + Instability);
                    float y = Mathf.Lerp(-.04f, 1.02f, u) * length + Mathf.Sin(a * 1.7f) * .03f * taper;
                    pts[j] = origin + axis * y + right * (Mathf.Cos(a) * (r + ripple)) + fwd * (Mathf.Sin(a) * r);
                }
                halos[i].SetPositions(pts); cores[i].SetPositions(pts);
                float w = CoreWidth * (.65f + pulse * .5f) * (1f + flare);
                halos[i].widthMultiplier = w * 4.5f; cores[i].widthMultiplier = w;
                float strength = Mathf.Clamp01(.55f + .45f * pulse + flare * .3f);
                Color halo = Violet; halo.a = strength * .34f;
                Color core = Color.Lerp(Violet, Core, .65f + .35f * Mathf.Clamp01(flare)); core.a = strength;
                halos[i].startColor = halos[i].endColor = halo; cores[i].startColor = cores[i].endColor = core;
            }
        }
    }
}
