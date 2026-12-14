using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.World.Water
{
    /// <summary>
    /// Superficie de agua consultable (río, laguna, lagos): permite saber la altura del agua en un punto XZ sin
    /// colisionador. Lee la malla una vez al activarse; no mueve nada ni decide reglas de juego.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    public sealed class AsteriaWaterSurface : MonoBehaviour
    {
        static readonly List<AsteriaWaterSurface> active = new List<AsteriaWaterSurface>();
        const float Bucket = 8f;

        Vector3[] tris;
        Bounds bounds;
        readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();

        public static IReadOnlyList<AsteriaWaterSurface> Active => active;

        void OnEnable()
        {
            Bake(); active.Add(this);
            if(!Application.isPlaying || !gameObject.scene.IsValid() || GetComponent<Collider>())return;
            var mesh=GetComponent<MeshFilter>().sharedMesh;
            if(!mesh||bounds.size.y>.3f)return;
            // Exact shoreline including the last strip outside the old inset lagoon collider.
            gameObject.AddComponent<MeshCollider>().sharedMesh=mesh;
        }
        void OnDisable() { active.Remove(this); }

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        public void Bake()
        {
            grid.Clear();
            var mesh = GetComponent<MeshFilter>().sharedMesh;
            if (!mesh) { tris = new Vector3[0]; return; }
            var v = mesh.vertices; var idx = mesh.triangles;
            tris = new Vector3[idx.Length];
            for (int i = 0; i < idx.Length; i++) tris[i] = transform.TransformPoint(v[idx[i]]);
            bounds = GetComponent<Renderer>() ? GetComponent<Renderer>().bounds : new Bounds(transform.position, Vector3.zero);
            for (int t = 0; t < tris.Length; t += 3)
            {
                float minX = Mathf.Min(tris[t].x, Mathf.Min(tris[t + 1].x, tris[t + 2].x)), maxX = Mathf.Max(tris[t].x, Mathf.Max(tris[t + 1].x, tris[t + 2].x));
                float minZ = Mathf.Min(tris[t].z, Mathf.Min(tris[t + 1].z, tris[t + 2].z)), maxZ = Mathf.Max(tris[t].z, Mathf.Max(tris[t + 1].z, tris[t + 2].z));
                for (int x = Mathf.FloorToInt(minX / Bucket); x <= Mathf.FloorToInt(maxX / Bucket); x++)
                    for (int z = Mathf.FloorToInt(minZ / Bucket); z <= Mathf.FloorToInt(maxZ / Bucket); z++)
                    {
                        if (!grid.TryGetValue(Key(x, z), out var list)) grid[Key(x, z)] = list = new List<int>();
                        list.Add(t);
                    }
            }
        }

        public bool TryGetLevel(Vector2 p, out float level)
        {
            level = 0;
            if (tris == null || p.x < bounds.min.x || p.x > bounds.max.x || p.y < bounds.min.z || p.y > bounds.max.z) return false;
            if (!grid.TryGetValue(Key(Mathf.FloorToInt(p.x / Bucket), Mathf.FloorToInt(p.y / Bucket)), out var list)) return false;
            foreach (int t in list)
            {
                Vector3 a = tris[t], b = tris[t + 1], c = tris[t + 2];
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-6f) continue;
                float u = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.y - c.z)) / d;
                float w = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.y - c.z)) / d;
                if (u < 0 || w < 0 || u + w > 1) continue;
                level = u * a.y + w * b.y + (1 - u - w) * c.y;
                return true;
            }
            return false;
        }

        /// <summary>Altura del agua más alta en ese punto, si hay agua.</summary>
        public static bool Sample(Vector3 position, out float level)
        {
            level = float.NegativeInfinity;
            var p = new Vector2(position.x, position.z);
            bool any = false;
            foreach (var s in active)
                if (s.TryGetLevel(p, out float l) && l > level) { level = l; any = true; }
            return any;
        }
    }
}
