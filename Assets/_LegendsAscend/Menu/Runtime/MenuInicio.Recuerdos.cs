using System.Collections;
using System.Collections.Generic;
using LegendsAscend.Enemies.Beasts;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.UI;

namespace LegendsAscend.Menu
{
    /// <summary>
    /// Recuerdos durante la caída de Nueva partida (12-12-2026, petición del usuario). La caída dura lo que la música
    /// (27,5 s) y se corta tres veces con un glitch al ritmo del sonido «recordar» (3,7 s):
    ///  1) bioma de hielo: el yeti lanza su poder helado contra tres soldados;
    ///  2) bioma de fuego: dos dragones atacan con fuego a tres soldados;
    ///  3) bioma de fuego: Ren lanza la V contra un soldado; en los cortes la imagen se va a negro con el último segundo
    ///     de la música y empieza el juego.
    /// Los recuerdos ocurren de verdad en los biomas de la escena (Maqueta_Hielo / Maqueta_Fuego, bajo el mar de nubes)
    /// con los modelos y efectos del juego, sin IA ni daño: solo presentación. Tiempos y posiciones provisionales.
    /// </summary>
    public sealed partial class MenuInicio
    {
        [Header("Recuerdos de la caída (valores provisionales)")]
        [Tooltip("Segundo de la música en que empieza el recuerdo del yeti.")]
        public float inicioRecuerdo1 = 7.6f;
        [Tooltip("Segundo de la música en que empieza el recuerdo de los dragones. El de Ren acaba con la música.")]
        public float inicioRecuerdo2 = 15.4f;
        [Tooltip("Soldado del juego (Mejorados_V2/Soldado/Soldado_V2.prefab).")]
        public GameObject soldado;
        [Tooltip("Controller con los estados Idle/Roar/Attack del dragón (Cap1_Dragon_Prueba).")]
        public RuntimeAnimatorController controladorDragon;
        [Tooltip("Modelo de la espada de Ren (dark_fantasy_sword_3d_model).")]
        public GameObject espada;
        [Tooltip("Animación de la V (Protagonista_SkillVPowerSlash_G).")]
        public AnimationClip animacionV;
        public Material materialRecuerdo;
        [Tooltip("Centro (x, z) de cada recuerdo sobre su terreno.")]
        public Vector2 sitioHielo = new Vector2(-800f, 850f), sitioFuego = new Vector2(800f, 872f), sitioRen = new Vector2(745f, 850f);

        private const float DuracionRecordarPorDefecto = 3.68f;
        private Transform raizRecuerdos;
        private GameObject yeti;
        private Actor actorYeti;
        private AnimationClip yetiPoder, yetiReposo;
        private Material cristalHielo;
        private readonly List<Actor> soldados = new List<Actor>();
        private readonly List<GameObject> dragones = new List<GameObject>();
        private bool recuerdosListos;
        private GameObject espadaRecuerdo;
        private AudioSource fuenteRecordar;
        private RenderTexture imagenRecuerdo;
        private RawImage pantallaRecuerdo;
        private Material materialPantalla;
        private RectTransform capaCortes;
        private float inicioMusica;

        // ------------------------------------------------------------------ reloj de la música
        private const float EsperaMaximaRecuerdos = 3f;

        /// <summary>Para la intro: espera en negro a que los recuerdos estén listos.</summary>
        private IEnumerator EsperarRecuerdos()
        {
            StartCoroutine(PrepararRecuerdos());
            for (float t = 0f; !recuerdosListos && t < EsperaMaximaRecuerdos; t += Time.unscaledDeltaTime) yield return null;
        }

        private float TiempoMusica()
        {
            if (musicaCine && musicaCine.clip && musicaCine.isPlaying) return musicaCine.time;
            return Time.unscaledTime - inicioMusica;
        }

        private float FinMusica => musicaCine && musicaCine.clip ? musicaCine.clip.length : 27.5f;
        private float DuracionRecordar => fuenteRecordar && fuenteRecordar.clip ? fuenteRecordar.clip.length : DuracionRecordarPorDefecto;
        private float InicioRecuerdo3 => FinMusica - DuracionRecordar;

        private ResourceRequest pideYeti, pideDragon;

        /// <summary>Desde el menú: los modelos del yeti y el dragón se leen del disco en segundo plano.</summary>
        private void PrecargarRecuerdos()
        {
            pideYeti = Resources.LoadAsync<GameObject>("Demo/Demo_Yeti_V2");
            pideDragon = Resources.LoadAsync<GameObject>("Demo/Demo_Dragon");
        }

        /// <summary>
        /// Dibuja una vez, con una cámara propia y lejos de todo, los personajes y efectos de los recuerdos: así los
        /// shaders y las piscinas de efectos ya están listos y el corte al recuerdo no da un tirón.
        /// </summary>
        private IEnumerator Precalentar()
        {
            var lugar = new Vector3(0f, -1200f, 0f);
            var actores = new List<GameObject>();
            if (yeti) actores.Add(yeti);
            foreach (var s in soldados) actores.Add(s.Go);
            actores.AddRange(dragones);
            if (espadaRecuerdo) actores.Add(espadaRecuerdo);
            for (int i = 0; i < actores.Count; i++)
                if (actores[i]) { actores[i].transform.SetPositionAndRotation(lugar + Vector3.right * (i - actores.Count * 0.5f) * 2.5f, Quaternion.Euler(0f, 180f, 0f)); actores[i].SetActive(true); }
            raizRecuerdos.gameObject.SetActive(true);
            using (RefFx.Tint(new Color(.62f, .88f, 1f), new Color(.2f, .55f, 1f), Color.white))
            {
                RefFx.Glow(lugar, .3f, .6f, .1f, .5f);
                RefFx.Slash(lugar, Quaternion.identity, .3f, .6f, .1f, Vector3.zero, .5f);
                RefFx.Smoke(lugar, 1, .5f, .3f, Vector3.up, .5f);
                RefFx.Sparks(lugar, 2, 1f, 2f, .2f, Vector3.up, .5f, .05f);
                RefFx.ForceWave(lugar, Quaternion.identity, .3f, .6f, .1f, Vector3.zero, .5f, true);
                RefFx.Ring(lugar, Vector3.up, .2f, .5f, .1f, true, .5f, false);
                RefFx.Flash(lugar, 1f, 1f, .05f);
                RefFx.Flare(lugar, 1f, .05f, .5f);
                RefFx.Converge(lugar, .5f, 1, .1f);
            }
            if (cristalHielo) IceCrystals.Spawn(lugar, Vector3.up, .5f, .2f, cristalHielo, .02f, .05f, .02f);
            var go = new GameObject("Camara_Precalentar");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(camara);
            cam.enabled = false;
            cam.targetTexture = imagenRecuerdo;
            cam.transform.SetPositionAndRotation(lugar + new Vector3(0f, 1.5f, -14f), Quaternion.LookRotation(Vector3.forward));
            yield return null;
            reloj.Restart();
            cam.Render();
            Medir("precalentar 1");
            yield return null;
            cam.Render();
            Medir("precalentar 2");
            Destroy(go);
            foreach (var a in actores) if (a) a.SetActive(false);
            raizRecuerdos.gameObject.SetActive(false);
        }

        /// <summary>Copia inactiva instanciada fuera del hilo principal (InstantiateAsync) y preparada para mirar.</summary>
        private IEnumerator CrearActor(GameObject plantilla, string nombre, List<GameObject> salida)
        {
            var op = InstantiateAsync(plantilla, raizRecuerdos);
            while (!op.isDone) yield return null;
            reloj.Restart();
            if (op.Result != null && op.Result.Length > 0) salida.Add(Preparar(op.Result[0], nombre));
            Medir(nombre);
        }

        // ------------------------------------------------------------------ preparación (repartida en varios fotogramas)
        private bool preparandoRecuerdos;

        /// <summary>
        /// Se lanza al empezar la intro, con la pantalla aún en negro (la intro espera a que acabe, como mucho
        /// <see cref="EsperaMaximaRecuerdos"/>): cualquier coste de cargar y precalentar queda oculto.
        /// </summary>
        private IEnumerator PrepararRecuerdos()
        {
            if (preparandoRecuerdos) yield break;
            preparandoRecuerdos = true;
            fuenteRecordar = CrearFuenteMenu("Audio_Recuerdos", "Recordar", false, 1f);
            Presentation.GananciaAudio.Aplicar(fuenteRecordar);
            if (fuenteRecordar.clip) fuenteRecordar.clip.LoadAudioData();
            terrenosEscena = FindObjectsByType<Terrain>(FindObjectsInactive.Include);

            raizRecuerdos = new GameObject("Recuerdos").transform;
            raizRecuerdos.gameObject.SetActive(false);   // nada se despierta hasta su recuerdo
            yield return null;

            // Carga ya pedida desde el menú; instanciación asíncrona y un actor por fotograma: la caída no da tirones.
            if (pideYeti == null) PrecargarRecuerdos();
            var creados = new List<GameObject>();
            while (!pideYeti.isDone) yield return null;
            var plantillaYeti = pideYeti.asset as GameObject;
            if (plantillaYeti)
            {
                var especial = plantillaYeti.GetComponentInChildren<YetiFrostSpecial>(true);
                if (especial) { yetiPoder = especial.Clip; cristalHielo = especial.CrystalMaterial; }
                var an = plantillaYeti.GetComponentInChildren<Animator>(true);
                if (an && an.runtimeAnimatorController)
                    foreach (var c in an.runtimeAnimatorController.animationClips) if (c && c.name.Contains("Idle")) { yetiReposo = c; break; }
                yield return CrearActor(plantillaYeti, "Recuerdo_Yeti", creados);
                if (creados.Count > 0) { yeti = creados[0]; actorYeti = new Actor(yeti); }
            }
            yield return null;

            for (int i = 0; i < 3 && soldado; i++)
            {
                creados.Clear();
                yield return CrearActor(soldado, "Recuerdo_Soldado_" + i, creados);
                if (creados.Count > 0) soldados.Add(new Actor(creados[0], true));   // con su controller del juego
                yield return null;
            }

            while (!pideDragon.isDone) yield return null;
            var plantillaDragon = pideDragon.asset as GameObject;
            for (int i = 0; i < 2 && plantillaDragon; i++)
            {
                creados.Clear();
                yield return CrearActor(plantillaDragon, "Recuerdo_Dragon_" + i, creados);
                if (creados.Count == 0) continue;
                var an = creados[0].GetComponentInChildren<Animator>(true);
                if (an && controladorDragon) an.runtimeAnimatorController = controladorDragon;
                dragones.Add(creados[0]);
                yield return null;
            }
            if (espada)
            {
                creados.Clear();
                yield return CrearActor(espada, "Recuerdo_Espada", creados);
                if (creados.Count > 0) espadaRecuerdo = creados[0];
            }
            PrepararImagenRecuerdo();
            yield return Precalentar();
            recuerdosListos = true;
        }

        private static readonly System.Diagnostics.Stopwatch reloj = new System.Diagnostics.Stopwatch();
        [System.Diagnostics.Conditional("RECUERDOS_MEDIR")]
        private static void Medir(string paso) { Debug.Log("[Recuerdos] " + paso + " " + reloj.ElapsedMilliseconds + " ms"); reloj.Restart(); }

        /// <summary>Copia del personaje solo para mirar: sin IA, sin vida, sin colisiones ni barras.</summary>
        private GameObject Preparar(GameObject go, string nombre)
        {
            go.name = nombre;   // bajo la raíz apagada: nadie ha hecho Awake aún
            // Varias vueltas: primero los scripts de los que no depende nadie (RequireComponent).
            for (int vuelta = 0; vuelta < 6; vuelta++)
            {
                var todos = go.GetComponentsInChildren<MonoBehaviour>(true);
                if (todos.Length == 0) break;
                foreach (var mb in todos)
                    if (mb && !Requerido(mb, todos)) DestroyImmediate(mb);
            }
            // Un solo nivel de detalle fijo: el primero con malla válida. (El LOD0 de Soldado_V2 apunta a una malla que
            // falta en el proyecto y lo dejaba invisible de cerca.) Se apaga el renderer, no su objeto, y Destroy diferido.
            foreach (var lg in go.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = lg.GetLODs();
                int elegido = -1;
                for (int i = 0; i < lods.Length && elegido < 0; i++)
                {
                    bool valido = lods[i].renderers.Length > 0;
                    foreach (var r in lods[i].renderers) valido &= MallaValida(r);
                    if (valido) elegido = i;
                }
                for (int i = 0; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r) r.enabled = i == elegido;
                Destroy(lg);
            }
            foreach (var cc in go.GetComponentsInChildren<CharacterController>(true)) DestroyImmediate(cc);
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var an in go.GetComponentsInChildren<Animator>(true)) { an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            go.SetActive(false);
            return go;
        }

        private static bool MallaValida(Renderer r)
        {
            if (!r) return false;
            if (r is SkinnedMeshRenderer smr) return smr.sharedMesh;
            var mf = r.GetComponent<MeshFilter>();
            return !mf || mf.sharedMesh;
        }

        private static bool Requerido(Component c, MonoBehaviour[] todos)
        {
            var tipo = c.GetType();
            foreach (var o in todos)
            {
                if (!o || o == c || o.gameObject != c.gameObject) continue;
                foreach (RequireComponent rc in o.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                    if ((rc.m_Type0 != null && rc.m_Type0.IsAssignableFrom(tipo)) || (rc.m_Type1 != null && rc.m_Type1.IsAssignableFrom(tipo)) || (rc.m_Type2 != null && rc.m_Type2.IsAssignableFrom(tipo)))
                        return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ recuerdo genérico: entrada y salida con glitch
        /// <summary>
        /// Corta al recuerdo n (0 hielo, 1 fuego, 2 Ren). Devuelve el control a la caída tal como estaba, salvo el último,
        /// que acaba en negro.
        /// </summary>
        private IEnumerator Recuerdo(int n)
        {
            float duracion = DuracionRecordar;
            if (fuenteRecordar && fuenteRecordar.clip) fuenteRecordar.Play();
            var camPos = camara.transform.position; var camRot = camara.transform.rotation; float fov = camara.fieldOfView;
            float nearClip = camara.nearClipPlane;
            ActivarPantallaRecuerdo(n == 0 ? new Color(0.72f, 0.86f, 1f) : new Color(1f, 0.8f, 0.62f));

            // Entrada: la caída se rompe en glitch y, en el pico, salta al recuerdo.
            for (float u = 0f; u < 0.16f; u += Time.unscaledDeltaTime) { Glitch(1f - (0.16f - u) * 2f); yield return null; }
            reloj.Restart();
            Mundos(n == 0 ? "Maqueta_Hielo" : "Maqueta_Fuego", true);
            Terrenos(n == 0 ? "Terreno_Nieve" : "Terreno_Ceniza");
            CieloCaida(false);
            Medir("entrada " + n);
            camara.nearClipPlane = 0.1f;

            IEnumerator escena = n == 0 ? EscenaYeti(duracion - 0.16f) : n == 1 ? EscenaDragones(duracion - 0.16f) : EscenaRen(duracion - 0.16f);
            while (escena.MoveNext()) { if (saltarCinematica) break; yield return escena.Current; }

            Time.timeScale = 1f;
            if (n == 2 || saltarCinematica) yield break;   // el último acaba en negro: la carga la hace Salto

            // Salida: glitch fuerte y vuelta a la caída en el mismo punto.
            Mundos(n == 0 ? "Maqueta_Hielo" : "Maqueta_Fuego", false);
            Terrenos(null);
            LimpiarEscena();
            CieloCaida(true);
            camara.transform.SetPositionAndRotation(camPos, camRot);
            camara.fieldOfView = fov; camara.nearClipPlane = nearClip;
            for (float u = 0f; u < 0.3f; u += Time.unscaledDeltaTime) { Glitch(1f - u / 0.3f); yield return null; }
            DesactivarPantallaRecuerdo();
        }

        private void Mundos(string raiz, bool visibles)
        {
            var go = GameObject.Find(raiz);
            if (go) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = visibles;
        }

        /// <summary>Mar de nubes, jirones y líneas de viento: fuera durante el recuerdo (allí abajo se ve el cielo).</summary>
        private void CieloCaida(bool visible)
        {
            var ambiente = GameObject.Find("Menu_Ambiente");
            if (ambiente)
                foreach (Transform h in ambiente.transform)
                    if (h.name.StartsWith("MarDeNubes_")) { var r = h.GetComponent<Renderer>(); if (r) r.enabled = visible; }
            foreach (var j in jironesVuelo) if (j) j.gameObject.SetActive(visible);
            if (lineasViento) lineasViento.gameObject.SetActive(visible);
            if (prota) foreach (var r in prota.GetComponentsInChildren<Renderer>(true)) r.enabled = visible || recuerdoRen;
        }

        private bool recuerdoRen;

        private void LimpiarEscena()
        {
            if (yeti) yeti.SetActive(false);
            foreach (var d in dragones) if (d) d.SetActive(false);
            foreach (var s in soldados) s.Mostrar(false);
        }

        // ------------------------------------------------------------------ pantalla del recuerdo (glitch)
        private void PrepararImagenRecuerdo()
        {
            int w = Mathf.Max(320, Screen.width), h = Mathf.Max(180, Screen.height);
            if (imagenRecuerdo && imagenRecuerdo.width == w && imagenRecuerdo.height == h) return;
            if (imagenRecuerdo) { imagenRecuerdo.Release(); Destroy(imagenRecuerdo); }
            imagenRecuerdo = new RenderTexture(w, h, 24, RenderTextureFormat.Default) { name = "Recuerdo" };
            imagenRecuerdo.Create();
        }

        private void ActivarPantallaRecuerdo(Color tinte)
        {
            if (!materialRecuerdo || !canvas) return;
            PrepararImagenRecuerdo();
            if (!pantallaRecuerdo)
            {
                var go = new GameObject("PantallaRecuerdo", typeof(RectTransform), typeof(RawImage));
                var r = (RectTransform)go.transform;
                r.SetParent(canvas.transform, false);
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
                pantallaRecuerdo = go.GetComponent<RawImage>();
                pantallaRecuerdo.raycastTarget = false;
                materialPantalla = new Material(materialRecuerdo);
                pantallaRecuerdo.material = materialPantalla;
            }
            pantallaRecuerdo.texture = imagenRecuerdo;
            materialPantalla.SetColor("_Tinte", tinte);
            materialPantalla.SetFloat("_Oscuro", 0f);
            pantallaRecuerdo.gameObject.SetActive(true);
            pantallaRecuerdo.transform.SetAsLastSibling();
            if (negro) negro.transform.SetAsLastSibling();
            camara.targetTexture = imagenRecuerdo;
        }

        private void DesactivarPantallaRecuerdo()
        {
            camara.targetTexture = null;
            if (pantallaRecuerdo) pantallaRecuerdo.gameObject.SetActive(false);
        }

        private void Glitch(float g) { if (materialPantalla) materialPantalla.SetFloat("_Glitch", Mathf.Clamp01(g)); }
        private void Oscuro(float o) { if (materialPantalla) materialPantalla.SetFloat("_Oscuro", Mathf.Clamp01(o)); }

        /// <summary>Glitch del recuerdo según su tiempo: roto al entrar y al salir, con tirones sueltos en medio.</summary>
        private float CurvaGlitch(float u, float d)
        {
            float entrada = 1f - Mathf.SmoothStep(0f, 1f, u / 0.45f);
            float salida = Mathf.SmoothStep(0f, 1f, (u - (d - 0.35f)) / 0.3f);
            float tiron = Mathf.PerlinNoise(u * 7f, 3.1f) > 0.72f ? 0.55f : 0.08f;
            return Mathf.Max(Mathf.Max(entrada, salida), tiron);
        }

        // ------------------------------------------------------------------ utilidades de escena
        private static Terrain[] terrenosEscena = new Terrain[0];

        /// <summary>Solo el terreno del recuerdo se dibuja; en la caída ninguno (quedan bajo el mar de nubes).</summary>
        private static void Terrenos(string visible)
        {
            foreach (var t in terrenosEscena) if (t) t.enabled = visible != null && t.name == visible;
        }

        private static Terrain TerrenoBajo(Vector2 xz)
        {
            foreach (var t in terrenosEscena)
            {
                var o = t.transform.position; var s = t.terrainData.size;
                if (xz.x >= o.x && xz.x <= o.x + s.x && xz.y >= o.z && xz.y <= o.z + s.z) return t;
            }
            return null;
        }

        private static Vector3 Suelo(Vector3 p)
        {
            var t = TerrenoBajo(new Vector2(p.x, p.z));
            return t ? new Vector3(p.x, t.SampleHeight(p) + t.transform.position.y, p.z) : p;
        }

        private static Vector3 Curva(IList<Vector3> k, float u01)
        {
            int n = k.Count - 1;
            float x = Mathf.Clamp01(u01) * n;
            int i = Mathf.Min((int)x, n - 1);
            float f = x - i;
            var p0 = k[Mathf.Max(i - 1, 0)]; var p1 = k[i]; var p2 = k[i + 1]; var p3 = k[Mathf.Min(i + 2, n)];
            return 0.5f * (2f * p1 + (p2 - p0) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f * f + (3f * p1 - p0 - 3f * p2 + p3) * f * f * f);
        }

        /// <summary>Cámara de cine: recorrido suave por claves y mirada suavizada al objetivo.</summary>
        private void CamaraCine(IList<Vector3> claves, float u01, Vector3 objetivo, float dt, float primera)
        {
            var pos = Curva(claves, Mathf.SmoothStep(0f, 1f, u01));
            camara.transform.position = pos;
            var giro = Quaternion.LookRotation(objetivo - pos, Vector3.up);
            camara.transform.rotation = primera > 0f ? giro : Quaternion.Slerp(camara.transform.rotation, giro, 1f - Mathf.Exp(-6f * dt));
        }

        private static Transform BuscarHueso(GameObject go, string nombre)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == nombre) return t;
            return null;
        }

        // ------------------------------------------------------------------ 1) el yeti contra tres soldados (hielo)
        private IEnumerator EscenaYeti(float d)
        {
            var c = Suelo(new Vector3(sitioHielo.x, 0f, sitioHielo.y));
            var dir = Vector3.back;                    // el yeti mira al sur, hacia los soldados
            var lado = Vector3.Cross(Vector3.up, dir);
            raizRecuerdos.gameObject.SetActive(true);
            var posYeti = Suelo(c - dir * 6.5f);
            if (yeti) { yeti.transform.SetPositionAndRotation(posYeti, Quaternion.LookRotation(dir)); yeti.SetActive(true); }
            actorYeti?.Reproducir(yetiReposo, 0f);
            ColocarSoldados(c + dir * 5.5f, -dir, lado);

            float escala = yeti ? yeti.transform.lossyScale.y : 1f;
            var manoYeti = yeti ? BuscarHueso(yeti, "Left_Hand") : null;
            // Medidas del poder como en el juego (YetiFrostSpecial): absolutas, no escaladas con el yeti.
            var claves = new List<Vector3>
            {
                c + dir * 8.5f + lado * 1.6f + Vector3.up * 1.1f,  // a la espalda de los soldados, el yeti cargando al fondo
                c + dir * 8f + lado * 4.5f + Vector3.up * 1.3f,
                c + dir * 3f + lado * 7f + Vector3.up * 1.6f,      // de costado: la ola de hielo cruza la pantalla
                c + dir * 7f + lado * 7.5f + Vector3.up * 2.4f,    // se abre para ver a los soldados salir despedidos
            };
            float s = 0f, siguienteFx = 0f, frente = 0f; int siguientePico = 0;
            bool lanzado = false, impacto = false;
            var golpeados = new bool[soldados.Count];
            var origen = posYeti + dir * 1.2f;
            float alcance = Vector3.Dot(c + dir * 5.5f - origen, dir) + 1.5f;
            camara.fieldOfView = 40f;
            for (float u = 0f; u < d; u += Time.unscaledDeltaTime)
            {
                // cámara lenta desde el impacto hasta que los soldados caen
                Time.timeScale = Mathf.Lerp(1f, 0.32f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.2f, 1.45f, u)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.7f, 3.2f, u))));
                float dt = Time.deltaTime; s += dt;
                Glitch(CurvaGlitch(u, d));
                var manos = manoYeti ? manoYeti.position : posYeti + Vector3.up * 2f * escala;
                if (!lanzado && s > 0.05f) { lanzado = true; actorYeti?.Reproducir(yetiPoder, 0.1f); }
                if (!impacto && s < 1.1f && Time.time >= siguienteFx)
                {
                    float k = s / 1.1f;
                    siguienteFx = Time.time + Mathf.Lerp(0.12f, 0.04f, k);
                    using (RefFx.Tint(new Color(.62f, .88f, 1f), new Color(.2f, .55f, 1f), Color.white))
                    {
                        var rot = Quaternion.LookRotation(dir) * Quaternion.Euler(Random.Range(-60f, 60f), Random.Range(0f, 360f), Random.Range(0f, 180f));
                        RefFx.Slash(manos, rot, .4f * escala, Mathf.Lerp(.9f, 1.8f, k) * escala, .25f, Vector3.zero, .8f + k * .6f);
                        RefFx.Glow(manos, .3f * escala, Mathf.Lerp(.6f, 1.6f, k) * escala, .15f, .5f + k * .6f);
                        if (Random.value < .5f) RefFx.Converge(manos, 1.8f * escala, 4, .3f);
                        RefFx.Smoke(posYeti + Vector3.up * .2f, 2, 1.2f * escala, 1f, Vector3.up * .3f, 1.4f * escala);
                    }
                }
                if (!impacto && s >= 1.1f)
                {
                    impacto = true;
                    using (RefFx.Tint(new Color(.62f, .88f, 1f), new Color(.2f, .55f, 1f), Color.white))
                    {
                        RefFx.Flash(manos, 8f, 14f, .25f);
                        RefFx.Flare(manos, 5f, .3f, 1.4f);
                        RefFx.ForceWave(manos, Quaternion.LookRotation(dir), .6f * escala, 3.5f * escala, .45f, dir * 12f, 1.3f, true);
                        RefFx.Ring(posYeti + Vector3.up * .05f, Vector3.up, .5f, 6f * escala, .5f, true, 1.2f, false);
                        RefFx.Smoke(posYeti + dir * 2f * escala + Vector3.up * .5f, 22, 2f * escala, 1.8f, dir * 4f + Vector3.up * .6f, 2f * escala);
                        RefFx.Sparks(manos, 30, 6f, 16f, .5f, dir, .8f, .06f);
                    }
                    if (cristalHielo) IceCrystals.Burst(posYeti + dir * 1.5f, 8, 1.8f, .8f, 1.8f, cristalHielo, 30f, 1.4f);
                    RefFx.ScreenFlash(.8f, .35f);
                }
                if (impacto && frente < alcance)
                {
                    // frente de picos de hielo hacia los soldados (se detiene justo detrás de ellos, antes de la cámara)
                    frente = Mathf.Min(alcance, frente + 26f * dt);
                    while (siguientePico * 1.1f <= frente)
                    {
                        var p = Suelo(origen + dir * (siguientePico * 1.1f));
                        if (cristalHielo)
                        {
                            IceCrystals.Spawn(p, (Vector3.up + dir * .25f).normalized, Random.Range(1.4f, 3.4f), .55f, cristalHielo, .07f, 1.3f, .5f);
                            for (int k = -1; k <= 1; k += 2)
                                IceCrystals.Spawn(Suelo(p + lado * k * 1.8f * Random.Range(.5f, .9f)), (Vector3.up + lado * k * .45f + dir * .2f).normalized, Random.Range(.9f, 2.7f), .42f, cristalHielo, .07f, 1.2f, .5f);
                        }
                        using (RefFx.Tint(new Color(.62f, .88f, 1f), new Color(.2f, .55f, 1f), Color.white)) RefFx.Smoke(p + Vector3.up * .3f, 3, 1.1f, 1.1f, Vector3.up * .5f, .8f);
                        siguientePico++;
                    }
                    for (int i = 0; i < soldados.Count; i++)
                    {
                        if (golpeados[i]) continue;
                        float hasta = Vector3.Dot(soldados[i].Raiz.position - origen, dir);
                        if (hasta > frente) continue;
                        golpeados[i] = true;
                        soldados[i].Derribar(dir * Random.Range(3f, 5f) + Vector3.up * Random.Range(6f, 8f) + lado * Random.Range(-1.5f, 1.5f), "CritBackFall");
                        var pp = soldados[i].Raiz.position + Vector3.up;
                        if (cristalHielo) IceCrystals.Burst(Suelo(pp), 6, 1f, .7f, 1.6f, cristalHielo, 35f, 1f);
                        using (RefFx.Tint(new Color(.62f, .88f, 1f), new Color(.2f, .55f, 1f), Color.white)) RefFx.Flash(pp, 4f, 6f, .2f);
                    }
                }
                foreach (var so in soldados) so.Tick(dt);
                actorYeti?.Tick(dt);
                var foco = impacto ? Vector3.Lerp(manos, c + dir * 5f + Vector3.up * 1.6f, Mathf.InverseLerp(1.5f, 2.6f, u)) : Vector3.Lerp(c + Vector3.up * 1.5f, manos, Mathf.InverseLerp(0f, 0.9f, u));
                CamaraCine(claves, u / d, foco, Time.unscaledDeltaTime, u == 0f ? 1f : 0f);
                yield return null;
            }
            Time.timeScale = 1f;
        }

        private void ColocarSoldados(Vector3 centro, Vector3 mirando, Vector3 lado)
        {
            float[] x = { -2.6f, 0.2f, 2.8f }, z = { 0.6f, -0.5f, 0.9f };
            for (int i = 0; i < soldados.Count; i++)
            {
                var p = Suelo(centro + lado * x[i] + mirando * z[i]);
                soldados[i].Colocar(p, Quaternion.LookRotation(mirando));
                soldados[i].Mostrar(true);
                soldados[i].Estado(i == 1 ? "Taunt" : "BlockIdle", 0f, Random.Range(0f, 0.6f));
            }
        }

        // ------------------------------------------------------------------ 2) dos dragones contra tres soldados (fuego)
        private IEnumerator EscenaDragones(float d)
        {
            var c = Suelo(new Vector3(sitioFuego.x, 0f, sitioFuego.y));
            var dir = Vector3.back;
            var lado = Vector3.Cross(Vector3.up, dir);
            raizRecuerdos.gameObject.SetActive(true);
            if (yeti) yeti.SetActive(false);
            var bocas = new List<Transform>();
            for (int i = 0; i < dragones.Count; i++)
            {
                var dr = dragones[i];
                var p = Suelo(c - dir * 7.5f + lado * (i == 0 ? -4.2f : 4.2f));
                dr.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(c + dir * 5f - p, Vector3.up)));
                dr.SetActive(true);
                var an = dr.GetComponentInChildren<Animator>();
                if (an) { an.speed = 1f; an.Play("Roar", 0, i * 0.15f); }
                Transform boca = null;
                foreach (var t in dr.GetComponentsInChildren<Transform>(true)) if (t.name.Contains("Head")) { boca = t; break; }
                bocas.Add(boca ? boca : dr.transform);
            }
            ColocarSoldados(c + dir * 5f, -dir, lado);
            var claves = new List<Vector3>
            {
                c + dir * 8.5f + lado * 5f + Vector3.up * 1.5f,  // por encima del hombro de los soldados, los dragones rugiendo
                c + dir * 5f - lado * 6f + Vector3.up * 1.6f,
                c - dir * 1.5f - lado * 8.5f + Vector3.up * 2.2f, // de costado: el fuego cruza la pantalla
                c + dir * 4f - lado * 5f + Vector3.up * 1.6f,    // cerca de los soldados derribados, los dragones al fondo
            };
            var naranja = new Color(1f, .55f, .15f); var rojo = new Color(.9f, .12f, .02f); var nucleo = new Color(1f, .92f, .6f);
            float s = 0f, siguienteFx = 0f; bool ataque = false;
            var golpeados = new bool[soldados.Count];
            camara.fieldOfView = 44f;
            for (float u = 0f; u < d; u += Time.unscaledDeltaTime)
            {
                Time.timeScale = Mathf.Lerp(1f, 0.35f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.3f, 1.6f, u)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.8f, 3.3f, u))));
                float dt = Time.deltaTime; s += dt;
                Glitch(CurvaGlitch(u, d));
                if (!ataque && s > 0.75f)
                {
                    ataque = true;
                    for (int i = 0; i < dragones.Count; i++) { var an = dragones[i].GetComponentInChildren<Animator>(); if (an) an.CrossFade(i == 0 ? "Attack1" : "Attack2", 0.12f, 0, 0f); }
                }
                // aliento de fuego de los dos dragones hacia los soldados
                if (ataque && s < 2.4f && Time.time >= siguienteFx)
                {
                    siguienteFx = Time.time + 0.05f;
                    for (int i = 0; i < bocas.Count; i++)
                    {
                        var dr = dragones[i].transform;
                        var boca = bocas[i].position + dr.forward * 0.6f * dr.lossyScale.y;
                        var hacia = (c + dir * 5f + Vector3.up * 0.8f - boca).normalized;
                        using (RefFx.Tint(naranja, rojo, nucleo))
                        {
                            RefFx.Glow(boca, .6f, 1.8f, .12f, 1.5f);
                            RefFx.Smoke(boca + hacia * Random.Range(1f, 7f), 4, 2f, .7f, hacia * 10f + Vector3.up * .8f, 1.2f);
                            RefFx.Sparks(boca, 12, 9f, 20f, .5f, hacia, .3f, .08f);
                            if (Random.value < .5f) RefFx.ForceWave(boca, Quaternion.LookRotation(hacia), .4f, 2.8f, .45f, hacia * 15f, 1.3f, true);
                            if (Random.value < .2f) RefFx.Flash(boca, 4f, 6f, .1f);
                        }
                    }
                }
                if (ataque && s > 1.15f)
                    for (int i = 0; i < soldados.Count; i++)
                    {
                        if (golpeados[i] || s < 1.15f + i * 0.12f) continue;
                        golpeados[i] = true;
                        var pp = soldados[i].Raiz.position + Vector3.up;
                        soldados[i].Derribar(dir * Random.Range(2f, 3.5f) + Vector3.up * Random.Range(5f, 6.5f) + lado * Random.Range(-1.5f, 1.5f), "CritBackFall");
                        using (RefFx.Tint(naranja, rojo, nucleo))
                        {
                            RefFx.Flash(pp, 6f, 8f, .25f);
                            RefFx.Smoke(pp, 10, 1.6f, 1.2f, Vector3.up * 1.5f, 1f);
                            RefFx.Sparks(pp, 24, 4f, 10f, .6f, Vector3.up, 1f, .06f);
                        }
                    }
                foreach (var so in soldados) so.Tick(dt);
                var foco = Vector3.Lerp(c - dir * 7.5f + Vector3.up * 2.2f, c + dir * 6.5f + Vector3.up * 0.7f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.9f, 2.6f, u)));
                CamaraCine(claves, u / d, foco, Time.unscaledDeltaTime, u == 0f ? 1f : 0f);
                yield return null;
            }
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ 3) Ren lanza la V contra un soldado (fuego)
        private IEnumerator EscenaRen(float d)
        {
            recuerdoRen = true;
            var c = Suelo(new Vector3(sitioRen.x, 0f, sitioRen.y));
            var dir = Vector3.forward;                   // Ren mira al norte, al volcán
            var lado = Vector3.Cross(Vector3.up, dir);
            raizRecuerdos.gameObject.SetActive(true);
            if (yeti) yeti.SetActive(false);
            foreach (var dr in dragones) if (dr) dr.SetActive(false);
            for (int i = 0; i < soldados.Count; i++) soldados[i].Mostrar(i == 0);
            var objetivo = soldados.Count > 0 ? soldados[0] : null;
            var posSoldado = Suelo(c + dir * 4.2f);
            if (objetivo != null) { objetivo.Colocar(posSoldado, Quaternion.LookRotation(-dir)); objetivo.Estado("BlockIdle", 0f); }

            // Ren de pie con la espada, en el suelo de fuego (se acaba la caída).
            enCaidaLibre = false;
            prota.SetPositionAndRotation(c, Quaternion.LookRotation(dir));
            foreach (var r in prota.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            if (lineasViento) lineasViento.gameObject.SetActive(false);
            PonerEspada();
            Reproducir(animacionV ? animacionV : reposo, 0f);
            if (clipActual.IsValid()) clipActual.SetSpeed(1f);

            var claves = new List<Vector3>
            {
                c - dir * 3.2f + lado * 2.4f + Vector3.up * 0.6f,   // detrás de Ren, bajo, el soldado al fondo
                c - dir * 1.2f + lado * 2.6f + Vector3.up * 1.0f,   // de costado
                c + dir * 1.6f + lado * 1.7f + Vector3.up * 1.3f,   // por delante: su cara al levantar la espada
                c + dir * 2.2f + lado * 0.6f + Vector3.up * 1.7f,
            };
            var halo = new Color(1.2f, 0.08f, 3.0f); var morado = new Color(.55f, .1f, 1f); var blanco = new Color(1f, .95f, 1f);
            camara.fieldOfView = 40f;
            var manoRen = BuscarHueso(prota.gameObject, "Right_Hand");
            float siguienteFx = 0f; bool golpe = false, cortes = false, ultimo = false;
            float finCortes = d - 0.42f;   // negro justo con el último segundo de la música
            float siguienteCorte = 0f;
            for (float u = 0f; u < d; u += Time.unscaledDeltaTime)
            {
                float dt = Time.unscaledDeltaTime;
                Glitch(u < 0.45f ? 1f - u / 0.45f : cortes ? 0.12f : (Mathf.PerlinNoise(u * 7f, 5f) > 0.75f ? 0.5f : 0.06f));
                // velocidades de la V: arranque normal, carga lenta con energía, golpe rápido (fotogramas a 30 fps)
                float fot = clipActual.IsValid() ? (float)clipActual.GetTime() * 30f : 0f;
                if (clipActual.IsValid()) clipActual.SetSpeed(fot < 19f ? 1f : fot < 31f ? (u < 2.0f ? 0.22f : 1.2f) : 1.4f);
                var mano = manoRen ? manoRen.position : c + Vector3.up * 1.4f;
                if (!golpe && fot >= 19f && Time.time >= siguienteFx)
                {
                    siguienteFx = Time.time + 0.06f;
                    using (RefFx.Tint(morado, halo, blanco))
                    {
                        RefFx.Glow(mano, .3f, 1.1f, .15f, 1.2f);
                        if (Random.value < .6f) RefFx.Converge(mano, 2.2f, 5, .35f);
                        RefFx.Smoke(c + Vector3.up * .1f, 2, 1.4f, .9f, Vector3.up * .5f, 1.6f);
                    }
                }
                if (!golpe && fot >= 37f)
                {
                    golpe = true; cortes = true;
                    using (RefFx.Tint(morado, halo, blanco))
                    {
                        RefFx.Flash(mano, 10f, 12f, .2f);
                        RefFx.ForceWave(c + Vector3.up, Quaternion.LookRotation(dir), .5f, 4f, .4f, dir * 10f, 1.4f, true);
                        RefFx.Ring(c + Vector3.up * .05f, Vector3.up, .6f, 7f, .5f, true, 1.4f, false);
                    }
                    foreach (var r in prota.GetComponentsInChildren<Renderer>(true)) r.enabled = false;   // desaparece como en el juego
                    objetivo?.Estado("BlockReact", 0.05f);
                }
                if (cortes && !ultimo)
                {
                    Oscuro(Mathf.Lerp(materialPantalla ? materialPantalla.GetFloat("_Oscuro") : 0f, 0.72f, 1f - Mathf.Exp(-5f * dt)));
                    if (u >= siguienteCorte)
                    {
                        CorteSonoro(false);
                        siguienteCorte = u + Random.Range(0.035f, 0.07f);
                        CortePantalla(Random.Range(-70f, 70f) + (Random.value < .5f ? 0f : 180f), Random.Range(0.55f, 1.25f), 1f);
                        using (RefFx.Tint(morado, halo, blanco))
                            RefFx.Slash(posSoldado + Vector3.up * Random.Range(0.6f, 1.8f), Quaternion.Euler(Random.Range(-80f, 80f), Random.Range(0f, 360f), Random.Range(0f, 180f)), .3f, Random.Range(1.6f, 3.2f), .3f, Vector3.zero, 1.6f);
                    }
                    if (u >= finCortes - 0.12f)
                    {
                        ultimo = true;
                        CorteSonoro(true);
                        CortePantalla(-28f, 2.2f, 2.4f);   // el último, el más fuerte
                        objetivo?.Derribar(dir * 6f + Vector3.up * 5f, "CritBackFall");
                        RefFx.ScreenFlash(1f, .12f);
                    }
                }
                if (ultimo && u >= finCortes)
                {
                    // negro de golpe con el último segundo de la música
                    if (negro) { negro.color = Color.black; negro.transform.SetAsLastSibling(); }
                }
                objetivo?.Tick(Time.deltaTime);
                var foco = golpe ? posSoldado + Vector3.up * 1.3f : Vector3.Lerp(c + dir * 3f + Vector3.up * 1.4f, (cabeza ? cabeza.position : c + Vector3.up * 1.6f), Mathf.InverseLerp(0.9f, 1.8f, u) * (1f - Mathf.InverseLerp(2.0f, 2.3f, u)));
                CamaraCine(claves, u / d, foco, dt, u == 0f ? 1f : 0f);
                yield return null;
            }
            if (negro) negro.color = Color.black;
            if(ultimo && !saltarCinematica)yield return new WaitForSecondsRealtime(.62f);
        }

        private void PonerEspada()
        {
            if (!espada || !prota) return;
            Transform mano = null;
            foreach (var t in prota.GetComponentsInChildren<Transform>(true)) if (t.name == "Right_Hand") { mano = t; break; }
            if (!mano) return;
            // mismo encaje que la espada del jugador (RightHandSocket_Invocation)
            var socket = new GameObject("Socket_EspadaRecuerdo").transform;
            socket.SetParent(mano, false);
            socket.localPosition = new Vector3(0f, 0.0004f, 0f);
            socket.localRotation = Quaternion.Euler(15.59f, 199.56f, 8.26f);
            socket.localScale = Vector3.one * 0.01f;
            var modelo = (espadaRecuerdo ? espadaRecuerdo : Instantiate(espada)).transform;
            modelo.gameObject.SetActive(true);
            modelo.SetParent(socket, false);
            modelo.localPosition = new Vector3(0f, 0.559f, 0f);
            modelo.localRotation = Quaternion.Euler(90f, 180f, 0f);
            modelo.localScale = Vector3.one * 0.65f;
        }

        // ------------------------------------------------------------------ cortes en pantalla (V)
        private Material materialCorte;

        private void CortePantalla(float angulo, float largo, float grosor)
        {
            if (!canvas) return;
            if (!capaCortes)
            {
                capaCortes = (RectTransform)new GameObject("CortesV", typeof(RectTransform)).transform;
                capaCortes.SetParent(canvas.transform, false);
                capaCortes.anchorMin = Vector2.zero; capaCortes.anchorMax = Vector2.one; capaCortes.offsetMin = capaCortes.offsetMax = Vector2.zero;
                if (materialViento) materialCorte = new Material(materialViento);
            }
            capaCortes.SetAsLastSibling();
            if (negro) negro.transform.SetAsLastSibling();
            StartCoroutine(Corte(angulo, largo, grosor));
        }

        private IEnumerator Corte(float angulo, float largo, float grosor)
        {
            var go = new GameObject("Corte", typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(capaCortes, false);
            r.anchorMin = r.anchorMax = new Vector2(Random.Range(0.25f, 0.75f), Random.Range(0.3f, 0.7f));
            r.localRotation = Quaternion.Euler(0f, 0f, angulo);
            float ancho = 1920f * largo;
            var halo = Linea(r, new Color(0.62f, 0.12f, 1f, 0.85f), 30f * grosor);
            var nucleo = Linea(r, new Color(1f, 0.97f, 1f, 1f), 6f * grosor);
            for (float t = 0f; t < 0.06f; t += Time.unscaledDeltaTime)   // trazo rápido
            {
                float w = ancho * (t / 0.06f);
                halo.sizeDelta = new Vector2(w, halo.sizeDelta.y); nucleo.sizeDelta = new Vector2(w, nucleo.sizeDelta.y);
                yield return null;
            }
            halo.sizeDelta = new Vector2(ancho, halo.sizeDelta.y); nucleo.sizeDelta = new Vector2(ancho, nucleo.sizeDelta.y);
            var ih = halo.GetComponent<Image>(); var inu = nucleo.GetComponent<Image>();
            for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)   // brilla y se apaga
            {
                float a = 1f - t / 0.4f;
                ih.color = new Color(ih.color.r, ih.color.g, ih.color.b, 0.85f * a);
                inu.color = new Color(1f, 0.97f, 1f, a);
                yield return null;
            }
            Destroy(go);
        }

        private RectTransform Linea(Transform padre, Color color, float alto)
        {
            var go = new GameObject("Linea", typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(padre, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(0f, alto);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false; img.color = color;
            if (materialCorte) img.material = materialCorte;
            return r;
        }

        private void LiberarRecuerdos()
        {
            Time.timeScale = 1f;
            if (camara) camara.targetTexture = null;
            if (imagenRecuerdo) { imagenRecuerdo.Release(); Destroy(imagenRecuerdo); }
            foreach (var s in soldados) s.Destruir();
            actorYeti?.Destruir();
        }

        // ------------------------------------------------------------------ actor de recuerdo: clips mezclados sin controller
        private sealed class Actor
        {
            public readonly GameObject Go;
            public Transform Raiz => Go.transform;
            private readonly Animator an;
            private PlayableGraph grafoActor;
            private AnimationMixerPlayable mezclaActor;
            private AnimationClipPlayable actual;
            private AnimationClip clip;
            private float peso = 1f, velocidadPeso;
            private Vector3 velocidad;
            private bool volando;

            private readonly bool conControlador;

            /// <param name="controlador">true: se anima con su propio Animator Controller (estados por nombre);
            /// false: con clips sueltos en un PlayableGraph (el rig del soldado no admite el grafo sin su controller).</param>
            public Actor(GameObject go, bool controlador = false)
            {
                Go = go;
                an = go ? go.GetComponentInChildren<Animator>(true) : null;
                conControlador = controlador && an && an.runtimeAnimatorController;
                if (!an || conControlador) return;
                an.runtimeAnimatorController = null;
                grafoActor = PlayableGraph.Create(go.name);
                grafoActor.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                mezclaActor = AnimationMixerPlayable.Create(grafoActor, 2);
                AnimationPlayableOutput.Create(grafoActor, "Recuerdo", an).SetSourcePlayable(mezclaActor);
                grafoActor.Play();
            }

            public void Mostrar(bool si) { if (Go) Go.SetActive(si); volando = false; }

            public void Colocar(Vector3 p, Quaternion r) { if (Go) Go.transform.SetPositionAndRotation(p, r); volando = false; }

            public void Estado(string estado, float fundido, float desde = 0f)
            {
                if (!conControlador || !Go || !Go.activeInHierarchy) return;
                if (fundido <= 0f) an.Play(estado, 0, desde);
                else an.CrossFadeInFixedTime(estado, fundido, 0, desde);
            }

            public void Reproducir(AnimationClip nuevo, float fundido, float desde = 0f)
            {
                if (!grafoActor.IsValid() || !nuevo) return;
                var previo = mezclaActor.GetInput(0);
                if (mezclaActor.GetInput(1).IsValid()) { var v = mezclaActor.GetInput(1); mezclaActor.DisconnectInput(1); v.Destroy(); }
                if (previo.IsValid()) { mezclaActor.DisconnectInput(0); mezclaActor.ConnectInput(1, previo, 0); }
                actual = AnimationClipPlayable.Create(grafoActor, nuevo);
                actual.SetApplyFootIK(false);
                actual.SetTime(desde);
                mezclaActor.ConnectInput(0, actual, 0);
                clip = nuevo;
                peso = fundido <= 0f || !previo.IsValid() ? 1f : 0f;
                velocidadPeso = fundido <= 0f ? 0f : 1f / fundido;
                mezclaActor.SetInputWeight(0, peso);
                if (mezclaActor.GetInput(1).IsValid()) mezclaActor.SetInputWeight(1, 1f - peso);
            }

            /// <summary>Sale despedido por el golpe con un arco balístico hasta el suelo.</summary>
            public void Derribar(Vector3 impulso, string estadoDerribo)
            {
                velocidad = impulso; volando = true;
                Estado(estadoDerribo, 0.06f);
                if (Go && impulso.sqrMagnitude > 0.01f) Go.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(-impulso, Vector3.up));
            }

            public void Tick(float dt)
            {
                if (grafoActor.IsValid() && actual.IsValid() && clip)
                {
                    if (clip.isLooping && actual.GetTime() >= clip.length) actual.SetTime(actual.GetTime() % clip.length);
                    if (!clip.isLooping && actual.GetTime() >= clip.length) actual.SetTime(clip.length);
                    if (peso < 1f)
                    {
                        peso = Mathf.Min(1f, peso + velocidadPeso * dt);
                        mezclaActor.SetInputWeight(0, peso);
                        if (mezclaActor.GetInput(1).IsValid()) mezclaActor.SetInputWeight(1, 1f - peso);
                    }
                }
                if (!volando || !Go) return;
                velocidad += Vector3.down * 18f * dt;
                var p = Go.transform.position + velocidad * dt;
                var suelo = Suelo(p);
                if (p.y <= suelo.y && velocidad.y < 0f) { p.y = suelo.y; volando = false; }
                Go.transform.position = p;
            }

            public void Destruir() { if (grafoActor.IsValid()) grafoActor.Destroy(); }
        }
    }
}
