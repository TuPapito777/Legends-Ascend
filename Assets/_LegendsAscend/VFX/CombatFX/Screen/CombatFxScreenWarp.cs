using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.VFX.CombatFX
{
    /// <summary>Parámetros de un pulso de distorsión de pantalla. Valores provisionales (02-12-2026).</summary>
    [System.Serializable]
    public struct CombatFxWarpSettings
    {
        [Tooltip("Duración total del pulso (s).")] [Min(0.02f)] public float Duration;
        [Tooltip("Radio final del frente de onda, en alturas de pantalla.")] [Range(0, 2)] public float RingEndRadius;
        [Tooltip("Grosor del frente de onda, en alturas de pantalla.")] [Range(0.005f, 0.4f)] public float RingThickness;
        [Tooltip("Refracción del frente de onda (desplazamiento UV máximo).")] [Range(0, 0.15f)] public float Refraction;
        [Tooltip("Desenfoque radial (zoom hacia el impacto). 0 = desactivado.")] [Range(0, 1.5f)] public float RadialBlur;
        [Tooltip("Radio del desenfoque radial, en alturas de pantalla.")] [Range(0.05f, 2)] public float RadialBlurRadius;
        [Tooltip("Fracción de la duración que dura el desenfoque radial.")] [Range(0.05f, 1)] public float RadialBlurPortion;
        [Tooltip("Aberración cromática en el frente y el desenfoque.")] [Range(0, 2)] public float Chromatic;
        [Tooltip("Color HDR del borde luminoso del frente (alfa = intensidad).")] [ColorUsage(true, true)] public Color Rim;

        public static CombatFxWarpSettings HeavyImpact => new CombatFxWarpSettings
        {
            Duration = 0.42f, RingEndRadius = 0.75f, RingThickness = 0.07f, Refraction = 0.025f,
            RadialBlur = 0.5f, RadialBlurRadius = 0.9f, RadialBlurPortion = 0.35f, Chromatic = 1f,
            Rim = new Color(0.25f, 0.9f, 2.4f, 0.35f)
        };
        public static CombatFxWarpSettings Shockwave => new CombatFxWarpSettings
        {
            Duration = 0.5f, RingEndRadius = 0.9f, RingThickness = 0.06f, Refraction = 0.05f,
            RadialBlur = 0f, RadialBlurRadius = 0.5f, RadialBlurPortion = 0.3f, Chromatic = 0.8f,
            Rim = new Color(0.25f, 0.9f, 2.4f, 0.25f)
        };
    }

    /// <summary>
    /// Dibuja la distorsión de pantalla de CombatFX con un quad hijo de la cámara (mismo patrón que ScreenFxOverlay, sin
    /// Renderer Feature ni cambios en assets globales). Hasta 4 pulsos simultáneos; sin pulsos el quad se desactiva.
    /// Requiere Opaque Texture en el URP asset (PC_RPAsset la tiene activada).
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class CombatFxScreenWarp : MonoBehaviour
    {
        const int Max = 4;
        struct Pulse { public Vector3 World; public float Start; public CombatFxWarpSettings S; }

        public Shader WarpShader;
        readonly Pulse[] pulses = new Pulse[Max];
        int count;
        Camera cam;
        Material material;
        Mesh mesh;
        GameObject surface;
        MeshRenderer draw;
        MaterialPropertyBlock block;
        readonly Vector4[] a = new Vector4[Max], b = new Vector4[Max], c = new Vector4[Max];
        static readonly int WarpA = Shader.PropertyToID("_WarpA"), WarpB = Shader.PropertyToID("_WarpB"),
            WarpC = Shader.PropertyToID("_WarpC"), WarpCount = Shader.PropertyToID("_WarpCount");

        /// <summary>Lanza un pulso en la cámara principal (crea el componente si falta).</summary>
        public static void Play(Vector3 worldPosition, CombatFxWarpSettings settings, Shader shader = null)
        {
            var main = Camera.main;
            if (!main) return;
            var warp = main.GetComponent<CombatFxScreenWarp>();
            if (!warp) warp = main.gameObject.AddComponent<CombatFxScreenWarp>();
            if (!warp.WarpShader) warp.WarpShader = shader ? shader : Shader.Find("LegendsAscend/CombatFX/ScreenWarp");
            warp.Add(worldPosition, settings);
        }

        public void Add(Vector3 worldPosition, CombatFxWarpSettings settings)
        {
            if (!Ensure()) return;
            settings.Duration = Mathf.Max(0.02f, settings.Duration);
            int slot = count < Max ? count++ : Oldest();
            pulses[slot] = new Pulse { World = worldPosition, Start = Time.time, S = settings };
            surface.SetActive(true);
        }

        int Oldest()
        {
            int o = 0;
            for (int i = 1; i < count; i++) if (pulses[i].Start < pulses[o].Start) o = i;
            return o;
        }

        bool Ensure()
        {
            if (material) return true;
            cam = GetComponent<Camera>();
            if (!WarpShader) WarpShader = Shader.Find("LegendsAscend/CombatFX/ScreenWarp");
            if (!WarpShader || !WarpShader.isSupported) { Debug.LogWarning("CombatFxScreenWarp: shader no disponible"); return false; }
            material = new Material(WarpShader) { hideFlags = HideFlags.DontSave, renderQueue = 2501 };
            mesh = new Mesh { name = "CombatFX warp quad", hideFlags = HideFlags.DontSave };
            mesh.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0), new Vector3(1, -1, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000);
            surface = new GameObject("CombatFX warp surface", typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.DontSave };
            surface.layer = gameObject.layer;
            surface.transform.SetParent(transform, false);
            surface.transform.localPosition = Vector3.forward * (cam.nearClipPlane + 0.01f);
            surface.GetComponent<MeshFilter>().sharedMesh = mesh;
            draw = surface.GetComponent<MeshRenderer>();
            draw.sharedMaterial = material;
            draw.shadowCastingMode = ShadowCastingMode.Off; draw.receiveShadows = false;
            draw.lightProbeUsage = LightProbeUsage.Off; draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
            block = new MaterialPropertyBlock();
            surface.SetActive(false);
            return true;
        }

        void LateUpdate()
        {
            if (!material || count == 0) return;
            float now = Time.time;
            int n = 0;
            for (int i = 0; i < count; i++)
            {
                var p = pulses[i];
                float t = (now - p.Start) / p.S.Duration;
                if (t >= 1f) continue;
                pulses[n] = p;
                Vector3 v = cam.WorldToViewportPoint(p.World);
                if (v.z <= 0f) { a[n] = Vector4.zero; b[n] = Vector4.zero; c[n] = Vector4.zero; n++; continue; } // detrás de la cámara: hueco inerte
                float grow = 1f - Mathf.Pow(1f - t, 3f);           // salida explosiva, frenado suave
                float fade = 1f - Mathf.SmoothStep(0f, 1f, t);
                float blurT = Mathf.Clamp01(t / Mathf.Max(0.05f, p.S.RadialBlurPortion));
                float blurW = p.S.RadialBlur * (1f - blurT) * (1f - blurT);
                a[n] = new Vector4(v.x, v.y, p.S.RingEndRadius * grow, p.S.RingThickness * (0.6f + 0.8f * grow));
                b[n] = new Vector4(p.S.Refraction * fade, blurW, p.S.Chromatic * fade, p.S.RadialBlurRadius);
                c[n] = new Vector4(p.S.Rim.r, p.S.Rim.g, p.S.Rim.b, p.S.Rim.a * fade);
                n++;
            }
            count = n;
            if (count == 0) { surface.SetActive(false); return; }
            for (int i = count; i < Max; i++) { a[i] = Vector4.zero; b[i] = Vector4.zero; c[i] = Vector4.zero; }
            block.SetVectorArray(WarpA, a); block.SetVectorArray(WarpB, b); block.SetVectorArray(WarpC, c);
            block.SetFloat(WarpCount, count);
            draw.SetPropertyBlock(block);
        }

        void OnDisable() { count = 0; if (surface) surface.SetActive(false); }

        void OnDestroy()
        {
            if (surface) Destroy(surface);
            if (material) Destroy(material);
            if (mesh) Destroy(mesh);
        }
    }
}
