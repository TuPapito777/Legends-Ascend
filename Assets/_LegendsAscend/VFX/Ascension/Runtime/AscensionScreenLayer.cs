using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Vfx.Ascension
{
    // Camera-space overlay (edge darkening, diagonal slashes, radial speed lines, flashes, beam) and the inverted
    // impact frame. Independent from ScreenFxOverlay so both systems never fight over the same channels.
    public sealed class AscensionScreenLayer : AscensionLayer
    {
        readonly Material template, backdropMat;
        Mesh backdropQuad; MeshRenderer backdrop;
        Material overlay, impact; Mesh quad; GameObject surface; MeshRenderer overlayR, impactR;
        bool visible, impactVisible;
        static readonly int Center = Shader.PropertyToID("_Center"), A = Shader.PropertyToID("_A"), B = Shader.PropertyToID("_B"),
            FlashColor = Shader.PropertyToID("_FlashColor"), SlashColor = Shader.PropertyToID("_SlashColor"), BeamColor = Shader.PropertyToID("_BeamColor");

        public AscensionScreenLayer(Material template, Material backdrop) { this.template = template; backdropMat = backdrop; }

        protected override void Build()
        {
            if (!template || !C.Camera) return;
            overlay = new Material(template) { hideFlags = HideFlags.DontSave };
            overlay.SetFloat("_SrcBlend", (float)BlendMode.One); overlay.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); overlay.SetFloat("_ImpactPass", 0);
            impact = new Material(template) { hideFlags = HideFlags.DontSave, renderQueue = template.renderQueue - 1 };
            impact.SetFloat("_SrcBlend", (float)BlendMode.OneMinusDstColor); impact.SetFloat("_DstBlend", (float)BlendMode.Zero); impact.SetFloat("_ImpactPass", 1);
            quad = new Mesh { name = "Ascension screen quad", hideFlags = HideFlags.DontSave };
            quad.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0), new Vector3(1, -1, 0) };
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 }; quad.bounds = new Bounds(Vector3.zero, Vector3.one * 100000);
            surface = new GameObject("Ascension screen overlay") { hideFlags = HideFlags.DontSave };
            surface.transform.SetParent(C.Camera.transform, false);
            overlayR = AscensionContext.Surface("Overlay", surface.transform, quad, overlay);
            impactR = AscensionContext.Surface("Impact frame", surface.transform, quad, impact);
            overlayR.gameObject.layer = impactR.gameObject.layer = C.Camera.gameObject.layer;
            if (backdropMat)
            {
                backdropQuad = new Mesh { name = "Ascension impact backdrop quad" };
                backdropQuad.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0), new Vector3(.5f, -.5f, 0) };
                backdropQuad.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
                backdropQuad.triangles = new[] { 0, 1, 2, 0, 2, 3 }; backdropQuad.RecalculateBounds();
                backdrop = AscensionContext.Surface("Impact frame backdrop", C.Root, backdropQuad, backdropMat);
            }
            RenderPipelineManager.beginCameraRendering += Begin; RenderPipelineManager.endCameraRendering += End;
        }

        void UpdateBackdrop(in AscensionFrame f, Camera cam)
        {
            if (!backdrop) return;
            bool on = f.Impact > 0.001f; backdrop.enabled = on; if (!on) return;
            var toBody = C.Chest - cam.transform.position;
            var pos = C.Chest + toBody.normalized * 0.45f * C.Height;
            float dist = Vector3.Dot(pos - cam.transform.position, cam.transform.forward);
            float height = 2.6f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var t = backdrop.transform;
            t.SetPositionAndRotation(cam.transform.position + cam.transform.forward * dist, cam.transform.rotation);
            t.localScale = new Vector3(height * cam.aspect, height, 1);
            Block.Clear(); Block.SetFloat("_Seed", Mathf.Floor(f.Time * 30)); backdrop.SetPropertyBlock(Block);
        }

        void Begin(ScriptableRenderContext ctx, Camera cam)
        {
            if (overlayR) overlayR.enabled = visible && cam == C.Camera;
            if (impactR) impactR.enabled = impactVisible && cam == C.Camera;
        }
        void End(ScriptableRenderContext ctx, Camera cam) { if (overlayR) overlayR.enabled = false; if (impactR) impactR.enabled = false; }

        public override void Apply(in AscensionFrame f, float previousTime, float dt)
        {
            if (!overlay) return;
            var p = C.Profile; var cam = C.Camera;
            var vp = cam.WorldToViewportPoint(C.Chest);
            Vector2 center = vp.z > 0 ? new Vector2(vp.x, vp.y) : new Vector2(0.5f, 0.5f);
            float vig = Mathf.Clamp01(f.Darkness) * p.ScreenVignette;
            float flash = f.Flash * p.FlashStrength;
            float slashes = f.Slashes * p.ScreenSlashes;
            visible = vig + flash + f.SpeedLines + slashes + f.Beam > 0.002f;
            impactVisible = false; // inversion pass kept available; the reference look uses the white backdrop instead
            UpdateBackdrop(f, cam);
            Block.Clear();
            Block.SetVector(Center, new Vector4(center.x, center.y, (float)cam.pixelWidth / Mathf.Max(1, cam.pixelHeight), Time.time));
            Block.SetVector(A, new Vector4(vig, flash, f.SpeedLines, slashes));
            Block.SetVector(B, new Vector4(f.Impact, impactVisible ? 1f : 0.85f, f.Beam, 0));
            var flashColor = Color.Lerp(new Color(2.0f, 1.5f, 3.0f), new Color(3f, 2.5f, 1.4f), f.Gold);
            Block.SetColor(FlashColor, flashColor);
            Block.SetColor(SlashColor, Color.Lerp(new Color(0.5f, 0.8f, 3f), p.GoldMid, f.Gold));
            Block.SetColor(BeamColor, Color.Lerp(p.ChargeBoltRed, p.GoldCore, f.Gold));
            overlayR.SetPropertyBlock(Block); impactR.SetPropertyBlock(Block);
        }

        public override void Clear() { if (backdrop) backdrop.enabled = false; visible = impactVisible = false; if (overlayR) overlayR.enabled = false; if (impactR) impactR.enabled = false; }

        public override void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Begin; RenderPipelineManager.endCameraRendering -= End;
            if (surface) Object.Destroy(surface); if (quad) Object.Destroy(quad); if (backdropQuad) Object.Destroy(backdropQuad); if (overlay) Object.Destroy(overlay); if (impact) Object.Destroy(impact);
        }
    }
}
