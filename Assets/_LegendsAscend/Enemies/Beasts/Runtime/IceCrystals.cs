using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Enemies.Beasts
{
    /// <summary>
    /// Cristales de hielo procedurales (11-12-2026) para el yeti: brotan del suelo, aguantan y se hunden.
    /// Malla hexagonal con punta generada una vez; reserva de objetos reutilizados (sin asignaciones por golpe).
    /// Solo presentación: no tienen colisión ni hacen daño.
    /// </summary>
    public sealed class IceCrystals : MonoBehaviour
    {
        struct Shard { public Transform T; public MeshRenderer R; public Vector3 Base, Dir; public float Height, Width, Age, Grow, Hold, Shrink; public bool Live; }

        static IceCrystals instance;
        static Mesh mesh;
        static Material fallback;
        readonly List<Shard> shards = new List<Shard>();
        MaterialPropertyBlock block;

#if UNITY_EDITOR
        /// <summary>
        /// En el editor el objeto (DontSave) sobrevive al salir de Play y, tras recargar scripts, sus cristales quedaban
        /// congelados en la siguiente partida. Se limpia al entrar en Play (12-12-2026).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void LimpiarRestosDelEditor()
        {
            instance = null;
            foreach (var resto in Resources.FindObjectsOfTypeAll<IceCrystals>())
                if (resto && !UnityEditor.EditorUtility.IsPersistent(resto)) Destroy(resto.gameObject);
        }
#endif

        static IceCrystals Get()
        {
            if (instance) return instance;
            var go = new GameObject("IceCrystals (VFX)") { hideFlags = HideFlags.DontSave };
            instance = go.AddComponent<IceCrystals>();
            return instance;
        }

        /// <summary>Un cristal que brota en <paramref name="at"/> hacia <paramref name="dir"/>.</summary>
        public static void Spawn(Vector3 at, Vector3 dir, float height, float width, Material mat, float grow = .09f, float hold = .9f, float shrink = .45f)
        {
            if (!Application.isPlaying) return;
            Get().Add(at, dir, height, width, mat, grow, hold, shrink);
        }

        /// <summary>Corona de cristales inclinados hacia fuera alrededor de un punto (remate del combo).</summary>
        public static void Burst(Vector3 center, int count, float radius, float minH, float maxH, Material mat, float tilt = 35f, float hold = .9f)
        {
            float off = Random.Range(0f, 360f);
            for (int i = 0; i < count; i++)
            {
                float a = (off + i * 360f / count + Random.Range(-12f, 12f)) * Mathf.Deg2Rad;
                var flat = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float r = radius * Random.Range(.35f, 1f);
                var dir = Quaternion.AngleAxis(tilt * Random.Range(.6f, 1.3f), Vector3.Cross(Vector3.up, flat)) * Vector3.up;
                float h = Random.Range(minH, maxH);
                Spawn(center + flat * r, dir, h, h * Random.Range(.22f, .32f), mat, Random.Range(.06f, .12f), hold * Random.Range(.8f, 1.2f));
            }
        }

        void Add(Vector3 at, Vector3 dir, float height, float width, Material mat, float grow, float hold, float shrink)
        {
            int idx = shards.FindIndex(s => !s.Live);
            Shard sh;
            if (idx < 0)
            {
                var go = new GameObject("Cristal") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = Mesh();
                sh = new Shard { T = go.transform, R = go.AddComponent<MeshRenderer>() };
                sh.R.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shards.Add(sh); idx = shards.Count - 1;
            }
            else sh = shards[idx];
            sh.R.sharedMaterial = mat ? mat : Fallback();
            sh.Base = at; sh.Dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.up;
            sh.Height = height; sh.Width = width; sh.Age = 0f; sh.Grow = Mathf.Max(.01f, grow); sh.Hold = hold; sh.Shrink = Mathf.Max(.01f, shrink); sh.Live = true;
            sh.T.gameObject.SetActive(true);
            sh.T.SetPositionAndRotation(at - sh.Dir * height * .15f, Quaternion.FromToRotation(Vector3.up, sh.Dir) * Quaternion.Euler(0f, Random.Range(0f, 60f), 0f));
            sh.T.localScale = new Vector3(width, .001f, width);
            shards[idx] = sh;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < shards.Count; i++)
            {
                var s = shards[i];
                if (!s.Live) continue;
                s.Age += dt;
                float k;
                if (s.Age < s.Grow) { float u = s.Age / s.Grow; k = 1f - (1f - u) * (1f - u) * (1f - u); k *= 1.08f; }   // brota con un pequeño exceso
                else if (s.Age < s.Grow + s.Hold) k = Mathf.Lerp(1.08f, 1f, Mathf.Clamp01((s.Age - s.Grow) / .08f));
                else
                {
                    float u = (s.Age - s.Grow - s.Hold) / s.Shrink;
                    if (u >= 1f) { s.Live = false; s.T.gameObject.SetActive(false); shards[i] = s; continue; }
                    k = 1f - u * u;
                    s.T.position = s.Base - s.Dir * (s.Height * (.15f + .6f * u * u));   // se hunde en el suelo
                }
                s.T.localScale = new Vector3(s.Width * Mathf.Min(1f, k + .15f), s.Height * Mathf.Max(.001f, k), s.Width * Mathf.Min(1f, k + .15f));
                shards[i] = s;
            }
        }

        static Material Fallback()
        {
            if (fallback) return fallback;
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            fallback = new Material(sh) { hideFlags = HideFlags.DontSave };
            var c = new Color(.72f, .92f, 1f, 1f);
            if (fallback.HasProperty("_BaseColor")) fallback.SetColor("_BaseColor", c);
            if (fallback.HasProperty("_Color")) fallback.SetColor("_Color", c);
            return fallback;
        }

        /// <summary>Prisma hexagonal de altura 1 (base en 0) con punta facetada; normales planas por cara.</summary>
        static Mesh Mesh()
        {
            if (mesh) return mesh;
            const int n = 6; const float body = .72f;
            var v = new List<Vector3>(); var t = new List<int>();
            Vector3 Ring(int i, float y, float r) { float a = i * Mathf.PI * 2f / n; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            void Tri(Vector3 a, Vector3 b, Vector3 c) { int s = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(s); t.Add(s + 1); t.Add(s + 2); s = v.Count; v.Add(a); v.Add(c); v.Add(b); t.Add(s); t.Add(s + 1); t.Add(s + 2); }   // doble cara
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 b0 = Ring(i, 0f, .42f), b1 = Ring(j, 0f, .42f), m0 = Ring(i, body, .5f), m1 = Ring(j, body, .5f);
                Tri(b0, m1, m0); Tri(b0, b1, m1);                                // costado
                Tri(m0, m1, new Vector3(0f, 1f, 0f));                            // punta
            }
            mesh = new Mesh { name = "IceCrystal", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy() { if (instance == this) instance = null; }
    }
}
