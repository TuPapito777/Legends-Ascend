using UnityEngine;

namespace LegendsAscend.Menu
{
    /// <summary>
    /// Ajustes del jugador que no son de calidad gráfica (esa la lleva <see cref="Rendimiento.CalidadGrafica"/>):
    /// volumen general y pantalla completa. Se guardan en PlayerPrefs y el volumen se aplica al arrancar.
    /// No toca reglas de juego ni la partida guardada.
    /// </summary>
    public static class AjustesJuego
    {
        public const string ClaveVolumen = "LegendsAscend.Volumen";
        public const float VolumenPorDefecto = 0.8f;

        public static float Volumen
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(ClaveVolumen, VolumenPorDefecto));
            set
            {
                float v = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(ClaveVolumen, v);
                AudioListener.volume = v;
            }
        }

        public static bool PantallaCompleta
        {
            get => Screen.fullScreen;
            set
            {
                if (Screen.fullScreen == value) return;
                if (value)
                {
                    var r = Screen.currentResolution;
                    Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
                }
                else
                {
                    var r = Screen.currentResolution;
                    Screen.SetResolution(Mathf.RoundToInt(r.width * 0.75f), Mathf.RoundToInt(r.height * 0.75f), FullScreenMode.Windowed);
                }
            }
        }

        /// <summary>Escribe en disco lo cambiado (se llama al cerrar el panel, no en cada movimiento del deslizador).</summary>
        public static void Guardar() => PlayerPrefs.Save();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AlArrancar() => AudioListener.volume = Volumen;
    }
}
