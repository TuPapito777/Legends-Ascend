using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Tower
{
    /// <summary>Mallas low-poly procedurales con sombreado plano (vértices por cara) y UV en escala de mundo.</summary>
    public static class LowPolyMesh
    {
        /// <summary>Tronco de cono con base en y=0 y cara superior en y=height. jitter deforma el contorno (0..0.4).</summary>
        public static Mesh Frustum(int sides, float bottomRadius, float topRadius, float height, float jitter, System.Random rng, float uvScale = 0.125f)
        {
            sides = Mathf.Max(3, sides);
            var bottom = new Vector3[sides]; var top = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i + (float)rng.NextDouble() * jitter * 0.5f) / sides * Mathf.PI * 2f;
                float k = 1f + ((float)rng.NextDouble() * 2f - 1f) * jitter;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                bottom[i] = dir * bottomRadius * k;
                top[i] = dir * topRadius * k + Vector3.up * height;
            }
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            // cara superior (abanico) mirando arriba
            int c = v.Count; v.Add(Vector3.up * height); uv.Add(Vector2.zero);
            for (int i = 0; i < sides; i++) { v.Add(top[i]); uv.Add(new Vector2(top[i].x, top[i].z) * uvScale); }
            for (int i = 0; i < sides; i++) { t.Add(c); t.Add(c + 1 + (i + 1) % sides); t.Add(c + 1 + i); }
            // laterales
            float arc = 0f;
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides; int s = v.Count;
                float w = Vector3.Distance(bottom[i], bottom[j]);
                v.Add(bottom[i]); v.Add(bottom[j]); v.Add(top[j]); v.Add(top[i]);
                uv.Add(new Vector2(arc, 0f) * uvScale); uv.Add(new Vector2(arc + w, 0f) * uvScale);
                uv.Add(new Vector2(arc + w, height) * uvScale); uv.Add(new Vector2(arc, height) * uvScale);
                arc += w;
                t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2);
            }
            return Finish("Frustum", v, uv, t);
        }

        /// <summary>Roca irregular: icosaedro deformado, centrada en el origen con radio aproximado 1.</summary>
        public static Mesh Rock(System.Random rng, float roughness = 0.3f)
        {
            float p = (1f + Mathf.Sqrt(5f)) / 2f;
            var b = new[] {
                new Vector3(-1,p,0), new Vector3(1,p,0), new Vector3(-1,-p,0), new Vector3(1,-p,0),
                new Vector3(0,-1,p), new Vector3(0,1,p), new Vector3(0,-1,-p), new Vector3(0,1,-p),
                new Vector3(p,0,-1), new Vector3(p,0,1), new Vector3(-p,0,-1), new Vector3(-p,0,1) };
            for (int i = 0; i < b.Length; i++)
                b[i] = b[i].normalized * (1f + ((float)rng.NextDouble() * 2f - 1f) * roughness);
            int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                        3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < f.Length; i += 3)
            {
                int s = v.Count;
                // en Unity la cara visible cumple cross(b-a, c-a) hacia el observador: la tabla ya da normales hacia fuera
                v.Add(b[f[i]]); v.Add(b[f[i + 1]]); v.Add(b[f[i + 2]]);
                uv.Add(new Vector2(b[f[i]].x, b[f[i]].y)); uv.Add(new Vector2(b[f[i + 1]].x, b[f[i + 1]].y)); uv.Add(new Vector2(b[f[i + 2]].x, b[f[i + 2]].y));
                t.Add(s); t.Add(s + 1); t.Add(s + 2);
            }
            return Finish("Rock", v, uv, t);
        }

        /// <summary>Caja con UV en escala de mundo (rampas, losas, columnas).</summary>
        public static Mesh Box(Vector3 size, float uvScale = 0.125f)
        {
            Vector3 h = size * 0.5f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Face(Vector3 o, Vector3 u, Vector3 w)
            {
                int s = v.Count;
                v.Add(o); v.Add(o + u); v.Add(o + u + w); v.Add(o + w);
                float lu = u.magnitude, lw = w.magnitude;
                uv.Add(Vector2.zero); uv.Add(new Vector2(lu, 0) * uvScale); uv.Add(new Vector2(lu, lw) * uvScale); uv.Add(new Vector2(0, lw) * uvScale);
                t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2);
            }
            Face(new Vector3(-h.x, h.y, -h.z), new Vector3(size.x, 0, 0), new Vector3(0, 0, size.z));   // arriba
            Face(new Vector3(-h.x, -h.y, h.z), new Vector3(size.x, 0, 0), new Vector3(0, 0, -size.z));  // abajo
            Face(new Vector3(-h.x, -h.y, -h.z), new Vector3(size.x, 0, 0), new Vector3(0, size.y, 0));  // frente -z
            Face(new Vector3(h.x, -h.y, h.z), new Vector3(-size.x, 0, 0), new Vector3(0, size.y, 0));   // detrás +z
            Face(new Vector3(-h.x, -h.y, h.z), new Vector3(0, 0, -size.z), new Vector3(0, size.y, 0));  // izquierda
            Face(new Vector3(h.x, -h.y, -h.z), new Vector3(0, 0, size.z), new Vector3(0, size.y, 0));   // derecha
            return Finish("Box", v, uv, t);
        }

        /// <summary>Plano subdividido (centrado, cara arriba) para superficies con olas en el vertex shader.</summary>
        public static Mesh Grid(float sizeX, float sizeZ, int cellsX, int cellsZ)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int z = 0; z <= cellsZ; z++)
                for (int x = 0; x <= cellsX; x++)
                {
                    float px = (x / (float)cellsX - 0.5f) * sizeX, pz = (z / (float)cellsZ - 0.5f) * sizeZ;
                    v.Add(new Vector3(px, 0f, pz)); uv.Add(new Vector2(px, pz) * 0.125f);
                }
            int w = cellsX + 1;
            for (int z = 0; z < cellsZ; z++)
                for (int x = 0; x < cellsX; x++)
                {
                    int i = z * w + x;
                    t.Add(i); t.Add(i + w); t.Add(i + 1); t.Add(i + 1); t.Add(i + w); t.Add(i + w + 1);
                }
            var m = new Mesh { name = "Grid", indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals();
            m.bounds = new Bounds(Vector3.zero, new Vector3(sizeX, 2f, sizeZ));   // margen para las olas
            return m;
        }

        static Mesh Finish(string name, List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }
    }
}
