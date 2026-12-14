using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Hielo.EditorTools
{
    /// <summary>
    /// Real floor plan of a cave mountain's entrance slot, read from the placed LOD1 mesh (world space).
    /// The mesh is sliced at a height above the floor; the slice segments are a wall on a 0.5 m grid; a flood fill from the
    /// outside enters the slot and nothing else (the solid interior is enclosed). Cells inside the convex hull of the
    /// mountain outline are the slot; the geodesic distance from the mouth orders them.
    /// </summary>
    internal sealed class HieloCaveFootprint
    {
        public const float Cell = 0.5f;
        public int N;                       // grid is N x N cells
        public Vector2 Origin;              // world (x, z) of cell (0, 0) corner
        public bool[] Wall;                 // slice segment passes through the cell
        public bool[] Slot;                 // free cell of the slot (inside the mountain hull, reachable from outside)
        public float[] Dist;                // geodesic distance from the mouth (m), -1 outside the slot
        public Vector2 Mouth;               // world position of the mouth cell
        public Vector2 End;                 // world position of the deepest slot cell
        public Vector2 EndDir;              // unit direction of the slot at its end (pointing inward)
        public float Length;                // geodesic length of the slot
        public readonly List<Vector2> Path = new List<Vector2>();   // world centre line, mouth -> end, 1 m apart

        public Vector2 CellCentre(int i, int j) => Origin + new Vector2((i + 0.5f) * Cell, (j + 0.5f) * Cell);
        public bool InGrid(int i, int j) => i >= 0 && j >= 0 && i < N && j < N;
        public int Index(int i, int j) => j * N + i;
        public bool IsSlot(Vector2 world)
        {
            int i = Mathf.FloorToInt((world.x - Origin.x) / Cell), j = Mathf.FloorToInt((world.y - Origin.y) / Cell);
            return InGrid(i, j) && Slot[Index(i, j)];
        }

        public static HieloCaveFootprint Extract(Mesh mesh, Matrix4x4 toWorld, Vector2 centre, Vector2 mouthSeed, float sliceY, float halfSize)
        {
            var f = new HieloCaveFootprint();
            f.N = Mathf.CeilToInt(halfSize * 2f / Cell);
            f.Origin = centre - Vector2.one * halfSize;
            f.Wall = new bool[f.N * f.N];
            f.Slot = new bool[f.N * f.N];
            f.Dist = new float[f.N * f.N];
            for (int k = 0; k < f.Dist.Length; k++) f.Dist[k] = -1f;

            var v = mesh.vertices;
            var t = mesh.triangles;
            for (int k = 0; k < v.Length; k++) v[k] = toWorld.MultiplyPoint3x4(v[k]);
            var hullPts = new List<Vector2>();
            for (int k = 0; k < t.Length; k += 3)
            {
                Vector3 a = v[t[k]], b = v[t[k + 1]], c = v[t[k + 2]];
                var p = new Vector2[3]; int n = 0;
                void Edge(Vector3 s, Vector3 e)
                {
                    if ((s.y - sliceY) * (e.y - sliceY) < 0f && n < 3)
                    {
                        float q = (sliceY - s.y) / (e.y - s.y);
                        p[n++] = new Vector2(Mathf.Lerp(s.x, e.x, q), Mathf.Lerp(s.z, e.z, q));
                    }
                }
                Edge(a, b); Edge(b, c); Edge(c, a);
                if (n != 2) continue;
                float len = Vector2.Distance(p[0], p[1]);
                int steps = Mathf.Max(1, Mathf.CeilToInt(len / (Cell * 0.35f)));
                for (int s = 0; s <= steps; s++)
                {
                    Vector2 w = Vector2.Lerp(p[0], p[1], s / (float)steps);
                    int i = Mathf.FloorToInt((w.x - f.Origin.x) / Cell), j = Mathf.FloorToInt((w.y - f.Origin.y) / Cell);
                    if (f.InGrid(i, j)) f.Wall[f.Index(i, j)] = true;
                }
                hullPts.Add(p[0]); hullPts.Add(p[1]);
            }

            // Convex hull of the outline (Andrew's monotone chain).
            var hull = ConvexHull(hullPts);

            // Flood fill from the mouth seed through non-wall cells; keep the cells inside the hull.
            int si = Mathf.FloorToInt((mouthSeed.x - f.Origin.x) / Cell), sj = Mathf.FloorToInt((mouthSeed.y - f.Origin.y) / Cell);
            var open = new bool[f.N * f.N];
            var queue = new Queue<int>();
            if (f.InGrid(si, sj)) { open[f.Index(si, sj)] = true; queue.Enqueue(f.Index(si, sj)); }
            int[] di = { 1, -1, 0, 0 }, dj = { 0, 0, 1, -1 };
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int ci = cur % f.N, cj = cur / f.N;
                for (int d = 0; d < 4; d++)
                {
                    int ni = ci + di[d], nj = cj + dj[d];
                    if (!f.InGrid(ni, nj)) continue;
                    int idx = f.Index(ni, nj);
                    if (open[idx] || f.Wall[idx]) continue;
                    open[idx] = true; queue.Enqueue(idx);
                }
            }
            for (int j = 0; j < f.N; j++)
            for (int i = 0; i < f.N; i++)
            {
                int idx = f.Index(i, j);
                f.Slot[idx] = open[idx] && InsideHull(hull, f.CellCentre(i, j));
            }
            // Keep only the slot component that touches the mouth: BFS inside the slot from the hull cell nearest to the seed.
            int best = -1; float bestD = float.MaxValue;
            for (int j = 0; j < f.N; j++)
            for (int i = 0; i < f.N; i++)
                if (f.Slot[f.Index(i, j)])
                {
                    float d = Vector2.Distance(f.CellCentre(i, j), mouthSeed);
                    if (d < bestD) { bestD = d; best = f.Index(i, j); }
                }
            if (best < 0) return f;
            var bfs = new Queue<int>();
            f.Dist[best] = 0f; bfs.Enqueue(best);
            int far = best;
            while (bfs.Count > 0)
            {
                int cur = bfs.Dequeue();
                int ci = cur % f.N, cj = cur / f.N;
                for (int d = 0; d < 4; d++)
                {
                    int ni = ci + di[d], nj = cj + dj[d];
                    if (!f.InGrid(ni, nj)) continue;
                    int idx = f.Index(ni, nj);
                    if (!f.Slot[idx] || f.Dist[idx] >= 0f) continue;
                    f.Dist[idx] = f.Dist[cur] + Cell;
                    if (f.Dist[idx] > f.Dist[far]) far = idx;
                    bfs.Enqueue(idx);
                }
            }
            for (int k = 0; k < f.Slot.Length; k++) if (f.Slot[k] && f.Dist[k] < 0f) f.Slot[k] = false;   // other pockets
            f.Mouth = f.CellCentre(best % f.N, best / f.N);
            f.End = f.CellCentre(far % f.N, far / f.N);
            f.Length = f.Dist[far];

            // Centre line: walk back from the end following decreasing distance, then smooth and resample every metre.
            var raw = new List<Vector2>();
            int walk = far;
            while (f.Dist[walk] > 0f)
            {
                raw.Add(f.CellCentre(walk % f.N, walk / f.N));
                int ci = walk % f.N, cj = walk / f.N, next = -1; float bd = f.Dist[walk];
                for (int d = 0; d < 4; d++)
                {
                    int ni = ci + di[d], nj = cj + dj[d];
                    if (!f.InGrid(ni, nj)) continue;
                    int idx = f.Index(ni, nj);
                    if (f.Slot[idx] && f.Dist[idx] >= 0f && f.Dist[idx] < bd) { bd = f.Dist[idx]; next = idx; }
                }
                if (next < 0) break;
                walk = next;
            }
            raw.Reverse();
            // Pull the BFS staircase to the middle of the slot: move each point to the centroid of free cells within 2.5 m.
            var centred = new List<Vector2>();
            foreach (var pnt in raw)
            {
                Vector2 sum = Vector2.zero; int cnt = 0;
                for (float dx = -2.5f; dx <= 2.5f; dx += Cell) for (float dz = -2.5f; dz <= 2.5f; dz += Cell)
                {
                    var q = pnt + new Vector2(dx, dz);
                    if (f.IsSlot(q) && dx * dx + dz * dz <= 6.25f) { sum += q; cnt++; }
                }
                centred.Add(cnt > 0 ? sum / cnt : pnt);
            }
            for (int pass = 0; pass < 6; pass++)
                for (int k = 1; k < centred.Count - 1; k++) centred[k] = (centred[k - 1] + centred[k] * 2f + centred[k + 1]) * 0.25f;
            float acc = 0f; Vector2 last = centred.Count > 0 ? centred[0] : f.Mouth;
            f.Path.Add(last);
            foreach (var pnt in centred)
            {
                acc += Vector2.Distance(last, pnt); last = pnt;
                if (acc >= 1f) { f.Path.Add(pnt); acc = 0f; }
            }
            if (f.Path.Count >= 2)
            {
                int c = f.Path.Count;
                f.EndDir = (f.Path[c - 1] - f.Path[Mathf.Max(0, c - 5)]).normalized;
            }
            return f;
        }

        // ---------------------------------------------------------------- fields (for the cave SDF)

        private float[] signed;     // < 0 inside the slot (m to the wall), > 0 outside
        private float[] sFill;      // geodesic distance, extended a few cells beyond the slot

        public void BuildFields()
        {
            int n = N * N;
            var dOut = new float[n];     // for slot cells: distance to the nearest non-slot cell
            var dIn = new float[n];      // for non-slot cells: distance to the nearest slot cell
            const float big = 1e6f;
            for (int k = 0; k < n; k++) { dOut[k] = Slot[k] ? big : 0f; dIn[k] = Slot[k] ? 0f : big; }
            Chamfer(dOut); Chamfer(dIn);
            signed = new float[n];
            for (int k = 0; k < n; k++) signed[k] = Slot[k] ? -(dOut[k] - 0.5f) * Cell : (dIn[k] - 0.5f) * Cell;
            // geodesic distance extended outward (multi-source BFS, 12 cells)
            sFill = new float[n];
            var q = new Queue<int>();
            var seen = new bool[n];
            for (int k = 0; k < n; k++) { sFill[k] = Dist[k]; if (Slot[k]) { seen[k] = true; q.Enqueue(k); } }
            var depth = new int[n];
            int[] di = { 1, -1, 0, 0 }, dj = { 0, 0, 1, -1 };
            while (q.Count > 0)
            {
                int cur = q.Dequeue(); int ci = cur % N, cj = cur / N;
                if (depth[cur] >= 12) continue;
                for (int d = 0; d < 4; d++)
                {
                    int ni = ci + di[d], nj = cj + dj[d];
                    if (!InGrid(ni, nj)) continue;
                    int idx = Index(ni, nj);
                    if (seen[idx]) continue;
                    seen[idx] = true; sFill[idx] = sFill[cur]; depth[idx] = depth[cur] + 1; q.Enqueue(idx);
                }
            }
        }

        private void Chamfer(float[] d)
        {
            const float a = 1f, b = 1.4142f;
            for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                int k = Index(i, j); float v = d[k];
                if (i > 0) v = Mathf.Min(v, d[Index(i - 1, j)] + a);
                if (j > 0) { v = Mathf.Min(v, d[Index(i, j - 1)] + a); if (i > 0) v = Mathf.Min(v, d[Index(i - 1, j - 1)] + b); if (i < N - 1) v = Mathf.Min(v, d[Index(i + 1, j - 1)] + b); }
                d[k] = v;
            }
            for (int j = N - 1; j >= 0; j--)
            for (int i = N - 1; i >= 0; i--)
            {
                int k = Index(i, j); float v = d[k];
                if (i < N - 1) v = Mathf.Min(v, d[Index(i + 1, j)] + a);
                if (j < N - 1) { v = Mathf.Min(v, d[Index(i, j + 1)] + a); if (i < N - 1) v = Mathf.Min(v, d[Index(i + 1, j + 1)] + b); if (i > 0) v = Mathf.Min(v, d[Index(i - 1, j + 1)] + b); }
                d[k] = v;
            }
        }

        private float Bilinear(float[] f, float x, float z, float outside)
        {
            float fx = (x - Origin.x) / Cell - 0.5f, fz = (z - Origin.y) / Cell - 0.5f;
            int i = Mathf.FloorToInt(fx), j = Mathf.FloorToInt(fz);
            if (i < 0 || j < 0 || i >= N - 1 || j >= N - 1) return outside;
            float tx = fx - i, tz = fz - j;
            float a = Mathf.Lerp(f[Index(i, j)], f[Index(i + 1, j)], tx);
            float b = Mathf.Lerp(f[Index(i, j + 1)], f[Index(i + 1, j + 1)], tx);
            return Mathf.Lerp(a, b, tz);
        }

        /// <summary>Signed distance to the slot outline in plan (m): negative inside.</summary>
        public float D2(float x, float z) => Bilinear(signed, x, z, 60f);

        /// <summary>Geodesic distance from the mouth, extended outside the slot.</summary>
        public float S(float x, float z) => Bilinear(sFill, x, z, Length);

        // ---------------------------------------------------------------- geometry helpers

        private static List<Vector2> ConvexHull(List<Vector2> pts)
        {
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>();
            float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
            foreach (var p in pts) { while (h.Count >= 2 && Cross(h[h.Count - 2], h[h.Count - 1], p) <= 0f) h.RemoveAt(h.Count - 1); h.Add(p); }
            int lower = h.Count + 1;
            for (int i = pts.Count - 2; i >= 0; i--) { var p = pts[i]; while (h.Count >= lower && Cross(h[h.Count - 2], h[h.Count - 1], p) <= 0f) h.RemoveAt(h.Count - 1); h.Add(p); }
            if (h.Count > 1) h.RemoveAt(h.Count - 1);
            return h;
        }

        private static bool InsideHull(List<Vector2> hull, Vector2 p)
        {
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[i], b = hull[(i + 1) % hull.Count];
                if ((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) < 0f) return false;
            }
            return true;
        }

        public void DebugImage(string path, int scale = 5)
        {
            var tex = new Texture2D(N * scale, N * scale);
            for (int j = 0; j < N * scale; j++)
            for (int i = 0; i < N * scale; i++)
            {
                int idx = Index(i / scale, j / scale);
                Color c = Wall[idx] ? Color.white : Slot[idx] ? Color.HSVToRGB(Mathf.Clamp01(Dist[idx] / 40f) * 0.7f, 0.8f, 1f) : new Color(0.08f, 0.08f, 0.16f);
                tex.SetPixel(i, j, c);
            }
            foreach (var p in Path) { int i = Mathf.FloorToInt((p.x - Origin.x) / Cell * scale), j = Mathf.FloorToInt((p.y - Origin.y) / Cell * scale); for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) tex.SetPixel(i + a, j + b, Color.black); }
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        }
    }
}
