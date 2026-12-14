using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Vfx.Ascension
{
    public enum AscensionState { Base, Transforming, Ascended }
    public enum AscensionDrive { Clock, External }

    // V4 "Ascenso Dorado" transformation VFX — presentation only.
    // Reads nothing from combat/movement and writes no stats, damage, energy, duration or animation.
    // Y (test binding) starts the transformation; pressing it again replays it from the beginning.
    // Later sync with the definitive animation: set Drive = External and call SetExternalTime(seconds) every frame
    // (e.g. clip normalizedTime * profile.Duration), or retime the profile keys to the clip's events.
    [DefaultExecutionOrder(12600), DisallowMultipleComponent]
    public sealed class AscensionTransformation : MonoBehaviour
    {
        public AscensionVfxProfile Profile;
        public SkinnedMeshRenderer Body;
        public Camera TargetCamera;
        public Texture TattooMask;
        [Header("Materials (Assets/_LegendsAscend/VFX/Ascension/Materials)")]
        public Material AuraMaterial, HazeMaterial, BoltMaterial, RingMaterial, GroundMaterial, DomeMaterial;
        public Material StreakMaterial, MistMaterial, SparkMaterial, SkinMaterial, ScreenMaterial, ImpactBackdropMaterial;
        public Material DarkPoolMaterial, DarkBoltMaterial, DarkFogMaterial;
        [Tooltip("Vefects Easy Impact Frames prefab (played in its inverted, black variant).")]
        public GameObject ImpactFramePrefab;
        [Header("Test input (provisional)")]
        public bool ListenToInput = true;
        public string Binding = "<Keyboard>/y";
        public AscensionDrive Drive = AscensionDrive.Clock;
        [Range(0.1f, 2f)] public float TimeScale = 1f;

        public AscensionState State { get; private set; }
        public float ElapsedTime => time;
        public float NormalizedTime => Profile ? Mathf.Clamp01(time / Profile.Duration) : 0;
        public AscensionFrame LastFrame { get; private set; }
        public event Action Started, Exploded, Completed;
        // Another presentation (e.g. skill V hides the player) can mute this one temporarily without changing its state.
        [NonSerialized] public bool Suppressed;
        /// <summary>Optional gameplay gate for the Y press (AscensionChargeDrain: only with the bar full). Null = always.</summary>
        [NonSerialized] public Func<bool> StartGate;
        bool wasSuppressed;

        AscensionContext ctx;
        AscensionLayer[] layers;
        InputAction action;
        float time, previous, externalTime;
        bool built;

        void Awake()
        {
            if (!Body) Body = GetComponentInChildren<SkinnedMeshRenderer>();
            if (!TargetCamera) TargetCamera = Camera.main;
            // gameplay of the transformation (speed/damage x1.25, charge drain, 25-11) lives in its own component; this one stays presentation
            if (!GetComponent<LegendsAscend.Player.AscensionGameplay>()) gameObject.AddComponent<LegendsAscend.Player.AscensionGameplay>().Transformation = this;
        }

        void OnEnable()
        {
            if (ListenToInput && !string.IsNullOrEmpty(Binding))
            {
                action = new InputAction("AscensionV4", InputActionType.Button, Binding);
                action.Enable();
            }
        }

        void OnDisable()
        {
            if (action != null) { action.Disable(); action.Dispose(); action = null; }
            Revert();
        }

        void OnDestroy()
        {
            if (layers != null) foreach (var l in layers) l.Dispose();
            if (ctx != null && ctx.Root) Destroy(ctx.Root.gameObject);
        }

        bool EnsureBuilt()
        {
            if (built) return true;
            if (!Profile || !Body) { Debug.LogWarning("[Ascension] Missing profile or body renderer.", this); return false; }
            var root = new GameObject("Ascension V4 VFX (runtime)").transform; // world space: never inherits player scale/rotation
            ctx = new AscensionContext { Profile = Profile, Player = transform, Root = root, Body = Body, Camera = TargetCamera ? TargetCamera : Camera.main };
            ctx.InitBody();
            UpdateAnchors();
            layers = new AscensionLayer[]
            {
                new AscensionCameraLayer(), // first: every camera-relative layer then sees the final camera pose
                new AscensionLightingLayer(),
                new AscensionGroundLayer(GroundMaterial, RingMaterial, DomeMaterial, DarkPoolMaterial),
                new AscensionAuraLayer(AuraMaterial, HazeMaterial),
                new AscensionParticleLayer(StreakMaterial, MistMaterial, SparkMaterial),
                new AscensionFogLayer(DarkFogMaterial, StreakMaterial),
                new AscensionLightningLayer(BoltMaterial, DarkBoltMaterial),
                new AscensionSkinLayer(SkinMaterial, TattooMask),
                new AscensionScreenLayer(ScreenMaterial, ImpactBackdropMaterial),
                new AscensionImpactFrameLayer(ImpactFramePrefab),
            };
            foreach (var l in layers) l.Init(ctx);
            built = true; return true;
        }

        void UpdateAnchors() => ctx.UpdateAnchors();

        [ContextMenu("Play transformation")]
        public void Play()
        {
            if (!EnsureBuilt()) return;
            foreach (var l in layers) l.Clear();
            time = previous = 0; externalTime = 0;
            State = AscensionState.Transforming;
            Started?.Invoke();
        }

        [ContextMenu("Revert to base")]
        public void Revert()
        {
            if (layers != null) foreach (var l in layers) l.Clear();
            time = previous = 0; State = AscensionState.Base;
        }

        public void SetExternalTime(float seconds) { externalTime = Mathf.Max(0, seconds); }

        void LateUpdate()
        {
            if (action != null && action.WasPressedThisFrame() && (StartGate == null || StartGate())) Play();   // gate: gameplay (e.g. full charge bar) may refuse
            if (State == AscensionState.Base || !built) return;
            if (Suppressed) { if (!wasSuppressed) foreach (var l in layers) l.Clear(); wasSuppressed = true; return; }
            wasSuppressed = false;
            if (!Body || !Body.gameObject.activeInHierarchy) { Revert(); return; }
            float dt = Time.deltaTime;
            previous = time;
            time = Drive == AscensionDrive.External ? externalTime : time + dt * TimeScale;
            if (State == AscensionState.Transforming && previous < Profile.ExplosionAt && time >= Profile.ExplosionAt)
            {
                LegendsAscend.World.LightFlashService.Flash(gameObject.scene, transform.position + Vector3.up, new Color(1, .7f, .18f), 8, 8, .36f);
                Exploded?.Invoke();
            }
            if (State == AscensionState.Transforming && time >= Profile.Duration) { State = AscensionState.Ascended; Completed?.Invoke(); }
            UpdateAnchors();
            var frame = AscensionTimeline.Evaluate(Profile, time);
            LastFrame = frame;
            foreach (var l in layers) l.Apply(frame, previous, dt);
        }
    }
}
