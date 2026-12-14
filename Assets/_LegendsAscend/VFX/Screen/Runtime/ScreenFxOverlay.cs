using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Vfx.Screen
{
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class ScreenFxOverlay : MonoBehaviour
    {
        public Material Template;
        public ScreenFxProfile Profile;
        public Camera TargetCamera { get; private set; }
        private Mesh mesh;
        private GameObject surface;
        private MeshRenderer draw;
        private MeshRenderer impactDraw;
        private Material material;
        private Material impactMaterial;
        private MaterialPropertyBlock properties;
        private Color washColor;
        private float washUntil, washDuration, washAlpha;
        public void PlayColorWash(Color color, float alpha = .16f, float duration = .095f)
        {
            if (!isActiveAndEnabled) return;
            washColor = color; washAlpha = Mathf.Clamp(alpha, 0, .2f);
            washDuration = Mathf.Clamp(duration, .01f, .12f); washUntil = Time.unscaledTime + washDuration;
        }
        private bool visible;
        private bool impactVisible;
        private static readonly int Center = Shader.PropertyToID("_Center");
        private static readonly int Channels = Shader.PropertyToID("_Channels");
        private static readonly int Detail = Shader.PropertyToID("_Detail");
        private static readonly int Config = Shader.PropertyToID("_Config");
        private static readonly int Violet = Shader.PropertyToID("_Violet");
        private static readonly int FlashColor = Shader.PropertyToID("_FlashColor");
        private static readonly int Black = Shader.PropertyToID("_Black");
        private static readonly int Red = Shader.PropertyToID("_Red");

        private void Awake()
        {
            TargetCamera = GetComponent<Camera>();
            properties = new MaterialPropertyBlock();
            if (!Template || !Profile) { enabled = false; return; }
            material = new Material(Template) { hideFlags = HideFlags.DontSave };
            material.SetInt("_SrcBlend", (int)BlendMode.One);
            material.SetFloat("_ImpactPass", 0);
            impactMaterial = new Material(material) { hideFlags = HideFlags.DontSave, renderQueue = material.renderQueue + 1 };
            impactMaterial.SetInt("_SrcBlend", (int)BlendMode.OneMinusDstColor);
            impactMaterial.SetFloat("_ImpactPass", 1);
            mesh = new Mesh { name = "Screen FX quad", hideFlags = HideFlags.DontSave };
            mesh.vertices = new[] { new Vector3(-1,-1,0), new Vector3(-1,1,0), new Vector3(1,1,0), new Vector3(1,-1,0) };
            mesh.triangles = new[] { 0,1,2,0,2,3 };
            // Vertex shader writes clip space. Bounds only ensure CPU frustum culling keeps this camera child.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000);
            surface = new GameObject("Screen FX runtime surface", typeof(MeshFilter), typeof(MeshRenderer));
            surface.hideFlags = HideFlags.DontSave;
            surface.layer = gameObject.layer;
            surface.transform.SetParent(transform, false);
            surface.GetComponent<MeshFilter>().sharedMesh = mesh;
            draw = surface.GetComponent<MeshRenderer>();
            draw.sharedMaterial = material;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            draw.lightProbeUsage = LightProbeUsage.Off;
            draw.reflectionProbeUsage = ReflectionProbeUsage.Off;
            draw.allowOcclusionWhenDynamic = false;
            draw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            var impactSurface = new GameObject("Impact frame", typeof(MeshFilter), typeof(MeshRenderer));
            impactSurface.hideFlags = HideFlags.DontSave;
            impactSurface.layer = surface.layer;
            impactSurface.transform.SetParent(surface.transform, false);
            impactSurface.GetComponent<MeshFilter>().sharedMesh = mesh;
            impactDraw = impactSurface.GetComponent<MeshRenderer>();
            impactDraw.sharedMaterial = impactMaterial;
            impactDraw.shadowCastingMode = ShadowCastingMode.Off;
            impactDraw.receiveShadows = false;
            impactDraw.lightProbeUsage = LightProbeUsage.Off;
            impactDraw.reflectionProbeUsage = ReflectionProbeUsage.Off;
            impactDraw.allowOcclusionWhenDynamic = false;
            impactDraw.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            Clear();
        }
        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }
        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            washUntil = 0;
            Clear();
        }
        private void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (draw)
            {
                float wash = Mathf.Clamp01((washUntil-Time.unscaledTime)/Mathf.Max(.01f,washDuration))*washAlpha;
                material.SetColor("_Wash", new Color(Mathf.Clamp01(washColor.r),Mathf.Clamp01(washColor.g),Mathf.Clamp01(washColor.b),wash));
                draw.enabled = (visible || wash > 0) && camera == TargetCamera;
            }
            if (impactDraw) impactDraw.enabled = impactVisible && camera == TargetCamera;
        }
        private void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (draw) draw.enabled = false;
            if (impactDraw) impactDraw.enabled = false;
        }

        public void Clear()
        {
            visible = false; impactVisible = false;
            // Invocation resets must clear old channels without cancelling Cine's timed wash.
            if (draw) draw.SetPropertyBlock(null);
            if (impactDraw) impactDraw.SetPropertyBlock(null);
            if (draw) draw.enabled = false;
            if (impactDraw) impactDraw.enabled = false;
        }

        public void Present(Vector2 center, float lines, float flash, float vignette, float rays, float impact)
        {
            if (!isActiveAndEnabled || !draw || !Profile) { Clear(); return; }
            var p = Profile;
            lines = p.Lines ? Mathf.Max(0, lines) * p.LineIntensity : 0;
            flash = p.Flash ? Mathf.Max(0, flash) * p.FlashIntensity : 0;
            vignette = p.Vignette ? Mathf.Clamp01(vignette) * p.VignetteIntensity : 0;
            rays = p.Rays ? Mathf.Max(0, rays) * p.RayIntensity : 0;
            impact = p.Impact ? Mathf.Clamp01(impact) * p.ImpactIntensity : 0;
            visible = lines + flash + vignette + rays > 0.0001f;
            impactVisible = impact > 0.0001f;
            if (!visible && !impactVisible) { Clear(); return; }
            properties.SetVector(Center, new Vector4(center.x, center.y, (float)TargetCamera.pixelWidth / Mathf.Max(1, TargetCamera.pixelHeight), Time.time));
            properties.SetVector(Channels, new Vector4(lines, flash, vignette, rays));
            properties.SetVector(Detail, new Vector4(impact, p.Grain ? p.GrainIntensity : 0, p.Aberration ? p.AberrationAmount : 0, p.Quality == ScreenFxQuality.High ? 1 : 0));
            properties.SetVector(Config, new Vector4(Mathf.Clamp(p.LineDensity, 8, 160), 0, 0, 0));
            properties.SetColor(Violet, p.Violet); properties.SetColor(FlashColor, p.FlashColor);
            properties.SetColor(Black, p.EdgeBlack); properties.SetColor(Red, p.AccentRed);
            draw.SetPropertyBlock(properties);
            impactDraw.SetPropertyBlock(properties);
        }
        private void OnDestroy()
        {
            if (surface) Destroy(surface);
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
            if (impactMaterial) Destroy(impactMaterial);
        }
    }
}
