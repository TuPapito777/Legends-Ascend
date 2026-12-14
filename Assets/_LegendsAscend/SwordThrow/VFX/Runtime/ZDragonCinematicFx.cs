using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.SwordThrow.Vfx
{
    // Presentation only, driven by SwordThrowAbility's dragon events: a wide energy wake that bends the air (Z Energy
    // Trail with _BLADE_WIND), two helical wisps around the body, motes left along the path, a violet light that makes
    // the dragon stand out, a refraction shell over the dragon (Z Dragon Haze, extra material slot only while
    // flying) and a light Easy Impact Frames pulse when the player turns into the dragon. Moves nothing but its own
    // objects; the dragon's materials are restored on arrival/abort.
    [DefaultExecutionOrder(11600), DisallowMultipleComponent]
    public sealed class ZDragonCinematicFx : MonoBehaviour
    {
        public SwordThrowAbility Ability;
        public LegendsAscend.Vfx.ImpactFrameService ImpactFrames;
        [Tooltip("LegendsAscend/Z Energy Trail material with _BLADE_WIND (refracts the air behind the dragon).")]
        public Material TrailMaterial;
        [Tooltip("LegendsAscend/Z Dragon Haze material.")]
        public Material HazeMaterial;
        [Tooltip("Additive particle material (LegendsAscend/Z Energy Additive).")]
        public Material MoteMaterial;
        [ColorUsage(true, true)] public Color Energy = new Color(2.2f, .2f, 6f, 1), Core = new Color(4.2f, 2.6f, 7f, 1);
        public Color Dark = new Color(.03f, .004f, .07f, .85f);
        [Header("Wake (provisional)")]
        [Tooltip("Bone the wake leaves from; empty = Dragon_Flow_09 or the dragon root.")]
        public Transform WakeAnchor;
        [Min(.05f)] public float WakeWidth = .95f;
        [Min(.05f)] public float WakeTime = .32f;
        [Min(0f)] public float WakeIntensity = 1.15f;
        [Range(0, 4)] public int WispCount = 2;
        [Min(.01f)] public float WispWidth = .14f;
        [Min(.05f)] public float WispTime = .45f;
        [Min(0f)] public float WispRadius = .6f;
        [Min(0f)] public float WispSpin = 6f;
        [Min(0f)] public float MotesPerMetre = 5f;
        [Header("Glow and distortion")]
        [Min(0f)] public float LightIntensity = 4.5f;
        [Min(.1f)] public float LightRange = 7f;
        [Range(0f, 1f)] public float HazeStrength = 1f;
        [Min(.01f)] public float HazeFadeIn = .15f;
        [Tooltip("Easy Impact Frames pulse when the player becomes the dragon (0 = off).")]
        [Range(0f, 1f)] public float TransformFrameIntensity = .3f;

        TrailRenderer wake; TrailRenderer[] wisps; ParticleSystem motes; Light glow;
        Material wakeMat, wispMat, moteMat, hazeMat;
        Renderer[] dragonRenderers; Material[][] plain, hazed;
        Transform anchor, root; bool flying; float clock, fadeOut = -1f;
        static readonly int EnergyId = Shader.PropertyToID("_Energy"), CoreId = Shader.PropertyToID("_Core"), DarkId = Shader.PropertyToID("_Dark"),
            IntensityId = Shader.PropertyToID("_Intensity"), HazeId = Shader.PropertyToID("_HazeStrength");
        public bool Flying => flying;
        public bool HazeAttached { get; private set; }

        void Awake()
        {
            if (!Ability || !TrailMaterial) { Debug.LogError("ZDragonCinematicFx: missing references", this); enabled = false; return; }
            // Outside the player hierarchy: SwordThrowAbility hides every renderer under the player while it is the dragon.
            root = new GameObject("Z dragon cinematic FX (reused)").transform;
            wakeMat = Instance(TrailMaterial, "Z dragon wake", WakeIntensity);
            wakeMat.EnableKeyword("_BLADE_WIND"); wakeMat.SetFloat("_BladeWind", 1f);
            wispMat = Instance(TrailMaterial, "Z dragon wisp", WakeIntensity * 1.4f);
            wispMat.DisableKeyword("_BLADE_WIND");
            wake = MakeTrail(root, "Z dragon wake", wakeMat, WakeWidth, WakeTime);
            wisps = new TrailRenderer[WispCount];
            for (int i = 0; i < WispCount; i++) wisps[i] = MakeTrail(root, "Z dragon wisp " + i, wispMat, WispWidth, WispTime);
            if (HazeMaterial) hazeMat = new Material(HazeMaterial) { name = HazeMaterial.name + " (runtime)" };
            if (MoteMaterial) motes = MakeMotes(root);
            glow = new GameObject("Z dragon glow").AddComponent<Light>(); glow.transform.SetParent(root, false);
            glow.type = LightType.Point; glow.shadows = LightShadows.None; glow.color = new Color(.55f, .16f, 1f); glow.range = LightRange; glow.enabled = false;
        }

        Material Instance(Material src, string label, float intensity)
        {
            var m = new Material(src) { name = label + " (runtime)" };
            m.SetColor(EnergyId, Energy); m.SetColor(CoreId, Core); m.SetColor(DarkId, Dark); m.SetFloat(IntensityId, intensity);
            return m;
        }

        static TrailRenderer MakeTrail(Transform parent, string label, Material mat, float width, float time)
        {
            var go = new GameObject(label); go.transform.SetParent(parent, false);
            var t = go.AddComponent<TrailRenderer>();
            t.sharedMaterial = mat; t.time = time; t.widthMultiplier = width; t.minVertexDistance = .06f;
            t.widthCurve = new AnimationCurve(new Keyframe(0, .55f), new Keyframe(.12f, 1f), new Keyframe(1, 0));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(.95f, 0), new GradientAlphaKey(.55f, .45f), new GradientAlphaKey(0, 1) });
            t.colorGradient = g; t.numCapVertices = 4; t.numCornerVertices = 3; t.alignment = LineAlignment.View;
            t.shadowCastingMode = ShadowCastingMode.Off; t.receiveShadows = false; t.emitting = false;
            return t;
        }

        ParticleSystem MakeMotes(Transform parent)
        {
            var ps = new GameObject("Z dragon motes").AddComponent<ParticleSystem>(); ps.transform.SetParent(parent, false);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .7f); main.startSpeed = new ParticleSystem.MinMaxCurve(.2f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(.05f, .16f); main.maxParticles = 160; main.startColor = new Color(1f, .75f, 1f, 1f);
            var em = ps.emission; em.rateOverTime = 0f; em.rateOverDistance = MotesPerMetre;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .45f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.6f, .3f, 1f), 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .1f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, .2f));
            var noise = ps.noise; noise.enabled = true; noise.strength = .6f; noise.frequency = 1.4f; noise.scrollSpeed = 1f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            moteMat = Instance(MoteMaterial, "Z dragon motes", 1.6f); r.sharedMaterial = moteMat;
            r.renderMode = ParticleSystemRenderMode.Billboard; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        void OnEnable()
        {
            if (!Ability) return;
            Ability.DragonDashStarted += OnStart; Ability.DragonDashEnded += OnEnd; Ability.Aborted += OnAbort;
        }

        void OnDisable()
        {
            if (Ability) { Ability.DragonDashStarted -= OnStart; Ability.DragonDashEnded -= OnEnd; Ability.Aborted -= OnAbort; }
            Stop(true);
        }

        void ResolveDragon()
        {
            var dragon = Ability.Dragon ? Ability.Dragon.transform : null;
            if (!dragon) return;
            if (!anchor)
            {
                anchor = WakeAnchor;
                if (!anchor) foreach (var t in dragon.GetComponentsInChildren<Transform>(true)) if (t.name == "Dragon_Flow_09") { anchor = t; break; }
                if (!anchor) anchor = dragon;
            }
            if (dragonRenderers != null || !hazeMat) return;
            // after DragonDashVisual swapped in its energy materials (first activation): build both slot sets once
            dragonRenderers = dragon.GetComponentsInChildren<Renderer>(true);
            plain = new Material[dragonRenderers.Length][]; hazed = new Material[dragonRenderers.Length][];
            for (int i = 0; i < dragonRenderers.Length; i++)
            {
                plain[i] = dragonRenderers[i].sharedMaterials;
                hazed[i] = new Material[plain[i].Length + 1];
                plain[i].CopyTo(hazed[i], 0); hazed[i][plain[i].Length] = hazeMat;
            }
        }

        void SetHaze(bool on)
        {
            if (dragonRenderers == null || on == HazeAttached) return;
            for (int i = 0; i < dragonRenderers.Length; i++) if (dragonRenderers[i]) dragonRenderers[i].sharedMaterials = on ? hazed[i] : plain[i];
            HazeAttached = on;
        }

        void OnStart(Vector3 start, Vector3 dir)
        {
            ResolveDragon();
            if (!anchor) return;
            flying = true; clock = 0f; fadeOut = -1f;
            Vector3 p = anchor.position;
            wake.transform.position = p; wake.Clear(); wake.emitting = true;
            for (int i = 0; i < wisps.Length; i++) { wisps[i].transform.position = p; wisps[i].Clear(); wisps[i].emitting = true; }
            if (motes) { motes.transform.position = p; motes.Clear(); motes.Play(); }
            glow.enabled = true; glow.intensity = 0f;
            if (hazeMat) { hazeMat.SetFloat(HazeId, 0f); SetHaze(true); }
            if (ImpactFrames && TransformFrameIntensity > 0f) ImpactFrames.Play(start + Vector3.up, .05f, TransformFrameIntensity);
        }

        void OnEnd(Vector3 at, float metres) => Stop(false);
        void OnAbort() => Stop(true);

        void Stop(bool hard)
        {
            flying = false; SetHaze(false);
            if (wake) { wake.emitting = false; if (hard) wake.Clear(); }
            if (wisps != null) foreach (var w in wisps) if (w) { w.emitting = false; if (hard) w.Clear(); }
            if (motes) motes.Stop(false, hard ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
            fadeOut = hard ? -1f : .25f;
            if (hard && glow) { glow.intensity = 0f; glow.enabled = false; }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (fadeOut > 0f)
            {   // the light dies with the wake after the arrival
                fadeOut -= dt; glow.intensity = LightIntensity * Mathf.Max(0f, fadeOut / .25f);
                if (fadeOut <= 0f) { glow.enabled = false; fadeOut = -1f; }
            }
            if (!flying || !anchor) return;
            if (!Ability.Dragon || !Ability.Dragon.gameObject.activeInHierarchy) { Stop(false); return; }
            clock += dt;
            Vector3 p = anchor.position;
            Vector3 travel = Ability.Dragon.TravelDirection.sqrMagnitude > .5f ? Ability.Dragon.TravelDirection : Ability.transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, travel).normalized;
            wake.transform.position = p;
            for (int i = 0; i < wisps.Length; i++)
            {
                float a = clock * WispSpin + i * Mathf.PI * 2f / Mathf.Max(1, wisps.Length);
                wisps[i].transform.position = p + (side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * WispRadius;
            }
            if (motes) motes.transform.position = p;
            float inK = Mathf.Clamp01(clock / HazeFadeIn);
            glow.transform.position = Ability.Dragon.transform.position;
            glow.range = LightRange; glow.intensity = LightIntensity * inK * (.85f + .15f * Mathf.Sin(clock * 9f));
            if (hazeMat) hazeMat.SetFloat(HazeId, HazeStrength * inK);
        }

        void OnDestroy()
        {
            SetHaze(false);
            foreach (var m in new[] { wakeMat, wispMat, moteMat, hazeMat }) if (m) Destroy(m);
            if (root) Destroy(root.gameObject);
        }
    }
}
