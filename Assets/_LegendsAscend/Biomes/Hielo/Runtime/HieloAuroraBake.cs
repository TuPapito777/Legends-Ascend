using UnityEngine;

namespace LegendsAscend.Hielo
{
    /// <summary>
    /// Renders the aurora of the polar skybox into a small texture about 24 times per second and publishes it as a
    /// global; the skybox then only samples it. Presentation only.
    /// </summary>
    [ExecuteAlways]
    public sealed class HieloAuroraBake : MonoBehaviour
    {
        [SerializeField] private Material skyMaterial;
        [SerializeField] private Shader bakeShader;   // referenced so the player build includes it
        [SerializeField, Min(1f)] private float updatesPerSecond = 24f;
        [SerializeField] private Vector2Int resolution = new Vector2Int(1024, 256);

        private RenderTexture target;
        private Material bakeMaterial;
        private float nextUpdate;
        private static readonly int BakeTexture = Shader.PropertyToID("_LA_AuroraBake");
        private static readonly int BakeOn = Shader.PropertyToID("_LA_AuroraBakeOn");

        public void Configure(Material material, Shader shader) { skyMaterial = material; bakeShader = shader; }

        private void OnEnable() { Bake(); }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(BakeOn, 0f);
            if (bakeMaterial != null) { DestroyImmediate(bakeMaterial); bakeMaterial = null; }
            if (target != null)
            {
                if (RenderTexture.active == target) RenderTexture.active = null;
                if (Shader.GetGlobalTexture(BakeTexture) == target) Shader.SetGlobalTexture(BakeTexture, Texture2D.blackTexture);
                target.Release(); DestroyImmediate(target); target = null;
            }
        }

        private void Update()
        {
            float now = Application.isPlaying ? Time.unscaledTime : Time.realtimeSinceStartup;
            if (now < nextUpdate) return;
            nextUpdate = now + 1f / updatesPerSecond;
            Bake();
        }

        public void Bake()
        {
            if (skyMaterial == null || skyMaterial.shader == null || !skyMaterial.shader.isSupported) return;
            if (target == null)
            {
                target = new RenderTexture(resolution.x, resolution.y, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "Hielo_AuroraBake", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
                };
                target.Create();
            }
            if (bakeMaterial == null)
            {
                if (bakeShader == null) return;
                bakeMaterial = new Material(bakeShader) { hideFlags = HideFlags.HideAndDontSave };
            }
            bakeMaterial.CopyPropertiesFromMaterial(skyMaterial);
            Shader.SetGlobalFloat(BakeOn, 0f);          // bake must not read its own previous output
            var previous = RenderTexture.active;
            try { Graphics.Blit(null, target, bakeMaterial, 0); }
            finally { RenderTexture.active = previous; }
            Shader.SetGlobalTexture(BakeTexture, target);
            Shader.SetGlobalFloat(BakeOn, 1f);
        }
    }
}
