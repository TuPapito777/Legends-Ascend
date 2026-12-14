using UnityEngine;

namespace LegendsAscend.World
{
    /// <summary>
    /// One place to tune the anime look of every material using "LegendsAscend/Environment Anime Lit" (presentation
    /// only). Writes global shader values on enable and whenever a value changes in the Inspector, also in Edit Mode.
    /// All values are provisional and adjustable per hardware/art review.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class AsteriaAnimeStyle : MonoBehaviour
    {
        [Tooltip("0 = luz física continua, 1 = totalmente por bandas (anime).")]
        [Range(0f, 1f)] public float Band = 0.35f;
        [Tooltip("Dónde empieza la banda iluminada (N·L × sombra).")]
        [Range(0f, 1f)] public float Threshold = 0.35f;
        [Tooltip("Suavidad del borde de la banda.")]
        [Range(0.005f, 0.5f)] public float Softness = 0.12f;
        [Tooltip("Tinte del ambiente donde no llega el sol (frío, oscurece sin crear luz).")]
        public Color ShadowTint = new Color(0.70f, 0.73f, 0.82f, 1f);
        [Tooltip("Rim sutil en el lado iluminado.")]
        [Range(0f, 0.3f)] public float Rim = 0.03f;
        [Range(1f, 10f)] public float RimPower = 5f;
        [Tooltip("Escala del brillo especular directo.")]
        [Range(0f, 2f)] public float Specular = 1f;

        static readonly int BandId = Shader.PropertyToID("_AnimeBand"), ThresholdId = Shader.PropertyToID("_AnimeThreshold"),
            SoftId = Shader.PropertyToID("_AnimeSoftness"), TintId = Shader.PropertyToID("_AnimeShadowTint"),
            RimId = Shader.PropertyToID("_AnimeRim"), RimPowId = Shader.PropertyToID("_AnimeRimPower"), SpecId = Shader.PropertyToID("_AnimeSpecular");

        void OnEnable()
        {
            Apply();
            // the scene has no baked lighting data: rebuild the ambient probe / default reflection from the current sky
            DynamicGI.UpdateEnvironment();
        }
        void OnValidate() => Apply();

        public void Apply()
        {
            Shader.SetGlobalFloat(BandId, Band);
            Shader.SetGlobalFloat(ThresholdId, Threshold);
            Shader.SetGlobalFloat(SoftId, Softness);
            Shader.SetGlobalVector(TintId, ShadowTint.linear);
            Shader.SetGlobalFloat(RimId, Rim);
            Shader.SetGlobalFloat(RimPowId, RimPower);
            Shader.SetGlobalFloat(SpecId, Specular);
        }

        void OnDisable()
        {   // neutral: the shader falls back to near-Lit behaviour
            Shader.SetGlobalFloat(BandId, 0f); Shader.SetGlobalVector(TintId, Vector4.one); Shader.SetGlobalFloat(RimId, 0f); Shader.SetGlobalFloat(SpecId, 1f);
        }
    }
}
