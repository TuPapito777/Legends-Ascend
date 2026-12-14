using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Hielo
{
    /// <summary>
    /// Sky, ambient light and fog of the ice biome, kept as data so that a scene shared with other worlds can apply them when
    /// the player travels here (the builder never writes them into an open scene).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HieloAmbiente : MonoBehaviour
    {
        public Material skybox;
        public Light sun;
        public Color ambientSky = new Color(0.30f, 0.52f, 0.70f);
        public Color ambientEquator = new Color(0.34f, 0.42f, 0.68f);
        public Color ambientGround = new Color(0.24f, 0.28f, 0.46f);
        public Color fogColor = new Color(0.08f, 0.18f, 0.44f);
        public float fogDensity = 0.00085f;

        public void Apply()
        {
            RenderSettings.skybox = skybox;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
        }
    }
}
