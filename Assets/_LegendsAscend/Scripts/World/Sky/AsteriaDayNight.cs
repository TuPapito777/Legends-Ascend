using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.World
{
    /// <summary>
    /// Ciclo completo de día y noche de Asteria (decisión del usuario 05-12-2026: "Sí, ciclo completo",
    /// luna llena todas las noches, noche bien iluminada pero que se sienta noche).
    /// Solo presentación: mueve la luz direccional (sol de día, luna de noche), la luz ambiental, la niebla
    /// y publica globales para el cielo (_LA_SkyState, _LA_MoonDir). No afecta a física ni a reglas de juego.
    /// En el Editor solo actúa con previewInEditor; en Play siempre. Valores provisionales editables.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class AsteriaDayNight : MonoBehaviour
    {
        static readonly int SkyStateId = Shader.PropertyToID("_LA_SkyState");
        static readonly int MoonDirId = Shader.PropertyToID("_LA_MoonDir");

        /// <summary>0 = día pleno, 1 = noche cerrada. Lo leen luciérnagas, mariposas y otros efectos.</summary>
        public static float Night01 { get; private set; }
        public static float Dusk01 { get; private set; }

        [Tooltip("Luz direccional principal (el Sol de la escena). Se reutiliza como luna de noche.")]
        public Light mainLight;
        [Tooltip("Hora del día 0..1 (0 medianoche, 0,25 amanecer, 0,5 mediodía, 0,75 atardecer).")]
        [Range(0f, 1f)] public float timeOfDay = 0.38f;
        [Tooltip("Duración de un ciclo completo en minutos reales (provisional).")]
        [Min(0.5f)] public float cycleMinutes = 24f;
        public bool paused;
        [Tooltip("Ver el ciclo en el Editor fuera de Play (no guarda nada).")]
        public bool previewInEditor;

        [Header("Sol")]
        [Range(0f, 360f)] public float azimuth = 142f;
        [Range(10f, 85f)] public float maxSunElevation = 50f;
        public float sunIntensity = 1.5f;
        public Color sunNoon = new(1f, 0.94f, 0.82f);
        public Color sunLow = new(1f, 0.58f, 0.32f);

        [Header("Luna llena")]
        [Range(10f, 85f)] public float maxMoonElevation = 52f;
        public float moonIntensity = 0.62f;
        public Color moonColor = new(0.62f, 0.74f, 1f);

        [Header("Ambiente")]
        [Tooltip("Multiplicador RGB de la luz ambiental de día para la noche (azulado, legible).")]
        public Color nightAmbient = new(0.36f, 0.45f, 0.75f);
        public Color duskAmbient = new(1.05f, 0.82f, 0.72f);
        public Color nightFog = new(0.07f, 0.11f, 0.21f);
        public Color duskFog = new(0.86f, 0.63f, 0.52f);

        SphericalHarmonicsL2 dayProbe;
        Color dayFog;
        AmbientMode dayMode;
        Quaternion lightRotation;
        Color lightColor;
        float lightIntensity, lightShadow;
        bool captured;

        bool Active => Application.isPlaying || previewInEditor;

        void OnEnable()
        {
            if (!mainLight) mainLight = RenderSettings.sun;
            Capture();
        }

        void Capture()
        {
            if (captured || !mainLight) return;
            dayProbe = RenderSettings.ambientProbe;
            dayFog = RenderSettings.fogColor;
            dayMode = RenderSettings.ambientMode;
            lightRotation = mainLight.transform.rotation;
            lightColor = mainLight.color;
            lightIntensity = mainLight.intensity;
            lightShadow = mainLight.shadowStrength;
            captured = true;
        }

        void OnDisable() => Restore();

        void Restore()
        {
            Shader.SetGlobalVector(SkyStateId, Vector4.zero);
            Night01 = 0f; Dusk01 = 0f;
            if (!captured) return;
            RenderSettings.ambientMode = dayMode;
            RenderSettings.ambientProbe = dayProbe;
            RenderSettings.fogColor = dayFog;
            if (mainLight)
            {
                mainLight.transform.rotation = lightRotation;
                mainLight.color = lightColor;
                mainLight.intensity = lightIntensity;
                mainLight.shadowStrength = lightShadow;
            }
            captured = false;
        }

        void Update()
        {
            if (!Active)
            {
                if (captured && !Application.isPlaying) Restore();
                return;
            }
            Capture();
            if (!paused && Application.isPlaying) timeOfDay = Mathf.Repeat(timeOfDay + Time.deltaTime / (cycleMinutes * 60f), 1f);
            Apply(timeOfDay);
        }

        /// <summary>Fija la hora (0..1) y aplica la iluminación de inmediato.</summary>
        public void SetTime(float t) { timeOfDay = Mathf.Repeat(t, 1f); if (Active) Apply(timeOfDay); }

        void Apply(float t)
        {
            if (!mainLight) return;
            Capture();   // siempre guardar el estado original antes de tocar luz, ambiente y niebla
            float sunSin = Mathf.Sin((t - 0.25f) * Mathf.PI * 2f);          // >0 de día
            float sunElev = sunSin * maxSunElevation;
            float moonElev = -sunSin * maxMoonElevation;                    // luna llena: opuesta al sol
            Vector3 toSun = Direction(sunElev, azimuth + (t - 0.5f) * 140f);
            Vector3 toMoon = Direction(moonElev, azimuth + 180f + (t - 0.5f) * 140f);

            float sunUp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.03f, 0.16f, sunSin));
            float moonUp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.03f, 0.16f, -sunSin));
            float night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.14f, 0.07f, sunSin));
            float dusk = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.16f, 0.0f, sunSin)) *
                         (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.04f, 0.32f, sunSin)));
            Night01 = night; Dusk01 = dusk;

            bool sunMain = sunSin >= 0f;
            var to = sunMain ? toSun : toMoon;
            mainLight.transform.rotation = Quaternion.LookRotation(-to, Vector3.up);
            if (sunMain)
            {
                float low = 1f - Mathf.InverseLerp(0.05f, 0.45f, sunSin);
                mainLight.color = Color.Lerp(sunNoon, sunLow, low);
                mainLight.intensity = sunIntensity * sunUp;
            }
            else
            {
                mainLight.color = moonColor;
                mainLight.intensity = moonIntensity * moonUp;
            }
            mainLight.shadowStrength = sunMain ? 1f : 0.75f;

            // Ambiente: la sonda de día escalada por canal hacia la noche (azul) o el atardecer (cálido).
            var tint = Color.Lerp(Color.Lerp(Color.white, duskAmbient, dusk), nightAmbient, night);
            var probe = dayProbe;
            for (int c = 0; c < 3; c++)
                for (int k = 0; k < 9; k++) probe[c, k] = dayProbe[c, k] * tint[c];
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = probe;
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(dayFog, duskFog, dusk), nightFog, night);

            Shader.SetGlobalVector(SkyStateId, new Vector4(night, dusk, Application.isPlaying ? Time.time : (float)Time.realtimeSinceStartupAsDouble, 1f));
            Shader.SetGlobalVector(MoonDirId, toMoon);
        }

        static Vector3 Direction(float elevationDeg, float azimuthDeg)
        {
            float e = elevationDeg * Mathf.Deg2Rad, a = azimuthDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(e) * Mathf.Sin(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(a));
        }
    }
}
