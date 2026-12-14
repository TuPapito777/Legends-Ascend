using System.IO;
using LegendsAscend.Save;
using LegendsAscend.Tower;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Testing
{
    /// <summary>
    /// Atajo de PRUEBA para ver los pisos de la torre sin terminar el Capítulo 1 (petición del usuario 30-11-2026).
    /// Solo en el Editor y en builds de desarrollo. Funciona en cualquier escena:
    ///  · F10 fuera de la torre: entra al Piso 1 (o al último piso probado).
    ///  · F10 dentro de la torre: siguiente piso.   · Shift+F10: piso anterior.
    /// Usa una partida de prueba en otra carpeta: el guardado real (Asteria, piso, nivel) NO se toca. La carpeta normal
    /// vuelve sola al iniciar el siguiente Play.
    /// </summary>
    public sealed class TowerQuickJump : MonoBehaviour
    {
        static readonly string SandboxDir = Path.Combine(Path.GetTempPath(), "LegendsAscendPruebaTorre");
        static bool sandbox;
        static int lastFloor = 1;
        string label; float labelUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {   // sin recarga de dominio los estáticos sobreviven entre Plays: cada sesión empieza con el guardado real
            if (sandbox) SaveService.SetDirectoryForTests(null);
            sandbox = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var go = new GameObject("TowerQuickJump (prueba)");
            DontDestroyOnLoad(go);
            go.AddComponent<TowerQuickJump>();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.f10Key.wasPressedThisFrame) return;
            bool back = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            bool inTower = SceneManager.GetActiveScene().name == FloorSession.FloorScene;
            int floor = inTower ? FloorSession.Floor + (back ? -1 : 1) : lastFloor;
            Jump(Mathf.Clamp(floor, 1, FloorCatalog.LastFloorOfMilestone));
        }

        void Jump(int floor)
        {
            if (!sandbox)
            {
                SaveService.SetDirectoryForTests(SandboxDir);
                SaveService.NewGame();
                SaveService.Current.Story.SetFlag(Story.StoryFlow.FlagChapterDone, true);
                sandbox = true;
            }
            SaveService.Current.World.Floor = floor;
            lastFloor = floor;
            FloorSession.Floor = floor;
            Time.timeScale = 1f;
            label = $"PRUEBA · {FloorCatalog.Get(floor).Title} ({FloorCatalog.BiomeName(FloorCatalog.BiomeOf(floor))})\n" +
                    "F10 siguiente · Shift+F10 anterior · partida de prueba: tu guardado no se toca";
            labelUntil = Time.unscaledTime + 5f;
            SceneManager.LoadScene(FloorSession.FloorScene);
        }

        void OnGUI()
        {
            if (Time.unscaledTime > labelUntil || string.IsNullOrEmpty(label)) return;
            var style = new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            GUI.Box(new Rect(Screen.width * 0.5f - 360f, 16f, 720f, 64f), label, style);
        }
    }
}
