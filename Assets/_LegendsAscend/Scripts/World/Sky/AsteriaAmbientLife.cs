using UnityEngine;

namespace LegendsAscend.World
{
    /// <summary>
    /// Vida ambiental de Asteria alrededor de la cámara: luciérnagas (de noche) y mariposas luminosas
    /// (de día, unas pocas de noche). Solo presentación, partículas sin colisión. 06-12-2026: las luciérnagas
    /// brillan con color HDR en el material (el color de vértice de partícula se recorta a 1) y unas pocas
    /// luces puntuales sin sombra siguen a las más cercanas a la cámara para iluminar el pasto.
    /// La cantidad sigue a AsteriaDayNight.Night01. Valores provisionales editables.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AsteriaAmbientLife : MonoBehaviour
    {
        public Material fireflyMaterial;
        public Material butterflyMaterial;

        [Header("Luciérnagas")]
        [Min(0)] public int fireflyMax = 30;            // 07-12-2026: «solo unas cuantas» (antes 220)
        [Min(0)] public float fireflyRateAtNight = 4f;
        public float fireflyArea = 44f;
        [ColorUsage(false, true)] public Color fireflyColor = new(1.5f, 1.45f, 0.42f); // 07-12-2026: punto cálido discreto; la luz real hace el resto
        [Tooltip("Luces puntuales reales que siguen a las luciérnagas más cercanas (0 = ninguna). Provisional.")]
        [Range(0, 24)] public int fireflyLights = 8;
        [Min(0.1f)] public float fireflyLightRange = 3.6f;
        [Min(0f)] public float fireflyLightIntensity = 1.8f;

        [Header("Mariposas")]
        [Min(0)] public int butterflyMax = 28;
        [Min(0)] public float butterflyRateDay = 3f;
        [Min(0)] public float butterflyRateNight = 0.8f;
        public float butterflyArea = 34f;

        [Header("Efectos existentes solo de noche")]
        [Tooltip("Sistemas de partículas ya presentes en la escena que solo deben verse de noche (p. ej. Ambiente_Luciernagas).")]
        public ParticleSystem[] nightOnly = new ParticleSystem[0];

        ParticleSystem fireflies, butterflies;
        Material fireflyRuntimeMaterial;
        Light[] lightPool;
        ParticleSystem.Particle[] fireflyParticles;
        int[] nearest;
        float[] nearestDist;
        float[] nightOnlyRates;
        Transform follow;

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            if (fireflyMaterial) { fireflies = BuildFireflies(); BuildFireflyLights(); }
            if (butterflyMaterial) butterflies = BuildButterflies();
            nightOnlyRates = new float[nightOnly.Length];
            for (int i = 0; i < nightOnly.Length; i++)
                if (nightOnly[i]) nightOnlyRates[i] = nightOnly[i].emission.rateOverTimeMultiplier;
        }

        void OnDisable()
        {
            if (fireflies) Destroy(fireflies.gameObject);
            if (fireflyRuntimeMaterial) Destroy(fireflyRuntimeMaterial);
            if (lightPool != null) foreach (var l in lightPool) if (l) Destroy(l.gameObject);
            lightPool = null;
            if (butterflies) Destroy(butterflies.gameObject);
        }

        void LateUpdate()
        {
            if (!follow) { var cam = Camera.main; if (cam) follow = cam.transform; else return; }
            float night = AsteriaDayNight.Night01;
            float nightGate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.9f, night));
            for (int i = 0; nightOnlyRates != null && i < nightOnly.Length; i++)
            {
                if (!nightOnly[i]) continue;
                var em = nightOnly[i].emission; em.rateOverTimeMultiplier = nightOnlyRates[i] * nightGate;
            }
            var p = follow.position;
            var ground = Terrain.activeTerrain;
            float y = ground ? ground.SampleHeight(p) + ground.transform.position.y : p.y - 1.5f;
            if (fireflies)
            {
                fireflies.transform.position = new Vector3(p.x, y + 1.3f, p.z);
                var e = fireflies.emission; e.rateOverTimeMultiplier = fireflyRateAtNight * nightGate;
                UpdateFireflyLights(p, nightGate);
            }
            if (butterflies)
            {
                butterflies.transform.position = new Vector3(p.x, y + 2.2f, p.z);
                var e = butterflies.emission; e.rateOverTimeMultiplier = Mathf.Lerp(butterflyRateDay, butterflyRateNight, night);
            }
        }

        ParticleSystem Create(string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        ParticleSystem BuildFireflies()
        {
            // Instancia propia: el brillo HDR va en _BaseColor (el asset compartido no se modifica).
            fireflyRuntimeMaterial = new Material(fireflyMaterial) { name = fireflyMaterial.name + " (HDR)" };
            if (fireflyRuntimeMaterial.HasProperty("_BaseColor")) fireflyRuntimeMaterial.SetColor("_BaseColor", fireflyColor);
            var ps = Create("Luciernagas", fireflyRuntimeMaterial);
            var main = ps.main;
            main.maxParticles = fireflyMax;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.15f);
            main.startColor = Color.white;
            main.gravityModifier = -0.01f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(fireflyArea, 2.2f, fireflyArea);
            var em = ps.emission; em.rateOverTime = 0f;
            var noise = ps.noise;
            noise.enabled = true; noise.strength = 0.55f; noise.frequency = 0.28f; noise.scrollSpeed = 0.18f; noise.octaveCount = 2;
            // Parpadeo: encendido-apagado lento, cada luciérnaga a su ritmo (vida aleatoria).
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.15f, 0.32f),
                        new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0.25f, 0.72f), new GradientAlphaKey(1f, 0.86f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ps.Play();
            return ps;
        }

        void BuildFireflyLights()
        {
            int n = Mathf.Clamp(fireflyLights, 0, 24);
            lightPool = new Light[n];
            nearest = new int[n];
            nearestDist = new float[n];
            fireflyParticles = new ParticleSystem.Particle[Mathf.Max(1, fireflyMax)];
            float peak = Mathf.Max(fireflyColor.r, Mathf.Max(fireflyColor.g, fireflyColor.b));
            var tint = peak > 0f ? new Color(fireflyColor.r / peak, fireflyColor.g / peak, fireflyColor.b / peak) : Color.yellow;
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("Luz_Luciernaga_" + i);
                go.transform.SetParent(transform, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = tint;
                l.range = fireflyLightRange;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForcePixel;
                l.enabled = false;
                lightPool[i] = l;
            }
        }

        // Las N luciérnagas visibles más cercanas a la cámara llevan una luz que sigue su parpadeo.
        void UpdateFireflyLights(Vector3 cam, float nightGate)
        {
            if (lightPool == null || lightPool.Length == 0) return;
            int count = nightGate > 0.01f ? fireflies.GetParticles(fireflyParticles) : 0;
            int n = lightPool.Length, used = 0;
            for (int i = 0; i < count; i++)
            {
                float d = (fireflyParticles[i].position - cam).sqrMagnitude;
                if (used < n) { nearest[used] = i; nearestDist[used] = d; used++; continue; }
                int worst = 0;
                for (int k = 1; k < n; k++) if (nearestDist[k] > nearestDist[worst]) worst = k;
                if (d < nearestDist[worst]) { nearest[worst] = i; nearestDist[worst] = d; }
            }
            for (int k = 0; k < n; k++)
            {
                var l = lightPool[k];
                if (k >= used) { if (l.enabled) l.enabled = false; continue; }
                var part = fireflyParticles[nearest[k]];
                float blink = part.GetCurrentColor(fireflies).a / 255f;
                l.transform.position = part.position;
                l.intensity = fireflyLightIntensity * blink * nightGate;
                l.enabled = l.intensity > 0.02f;
            }
        }

        ParticleSystem BuildButterflies()
        {
            var ps = Create("Mariposas", butterflyMaterial);
            var main = ps.main;
            main.maxParticles = butterflyMax;
            main.startLifetime = new ParticleSystem.MinMaxCurve(12f, 20f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.75f);
            var colors = new Gradient();
            colors.SetKeys(new[] { new GradientColorKey(new Color(0.45f, 0.95f, 1f), 0f), new GradientColorKey(new Color(1f, 0.62f, 0.9f), 0.4f),
                                   new GradientColorKey(new Color(1f, 0.86f, 0.35f), 0.75f), new GradientColorKey(new Color(0.7f, 0.75f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colors) { mode = ParticleSystemGradientMode.RandomColor };
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(butterflyArea, 2.4f, butterflyArea);
            var em = ps.emission; em.rateOverTime = butterflyRateDay;
            var noise = ps.noise;
            noise.enabled = true; noise.strength = 1.1f; noise.frequency = 0.22f; noise.scrollSpeed = 0.35f; noise.octaveCount = 2;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(1f, 0.9f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            // Aleteo: 2 fotogramas (abiertas/cerradas) a ~9 aleteos por segundo.
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true; sheet.numTilesX = 2; sheet.numTilesY = 1;
            sheet.timeMode = ParticleSystemAnimationTimeMode.FPS; sheet.fps = 18f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.alignment = ParticleSystemRenderSpace.Velocity;
            ps.Play();
            return ps;
        }
    }
}
