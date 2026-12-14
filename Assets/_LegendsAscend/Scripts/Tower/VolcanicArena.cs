using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace LegendsAscend.Tower
{
    /// <summary>Puntos útiles del mapa generado.</summary>
    public sealed class ArenaInfo
    {
        public Vector3 Spawn, Portal, Center;
        public float SpawnYaw;
        public float LavaSeaY = -4f;
        public readonly List<Vector3> GroundPoints = new List<Vector3>();   // suelo transitable (enemigos, altares)
        public readonly List<Vector3> HighPoints = new List<Vector3>();     // cimas de plataformas (fragmentos)
        public readonly List<Vector3> AltarPoints = new List<Vector3>();
        public readonly List<LavaZone> Pools = new List<LavaZone>();
        public readonly List<Vector3> ArenaCenters = new List<Vector3>();      // laberinto: zonas de combate
        public readonly List<Bounds> SafeTops = new List<Bounds>();            // laberinto: plataformas (puntos de control)
        public readonly List<MazeHint> Hints = new List<MazeHint>();           // laberinto: avisos de mecánica
        public readonly List<Vector3> FragmentSpots = new List<Vector3>();     // laberinto: Fragmentos de Piedra
        public readonly List<Vector3> LavaCells = new List<Vector3>();         // laberinto: celdas de LavaViva (lava que salta)
    }

    /// <summary>Materiales de un bioma (los genera el constructor del Editor).</summary>
    [Serializable]
    public sealed class BiomeMaterials
    {
        public BiomeKind Biome;
        public Material Ground, Rock, Hazard, Accent, Crystal, Foliage, Trunk, Particle;
        [Tooltip("Cielo anime del bioma (LegendsAscend/Sky Anime).")] public Material Sky;
    }

    /// <summary>
    /// Genera en tiempo de ejecución una isla jugable por semilla y bioma: suelo irregular, mesetas con rampas,
    /// escalones para el triple salto, cobertura, charcas peligrosas, «mar» del bioma, decorado de fondo y NavMesh.
    /// Solo crea geometría y peligros pasivos: no decide reglas de misión. (Nombre histórico: empezó volcánica.)
    /// </summary>
    public sealed partial class VolcanicArena : MonoBehaviour
    {
        [Header("Materiales volcánicos (compatibilidad) y por bioma")]
        public Material Ground, Rock, Lava, Obsidian, Crystal;
        public BiomeMaterials[] Biomes = new BiomeMaterials[0];
        [Tooltip("Capa de los volúmenes peligrosos (excluida del NavMesh). 2 = Ignore Raycast.")]
        public int HazardLayer = 2;

        Transform root;
        public Transform Root => root;
        public BiomeMaterials Current { get; private set; }

        public BiomeMaterials For(BiomeKind biome)
        {
            foreach (var b in Biomes) if (b != null && b.Biome == biome && b.Ground) return Fill(b);
            return Fill(new BiomeMaterials { Biome = biome });
        }

        public ArenaInfo Build(FloorDefinition def)
        {
            var m = Current = For(def.Biome);
            var rng = new System.Random(def.Seed);
            if (root) Destroy(root.gameObject);
            root = new GameObject("Arena_Piso" + def.Number).transform;
            root.SetParent(transform, false);
            var info = new ArenaInfo();
            float R = def.ArenaRadius;
            var biome = def.Biome;

            Solid("Isla", LowPolyMesh.Frustum(28, R * 0.82f, R, 6f, 0.07f, rng, 0.1f), m.Ground, new Vector3(0, -6f, 0), true);
            Solid("Orilla", LowPolyMesh.Frustum(22, R * 1.02f, R * 1.08f, 4.5f, 0.12f, rng), m.Accent, new Vector3(0, -5.2f, 0), true);

            float spawnAngle = (float)rng.NextDouble() * Mathf.PI * 2f;
            Vector3 dirSpawn = new Vector3(Mathf.Cos(spawnAngle), 0, Mathf.Sin(spawnAngle));
            info.Spawn = dirSpawn * (R * 0.78f);
            info.Portal = -dirSpawn * (R * 0.74f);
            info.Center = Vector3.zero;
            info.SpawnYaw = Quaternion.LookRotation(-dirSpawn).eulerAngles.y;
            Solid("Losa_Inicio", LowPolyMesh.Frustum(8, 4.2f, 3.9f, 0.3f, 0.05f, rng), m.Accent, info.Spawn + Vector3.down * 0.15f, true);
            Solid("Estrado_Portal", LowPolyMesh.Frustum(10, 6.5f, 5.8f, 0.6f, 0.04f, rng), m.Accent, info.Portal + Vector3.down * 0.05f, true);
            info.Portal += Vector3.up * 0.55f;

            var blocked = new List<(Vector3 p, float r)> { (info.Spawn, 6f), (info.Portal, 7.5f), (Vector3.zero, def.Mission == MissionKind.Guardian ? 10f : 5f) };

            // mesetas con rampa (transitables por enemigos) y torres de escalones (solo saltando)
            int mesas = 4 + rng.Next(3);
            for (int i = 0; i < mesas; i++)
            {
                if (!FreeSpot(rng, R * 0.68f, 6f, blocked, out Vector3 p)) continue;
                float radius = 3.5f + (float)rng.NextDouble() * 3f, h = 1.6f + (float)rng.NextDouble() * 1.8f;
                Solid("Meseta_" + i, LowPolyMesh.Frustum(9, radius * 1.15f, radius, h, 0.12f, rng), m.Rock, p, true);
                Vector3 toC = (-p).normalized; if (toC.sqrMagnitude < 0.01f) toC = Vector3.forward;
                float len = h / Mathf.Tan(24f * Mathf.Deg2Rad);
                Vector3 a = p + toC * (radius * 0.85f) + Vector3.up * h, b = a + toC * len + Vector3.down * h;
                Ramp("Rampa_" + i, a, b, 3.2f, m.Rock);
                blocked.Add((p, radius + 2.5f));
                info.HighPoints.Add(p + Vector3.up * (h + 1.2f));
                if (biome == BiomeKind.Forest && rng.NextDouble() < 0.6) Tree(p + toC * (-radius * 0.4f) + Vector3.up * h, rng, m, 0.8f);
            }
            int towers = 2 + rng.Next(2);
            for (int i = 0; i < towers; i++)
            {
                if (!FreeSpot(rng, R * 0.6f, 5f, blocked, out Vector3 p)) continue;
                float baseAngle = (float)rng.NextDouble() * 360f;
                const int steps = 4;
                for (int s = 0; s < steps; s++)
                {
                    float h = 1.15f * (s + 1);
                    Vector3 sp = p + Quaternion.Euler(0, baseAngle + s * 75f, 0) * Vector3.forward * (s == steps - 1 ? 0f : 3.4f);
                    Solid("Escalon_" + i + "_" + s, LowPolyMesh.Frustum(7, 1.9f, 1.6f, h, 0.1f, rng), s == steps - 1 ? m.Accent : m.Rock, sp, true);
                    if (s == steps - 1) info.HighPoints.Add(sp + Vector3.up * (h + 1.2f));
                }
                blocked.Add((p, 6f));
            }

            // cobertura propia del bioma
            int cover = 10 + rng.Next(6);
            for (int i = 0; i < cover; i++)
            {
                if (!FreeSpot(rng, R * 0.9f, 2.5f, blocked, out Vector3 p)) continue;
                float s = 0.9f + (float)rng.NextDouble() * 1.8f;
                switch (biome)
                {
                    case BiomeKind.Forest:
                        if (i % 3 == 0) Mushroom(p, rng, m, s); else Tree(p, rng, m, 0.9f + s * 0.35f);
                        break;
                    case BiomeKind.Ice:
                        if (i % 2 == 0) IceSpike(p, rng, m, s); else RockAt(p, rng, m.Ground, s * 1.2f, 0.45f);
                        break;
                    case BiomeKind.Arcane:
                        if (i % 3 == 0) Obelisk(p, rng, m, s); else RockAt(p, rng, m.Rock, s, 0.8f);
                        break;
                    default: RockAt(p, rng, m.Rock, s, 0.85f); break;
                }
                blocked.Add((p, s + 1.2f));
            }
            // silueta de la orilla
            for (int i = 0; i < 14; i++)
            {
                float a = (i + (float)rng.NextDouble() * 0.6f) / 14f * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (R * (0.97f + (float)rng.NextDouble() * 0.08f));
                if (Vector3.Distance(p, info.Spawn) < 9f || Vector3.Distance(p, info.Portal) < 10f) continue;
                float h = 3f + (float)rng.NextDouble() * 6f;
                if (biome == BiomeKind.Forest) Tree(p, rng, m, 1.6f + (float)rng.NextDouble());
                else if (biome == BiomeKind.Ice) IceSpike(p + Vector3.down * 0.5f, rng, m, 2.2f);
                else Solid("Pinaculo_" + i, LowPolyMesh.Frustum(5, 1.4f, 0.25f, h, 0.2f, rng), biome == BiomeKind.Arcane ? m.Crystal : m.Accent, p + Vector3.down * 0.5f, true);
            }

            // charcas peligrosas
            for (int i = 0; i < def.LavaPools; i++)
            {
                if (!FreeSpot(rng, R * 0.75f, 3f, blocked, out Vector3 p)) continue;
                float r = 2.2f + (float)rng.NextDouble() * 1.8f;
                var pool = Solid("Peligro_" + i, LowPolyMesh.Frustum(10, r, r, 0.06f, 0.15f, rng), m.Hazard, p + Vector3.up * 0.01f, false);
                pool.layer = HazardLayer;
                var zone = pool.AddComponent<LavaZone>(); zone.Radius = r * 0.92f;
                switch (biome)
                {
                    case BiomeKind.Forest: zone.DamagePerSecond = 14f; zone.SlowFactor = 0.75f; break;   // zarzas venenosas
                    case BiomeKind.Ice: zone.DamagePerSecond = 9f; zone.SlowFactor = 0.5f; break;        // agua helada
                    case BiomeKind.Arcane: zone.DamagePerSecond = 28f; break;                           // grieta del vacío
                }
                info.Pools.Add(zone);
                blocked.Add((p, r + 1.5f));
                if (i < 4) GlowLight(p + Vector3.up * 1.2f, HazardGlow(biome), 9f, 2.2f);
            }

            var sea = Solid("Mar", LowPolyMesh.Frustum(24, R * 4f, R * 4f, 0.1f, 0f, rng, 0.04f), m.Hazard, new Vector3(0, info.LavaSeaY, 0), false);
            sea.layer = HazardLayer;
            Backdrop(rng, info, m, biome, R);

            for (int i = 0, tries = 0; i < 40 && tries < 600; tries++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rng.NextDouble()) * R * 0.8f;
                Vector3 p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                if (Vector3.Distance(p, info.Spawn) < 12f) continue;
                bool ok = true; foreach (var b in blocked) if (Vector3.Distance(p, b.p) < b.r * 0.8f) ok = false;
                if (!ok) continue;
                info.GroundPoints.Add(p); i++;
            }
            for (int i = 0; i < def.AltarCount; i++)
            {
                float a = spawnAngle + Mathf.PI * (0.45f + i * 0.55f);
                info.AltarPoints.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (R * 0.5f));
            }

            BakeNavMesh();
            for (int i = info.GroundPoints.Count - 1; i >= 0; i--)
                if (NavMesh.SamplePosition(info.GroundPoints[i], out var hit, 2f, NavMesh.AllAreas)) info.GroundPoints[i] = hit.position;
                else info.GroundPoints.RemoveAt(i);
            return info;
        }

        public static Color HazardGlow(BiomeKind b) =>
            b == BiomeKind.Forest ? new Color(0.5f, 1f, 0.3f) : b == BiomeKind.Ice ? new Color(0.4f, 0.8f, 1f) : b == BiomeKind.Arcane ? new Color(0.75f, 0.3f, 1f) : new Color(1f, 0.35f, 0.05f);

        // ------------------------------------------------------------------ decorado
        void Backdrop(System.Random rng, ArenaInfo info, BiomeMaterials m, BiomeKind biome, float R)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f + (float)rng.NextDouble() * 0.08f) * Mathf.PI * 2f;
                float d = R * (2.2f + (float)rng.NextDouble() * 0.8f), h = 30f + (float)rng.NextDouble() * 30f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * d + Vector3.up * (info.LavaSeaY - 2f);
                switch (biome)
                {
                    case BiomeKind.Forest:   // árboles gigantes
                        Solid("TroncoGigante_" + i, LowPolyMesh.Frustum(8, h * 0.12f, h * 0.07f, h * 0.7f, 0.12f, rng), m.Trunk, p, false);
                        for (int k = 0; k < 3; k++)
                            Solid("CopaGigante_" + i + "_" + k, LowPolyMesh.Frustum(9, h * (0.5f - k * 0.12f), h * 0.04f, h * 0.35f, 0.15f, rng), m.Foliage, p + Vector3.up * (h * (0.45f + k * 0.2f)), false);
                        break;
                    case BiomeKind.Ice:      // picos nevados
                        Solid("Pico_" + i, LowPolyMesh.Frustum(7, h * 0.6f, h * 0.05f, h * 1.2f, 0.2f, rng), m.Ground, p, false);
                        Solid("Glaciar_" + i, LowPolyMesh.Frustum(7, h * 0.35f, h * 0.02f, h * 0.9f, 0.25f, rng), m.Crystal, p + new Vector3(h * 0.3f, 0, 0), false);
                        break;
                    case BiomeKind.Arcane:   // agujas flotantes
                        var spire = Solid("Aguja_" + i, LowPolyMesh.Frustum(5, h * 0.18f, 0.5f, h, 0.2f, rng), m.Accent, p + Vector3.up * (h * 0.4f), false);
                        spire.AddComponent<Floater>().Init(0.6f, 6f + i);
                        Solid("Runa_" + i, LowPolyMesh.Frustum(5, h * 0.05f, 0.2f, h * 0.6f, 0.1f, rng), m.Crystal, p + Vector3.up * (h * 0.5f) + Vector3.right * h * 0.25f, false)
                            .AddComponent<Floater>().Init(1.2f, 4f + i);
                        break;
                    default:                 // volcanes
                        Solid("Volcan_" + i, LowPolyMesh.Frustum(9, h * 0.75f, h * 0.12f, h, 0.15f, rng), m.Accent, p, false);
                        Solid("Crater_" + i, LowPolyMesh.Frustum(9, h * 0.11f, h * 0.09f, 0.4f, 0.1f, rng), m.Hazard, p + Vector3.up * (h - 0.3f), false);
                        break;
                }
            }
            if (biome == BiomeKind.Arcane)   // rocas flotando sobre la isla
                for (int i = 0; i < 12; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = R * (0.3f + (float)rng.NextDouble() * 1.1f);
                    var rock = Solid("RocaFlotante_" + i, LowPolyMesh.Rock(rng, 0.35f), m.Rock, new Vector3(Mathf.Cos(a) * d, 12f + (float)rng.NextDouble() * 14f, Mathf.Sin(a) * d), false);
                    rock.transform.localScale = Vector3.one * (1.5f + (float)rng.NextDouble() * 3f);
                    rock.AddComponent<Floater>().Init(0.8f + (float)rng.NextDouble(), 3f + (float)rng.NextDouble() * 4f, 8f);
                }
        }

        void Tree(Vector3 p, System.Random rng, BiomeMaterials m, float scale)
        {
            float h = 3.2f * scale;
            var trunk = Solid("Arbol", LowPolyMesh.Frustum(6, 0.35f * scale, 0.22f * scale, h, 0.15f, rng), m.Trunk, p + Vector3.down * 0.1f, true);
            for (int k = 0; k < 3; k++)
            {
                float r = (1.7f - k * 0.45f) * scale;
                var crown = Solid("Copa", LowPolyMesh.Frustum(7, r, 0.08f, 1.8f * scale, 0.18f, rng), m.Foliage, Vector3.zero, false);
                crown.transform.SetParent(trunk.transform, false);
                crown.transform.localPosition = Vector3.up * (h * 0.55f + k * 1.0f * scale);
            }
        }

        void Mushroom(Vector3 p, System.Random rng, BiomeMaterials m, float s)
        {
            var stem = Solid("Seta", LowPolyMesh.Frustum(6, 0.4f * s, 0.3f * s, 1.6f * s, 0.1f, rng), m.Trunk, p, true);
            var cap = Solid("Sombrero", LowPolyMesh.Frustum(9, 1.5f * s, 0.4f * s, 0.7f * s, 0.12f, rng), m.Crystal, Vector3.zero, true);
            cap.transform.SetParent(stem.transform, false); cap.transform.localPosition = Vector3.up * 1.5f * s;
            if (rng.NextDouble() < 0.35) GlowLight(p + Vector3.up * 2.2f * s, new Color(0.4f, 1f, 0.7f), 6f, 1.4f);
        }

        void IceSpike(Vector3 p, System.Random rng, BiomeMaterials m, float s)
        {
            int n = 2 + rng.Next(3);
            for (int k = 0; k < n; k++)
            {
                var spike = Solid("Hielo", LowPolyMesh.Frustum(5, 0.6f * s, 0.05f, (2.2f + (float)rng.NextDouble() * 2f) * s, 0.2f, rng), m.Crystal, p + new Vector3((float)rng.NextDouble() - 0.5f, -0.2f, (float)rng.NextDouble() - 0.5f) * s, true);
                spike.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 24f - 12f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 24f - 12f);
            }
        }

        void Obelisk(Vector3 p, System.Random rng, BiomeMaterials m, float s)
        {
            Solid("Obelisco", LowPolyMesh.Frustum(4, 0.8f * s, 0.25f * s, 3.5f * s, 0.05f, rng), m.Accent, p, true);
            var rune = Solid("RunaFlotante", LowPolyMesh.Rock(rng, 0.1f), m.Crystal, p + Vector3.up * (4.3f * s), false);
            rune.transform.localScale = new Vector3(0.35f, 0.6f, 0.35f) * s;
            rune.AddComponent<Floater>().Init(0.3f, 2.5f, 90f);
            if (rng.NextDouble() < 0.5) GlowLight(p + Vector3.up * 4f * s, new Color(0.7f, 0.35f, 1f), 7f, 1.6f);
        }

        void RockAt(Vector3 p, System.Random rng, Material mat, float s, float squash)
        {
            var go = Solid("Roca", LowPolyMesh.Rock(rng, 0.28f), mat, p + Vector3.up * (s * 0.35f), true);
            go.transform.localScale = new Vector3(s, s * (squash + (float)rng.NextDouble() * 0.5f), s);
            go.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
        }

        // ------------------------------------------------------------------ utilidades
        void BakeNavMesh()
        {
            var surface = root.gameObject.AddComponent<NavMeshSurface>();
            surface.agentTypeID = 0;
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~(1 << HazardLayer);
            surface.BuildNavMesh();
        }

        bool FreeSpot(System.Random rng, float maxRadius, float clearance, List<(Vector3 p, float r)> blocked, out Vector3 spot)
        {
            for (int t = 0; t < 60; t++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rng.NextDouble()) * maxRadius;
                Vector3 p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                bool ok = true;
                foreach (var b in blocked) if (Vector3.Distance(p, b.p) < b.r + clearance) { ok = false; break; }
                if (ok) { spot = p; return true; }
            }
            spot = default; return false;
        }

        GameObject Solid(string name, Mesh mesh, Material mat, Vector3 position, bool collide)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collide) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        void Ramp(string name, Vector3 top, Vector3 bottom, float width, Material mat)
        {
            Vector3 d = top - bottom; float len = d.magnitude;
            var go = Solid(name, LowPolyMesh.Box(new Vector3(width, 0.5f, len + 0.6f)), mat, (top + bottom) * 0.5f + Vector3.down * 0.22f, true);
            go.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        void GlowLight(Vector3 p, Color c, float range, float intensity)
        {
            var go = new GameObject("Luz"); go.transform.SetParent(root, false); go.transform.position = p;
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
        }

        static readonly System.Collections.Generic.Dictionary<string, Material> reserve = new System.Collections.Generic.Dictionary<string, Material>();

        BiomeMaterials Fill(BiomeMaterials b)
        {
            Material Make(string n, Color c, Color emission)
            {
                string key = b.Biome + "/" + n;   // una sola instancia por bioma y uso: no se acumulan al cambiar de piso
                if (reserve.TryGetValue(key, out var cached) && cached) return cached;
                var made = MakeNew(n, c, emission); reserve[key] = made; return made;
            }
            Material MakeNew(string n, Color c, Color emission)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = n + "_Reserva" };
                m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.1f);
                if (emission.maxColorComponent > 0) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); }
                return m;
            }
            if (b.Biome == BiomeKind.Volcanic)
            {
                if (!b.Ground) b.Ground = Ground; if (!b.Rock) b.Rock = Rock; if (!b.Hazard) b.Hazard = Lava;
                if (!b.Accent) b.Accent = Obsidian; if (!b.Crystal) b.Crystal = Crystal;
            }
            Color glow = HazardGlow(b.Biome);
            if (!b.Ground) b.Ground = Make("Suelo", new Color(0.16f, 0.12f, 0.12f), Color.black);
            if (!b.Rock) b.Rock = Make("Roca", new Color(0.22f, 0.17f, 0.16f), Color.black);
            if (!b.Accent) b.Accent = Make("Acento", new Color(0.07f, 0.06f, 0.08f), Color.black);
            if (!b.Hazard) b.Hazard = Make("Peligro", glow, glow * 2f);
            if (!b.Crystal) b.Crystal = Make("Cristal", new Color(0.4f, 0.9f, 1f), new Color(0.6f, 2.2f, 3f));
            if (!b.Foliage) b.Foliage = Make("Follaje", new Color(0.15f, 0.45f, 0.2f), Color.black);
            if (!b.Trunk) b.Trunk = Make("Tronco", new Color(0.3f, 0.2f, 0.12f), Color.black);
            return b;
        }
    }

    /// <summary>Flotación y giro suaves para decorado (sin colisión).</summary>
    public sealed class Floater : MonoBehaviour
    {
        float amp, period, spin; Vector3 basePos; float phase;
        public void Init(float amplitude, float periodSeconds, float spinDegPerSec = 0f)
        { amp = amplitude; period = Mathf.Max(0.5f, periodSeconds); spin = spinDegPerSec; basePos = transform.position; phase = basePos.x * 0.37f; }
        void Update()
        {
            transform.position = basePos + Vector3.up * Mathf.Sin(Time.time * Mathf.PI * 2f / period + phase) * amp;
            if (spin != 0f) transform.Rotate(0, spin * Time.deltaTime, 0, Space.World);
        }
    }
}
