using UnityEngine;

namespace LegendsAscend.Story
{
    /// <summary>
    /// Provisional props and atmosphere for the story, built from primitives at runtime (no art assets):
    /// objective beacons, tomb, backpack, crystal box, tower silhouette, energy ball, night with rain.
    /// Replace each with real models when they exist (see Docs/HISTORIA_IMPLEMENTACION.md).
    /// </summary>
    public static class StoryWorld
    {
        static Shader lit;
        static Material primitiveDefault;

        /// <summary>
        /// Coloured material for placeholders. Shader.Find only returns shaders included in the build, so when URP Lit is
        /// missing it falls back to a copy of the render pipeline's default material (always present on primitives).
        /// </summary>
        public static Material Lit(Color color, float emission = 0f)
        {
            if (!lit) lit = Shader.Find("Universal Render Pipeline/Lit");
            Material m;
            if (lit) m = new Material(lit);
            else
            {
                if (!primitiveDefault)
                {
                    var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    primitiveDefault = probe.GetComponent<Renderer>().sharedMaterial;
                    Object.Destroy(probe);
                }
                m = primitiveDefault ? new Material(primitiveDefault) : new Material(Shader.Find("Sprites/Default"));
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            m.color = color;
            if (emission > 0f && m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", color * emission); }
            return m;
        }

        public static GameObject Prop(PrimitiveType type, string name, Vector3 position, Vector3 scale, Color color, float emission = 0f, Transform parent = null, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name + " (reserva)";
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            if (parent) go.transform.SetParent(parent, true);
            go.transform.position = position; go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Lit(color, emission);
            r.shadowCastingMode = emission > 0f ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        /// <summary>Tall glowing column that marks the current objective.</summary>
        public static GameObject Beacon(Vector3 position, Color color, Transform parent = null)
        {
            var b = Prop(PrimitiveType.Cylinder, "Baliza_Objetivo", position + Vector3.up * 6f, new Vector3(0.6f, 6f, 0.6f), color, 2.5f, parent);
            var light = new GameObject("Luz").AddComponent<Light>();
            light.transform.SetParent(b.transform, false);
            light.color = color; light.range = 9f; light.intensity = 3f;
            return b;
        }

        /// <summary>Silueta provisional de la torre. <paramref name="facing"/>: hacia dónde mira la entrada (por defecto +Z).</summary>
        public static GameObject TowerSilhouette(Vector3 basePosition, Transform parent = null, Vector3 facing = default)
        {
            var root = new GameObject("Torre_Silueta (reserva)");
            if (parent) root.transform.SetParent(parent, true);
            root.transform.position = basePosition;
            var dark = new Color(0.08f, 0.07f, 0.1f);
            for (int i = 0; i < 6; i++)
            {
                float r = 22f - i * 2.6f, h = 40f;
                Prop(PrimitiveType.Cylinder, "Tramo_" + i, basePosition + Vector3.up * (h * i + h * 0.5f), new Vector3(r, h * 0.5f, r), dark, 0f, root.transform);
            }
            Prop(PrimitiveType.Cube, "Entrada", basePosition + new Vector3(0, 4f, 11.2f), new Vector3(6f, 8f, 1f), new Color(0.02f, 0.02f, 0.03f), 0f, root.transform);
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.001f) root.transform.rotation = Quaternion.LookRotation(facing.normalized);   // gira la entrada alrededor de la base
            return root;
        }

        public static GameObject Tomb(Vector3 position, Transform parent = null)
        {
            var root = new GameObject("Tumba_Haro (reserva)");
            if (parent) root.transform.SetParent(parent, true);
            Prop(PrimitiveType.Cube, "Tierra", position + Vector3.up * 0.1f, new Vector3(1.2f, 0.25f, 2.2f), new Color(0.22f, 0.15f, 0.1f), 0f, root.transform);
            var sword = Prop(PrimitiveType.Cube, "Espada_Haro", position + new Vector3(0, 0.75f, -0.9f), new Vector3(0.08f, 1.3f, 0.02f), new Color(0.75f, 0.75f, 0.8f), 0f, root.transform);
            Prop(PrimitiveType.Cube, "Guarda", sword.transform.position + Vector3.up * 0.35f, new Vector3(0.4f, 0.06f, 0.06f), new Color(0.4f, 0.3f, 0.15f), 0f, root.transform);
            return root;
        }

        public static GameObject Backpack(Vector3 position, Transform parent = null) =>
            Prop(PrimitiveType.Cube, "Mochila_Cargador", position + Vector3.up * 0.3f, new Vector3(0.6f, 0.6f, 0.4f), new Color(0.45f, 0.3f, 0.15f), 0f, parent);

        public static GameObject CrystalBox(Vector3 position, Transform parent = null)
        {
            var box = Prop(PrimitiveType.Cube, "Caja_Cristal", position + Vector3.up * 0.25f, new Vector3(0.6f, 0.4f, 0.4f), new Color(0.3f, 0.2f, 0.12f), 0f, parent);
            Prop(PrimitiveType.Sphere, "Cristal_Misterioso", position + Vector3.up * 0.6f, Vector3.one * 0.22f, new Color(0.55f, 0.35f, 1f), 3f, box.transform);
            return box;
        }

        /// <summary>Red eyes in the dark (creatures inside the tower).</summary>
        public static void Eyes(Vector3 center, int pairs, float radius, Transform parent, int seed = 7)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < pairs; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = radius * (0.4f + 0.6f * (float)rng.NextDouble());
                var p = center + new Vector3(Mathf.Cos(a) * d, 0.8f + (float)rng.NextDouble() * 3f, Mathf.Sin(a) * d);
                var look = Quaternion.LookRotation(center - p);
                for (int s = -1; s <= 1; s += 2)
                    Prop(PrimitiveType.Sphere, "Ojo", p + look * Vector3.right * (0.12f * s), Vector3.one * 0.09f, new Color(1f, 0.1f, 0.05f), 6f, parent);
            }
        }

        // ------------------------------------------------------------------ atmosphere
        public sealed class Atmosphere
        {
            public Color Fog, Ambient; public float FogDensity; public bool FogOn;
            public Color SunColor; public float SunIntensity; public Light Sun;
            public CameraClearFlags Clear; public Color Background;
        }

        public static Atmosphere Capture()
        {
            var a = new Atmosphere
            {
                FogOn = RenderSettings.fog, Fog = RenderSettings.fogColor, FogDensity = RenderSettings.fogDensity,
                Ambient = RenderSettings.ambientLight, Sun = RenderSettings.sun ? RenderSettings.sun : Object.FindAnyObjectByType<Light>()
            };
            if (a.Sun) { a.SunColor = a.Sun.color; a.SunIntensity = a.Sun.intensity; }
            if (Camera.main) { a.Clear = Camera.main.clearFlags; a.Background = Camera.main.backgroundColor; }
            return a;
        }

        public static void Restore(Atmosphere a)
        {
            RenderSettings.fog = a.FogOn; RenderSettings.fogColor = a.Fog; RenderSettings.fogDensity = a.FogDensity; RenderSettings.ambientLight = a.Ambient;
            if (a.Sun) { a.Sun.color = a.SunColor; a.Sun.intensity = a.SunIntensity; }
            if (Camera.main) { Camera.main.clearFlags = a.Clear; Camera.main.backgroundColor = a.Background; }
        }

        /// <summary>Red sky when Vael releases all his power (scene 10).</summary>
        public static void RedSky(Atmosphere a)
        {
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.35f, 0.03f, 0.03f); RenderSettings.fogDensity = 0.012f;
            if (a.Sun) { a.Sun.color = new Color(1f, 0.25f, 0.2f); a.Sun.intensity = a.SunIntensity * 0.7f; }
            if (Camera.main) { Camera.main.clearFlags = CameraClearFlags.SolidColor; Camera.main.backgroundColor = RenderSettings.fogColor; }
        }

        /// <summary>Night with heavy rain (scene 12). Rain follows the camera.</summary>
        public static ParticleSystem Night(Atmosphere a)
        {
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.04f, 0.07f); RenderSettings.fogDensity = 0.02f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.08f, 0.1f, 0.16f);
            if (a.Sun) { a.Sun.color = new Color(0.45f, 0.55f, 0.85f); a.Sun.intensity = 0.18f; }
            var cam = Camera.main;
            if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; }
            return Rain(cam ? cam.transform : null);
        }

        static ParticleSystem Rain(Transform follow)
        {
            var go = new GameObject("Lluvia (reserva)");
            if (follow) { go.transform.SetParent(follow, false); go.transform.localPosition = new Vector3(0, 12f, 4f); }
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = 1.1f; main.startSpeed = 22f; main.startSize = 0.015f; main.maxParticles = 6000;
            main.startColor = new Color(0.7f, 0.78f, 0.95f, 0.35f); main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 3500f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(40f, 1f, 40f);
            shape.rotation = new Vector3(90f, 0, 0); // emit downwards
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 3f; r.velocityScale = 0.015f; r.maxParticleSize = 0.006f;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!sh) sh = Shader.Find("Sprites/Default");
            if (sh) { var m = new Material(sh); m.color = main.startColor.color; r.sharedMaterial = m; }
            ps.Play();
            return ps;
        }
    }
}
