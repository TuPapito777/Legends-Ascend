using System;
using UnityEngine;

namespace LegendsAscend.Rendimiento
{
    /// <summary>
    /// Cada arranque normal empieza en Bajo, incluso tras haber elegido Alto o Auto.
    /// El argumento explícito -calidad sigue disponible para mediciones comparables.
    /// La selección del menú solo se aplica durante la sesión actual.
    /// </summary>
    public static class CalidadGrafica
    {
        public enum Nivel { Automatico = 0, Bajo = 1, Alto = 2 }

        public const string NombreBajo = "Bajo";
        public const string NombreAlto = "PC";
        public const string ClavePrefs = "LegendsAscend.Calidad";
        /// <summary>Perfil inicial de cada ejecución sin argumento explícito.</summary>
        public const Nivel NivelPorDefecto = Nivel.Bajo;
        public const string ClaveFps = "LegendsAscend.LimiteFps";
        public const int FpsObjetivoSinVSync = 60;
        public static int ValidarFps(int fps) => fps == 90 || fps == 120 ? fps : FpsObjetivoSinVSync;
        public static int LimiteFps => ValidarFps(PlayerPrefs.GetInt(ClaveFps, FpsObjetivoSinVSync));

        public static void EstablecerFps(int fps)
        {
            PlayerPrefs.SetInt(ClaveFps, ValidarFps(fps));
            PlayerPrefs.Save();
            AplicarFps();
        }

        static void AplicarFps()
        {
            // En Windows la sincronización vertical anula el límite elegido, incluso en Alto.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = LimiteFps;
        }
        /// <summary>Por debajo de esta memoria de vídeo (MiB) se considera GPU modesta. Valor provisional.</summary>
        public const int MemoriaVideoMinimaAltoMiB = 3000;

        public static Nivel Seleccion { get; private set; } = NivelPorDefecto;
        public static Nivel Elegido { get; private set; } = Nivel.Automatico;
        public static string Motivo { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AlArrancar()
        {
            // El editor conserva su calidad de trabajo. En Windows solo se recuerda el límite, no el nivel gráfico.
            if (Application.isEditor)
            {
                Seleccion = QualitySettings.names[QualitySettings.GetQualityLevel()] == NombreBajo ? Nivel.Bajo : Nivel.Alto;
                return;
            }
            var argumento = LeerArgumento(Environment.GetCommandLineArgs());
            Motivo = argumento == Nivel.Automatico ? "inicio predeterminado" : "argumento -calidad";
            Seleccion = NivelInicial(argumento);
            Aplicar(Seleccion);
        }

        public static Nivel NivelInicial(Nivel argumento) =>
            argumento == Nivel.Alto ? Nivel.Alto : NivelPorDefecto;

        /// <summary>Ambos menús reflejan la misma selección hasta cerrar el juego.</summary>
        public static void Establecer(Nivel nivel)
        {
            Seleccion = nivel;
            PlayerPrefs.SetInt(ClavePrefs, (int)nivel);
            PlayerPrefs.Save();
            Motivo = "elección del jugador";
            if (nivel == Nivel.Automatico)
                nivel = EsGpuModesta(SystemInfo.graphicsDeviceName, SystemInfo.graphicsMemorySize) ? Nivel.Bajo : Nivel.Alto;
            Aplicar(nivel);
        }

        public static Nivel LeerArgumento(string[] args)
        {
            if (args == null) return Nivel.Automatico;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (!string.Equals(args[i], "-calidad", StringComparison.OrdinalIgnoreCase)) continue;
                string v = args[i + 1].Trim().ToLowerInvariant();
                if (v == "bajo" || v == "baja" || v == "low") return Nivel.Bajo;
                if (v == "alto" || v == "alta" || v == "high" || v == "pc") return Nivel.Alto;
            }
            return Nivel.Automatico;
        }

        /// <summary>Heurística provisional: GPU integrada conocida o menos de 3 GB de VRAM.</summary>
        public static bool EsGpuModesta(string nombre, int memoriaMiB)
        {
            if (memoriaMiB > 0 && memoriaMiB < MemoriaVideoMinimaAltoMiB) return true;
            if (string.IsNullOrEmpty(nombre)) return false;
            string n = nombre.ToLowerInvariant();
            if (n.Contains("intel") && !n.Contains("arc")) return true;          // UHD / Iris / HD Graphics
            if (n.Contains("radeon(tm) graphics") || n.Contains("radeon graphics") || n.Contains("vega")) return true; // APU AMD
            if (n.Contains("microsoft basic render")) return true;
            return false;
        }

        public static void Aplicar(Nivel nivel)
        {
            string buscado = nivel == Nivel.Bajo ? NombreBajo : NombreAlto;
            int indice = Array.IndexOf(QualitySettings.names, buscado);
            if (indice < 0)
            {
                Debug.LogWarning("[CalidadGrafica] No existe el nivel de calidad '" + buscado + "'.");
                return;
            }
            QualitySettings.SetQualityLevel(indice, true);
            Elegido = nivel;
            AplicarFps();
            Debug.Log("[CalidadGrafica] Nivel '" + buscado + "' por " + Motivo + ".");
        }
    }
}
