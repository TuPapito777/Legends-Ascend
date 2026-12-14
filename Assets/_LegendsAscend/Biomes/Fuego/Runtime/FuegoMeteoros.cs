using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Fuego
{
    /// <summary>
    /// Builds the mesh of the GPU meteor shower: per meteor quads for streak, head, flash, ring, smoke, fireball and sparks that the
    /// shader animates from the clock. No per-frame work. Presentation only.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class FuegoMeteoros : MonoBehaviour
    {
        [SerializeField, Range(1, 200)] private int meteors = 36;
        [SerializeField] private int seed = 20261210;
        private const int Sparks = 14;
        private Mesh mesh;

        public void Configure(int count, int randomSeed) { meteors = count; seed = randomSeed; Rebuild(); }

        private void OnEnable() => Rebuild();

        private void OnDisable()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            mesh = null;
        }

        private void Rebuild()
        {
            if (mesh == null) mesh = new Mesh { name = "Meteoros", hideFlags = HideFlags.HideAndDontSave };
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            const int kinds = 6 + Sparks;
            var random = new System.Random(seed);
            var positions = new Vector3[meteors * kinds * 4];
            var corners = new Vector2[positions.Length];
            var info = new Vector2[positions.Length];
            var indices = new int[meteors * kinds * 6];
            for (int m = 0; m < meteors; m++)
            {
                var s = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
                float phase = (float)random.NextDouble();
                for (int k = 0; k < kinds; k++)
                {
                    int v = (m * kinds + k) * 4, t = (m * kinds + k) * 6;
                    for (int c = 0; c < 4; c++)
                    {
                        positions[v + c] = s;
                        corners[v + c] = new Vector2(c & 1, c >> 1);
                        info[v + c] = new Vector2(k, phase);
                    }
                    indices[t] = v; indices[t + 1] = v + 2; indices[t + 2] = v + 1;
                    indices[t + 3] = v + 1; indices[t + 4] = v + 2; indices[t + 5] = v + 3;
                }
            }
            mesh.vertices = positions;
            mesh.uv = corners;
            mesh.uv2 = info;
            mesh.triangles = indices;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
    }
}
