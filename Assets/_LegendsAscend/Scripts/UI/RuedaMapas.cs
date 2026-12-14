using System;
using System.Collections.Generic;
using LegendsAscend.Demo;
using LegendsAscend.Input;
using LegendsAscend.Menu;
using LegendsAscend.Personajes;
using LegendsAscend.Testing;
using LegendsAscend.UI.Radial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LegendsAscend.UI
{
    /// <summary>
    /// Consulta del atlas de mundos. La rueda y el mapa comparten la misma pausa.
    /// I o el botón CERRAR la cierran; Esc también (sin abrir la pausa). Se instala sola en escenas con jugador.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public sealed class RuedaMapas : MonoBehaviour
    {
        public const string Asteria = "mapa.asteria", Fuego = "mapa.fuego", Hielo = "mapa.hielo";

        /// <summary>Mapa consultado, sin desplazamiento del jugador.</summary>
        public static event Action<string> MapaElegido;
        public static bool Abierta { get; private set; }
        static RuedaMapas instancia;
        internal static bool Guided(int zone,bool landmark) => instancia && instancia.atlas &&
            instancia.atlas.Data != null && instancia.atlas.Data.HasRoute(zone,landmark);

        Canvas canvas;
        CanvasGroup grupo;
        AudioSource salida;
        bool cerrando;
        string destino;
        bool volviendo, entrando, cerrarAlEntrar;
        float inicioEntrada;
        float inicioCierre;
        RadialMenuView vista;
        AtlasMundos atlas;
        float escalaPrevia = 1f;
        int cerradaConEsc = -1;
        ProtagonistaOrbitCamera orbit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() { instancia = null; Abierta = false; MapaElegido = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Instalar()
        {
            SceneManager.sceneLoaded -= AlCargar;
            SceneManager.sceneLoaded += AlCargar;
            AlCargar(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void AlCargar(Scene escena, LoadSceneMode modo)
        {
            if (modo != LoadSceneMode.Single || instancia) return;
            if (FindAnyObjectByType<MenuInicio>()) return;   // el menú de inicio tiene su propia rueda
            // Solo en escenas con jugador (Asteria usa la locomoción del protagonista y la cámara órbita, no PlayerInputReader).
            if (!FindAnyObjectByType<PlayerInputReader>(FindObjectsInactive.Exclude) && !FindAnyObjectByType<ProtagonistaTestLocomotion>(FindObjectsInactive.Exclude)
                && !FindAnyObjectByType<ProtagonistaOrbitCamera>(FindObjectsInactive.Exclude)) return;
            new GameObject("RuedaMapas").AddComponent<RuedaMapas>();
        }

        void Awake()
        {
            if (instancia && instancia != this) { Destroy(gameObject); return; }
            instancia = this;
            atlas = gameObject.AddComponent<AtlasMundos>();
        }

        void OnEnable()
        {
            if (!instancia) instancia = this;
            if (vista && atlas) atlas.Theme = vista.theme;
        }

        void OnDestroy()
        {
            if (instancia != this) return;
            if (Abierta) { Abierta = false; Time.timeScale = escalaPrevia <= 0f ? 1f : escalaPrevia; }
            if (vista && vista.theme) Destroy(vista.theme);
            instancia = null;
        }

        void Update()
        {
            if (instancia != this) return;
            var k = Keyboard.current;
            if (Abierta)
            {
                if (DemoPauseMenu.IsPaused) { FinalizarCierre(false); return; }
                bool salir = k != null && (k.iKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame);
                if (entrando)
                {
                    cerrarAlEntrar |= salir;
                    float p = Mathf.Clamp01((Time.unscaledTime - inicioEntrada) / .48f);
                    grupo.alpha = Mathf.SmoothStep(0,1,p/.65f);
                    atlas.AnimarEntrada(p);
                    if (p >= 1)
                    {
                        entrando = false;
                        grupo.interactable = true;
                        if (cerrarAlEntrar) Cerrar();
                    }
                    return;
                }
                if (cerrando)
                {
                    if (salir && (destino != null || volviendo)) cerrarAlEntrar = true;
                    float duracion = destino != null || volviendo ? .32f : (salida.clip ? salida.clip.length : .6f);
                    float t = Mathf.Clamp01((Time.unscaledTime - inicioCierre) / duracion);
                    bool rueda = vista.gameObject.activeSelf;
                    // El relieve debe desaparecer antes de que se vuelva transparente la niebla.
                    float fade = rueda ? t : Mathf.InverseLerp(.35f,1,t);
                    grupo.alpha = 1 - Mathf.SmoothStep(0,1,fade);
                    if (rueda) vista.Fold(t);
                    else atlas.AnimarSalida(t);
                    if (t >= 1) CompletarTransicion();
                    return;
                }
                if (salir) Cerrar();
            }
            else if (!Story.HistoriaDirector.Defeated && k != null && k.iKey.wasPressedThisFrame && !DemoPauseMenu.IsPaused && !CambioPersonaje.RuedaAbierta && !CambioPersonaje.Volando
                && !(Story.HistoriaDirector.Instance && Story.HistoriaDirector.Instance.Awakening))
                Abrir();

        }

        void LateUpdate()
        {
            if (Abierta && Cursor.lockState != CursorLockMode.None) UiKit.ShowCursor(true);
            if (cerradaConEsc == Time.frameCount) UiKit.ShowCursor(false);
        }
        public static bool ConsumeEsc => Abierta || (instancia && instancia.cerradaConEsc == Time.frameCount);

        // ------------------------------------------------------------------ abrir / cerrar
        void Abrir()
        {
            Construir();
            grupo.alpha = 1;
            grupo.interactable = true;
            Abierta = true;
            escalaPrevia = Time.timeScale;
            Time.timeScale = 0f;
            orbit = Camera.main ? Camera.main.GetComponent<ProtagonistaOrbitCamera>() : null;
            if (orbit) orbit.inputEnabled = false;
            foreach (var r in FindObjectsByType<PlayerInputReader>(FindObjectsInactive.Exclude)) r.SetModalUi(true);
            UiKit.ShowCursor(true);
            vista.Open();
        }

        void Cerrar() => Transicion(null,false);
        void Elegir(string id) => Transicion(id,false);
#if UNITY_EDITOR
        internal void QaElegir(int zone) => Elegir(zone==0?Asteria:zone==1?Hielo:Fuego);
#endif
        void Transicion(string id,bool volver)
        {
            if (!Abierta || cerrando || entrando) return;
            destino = id;
            volviendo = volver;
            cerrando = true;
            inicioCierre = Time.unscaledTime;
            grupo.interactable = false;
            if (vista.gameObject.activeSelf) vista.BeginFold();
            else atlas.PlegarOpciones();
            if (!volver && id == null && salida.clip) salida.Play();
        }

        void FinalizarCierre(bool restaurarTiempo)
        {
            cerrando = entrando = cerrarAlEntrar = volviendo = false;
            destino = null;
            if (restaurarTiempo) cerradaConEsc = Time.frameCount;
            Abierta = false;
            atlas.Ocultar();
            if (vista && vista.gameObject.activeSelf) vista.gameObject.SetActive(false);
            if (restaurarTiempo) Time.timeScale = escalaPrevia <= 0f ? 1f : escalaPrevia;   // si la pausa tomó el control, ella lo restaura
            if (orbit) orbit.inputEnabled = true;
            if (DemoPauseMenu.IsPaused) return;
            UiKit.ShowCursor(false);
            foreach (var r in FindObjectsByType<PlayerInputReader>(FindObjectsInactive.Exclude)) r.SetModalUi(false);
        }

        void CompletarTransicion()
        {
            if (destino == null && !volviendo) { FinalizarCierre(true); return; }
            cerrando = false;
            if (volviendo)
            {
                volviendo = false;
                atlas.Ocultar();
                grupo.alpha = 1;
                grupo.interactable = true;
                vista.Open();
                if (cerrarAlEntrar) { FinalizarCierre(true); return; }
                return;
            }
            var id = destino;
            destino = null;
            vista.gameObject.SetActive(false);
            entrando = true;
            atlas.Mostrar(canvas.transform, id == Hielo ? 1 : id == Fuego ? 2 : 0,
                () => Transicion(null,true), Cerrar);
            atlas.AnimarEntrada(0);
            inicioEntrada = Time.unscaledTime;
            MapaElegido?.Invoke(id);
        }

        // ------------------------------------------------------------------ interfaz
        void Construir()
        {
            if (vista) return;
            canvas = UiKit.Canvas("RuedaMapas_Canvas", 30000);   // encima del HUD; también asegura EventSystem con Input System
            canvas.transform.SetParent(transform, false);
            grupo = canvas.gameObject.AddComponent<CanvasGroup>();
            salida = gameObject.AddComponent<AudioSource>();
            salida.playOnAwake = false;
            salida.ignoreListenerPause = true;
            salida.clip = Resources.Load<AudioClip>("Atlas/CerrarMenu");
            Presentation.GananciaAudio.Aplicar(salida);
            var raiz = UiKit.Stretch(canvas.transform, "RuedaMapas_Vista");
            raiz.gameObject.SetActive(false);   // la vista se reconstruye al activarse (Open)
            vista = raiz.gameObject.AddComponent<RadialMenuView>();
            var tema = Instantiate(Resources.Load<RadialMenuTheme>("Atlas/TintaMapa"));
            atlas.Theme = tema;
            tema.name = "TemaRuedaMapas";
            tema.radius = 290f;
            tema.fontSize = 28;
            tema.backdrop = new Color(0f, 0f, 0f, 0.72f);
            vista.theme = tema;
            salida.volume = tema.openingVolume;
            vista.deferClose = true;
            vista.title = "MAPAS";
            vista.subtitle = "ELIGE UN MUNDO";
            vista.closeLabel = "CERRAR  (I)";
            vista.closeOnSelection = false;
            vista.options = new List<RadialMenuOption>
            {
                Opcion(Asteria, "ASTERIA", "Mundo central"),
                Opcion(Fuego, "FUEGO", "Volcanes y lava"),
                Opcion(Hielo, "HIELO", "Cuevas heladas"),
            };
            vista.onClose.AddListener(Cerrar);

        }

        RadialMenuOption Opcion(string id, string nombre, string descripcion)
        {
            var o = new RadialMenuOption { id = id, label = nombre, description = descripcion };
            o.onSelected.AddListener(() => Elegir(id));
            return o;
        }
    }
}
