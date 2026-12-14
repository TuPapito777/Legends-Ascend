using System.Collections.Generic;
using LegendsAscend.Combat;
using LegendsAscend.Demo;
using LegendsAscend.Enemies;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Testing.PruebaPersonajes
{
    /// <summary>
    /// Controles de la escena Prueba_Personajes (solo presentación, no cambia el juego):
    /// F2/F3 animación anterior/siguiente de la fila, F4 antes/después, F11 enemigo extra para pelear.
    /// Al empezar hay una Criatura que no puede morir y persigue al jugador (10-12-2026, pedido del usuario).
    /// </summary>
    public sealed class PruebaPersonajesFila : MonoBehaviour
    {
        public List<PruebaPersonajesFicha> Fichas = new List<PruebaPersonajesFicha>();
        public Transform Jugador;
        public GameObject PlantillaCriatura;
        public Transform ZonaCombate;
        [Header("Criatura de prácticas (no muere)")]
        public bool EnemigoInmortal = true;
        [Range(0.05f, 0.9f), Tooltip("La vida del jugador se rellena al bajar de esta fracción.")]
        public float RellenarPorDebajo = 0.3f;
        const float VidaInagotable = 100000f;

        bool mejorado = true;
        int animacion;
        DemoBeasts enemigos;
        int siguienteEnemigo;
        string aviso = "";
        float avisoHasta;
        GUIStyle estilo;
        Health vidaJugador, vidaInmortal;
        ForestCreatureBrain cerebroInmortal;
        float siguienteAviso;
        public Health Inmortal => vidaInmortal;

        void Start()
        {
            foreach (var f in Fichas) if (f) f.Mostrar(mejorado, animacion);
            if (EnemigoInmortal) CrearInmortal();
        }

        void CrearInmortal()
        {
            if (!Jugador || !PlantillaCriatura) return;
            if (!enemigos) enemigos = DemoBeasts.Create(Jugador, PlantillaCriatura, transform);
            var vida = enemigos.CommonHealth;
            enemigos.CommonHealth = VidaInagotable;
            var centro = ZonaCombate ? ZonaCombate.position : Jugador.position + Jugador.forward * 6f;
            vidaInmortal = enemigos.Spawn(DemoBeasts.Kind.Common, centro);
            enemigos.CommonHealth = vida;
            if (!vidaInmortal) return;
            // recibe el golpe (y reacciona) y al momento recupera toda la vida: nunca llega a morir
            vidaInmortal.Damaged += _ => vidaInmortal.RestoreFull();
            cerebroInmortal = vidaInmortal.GetComponentInParent<ForestCreatureBrain>();
            if (!cerebroInmortal) cerebroInmortal = vidaInmortal.GetComponentInChildren<ForestCreatureBrain>();
            vidaJugador = Jugador.GetComponentInChildren<Health>();
            if (!vidaJugador) return;
            vidaJugador.MinimumHealth = 1f;
            vidaJugador.Damaged += RellenarJugador;
        }

        void RellenarJugador(DamageReport golpe)
        {
            if (vidaJugador.CurrentHealth > vidaJugador.MaximumHealth * RellenarPorDebajo) return;
            vidaJugador.RestoreFull();
            Avisar("Vida rellenada (zona de pruebas)");
        }

        void OnDestroy()
        {
            if (vidaJugador) { vidaJugador.Damaged -= RellenarJugador; vidaJugador.MinimumHealth = 0f; }
        }

        void Update()
        {
            // la Criatura de prácticas no se olvida del jugador aunque lo pierda de vista
            if (cerebroInmortal && Time.time >= siguienteAviso) { siguienteAviso = Time.time + 2f; cerebroInmortal.AlertAt(Jugador.position); }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f3Key.wasPressedThisFrame) Cambiar(1);
            if (kb.f2Key.wasPressedThisFrame) Cambiar(-1);
            if (kb.f4Key.wasPressedThisFrame)
            {
                mejorado = !mejorado;
                foreach (var f in Fichas) if (f) f.Mostrar(mejorado, animacion);
                Avisar(mejorado ? "Versiones MEJORADAS" : "Versiones ORIGINALES (como están hoy en el juego)");
            }
            if (kb.f11Key.wasPressedThisFrame) CrearEnemigo();
        }

        void Cambiar(int paso)
        {
            animacion += paso;
            foreach (var f in Fichas) if (f) f.Mostrar(mejorado, animacion);
            Avisar("Animación " + (animacion >= 0 ? "+" : "") + animacion);
        }

        void CrearEnemigo()
        {
            if (!Jugador || !PlantillaCriatura) return;
            if (!enemigos) enemigos = DemoBeasts.Create(Jugador, PlantillaCriatura, transform);
            var tipo = (DemoBeasts.Kind)(siguienteEnemigo++ % 3);
            var centro = ZonaCombate ? ZonaCombate.position : Jugador.position + Jugador.forward * 6f;
            var vida = enemigos.Spawn(tipo, centro + new Vector3(UnityEngine.Random.Range(-2f, 2f), 0f, UnityEngine.Random.Range(-2f, 2f)), centro);
            Avisar(vida ? "Enemigo creado: " + Nombre(tipo) + " (zona de combate)" : "No se pudo crear el enemigo");
        }

        static string Nombre(DemoBeasts.Kind k) => k == DemoBeasts.Kind.Wolf ? "Lobo" : k == DemoBeasts.Kind.Dragon ? "Dragón" : "Criatura";

        void Avisar(string texto) { aviso = texto; avisoHasta = Time.unscaledTime + 2.5f; }

        void OnGUI()
        {
            if (estilo == null) estilo = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleLeft, fontSize = 15, padding = new RectOffset(10, 10, 6, 6) };
            var ancho = 520f;
            GUI.Box(new Rect(Screen.width - ancho - 12, 12, ancho, 30), "F2/F3 animación · F4 antes/después · F11 otro enemigo · Ctrl caminar/correr", estilo);
            if (Time.unscaledTime < avisoHasta) GUI.Box(new Rect(Screen.width - ancho - 12, 46, ancho, 30), aviso, estilo);
        }
    }
}
