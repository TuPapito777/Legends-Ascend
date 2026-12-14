using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.World
{
    [DisallowMultipleComponent]
    public sealed class LavaGlowLight : MonoBehaviour
    {
        [Tooltip("Puntos sobre la lava, cerca de las paredes que deben recibir luz.")]
        [SerializeField] private Transform[] anchors;
        [SerializeField, Range(0, 8)] private int maxLights = 4;
        [SerializeField] private Color lightColor = new Color(1f, 0.36f, 0.085f);
        [SerializeField, Min(0.1f)] private float range = 5f;
        [SerializeField, Min(0f)] private float intensity = 2f;
        [SerializeField, Min(0f)] private float height = 0.7f;
        [SerializeField, Range(0f, 0.75f)] private float flickerAmount = 0.24f;
        [SerializeField, Min(0f)] private float flickerSpeed = 1.8f;

        private readonly List<Light> lights = new List<Light>(4);

        private void OnEnable()
        {
            if (anchors == null)
                return;

            int limit = Mathf.Clamp(maxLights, 0, 8);
            foreach (Transform anchor in anchors)
            {
                if (lights.Count >= limit)
                    break;
                if (anchor == null)
                    continue;

                var lightObject = new GameObject("Lava Glow");
                lightObject.transform.SetParent(anchor, false);
                lightObject.transform.position = anchor.position + Vector3.up * height;
                Light pointLight = lightObject.AddComponent<Light>();
                pointLight.type = LightType.Point;
                pointLight.color = lightColor;
                pointLight.range = range;
                pointLight.intensity = intensity;
                pointLight.shadows = LightShadows.None;
                lights.Add(pointLight);
            }
        }

        private void LateUpdate()
        {
            float time = Time.time * flickerSpeed;
            for (int i = 0; i < lights.Count; i++)
            {
                Light pointLight = lights[i];
                if (pointLight == null)
                    continue;

                float noise = Mathf.PerlinNoise(i * 3.71f + 0.47f, time);
                float flicker = (Mathf.Clamp01(noise) * 2f - 1f) * flickerAmount;
                pointLight.intensity = intensity * (1f + flicker);
            }
        }

        private void OnDisable()
        {
            foreach (Light pointLight in lights)
            {
                if (pointLight == null)
                    continue;

                pointLight.enabled = false;
                Destroy(pointLight.gameObject);
            }
            lights.Clear();
        }
    }

    // URP's _Time.y and LavaImpacts' scene-relative timestamps have different origins.
    internal static class LavaImpactClock
    {
        private static readonly int ClockOffsetId = Shader.PropertyToID("_LavaImpactClockOffset");
        private static float lastOffset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            lastOffset = float.NegativeInfinity;
            Shader.SetGlobalFloat(ClockOffsetId, 0f);
            RenderPipelineManager.beginContextRendering -= Sync;
            RenderPipelineManager.beginContextRendering += Sync;
        }

        private static void Sync(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (!Application.isPlaying)
                return;

            float offset = Time.time - Time.timeSinceLevelLoad;
            if (Mathf.Abs(offset - lastOffset) < 0.0005f)
                return;

            Shader.SetGlobalFloat(ClockOffsetId, offset);
            lastOffset = offset;
        }
    }
}
