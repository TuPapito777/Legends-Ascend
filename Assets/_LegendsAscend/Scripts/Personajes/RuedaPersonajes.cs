using System;
using System.Collections;
using LegendsAscend.Combat;
using LegendsAscend.Input;
using LegendsAscend.Menu;
using LegendsAscend.UI.Radial;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Personajes
{
    // La rueda sólo comunica la elección. Cada modo conserva su propio traspaso de control.
    public sealed class RuedaPersonajes : MonoBehaviour
    {
        static RuedaPersonajes activa;
        public static bool Abierta => activa;
        public static bool Disponible => !activa && !UI.RuedaMapas.Abierta && !Demo.DemoPauseMenu.IsPaused && Time.timeScale > 0;
        RadialMenuView vista;
        RadialMenuTheme tema;
        PlayerInputReader[] lectores;
        float escala;
        int apertura;
        InputAction alt;
        bool cerrando;
        Action<Transform> elegir;
        Transform actual;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Resetear() => activa = null;

        void Awake()
        {
            alt = new InputAction("Relevo", InputActionType.Button, "<Keyboard>/leftAlt");
            alt.AddBinding("<Keyboard>/rightAlt");
        }
        void OnEnable() => alt.Enable();
        void OnDisable()
        {
            alt.Disable();
            if (activa == this) { StopAllCoroutines(); Restaurar(); }
        }
        void OnDestroy()
        {
            alt?.Dispose();
            if (tema) Destroy(tema);
        }

        public bool Pulsada => Disponible && alt.WasPressedThisFrame();
        public void Abrir(Transform origen, Action<Transform> seleccion, params Transform[] heroes)
        {
            if (!Disponible || !origen) return;
            if (!vista)
            {
                var canvas = UiKit.Canvas("RuedaPersonajes", 30000);
                canvas.transform.SetParent(transform, false);
                var panel = UiKit.Stretch(canvas.transform, "SelectorHeroes");
                panel.gameObject.SetActive(false);
                vista = panel.gameObject.AddComponent<RadialMenuView>();
                vista.theme = tema = Instantiate(Resources.Load<RadialMenuTheme>("Atlas/TintaMapa"));
                vista.theme.radius = 290;
                vista.theme.fontSize = 29;
                vista.theme.muted = new Color(.62f, .62f, .62f);
                vista.theme.backdrop = new Color(0, 0, 0, .65f);
                vista.title = "ELIGE TU HÉROE";
                vista.subtitle = "RELEVO";
                vista.closeLabel = "CERRAR  (ALT)";
                vista.deferClose = true;
                vista.onClose.AddListener(() => Cerrar(null));
            }
            activa = this;
            actual = origen;
            apertura = Time.frameCount;
            elegir = seleccion;
            vista.options.Clear();
            foreach (var hero in heroes)
            {
                if (!hero) continue;
                var pj = hero.GetComponent<PersonajeJugable>();
                var vida = hero.GetComponentInChildren<Health>(true);
                bool vivo = vida && vida.IsAlive;
                string nombre = pj ? pj.Nombre.ToUpperInvariant() : "REN";
                var opcion = new RadialMenuOption {
                    id = nombre, available = vivo,
                    label = vivo ? nombre : nombre + " · " + (nombre == "ZOE" ? "CAÍDA" : "CAÍDO"),
                    description = vivo ? (hero == origen ? "EN CONTROL\n" : "") +
                        Mathf.CeilToInt(vida.CurrentHealth) + " / " + Mathf.CeilToInt(vida.MaximumHealth) + " PV" : ""
                };
                opcion.onSelected.AddListener(() => Cerrar(hero));
                if (hero == origen) vista.initialOption = vista.options.Count;
                vista.options.Add(opcion);
            }
            escala = Time.timeScale;
            Time.timeScale = 0;
            lectores = FindObjectsByType<PlayerInputReader>(FindObjectsInactive.Exclude);
            foreach (var lector in lectores) lector.SetModalUi(true);
            UiKit.ShowCursor(true);
            vista.Open();
        }

        void Update()
        {
            if (activa != this || cerrando || apertura == Time.frameCount) return;
            if (alt.WasPressedThisFrame() || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                Cerrar(null);
        }
        void LateUpdate()
        {
            if (activa == this && (Cursor.lockState != CursorLockMode.None || !Cursor.visible))
                UiKit.ShowCursor(true);
        }
        void Cerrar(Transform destino)
        {
            if (activa != this || cerrando) return;
            cerrando = true;
            StartCoroutine(Confirmar(destino));
        }
        IEnumerator Confirmar(Transform destino)
        {
            yield return vista.FoldOut();
            var aplicar = elegir;
            bool cambia = destino && destino != actual && destino.GetComponentInChildren<Health>(true) is Health h && h.IsAlive;
            Restaurar();
            if (cambia) aplicar(destino);
        }
        void Restaurar()
        {
            activa = null;
            cerrando = false;
            elegir = null;
            if (vista) vista.gameObject.SetActive(false);
            Time.timeScale = escala;
            foreach (var lector in lectores) if (lector) lector.SetModalUi(false);
            UiKit.ShowCursor(false);
        }
    }
}
