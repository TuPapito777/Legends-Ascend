using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Menu
{
    /// <summary>
    /// Viento sobre el protagonista del menú, solo presentación: mueve las puntas del pelo (vértices oscuros de la
    /// cabeza) sobre una copia horneada de la malla y añade dos puntas sueltas del cinturón rojo. No toca la malla,
    /// los materiales ni el rig originales.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class MenuViento : MonoBehaviour
    {
        public SkinnedMeshRenderer cuerpo;
        public Transform cabeza;
        public Transform cadera;
        public Material materialCinta;
        public Vector3 direccion = new Vector3(1f, 0.12f, -0.35f);
        public float fuerzaPelo = 0.035f;   // para un cuerpo de 1,75 m; se escala al tamaño real
        public float fuerzaCinta = 8.5f;
        private float escala = 1f;

        private Mesh horneada;
        private MeshRenderer copia;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private float[] peso;
        private bool preparado;

        private const int Tramos = 11;
        private const float Paso = 0.062f;   // x escala

        private sealed class Cinta
        {
            public Vector3 ancla;                  // local a la cadera
            public readonly Vector3[] pos = new Vector3[Tramos];
            public readonly Vector3[] antes = new Vector3[Tramos];
            public Mesh malla;
            public float desfase;
        }

        private readonly List<Cinta> cintas = new List<Cinta>();

        private void Preparar()
        {
            preparado = true;
            if (!cuerpo || !cabeza || !cadera) return;

            horneada = new Mesh { name = "Menu_CuerpoConViento" };
            horneada.MarkDynamic();
            var objeto = new GameObject("CuerpoConViento");
            objeto.transform.SetParent(cuerpo.transform, false);
            objeto.AddComponent<MeshFilter>().sharedMesh = horneada;
            copia = objeto.AddComponent<MeshRenderer>();
            copia.sharedMaterials = cuerpo.sharedMaterials;

            cuerpo.BakeMesh(horneada, true);
            escala = Mathf.Clamp(cuerpo.bounds.size.y / 1.75f, 0.3f, 2f);
            var rojo = ClasificarPelo();
            cuerpo.forceRenderingOff = true;
            CrearCintas(rojo);
        }

        // Peso por vértice según la pose inicial: pelo = oscuro, por encima del cuello y fuera de la cara.
        private Color ClasificarPelo()
        {
            var v = horneada.vertices;
            var uv = horneada.uv;
            peso = new float[v.Length];
            var centro = cabeza.position + Vector3.up * (0.09f * escala);
            var frente = transform.forward;
            var sumaRojo = Vector3.zero;
            int cuantos = 0;
            var materiales = cuerpo.sharedMaterials;
            for (int s = 0; s < horneada.subMeshCount; s++)
            {
                var textura = Legible(materiales.Length > 0 ? materiales[Mathf.Min(s, materiales.Length - 1)] : null);
                if (!textura) continue;
                foreach (int i in horneada.GetTriangles(s))
                {
                    if (peso[i] > 0f || i >= uv.Length) continue;
                    var color = textura.GetPixelBilinear(uv[i].x, uv[i].y);
                    var p = cuerpo.transform.TransformPoint(v[i]);
                    if (color.r > 0.25f && color.r > color.g * 1.8f && color.r > color.b * 1.6f && Mathf.Abs(p.y - cadera.position.y) < 0.3f * escala)
                    {
                        sumaRojo += new Vector3(color.r, color.g, color.b);
                        cuantos++;
                        continue;
                    }
                    float luz = color.r * 0.3f + color.g * 0.59f + color.b * 0.11f;
                    var desde = p - centro;
                    bool cara = Vector3.Dot(desde, frente) > 0.05f * escala && p.y < centro.y + 0.07f * escala;
                    if (luz < 0.22f && p.y > cabeza.position.y - 0.03f * escala && desde.magnitude < 0.42f * escala && !cara)
                        peso[i] = Mathf.InverseLerp(0.07f * escala, 0.24f * escala, desde.magnitude);
                }
                Destroy(textura);
            }
            if (cuantos == 0) return new Color(0.55f, 0.07f, 0.08f);
            var medio = sumaRojo / cuantos;
            return new Color(medio.x, medio.y, medio.z);
        }

        private static Texture2D Legible(Material material)
        {
            if (!material) return null;
            Texture origen = null;
            foreach (var nombre in new[] { "_BaseMap", "_MainTex", "_BaseColorMap", "_Albedo" })
                if (material.HasProperty(nombre) && (origen = material.GetTexture(nombre))) break;
            if (!origen) return null;
            var rt = RenderTexture.GetTemporary(512, 512, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(origen, rt);
            var anterior = RenderTexture.active;
            RenderTexture.active = rt;
            var copiaTextura = new Texture2D(512, 512, TextureFormat.RGBA32, false);
            copiaTextura.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
            copiaTextura.Apply();
            RenderTexture.active = anterior;
            RenderTexture.ReleaseTemporary(rt);
            return copiaTextura;
        }

        private void CrearCintas(Color color)
        {
            if (!materialCinta) return;
            var material = new Material(materialCinta);
            material.SetColor("_Color", color);
            for (int c = 0; c < 2; c++)
            {
                var ancla = cadera.position + (transform.right * (0.09f + 0.06f * c) - transform.forward * (0.12f - 0.02f * c)
                    + Vector3.up * (0.06f - 0.02f * c)) * escala;
                var cinta = new Cinta { ancla = cadera.InverseTransformPoint(ancla), desfase = c * 2.1f };
                for (int i = 0; i < Tramos; i++) cinta.pos[i] = cinta.antes[i] = ancla + Vector3.down * (Paso * escala * i);
                cinta.malla = new Mesh { name = "Menu_Cinta" + c };
                cinta.malla.MarkDynamic();
                var objeto = new GameObject("CintaSuelta" + c);
                objeto.AddComponent<MeshFilter>().sharedMesh = cinta.malla;
                objeto.AddComponent<MeshRenderer>().sharedMaterial = material;
                cintas.Add(cinta);
            }
        }

        private void LateUpdate()
        {
            if (!preparado) { if (Time.frameCount > 3) Preparar(); return; }   // deja que la pose de reposo se aplique
            if (peso == null) return;
            var viento = direccion.normalized;
            float t = Time.time;

            cuerpo.BakeMesh(horneada, true);
            horneada.GetVertices(vertices);
            var local = cuerpo.transform.InverseTransformVector(viento * (fuerzaPelo * escala));
            var arriba = cuerpo.transform.InverseTransformVector(Vector3.up * (fuerzaPelo * escala));
            float racha = 0.7f + 0.3f * Mathf.Sin(t * 0.8f) + 0.2f * Mathf.Sin(t * 2.3f);
            for (int i = 0; i < vertices.Count && i < peso.Length; i++)
            {
                float w = peso[i];
                if (w <= 0f) continue;
                var p = vertices[i];
                float onda = Mathf.Sin(t * 7.5f + p.x * 9f + p.y * 13f + p.z * 7f);
                vertices[i] = p + local * (w * w * (racha + 0.45f * onda)) + arriba * (w * w * 0.25f * Mathf.Sin(t * 5.3f + p.x * 11f));
            }
            horneada.SetVertices(vertices);
            horneada.RecalculateBounds();

            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            foreach (var cinta in cintas) Simular(cinta, viento * (fuerzaCinta * racha), t, dt);
        }

        private void Simular(Cinta c, Vector3 viento, float t, float dt)
        {
            var ancla = cadera.TransformPoint(c.ancla);
            var eje = cadera.position;
            for (int i = 1; i < Tramos; i++)
            {
                var actual = c.pos[i];
                var turbulencia = new Vector3(
                    Mathf.Sin(t * 6.1f + i * 0.9f + c.desfase),
                    Mathf.Sin(t * 8.3f + i * 1.3f + c.desfase) * 1.4f,
                    Mathf.Sin(t * 4.7f + i * 0.7f + c.desfase)) * (0.8f + i * 0.22f);
                c.pos[i] = actual + (actual - c.antes[i]) * 0.9f + (viento + turbulencia + Vector3.down * 5f) * (escala * dt * dt);
                c.antes[i] = actual;
            }
            c.pos[0] = ancla;
            for (int vuelta = 0; vuelta < 4; vuelta++)
                for (int i = 1; i < Tramos; i++)
                {
                    var tramo = c.pos[i] - c.pos[i - 1];
                    c.pos[i] = c.pos[i - 1] + tramo.normalized * (Paso * escala);
                    // fuera del cuerpo: cilindro alrededor de la cadera
                    var plano = new Vector3(c.pos[i].x - eje.x, 0f, c.pos[i].z - eje.z);
                    if (c.pos[i].y > eje.y - 0.75f * escala && plano.magnitude < 0.17f * escala)
                    {
                        var fuera = plano.normalized * (0.17f * escala);
                        c.pos[i] = new Vector3(eje.x + fuera.x, c.pos[i].y, eje.z + fuera.z);
                    }
                }

            var vert = new Vector3[Tramos * 2];
            var uvs = new Vector2[Tramos * 2];
            var tri = new int[(Tramos - 1) * 6];
            for (int i = 0; i < Tramos; i++)
            {
                float k = i / (float)(Tramos - 1);
                var dir = (c.pos[Mathf.Min(i + 1, Tramos - 1)] - c.pos[Mathf.Max(i - 1, 0)]).normalized;
                var lado = Vector3.Cross(dir, transform.forward).normalized;
                if (lado.sqrMagnitude < 0.1f) lado = Vector3.up;
                float ancho = Mathf.Lerp(0.026f, 0.015f, k) * (i == Tramos - 1 ? 0.35f : 1f) * escala;
                vert[i * 2] = c.pos[i] - lado * ancho;
                vert[i * 2 + 1] = c.pos[i] + lado * ancho;
                uvs[i * 2] = new Vector2(0f, k);
                uvs[i * 2 + 1] = new Vector2(1f, k);
            }
            for (int i = 0; i < Tramos - 1; i++)
            {
                int a = i * 2, n = i * 6;
                tri[n] = a; tri[n + 1] = a + 2; tri[n + 2] = a + 1;
                tri[n + 3] = a + 1; tri[n + 4] = a + 2; tri[n + 5] = a + 3;
            }
            c.malla.Clear();
            c.malla.vertices = vert;
            c.malla.uv = uvs;
            c.malla.triangles = tri;
            c.malla.RecalculateBounds();
        }
    }
}
