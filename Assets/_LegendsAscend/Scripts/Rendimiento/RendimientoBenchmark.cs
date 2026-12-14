using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace LegendsAscend.Rendimiento
{
    /// <summary>
    /// Medición reproducible de la build. Solo se activa con el argumento <c>-benchmark</c>; sin él no crea nada.
    /// Mide desde la cámara de juego (punto "inicio") y desde puntos fijos opcionales
    /// <c>-benchmark-puntos "x,y,z,yaw,pitch;..."</c> con una cámara propia que copia la principal.
    /// Escribe JSON en <c>-benchmark-salida ruta</c> (o persistentDataPath) y cierra la aplicación.
    /// No mueve al jugador ni cambia reglas de juego.
    /// </summary>
    public sealed class RendimientoBenchmark : MonoBehaviour
    {
        public const float Calentamiento = 4f;
        public const int Muestras = 600;

        [Serializable] public class Punto
        {
            public string nombre; public Vector3 posicion; public float yaw, pitch; public bool camaraJuego;
            /// <summary>Si es relativo, posicion es un desplazamiento (local a la cámara inicial sin inclinación) y yaw se suma.</summary>
            public bool relativo;
        }
        [Serializable] public class Resultado
        {
            public string punto;
            public int frames;
            public double cpuMediaMs, cpuP95Ms, cpuP99Ms, fpsMedio;
            public double gpuMediaMs, gpuP95Ms, mainThreadMediaMs, renderThreadMediaMs;
            public double gcBytesMedio, triangulosMedio, batchesMedio, setPassMedio, sombrasCastersMedio;
        }
        [Serializable] public class Informe
        {
            public string version, fecha, gpu, cpu, api, calidad, motivoCalidad, escena;
            public int anchoPantalla, altoPantalla, vramMiB, ramMiB, vSync, targetFps;
            public float renderScale, lodBias, distanciaSombras;
            public bool development;
            public Escena escenaInfo = new Escena();
            public List<Resultado> resultados = new List<Resultado>();
        }
        /// <summary>Datos de la escena cargada en la build (lectura, sin cambiar nada).</summary>
        [Serializable] public class Escena
        {
            public int renderersActivos, renderersConSombra, lodGroups, skinned, sistemasParticulas, terrenos;
            public int lucesDireccionales, lucesPuntuales, lucesFoco, lucesConSombra, lucesRealtime;
            public long triangulosActivosEstimados;
            public float terrenoPixelError, terrenoDistanciaDetalle, terrenoDensidadDetalle, terrenoDistanciaArboles, terrenoBasemap;
            public float camaraFar;
            public List<string> mallasMayores = new List<string>();
        }

        private static string salida;
        private static readonly List<Punto> puntos = new List<Punto>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AlArrancar()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.FindIndex(args, a => string.Equals(a, "-benchmark", StringComparison.OrdinalIgnoreCase)) < 0) return;
            salida = Valor(args, "-benchmark-salida") ?? Path.Combine(Application.persistentDataPath, "benchmark.json");
            puntos.Clear();
            puntos.Add(new Punto { nombre = "inicio (cámara de juego)", camaraJuego = true });
            string lista = Valor(args, "-benchmark-puntos");
            if (string.IsNullOrEmpty(lista))
            {
                // Vistas por defecto, relativas a la cámara inicial: los otros tres rumbos y una vista aérea del mapa.
                puntos.Add(new Punto { nombre = "giro 90", relativo = true, yaw = 90f, pitch = 8f });
                puntos.Add(new Punto { nombre = "giro 180", relativo = true, yaw = 180f, pitch = 8f });
                puntos.Add(new Punto { nombre = "giro 270", relativo = true, yaw = 270f, pitch = 8f });
                puntos.Add(new Punto { nombre = "aérea", relativo = true, posicion = new Vector3(0f, 45f, -35f), yaw = 0f, pitch = 35f });
            }
            else
            {
                int n = 0;
                foreach (var parte in lista.Split(';'))
                {
                    var v = parte.Split(',');
                    if (v.Length < 5) continue;
                    float F(int i) => float.Parse(v[i], CultureInfo.InvariantCulture);
                    puntos.Add(new Punto { nombre = v.Length > 5 ? v[5] : "punto " + (++n), posicion = new Vector3(F(0), F(1), F(2)), yaw = F(3), pitch = F(4) });
                }
            }
            var go = new GameObject("RendimientoBenchmark");
            DontDestroyOnLoad(go);
            go.AddComponent<RendimientoBenchmark>();
        }

        private static string Valor(string[] args, string clave)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], clave, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        private IEnumerator Start()
        {
            // El jugador normal nunca entra aquí. Medir la historia desde el menú con una partida temporal.
            if (!Application.isEditor && Array.Exists(Environment.GetCommandLineArgs(),
                    a => string.Equals(a, "-benchmark-asteria", StringComparison.OrdinalIgnoreCase)))
            {
                Save.SaveService.SetDirectoryForTests(Path.Combine(Application.temporaryCachePath, "QA_Asteria", Guid.NewGuid().ToString("N")));
                Save.SaveService.NewGame();
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Asteria_Mundo");
                yield return null;
                float deadline = Time.realtimeSinceStartup + 40f;
                while (Story.HistoriaDirector.Instance && Story.HistoriaDirector.Instance.Awakening &&
                       Time.realtimeSinceStartup < deadline) yield return null;
                if (!Story.HistoriaDirector.Instance || Story.HistoriaDirector.Instance.Awakening)
                    Debug.LogError("[RendimientoBenchmark] No se completó el despertar de Ren.");
            }
            var informe = new Informe
            {
                version = Application.unityVersion,
                fecha = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                gpu = SystemInfo.graphicsDeviceName, cpu = SystemInfo.processorType, api = SystemInfo.graphicsDeviceType.ToString(),
                vramMiB = SystemInfo.graphicsMemorySize, ramMiB = SystemInfo.systemMemorySize,
                development = Debug.isDebugBuild,
                escena = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
            };
            yield return new WaitForSecondsRealtime(Calentamiento);
            informe.calidad = QualitySettings.names[QualitySettings.GetQualityLevel()];
            informe.motivoCalidad = CalidadGrafica.Motivo;
            informe.anchoPantalla = Screen.width; informe.altoPantalla = Screen.height;
            informe.vSync = QualitySettings.vSyncCount; informe.targetFps = Application.targetFrameRate;
            informe.lodBias = QualitySettings.lodBias; informe.distanciaSombras = QualitySettings.shadowDistance;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset actual)
            {
                informe.renderScale = actual.renderScale;
                informe.distanciaSombras = actual.shadowDistance;
            }

            LeerEscena(informe.escenaInfo);
            Camera propia = null;
            var inicial = Camera.main;
            Vector3 origen = inicial ? inicial.transform.position : Vector3.zero;
            float yawInicial = inicial ? inicial.transform.eulerAngles.y : 0f;
            foreach (var punto in puntos)
            {
                var principal = Camera.main;
                if (!punto.camaraJuego)
                {
                    if (!propia)
                    {
                        propia = new GameObject("Camara benchmark").AddComponent<Camera>();
                        DontDestroyOnLoad(propia.gameObject);
                        if (principal) propia.CopyFrom(principal);
                        propia.depth = 100f;
                    }
                    if (punto.relativo)
                    {
                        var giro = Quaternion.Euler(0f, yawInicial, 0f);
                        propia.transform.SetPositionAndRotation(origen + giro * punto.posicion, Quaternion.Euler(punto.pitch, yawInicial + punto.yaw, 0f));
                    }
                    else propia.transform.SetPositionAndRotation(punto.posicion, Quaternion.Euler(punto.pitch, punto.yaw, 0f));
                    if (principal && principal != propia) principal.enabled = false;
                    propia.enabled = true;
                    yield return new WaitForSecondsRealtime(1.5f); // streaming/LOD estables antes de medir
                }
                yield return Medir(punto.nombre, informe.resultados);
            }

            File.WriteAllText(salida, JsonUtility.ToJson(informe, true), new UTF8Encoding(false));
            Debug.Log("[RendimientoBenchmark] Informe escrito en " + salida);
            Application.Quit();
        }

        private static IEnumerator Medir(string nombre, List<Resultado> resultados)
        {
            var cpu = new double[Muestras];
            var gpu = new double[Muestras];
            double main = 0, render = 0, gc = 0, tri = 0, batches = 0, setPass = 0, casters = 0;
            int gpuValidos = 0;
            var timings = new FrameTiming[1];
            using var rGc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            using var rTri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using var rBatch = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            using var rSet = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            using var rCast = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
            yield return null;
            for (int i = 0; i < Muestras; i++)
            {
                yield return null;
                cpu[i] = Time.unscaledDeltaTime * 1000.0;
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
                {
                    gpu[gpuValidos++] = timings[0].gpuFrameTime;
                    main += timings[0].cpuMainThreadFrameTime;
                    render += timings[0].cpuRenderThreadFrameTime;
                }
                gc += rGc.Valid ? rGc.LastValue : 0;
                tri += rTri.Valid ? rTri.LastValue : 0;
                batches += rBatch.Valid ? rBatch.LastValue : 0;
                setPass += rSet.Valid ? rSet.LastValue : 0;
                casters += rCast.Valid ? rCast.LastValue : 0;
            }
            var r = new Resultado { punto = nombre, frames = Muestras };
            r.cpuMediaMs = Media(cpu, Muestras); r.cpuP95Ms = Percentil(cpu, Muestras, .95); r.cpuP99Ms = Percentil(cpu, Muestras, .99);
            r.fpsMedio = r.cpuMediaMs > 0 ? 1000.0 / r.cpuMediaMs : 0;
            if (gpuValidos > 0)
            {
                r.gpuMediaMs = Media(gpu, gpuValidos); r.gpuP95Ms = Percentil(gpu, gpuValidos, .95);
                r.mainThreadMediaMs = main / gpuValidos; r.renderThreadMediaMs = render / gpuValidos;
            }
            r.gcBytesMedio = gc / Muestras; r.triangulosMedio = tri / Muestras; r.batchesMedio = batches / Muestras;
            r.setPassMedio = setPass / Muestras; r.sombrasCastersMedio = casters / Muestras;
            resultados.Add(r);
        }

        private static void LeerEscena(Escena e)
        {
            var mayores = new List<KeyValuePair<long, string>>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                e.renderersActivos++;
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) e.renderersConSombra++;
                if (r is SkinnedMeshRenderer) e.skinned++;
                Mesh m = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                if (!m) continue;
                long t = 0;
                for (int i = 0; i < m.subMeshCount; i++) t += (long)m.GetIndexCount(i) / 3;
                e.triangulosActivosEstimados += t;
                if (t > 20000) mayores.Add(new KeyValuePair<long, string>(t, r.name + " / " + m.name));
            }
            mayores.Sort((a, b) => b.Key.CompareTo(a.Key));
            for (int i = 0; i < Math.Min(15, mayores.Count); i++) e.mallasMayores.Add(mayores[i].Key + " tri: " + mayores[i].Value);
            e.lodGroups = FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Length;
            e.sistemasParticulas = FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!l.enabled || !l.gameObject.activeInHierarchy) continue;
                if (l.type == LightType.Directional) e.lucesDireccionales++;
                else if (l.type == LightType.Point) e.lucesPuntuales++;
                else if (l.type == LightType.Spot) e.lucesFoco++;
                if (l.shadows != LightShadows.None) e.lucesConSombra++;
                if (!l.bakingOutput.isBaked) e.lucesRealtime++;
            }
            var terrenos = Terrain.activeTerrains;
            e.terrenos = terrenos.Length;
            if (terrenos.Length > 0)
            {
                var t = terrenos[0];
                e.terrenoPixelError = t.heightmapPixelError; e.terrenoDistanciaDetalle = t.detailObjectDistance;
                e.terrenoDensidadDetalle = t.detailObjectDensity; e.terrenoDistanciaArboles = t.treeDistance; e.terrenoBasemap = t.basemapDistance;
            }
            if (Camera.main) e.camaraFar = Camera.main.farClipPlane;
        }

        private static double Media(double[] v, int n) { double s = 0; for (int i = 0; i < n; i++) s += v[i]; return n > 0 ? s / n : 0; }
        private static double Percentil(double[] v, int n, double p)
        {
            if (n == 0) return 0;
            var copia = new double[n]; Array.Copy(v, copia, n); Array.Sort(copia);
            return copia[Math.Min(n - 1, (int)Math.Ceiling(p * n) - 1)];
        }
    }
}
