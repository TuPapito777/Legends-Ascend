using System.Collections;
using System.Collections.Generic;
using LegendsAscend.Save;
using LegendsAscend.UI.Radial;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LegendsAscend.Menu
{
    /// <summary>
    /// Pantalla de inicio: reposo del protagonista, cámara que respira, viento, jirones de nube y aves.
    /// 12-12-2026 (petición del usuario): el texto «PRESIONA ENTER» se sustituye por el menú rueda de tinta en la esquina
    /// inferior izquierda con NUEVA PARTIDA, CARGAR PARTIDA (bloqueada sin guardado), CONTROLES, CRÉDITOS y SALIR.
    /// Controles y créditos comparten una ventana flotante. Nueva partida: cinemática de la caída
    /// (MenuInicio.Cinematica.cs) y se carga el juego. Antes del menú, intro: Ren camina hasta su pose (MenuInicio.Intro.cs).
    /// </summary>
    public sealed partial class MenuInicio : MonoBehaviour
    {
        [Header("Cámara")]
        public Camera camara;
        public Vector3 mira = new Vector3(-0.12f, -0.36f, 14f);
        public float vaiven = 0.05f;

        [Header("Protagonista")]
        public Animator protagonista;
        public AnimationClip reposo;
        [Tooltip("Impulso del salto desde la cima (Jump_Start del rig genérico).")]
        public AnimationClip salto;
        [Tooltip("Pose en el aire mientras cae (Air_Loop del rig genérico).")]
        public AnimationClip caida;

        [Header("Viento")]
        public Vector3 direccionViento = new Vector3(1f, 0.12f, -0.35f);

        [Header("Ambiente")]
        public Transform[] jirones;
        public float velocidadJirones = 2.4f;
        public float anchoJirones = 70f;
        public Transform[] aves;

        [Header("Menú rueda (valores provisionales)")]
        [Tooltip("Radio de la rueda en píxeles de referencia (1920×1080).")]
        [Range(180f, 420f)] public float radioRueda = 270f;
        [Tooltip("Centro de la rueda medido desde la esquina inferior izquierda (píxeles de referencia).")]
        public Vector2 centroRueda = new Vector2(400f, 410f);

        [Header("Nueva partida (valores provisionales)")]
        [Tooltip("Escena que se carga al empezar o cargar partida.")]
        public string escenaJuego = "Asteria_Mundo";
        [Tooltip("Retardo entre empezar el impulso y despegar de la roca (s).")]
        [Min(0f)] public float despegue = 0.22f;
        [Tooltip("Velocidad horizontal del salto (m/s).")]
        public float impulsoAdelante = 5.5f;
        [Tooltip("Velocidad vertical inicial del salto (m/s).")]
        public float impulsoArriba = 5f;
        public float gravedad = 14f;
        [Tooltip("Inclinación hacia delante en el arco del salto (grados).")]
        [Range(0f, 80f)] public float picado = 35f;
        [Min(0.1f)] public float duracionFundido = 0.9f;

        private Vector3 posicionBase;
        private PlayableGraph grafo;
        private AnimationMixerPlayable mezcla;
        private AnimationClipPlayable clipActual;
        private AnimationClip animacionActual;
        private float fundidoAnim = 1f, velocidadFundidoAnim;

        private Canvas canvas;
        private CanvasGroup grupoMenu;
        private RadialMenuView rueda;
        private GameObject ventana;
        private Text tituloVentana, detalleVentana;
        private Image negro;
        private bool saliendo;     // nueva partida o carga en marcha: la cámara deja de respirar y nada responde

        private void Start()
        {
            if (camara) posicionBase = camara.transform.position;
            if (!GetComponent<MenuAjustes>()) gameObject.AddComponent<MenuAjustes>();   // barrita de ajustes (esquina superior derecha)
            Shader.SetGlobalVector("_MenuViento", direccionViento.normalized);
            if (protagonista)
            {
                protagonista.applyRootMotion = false;
                protagonista.runtimeAnimatorController = null;
                protagonista.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                grafo = PlayableGraph.Create("MenuInicio_Protagonista");
                grafo.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                mezcla = AnimationMixerPlayable.Create(grafo, 2);
                AnimationPlayableOutput.Create(grafo, "Animacion", protagonista).SetSourcePlayable(mezcla);
                grafo.Play();
            }
            ConstruirMenu();
            ConstruirTitulo();
            PrepararAudioMenu();
            PrecargarRecuerdos();   // modelos de los recuerdos de la caída, en segundo plano
            StartCoroutine(Intro());   // Ren camina hasta su pose y luego salen título y menú (MenuInicio.Intro.cs)
        }

        // ------------------------------------------------------------------ animación (mezcla de dos clips)
        private void Reproducir(AnimationClip nuevo, float fundido)
        {
            if (!grafo.IsValid() || !nuevo) return;
            var previo = mezcla.GetInput(0);
            if (mezcla.GetInput(1).IsValid()) { var viejo = mezcla.GetInput(1); mezcla.DisconnectInput(1); viejo.Destroy(); }
            if (previo.IsValid()) { mezcla.DisconnectInput(0); mezcla.ConnectInput(1, previo, 0); }
            clipActual = AnimationClipPlayable.Create(grafo, nuevo);
            clipActual.SetApplyFootIK(false);
            mezcla.ConnectInput(0, clipActual, 0);
            animacionActual = nuevo;
            fundidoAnim = fundido <= 0f || !previo.IsValid() ? 1f : 0f;
            velocidadFundidoAnim = fundido <= 0f ? 0f : 1f / fundido;
            AplicarPesos();
        }

        private void AplicarPesos()
        {
            mezcla.SetInputWeight(0, fundidoAnim);
            if (mezcla.GetInput(1).IsValid()) mezcla.SetInputWeight(1, 1f - fundidoAnim);
        }

        private void Update()
        {
            if (grafo.IsValid() && clipActual.IsValid() && animacionActual)
            {
                // Bucle manual para clips en bucle (el reposo grabado no siempre trae loopTime); los de un solo uso se quedan en el final.
                float largo = animacionActual.length;
                bool bucle = animacionActual == reposo || animacionActual.isLooping;
                if (largo > 0.05f && clipActual.GetTime() >= largo)
                    clipActual.SetTime(bucle ? clipActual.GetTime() % largo : largo);
                if (fundidoAnim < 1f) { fundidoAnim = Mathf.Min(1f, fundidoAnim + velocidadFundidoAnim * Time.deltaTime); AplicarPesos(); }
            }

            if (ventana && ventana.activeSelf && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) CerrarVentana();
            UpdateIntro();
            UpdateCinematica();

            float t = Time.time;
            var viento = direccionViento.normalized;
            if (jirones != null)
                for (int i = 0; i < jirones.Length; i++)
                {
                    var j = jirones[i];
                    if (!j) continue;
                    var p = j.position + new Vector3(viento.x, 0f, 0f) * (velocidadJirones * (0.6f + 0.2f * (i % 4)) * Time.deltaTime);
                    if (p.x > anchoJirones) p.x = -anchoJirones;
                    if (p.x < -anchoJirones) p.x = anchoJirones;
                    j.position = p;
                }
            if (aves != null)
                for (int i = 0; i < aves.Length; i++)
                {
                    var a = aves[i];
                    if (!a) continue;
                    float radio = 45f + 11f * i, fase = t * (0.09f + 0.012f * i) + i * 1.7f;
                    var centro = new Vector3(25f - 9f * i, 6f + 2.5f * i, 190f + 14f * i);
                    var p = centro + new Vector3(Mathf.Cos(fase) * radio, Mathf.Sin(fase * 2.3f) * 2f, Mathf.Sin(fase) * radio * 0.5f);
                    var avance = p - a.position;
                    if (avance.sqrMagnitude > 1e-5f) a.rotation = Quaternion.LookRotation(avance.normalized, Vector3.up);
                    a.position = p;
                    float ala = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 4.2f + i * 2f));
                    a.localScale = new Vector3(1f, ala, 1f) * 1.6f;
                }
        }

        private void LateUpdate()
        {
            ActualizarAudioMenu();
            OcultarCierre();
            LateUpdateCinematica();
            if (!camara || saliendo || enIntro) return;   // en la intro y en el salto la cámara la lleva la corrutina
            camara.transform.position = posicionBase + Vaiven(Time.time);
            camara.transform.rotation = Quaternion.LookRotation(mira - camara.transform.position, Vector3.up);
        }

        // ------------------------------------------------------------------ menú rueda
        private void ConstruirMenu()
        {
            canvas = UiKit.Canvas("MenuInicio_Canvas", 50);   // también asegura EventSystem con Input System
            canvas.transform.SetParent(transform, false);

            var caja = UiKit.Rect(canvas.transform, "MenuRueda", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            caja.sizeDelta = Vector2.one * (radioRueda * 2f + 260f);
            caja.anchoredPosition = centroRueda;
            grupoMenu = caja.gameObject.AddComponent<CanvasGroup>();
            caja.gameObject.SetActive(false);   // la vista se construye al activarse

            var tema = ScriptableObject.CreateInstance<RadialMenuTheme>();
            tema.name = "TemaMenuInicio";
            tema.radius = radioRueda;
            tema.fontSize = 24;
            tema.backdrop = new Color(0f, 0f, 0f, 0f);   // sin velo: el paisaje se ve entero
            tema.wheelParallax = 8f;

            rueda = caja.gameObject.AddComponent<RadialMenuView>();
            rueda.theme = tema;
            rueda.title = "";   // el título es el logotipo centrado (MenuInicio.Intro.cs)
            rueda.subtitle = "";
            rueda.closeLabel = "__sin_cerrar__";   // el menú de inicio no se cierra: el botón se oculta en OcultarCierre
            rueda.closeOnSelection = false;
            bool hayPartida = SaveService.SaveExists;
            rueda.options = new List<RadialMenuOption>
            {
                Opcion("inicio.nueva", "NUEVA PARTIDA", "Empieza la aventura", true, NuevaPartida),
                Opcion("inicio.cargar", "CARGAR PARTIDA", hayPartida ? "Continúa donde lo dejaste" : "No hay partida guardada", hayPartida, CargarPartida),
                Opcion("inicio.controles", "CONTROLES", "Teclas y ratón", true, () => AbrirVentana("CONTROLES")),
                Opcion("inicio.creditos", "CRÉDITOS", "Quién hizo el juego", true, () => AbrirVentana("CRÉDITOS")),
                Opcion("inicio.salir", "SALIR", "Cerrar el juego", true, Salir),
            };
            caja.gameObject.SetActive(true);

            ConstruirVentana();

            negro = UiKit.Image(canvas.transform, "Fundido", Color.clear, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            negro.raycastTarget = false;
        }

        // La rueda del menú de inicio no tiene «cerrar»: se oculta ese botón cada vez que la vista se reconstruye.
        private void OcultarCierre()
        {
            if (!rueda) return;
            var generado = rueda.transform.Find("RadialMenu_Generated");
            var cerrar = generado ? generado.Find(rueda.closeLabel) : null;
            if (cerrar && cerrar.gameObject.activeSelf) cerrar.gameObject.SetActive(false);
        }

        private static RadialMenuOption Opcion(string id, string texto, string descripcion, bool disponible, UnityEngine.Events.UnityAction accion)
        {
            var o = new RadialMenuOption { id = id, label = texto, description = descripcion, available = disponible };
            o.onSelected.AddListener(accion);
            return o;
        }

        // Ventana flotante para controles y créditos: contenido según la opción elegida.
        private void ConstruirVentana()
        {
            ventana = UiKit.Stretch(canvas.transform, "Ventana").gameObject;
            var bloqueo = UiKit.Image(ventana.transform, "Bloqueo", new Color(0f, 0f, 0f, 0.45f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bloqueo.raycastTarget = true;   // la rueda no recibe clics mientras la ventana está abierta
            var marco = UiKit.Image(ventana.transform, "Marco", new Color(0.025f, 0.022f, 0.032f, 0.96f),
                                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-480f, -320f), new Vector2(480f, 320f));
            var borde = marco.gameObject.AddComponent<Outline>();
            borde.effectColor = new Color(0.65f, 0.025f, 0.055f, 0.9f); borde.effectDistance = new Vector2(3f, -3f);
            tituloVentana = UiKit.Text(marco.transform, "Titulo", "", 44, new Color(0.96f, 0.92f, 0.88f), TextAnchor.MiddleCenter,
                                       new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -110f), new Vector2(0f, -30f), FontStyle.Bold);
            UiKit.Image(marco.transform, "Linea", new Color(0.65f, 0.025f, 0.055f, 0.9f),
                        new Vector2(0.15f, 1f), new Vector2(0.85f, 1f), new Vector2(0f, -118f), new Vector2(0f, -114f));
            detalleVentana = UiKit.Text(marco.transform, "Contenido", "", 29, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0,0),Vector2.one,new Vector2(36,123),new Vector2(-36,-132));
            detalleVentana.supportRichText=true;
            detalleVentana.resizeTextForBestFit=true;
            detalleVentana.resizeTextMinSize=18;
            detalleVentana.resizeTextMaxSize=32;
            UiKit.Button(marco.transform, "CERRAR", 0, CerrarVentana, width: 300f, height: 64f, top: -220f);
            ventana.SetActive(false);
        }

        private void AbrirVentana(string titulo)
        {
            if (saliendo) return;
            tituloVentana.text = titulo;
            detalleVentana.text = titulo=="CRÉDITOS"
                ? "LEGENDS ASCEND\n\nCreado íntegramente por\n<size=42><b><color=#FFD693>Jhon Elmeth Quiroz Rocha</color></b></size>"
                : "<b>WASD</b>  Moverse     <b>Ratón</b>  Mirar y apuntar\n<b>Ctrl</b>  Correr o caminar     <b>Espacio</b>  Saltar (Ren ×2, Zoe ×1)     <b>Q</b>  Impulso\n<b>Clic izquierdo</b>  Atacar     <b>1 / 2</b>  Puños o espada\n<b>Z, X, C, V</b>  Habilidades según el estilo\n<b>E</b>  Interactuar     <b>I</b>  Abrir el mapa     <b>Esc</b>  Pausa\n<b>Alt</b>  Cambiar de héroe cuando estén reunidos\n\n<color=#FFD693>Importante · Marca el destino en el mapa con un clic.\nSigue la línea del minimapa para llegar.</color>";
            ventana.SetActive(true);
            var boton = ventana.GetComponentInChildren<Button>();
            if (boton) boton.Select();
        }

        private void CerrarVentana()
        {
            ventana.SetActive(false);
            rueda.Select(rueda.SelectedIndex < 0 ? 0 : rueda.SelectedIndex);   // devuelve el foco del teclado a la rueda
        }

        // ------------------------------------------------------------------ acciones
        private void NuevaPartida()
        {
            if (saliendo) return;
            saliendo = true;
            SaveService.NewGame();   // solo en memoria: el archivo se reemplaza en el próximo guardado
            IniciarMusicaCinematica();
            StartCoroutine(Salto());
        }

        private void CargarPartida()
        {
            if (saliendo || !SaveService.SaveExists) return;
            saliendo = true;
            var datos = SaveService.Load();
            string escena = datos.World != null && datos.World.HasSafePosition && Application.CanStreamedLevelBeLoaded(datos.World.SafeSceneId)
                ? datos.World.SafeSceneId : escenaJuego;
            StartCoroutine(FundirYCargar(escena, 0f));
        }

        private void Salir()
        {
            if (saliendo) return;
            saliendo = true;
            StartCoroutine(SalirTrasCierre());
        }

        private IEnumerator SalirTrasCierre()
        {
            yield return OcultarMenu();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private IEnumerator OcultarMenu()
        {
            var cierre = rueda && rueda.isActiveAndEnabled ? StartCoroutine(rueda.FoldOut()) : null;
            for (float a = 1f; a > 0f; a -= Time.unscaledDeltaTime / 0.6f)
            {
                if (grupoMenu) { grupoMenu.alpha = a; grupoMenu.interactable = false; grupoMenu.blocksRaycasts = false; }
                if (grupoTitulo) grupoTitulo.alpha = Mathf.Min(grupoTitulo.alpha, a);
                yield return null;
            }
            if (cierre != null) yield return cierre;
            if (grupoMenu) grupoMenu.gameObject.SetActive(false);
            if (grupoTitulo) { grupoTitulo.alpha = 0f; grupoTitulo.gameObject.SetActive(false); }   // sin restos del logotipo en la caída
        }

        private IEnumerator Fundir(float duracion)
        {
            if (!negro) yield break;
            negro.raycastTarget = true;
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / Mathf.Max(0.05f, duracion))
            {
                negro.color = new Color(0f, 0f, 0f, a);
                yield return null;
            }
            negro.color = Color.black;
        }

        private IEnumerator FundirYCargar(string escena, float espera)
        {
            if (espera > 0f) yield return new WaitForSeconds(espera);
            var cierre = StartCoroutine(OcultarMenu());
            yield return Fundir(duracionFundido);
            yield return cierre;
            Cargar(escena);
        }

        private static void Cargar(string escena)
        {
            if (!Application.CanStreamedLevelBeLoaded(escena))
            {
                Debug.LogError($"MenuInicio: la escena '{escena}' no está en Build Settings; no se puede cargar.");
                return;
            }
            SceneManager.LoadScene(escena);
        }

        private void OnDestroy()
        {
            if (grafo.IsValid()) grafo.Destroy();
            LiberarRecuerdos();
        }
    }
}
