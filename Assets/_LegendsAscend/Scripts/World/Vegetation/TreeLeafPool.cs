using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.World.Vegetation
{
    internal sealed class TreeLeafPool : IDisposable
    {
        private static readonly int Wind = Shader.PropertyToID("_LA_WindParams");
        private static readonly int Direction = Shader.PropertyToID("_LA_WindDir");
        private readonly System.Random random = new System.Random();
        private readonly ParticleSystem system;
        private readonly Material material;
        private readonly Texture2D texture;
        private readonly int capacity;

        public TreeLeafPool(Transform parent, int limit, Material template)
        {
            capacity = Mathf.Clamp(limit, 16, 512);
            var shader = template ? template.shader : Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader || !shader.isSupported)
            {
                Debug.LogWarning("Hojas de Asteria: asigna un material URP de partículas transparente.", parent);
                return;
            }

            var child = new GameObject("Hojas de Asteria");
            child.transform.SetParent(parent, false);
            system = child.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = capacity;
            main.startSpeed = 0f;
            main.startSize3D = true;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var drift = system.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            var color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .72f), new GradientAlphaKey(0, 1) });
            color.color = fade;

            texture = MakeLeaf();
            material = template ? new Material(template) : new Material(shader);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Surface", 1);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0);
            material.renderQueue = (int)RenderQueue.Transparent;
            var renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            system.Play(false);
        }

        private static Texture2D MakeLeaf()
        {
            const int size = 32;
            var result = new Texture2D(size, size, TextureFormat.RGBA32, true) {
                name = "Hoja procedural", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + .5f) / size;
                float width = .74f * Mathf.Sin(Mathf.PI * v);
                for (int x = 0; x < size; x++)
                {
                    float u = (x + .5f) / size * 2f - 1f - .12f * Mathf.Sin(2f * Mathf.PI * v);
                    float alpha = Mathf.Clamp01((width - Mathf.Abs(u)) * size * .5f);
                    float shade = Mathf.Abs(u) < .045f ? .80f : 1f;
                    pixels[y * size + x] = new Color(shade, shade, shade, alpha);
                }
            }
            result.SetPixels32(pixels);
            result.Apply(true, true);
            return result;
        }

        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        public void Emit(Bounds crown, Color tint, bool conifer, Vector3 direction)
        {
            if (!system) return;
            int count = Mathf.Min(random.Next(12, 23), capacity - system.particleCount);
            for (int i = 0; i < count; i++)
            {
                                // Capa exterior y mitad baja de la copa: si nacen dentro, el follaje las tapa hasta que salen por debajo.
                float h = Range(-.55f, .25f);
                float r = Range(.62f, .95f) * (conifer ? (.65f - .40f * h) : 1f);
                float angle = Range(0f, Mathf.PI * 2);
                var offset = new Vector3(r * Mathf.Cos(angle), h, r * Mathf.Sin(angle));
                float size = conifer ? Range(.16f, .24f) : Range(.22f, .36f);   // legibles a distancia de cámara (provisional)
                system.Emit(new ParticleSystem.EmitParams {
                    position = crown.center + Vector3.Scale(offset, crown.extents),
                    velocity = direction * Range(.05f, .24f) + new Vector3(Range(-.2f, .2f), Range(-1.2f, -.7f), Range(-.2f, .2f)),
                    startLifetime = Range(4f, 7f),
                    startSize3D = new Vector3(size * (conifer ? .20f : .72f), size, size),
                    rotation = Range(0f, 360f),
                    startColor = tint
                }, 1);
            }
        }

        public void UpdateWind()
        {
            if (!system || system.particleCount == 0) return;
            Vector4 wind = Shader.GetGlobalVector(Wind);
            Vector4 dir = Shader.GetGlobalVector(Direction);
            bool published = wind.w > .5f;
            float speed = .72f * (published ? wind.x : 1f);
            var drift = system.velocityOverLifetime;
            drift.x = speed * (published ? dir.x : .866f);
            drift.z = speed * (published ? dir.y : .5f);
        }

        public void Dispose()
        {
            if (system) UnityEngine.Object.Destroy(system.gameObject);
            if (material) UnityEngine.Object.Destroy(material);
            if (texture) UnityEngine.Object.Destroy(texture);
        }
    }
}
