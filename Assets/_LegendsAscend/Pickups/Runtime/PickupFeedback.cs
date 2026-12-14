using LegendsAscend.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.Pickups
{
    /// <summary>
    /// Presentación de la recogida: estallido de chispas del color del objeto, destello breve y aviso en pantalla.
    /// Un solo sistema de partículas y una sola luz reutilizados (sin instanciar por recogida). Solo presentación.
    /// </summary>
    public sealed class PickupFeedback : MonoBehaviour
    {
        static PickupFeedback instance;
        ParticleSystem burst;
        Light flash;
        Text toast;
        CanvasRenderer toastRenderer;
        float toastAt = -10f, flashAt = -10f;
        const float ToastSeconds = 2.4f, FlashSeconds = 0.35f;

        public static void Play(Vector3 position, Color color, Material sparkMaterial, string label, bool rare)
        {
            if (!instance) instance = Create();
            if (sparkMaterial) instance.burst.GetComponent<ParticleSystemRenderer>().sharedMaterial = sparkMaterial;
            instance.DoPlay(position, color, label, rare);
        }

        static PickupFeedback Create()
        {
            var go = new GameObject("PickupFeedback");
            var f = go.AddComponent<PickupFeedback>();
            f.BuildParticles();
            var l = new GameObject("Destello").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.type = LightType.Point; l.range = 6f; l.intensity = 0f; l.shadows = LightShadows.None;
            f.flash = l;
            var canvas = UiKit.Canvas("PickupToast", 40);
            canvas.transform.SetParent(go.transform, false);
            f.toast = UiKit.Text(canvas.transform, "Aviso", "", 30, Color.white, TextAnchor.MiddleCenter,
                                 new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(-500, -30), new Vector2(500, 30), FontStyle.Bold); // bajo el aviso de forja y el de amenazas (0,82)
            f.toast.horizontalOverflow = HorizontalWrapMode.Overflow;
            var shadow = f.toast.gameObject.AddComponent<Outline>(); shadow.effectColor = new Color(0, 0, 0, 0.85f); shadow.effectDistance = new Vector2(2, -2);
            f.toastRenderer = f.toast.canvasRenderer;
            f.toastRenderer.SetAlpha(0f);
            return f;
        }

        void BuildParticles()
        {
            var go = new GameObject("Chispas");
            go.transform.SetParent(transform, false);
            burst = go.AddComponent<ParticleSystem>();
            burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = burst.main;
            main.playOnAwake = false; main.loop = false; main.duration = 0.5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.gravityModifier = 0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            var em = burst.emission; em.enabled = true; em.rateOverTime = 0f;
            var shape = burst.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.25f;
            var col = burst.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = burst.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
            var r = go.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader)
            {
                var mat = new Material(shader);
                mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 2f); // transparente aditivo
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
                r.sharedMaterial = mat;
            }
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void DoPlay(Vector3 position, Color color, string label, bool rare)
        {
            burst.transform.position = position;
            var main = burst.main; main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.6f));
            burst.Emit(rare ? 70 : 32);
            flash.transform.position = position; flash.color = color; flashAt = Time.time;
            flash.range = rare ? 9f : 5f;
            toast.text = label; toast.color = Color.Lerp(color, Color.white, 0.35f);
            toast.fontSize = rare ? 36 : 28;
            toastAt = Time.time;
        }

        void Update()
        {
            float f = (Time.time - flashAt) / FlashSeconds;
            flash.intensity = f < 1f ? Mathf.Lerp(6f, 0f, f) : 0f;
            flash.enabled = f < 1f;
            float t = Time.time - toastAt;
            float a = t < 0.15f ? t / 0.15f : t > ToastSeconds - 0.5f ? Mathf.Clamp01((ToastSeconds - t) / 0.5f) : 1f;
            toastRenderer.SetAlpha(t < ToastSeconds ? a : 0f);
        }

        void OnDestroy() { if (instance == this) instance = null; }
    }
}
