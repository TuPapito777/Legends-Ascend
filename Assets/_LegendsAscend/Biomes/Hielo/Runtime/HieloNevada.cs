using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Hielo
{
    /// <summary>Builds the flake mesh drawn by the GPU snowfall shader. Presentation only.</summary>
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class HieloNevada : MonoBehaviour
    {
        [SerializeField, Range(100, 40000)] private int flakes = 9000;
        [SerializeField] private int seed = 7;
        private Mesh mesh;

        public void Configure(int count, int randomSeed) { flakes = count; seed = randomSeed; Rebuild(); }

        private void OnEnable() => Rebuild();

        private void OnDisable()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
            mesh = null;
        }

        private void Rebuild()
        {
            if (mesh == null) mesh = new Mesh { name = "Copos", hideFlags = HideFlags.HideAndDontSave };
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            var random = new System.Random(seed);
            var positions = new Vector3[flakes * 4];
            var corners = new Vector2[flakes * 4];
            var variation = new Vector2[flakes * 4];
            var indices = new int[flakes * 6];
            for (int i = 0; i < flakes; i++)
            {
                var p = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
                var r = new Vector2((float)random.NextDouble(), (float)random.NextDouble());
                int v = i * 4;
                for (int k = 0; k < 4; k++) { positions[v + k] = p; variation[v + k] = r; corners[v + k] = new Vector2(k & 1, k >> 1); }
                int t = i * 6;
                indices[t] = v; indices[t + 1] = v + 2; indices[t + 2] = v + 1;
                indices[t + 3] = v + 1; indices[t + 4] = v + 2; indices[t + 5] = v + 3;
            }
            mesh.vertices = positions;
            mesh.uv = corners;
            mesh.uv2 = variation;
            mesh.triangles = indices;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
    }
}
