using LegendsAscend.Player;
using LegendsAscend.Story;
using LegendsAscend.Testing;
using LegendsAscend.Tower;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.UI
{
    /// <summary>
    /// Instala el radar en escenas de juego (TowerFloor y Story_*) al cargarlas, sin tocar directores ni escenas
    /// (MAP01, 28-11-2026). Busca al jugador una vez; si aún no existe, el radar reintenta cada segundo.
    /// </summary>
    public static class MinimapBootstrap
    {
        public static bool Enabled = true;

        public static bool IsGameplayScene(string sceneName) =>
            !string.IsNullOrEmpty(sceneName) &&
            (sceneName == "TowerFloor" || sceneName.StartsWith("Story_", System.StringComparison.Ordinal));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure(scene);

        static void Ensure(Scene scene)
        {
            if (!Enabled || !scene.IsValid() || !IsGameplayScene(scene.name)) return;
            var current = MinimapRadar.Current;
            if (current && current.gameObject.scene.isLoaded) return; // ya hay un radar vivo (p. ej. carga aditiva)

            var go = new GameObject("Minimap");
            SceneManager.MoveGameObjectToScene(go, scene); // muere con su escena
            var radar = go.AddComponent<MinimapRadar>();
            var player = FindPlayer();
            if (player) radar.Bind(player);
        }

        /// <summary>Jugador de la escena: el que asignó el director (torre o capítulo), si no el controlador del protagonista.
        /// Solo lectura; se llama al cargar y, mientras falte, una vez por segundo.</summary>
        public static Transform FindPlayer()
        {
            var floor = Object.FindAnyObjectByType<FloorDirector>();
            if (floor && floor.Player) return floor.Player;
            var chapter = Object.FindAnyObjectByType<ChapterDirector>();
            if (chapter && chapter.Player) return chapter.Player;
            var loco = LegendsAscend.Personajes.PersonajeJugable.Principal();
            if (loco) return loco.transform;
            var motor = Object.FindAnyObjectByType<PlayerMotor>();
            return motor ? motor.transform : null;
        }
    }
}
