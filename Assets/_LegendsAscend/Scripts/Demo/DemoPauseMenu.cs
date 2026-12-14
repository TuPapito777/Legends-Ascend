using System;
using LegendsAscend.Input;
using LegendsAscend.Menu;
using LegendsAscend.Rendimiento;
using LegendsAscend.UI.Radial;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LegendsAscend.Demo
{
    /// <summary>
    /// Pausa de la demo con Esc: Continuar / Reiniciar demo / Menú principal / Salir.
    /// Congela con Time.timeScale = 0 y libera el cursor; mientras está en pausa re-aplica el cursor visible
    /// en cada LateUpdate (orden de ejecución tardío) para ganar a scripts que lo bloquean al hacer clic.
    /// Avisa a PlayerInputReader (SetModalUi) para que los clics del menú no lleguen al combate.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class DemoPauseMenu : MonoBehaviour
    {
        public const string MenuSceneName = "Demo_Menu";
        public const int SortingOrder = 31000;

        static DemoPauseMenu instance;
        public static bool IsPaused { get; private set; }
        /// <summary>Se invoca justo antes de recargar la escena (Reiniciar demo) o de ir al menú principal.</summary>
        public static Action BeforeRestart;

        GameObject panel;
        Canvas canvas;
        RadialMenuView radial;
        bool graphicsOpen, fpsOpen;
        float previousTimeScale = 1;
        readonly List<InputAction> suspendedActions = new List<InputAction>();
        bool resumeRequested; // re-enganchar el input en el LateUpdate del mismo fotograma en que se reanuda

        /// <summary>Devuelve la pausa de la escena actual, creándola si no existe.</summary>
        // 11-12-2026: la build de prueba (solo Asteria_Mundo) usa esta misma pausa con Esc, con la opción de gráficos.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void InstallInWorld()
        {
            SceneManager.sceneLoaded -= OnWorldLoaded;
            SceneManager.sceneLoaded += OnWorldLoaded;
            OnWorldLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnWorldLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single && scene.name == "Asteria_Mundo") Ensure();
        }

        public static DemoPauseMenu Ensure()
        {
            if (instance) return instance;
            instance = FindAnyObjectByType<DemoPauseMenu>();
            if (instance) return instance;
            return new GameObject("DemoPauseMenu").AddComponent<DemoPauseMenu>();
        }

        void Awake()
        {
            if (instance && instance != this) { Destroy(this); return; }
            instance = this;
            BuildUi();
            panel.SetActive(false);
        }

        void BuildUi()
        {
            UiKit.EnsureEventSystem();
            var prefab = Resources.Load<GameObject>("UI/MenuPausaRadial");
            if (!prefab) throw new InvalidOperationException("Falta Resources/UI/MenuPausaRadial.prefab");
            panel = Instantiate(prefab, transform, false);
            panel.name = "PausaRadial";
            panel.transform.localScale = Vector3.one;
            canvas = panel.GetComponent<Canvas>(); canvas.sortingOrder = SortingOrder;
            radial = panel.GetComponent<RadialMenuView>();
            radial.closeOnSelection = false;
            radial.deferClose = true;
            radial.onClose.AddListener(Back);
            ShowMain(false);
        }

        static RadialMenuOption Option(string id, string label, UnityEngine.Events.UnityAction action, string description = "")
        {
            var result = new RadialMenuOption { id = id, label = label, description = description };
            result.onSelected.AddListener(action); return result;
        }

        void ShowMain(bool rebuild = true)
        {
            fpsOpen = false; graphicsOpen = false; radial.title = "PAUSA"; radial.subtitle = "LEGENDS ASCEND"; radial.closeLabel = "CONTINUAR";
            radial.options = new List<RadialMenuOption> {
                Option("pause.resume", "CONTINUAR", Resume),
                Option("pause.graphics", "GRÁFICOS", ShowGraphics),
                Option("pause.restart", "REINICIAR", Restart)
            };
            if (Application.CanStreamedLevelBeLoaded(MenuSceneName))
                radial.options.Add(Option("pause.menu", "MENÚ PRINCIPAL", GoToMenu));
            radial.options.Add(Option("pause.quit", "SALIR", Quit));
            if (rebuild) radial.SetPage(0);
        }

        void ShowGraphics()
        {
            fpsOpen = false; graphicsOpen = true; radial.title = "GRÁFICOS"; radial.closeLabel = "VOLVER";
            int selected = (int)CalidadGrafica.Seleccion;
            radial.options = new List<RadialMenuOption>();
            string[] names = { "AUTOMÁTICO", "BAJO", "ALTO" };
            for (int i = 0; i < names.Length; i++)
            {
                var level = (CalidadGrafica.Nivel)i;
                radial.options.Add(Option("graphics." + level, names[i], () => ChooseGraphics(level), selected == i ? "Selección actual" : ""));
            }
            radial.options.Add(Option("graphics.fps", "LÍMITE · " + CalidadGrafica.LimiteFps + " FPS", ShowFps));
            radial.options.Add(Option("graphics.back", "VOLVER", () => ShowMain()));
            radial.SetPage(0); radial.Select(Mathf.Clamp(selected, 0, 2));
        }

        void ShowFps()
        {
            fpsOpen = true;
            radial.title = "LÍMITE DE FPS";
            radial.options = new List<RadialMenuOption>();
            int actual = CalidadGrafica.LimiteFps;
            foreach (int fps in new[] { 60, 90, 120 })
            {
                radial.options.Add(Option("fps." + fps, fps + " FPS", () =>
                {
                    CalidadGrafica.EstablecerFps(fps);
                    ShowFps();
                }, fps == actual ? "Selección actual" : ""));
            }
            radial.options.Add(Option("fps.back", "VOLVER", ShowGraphics));
            radial.SetPage(0);
            radial.Select((actual - 60) / 30);
        }

        void ChooseGraphics(CalidadGrafica.Nivel level)
        {
            CalidadGrafica.Establecer(level);
            ShowGraphics();
        }

        void Back()
        {
            if (fpsOpen) { panel.SetActive(true); ShowGraphics(); }
            else if (graphicsOpen) { ShowMain(false); panel.SetActive(true); radial.SetPage(0); }
            else Resume();
        }

        void Update()
        {
            if (instance != this) return;
            var k = Keyboard.current;
            if (Story.HistoriaDirector.Defeated || k == null || !k.escapeKey.wasPressedThisFrame || LegendsAscend.UI.RuedaMapas.ConsumeEsc || LegendsAscend.Personajes.CambioPersonaje.RuedaAbierta) return;
            if (IsPaused) Back(); else Pause();
        }

        void LateUpdate()
        {
            if (instance != this) return;
            if (IsPaused)
            {
                if (Cursor.lockState != CursorLockMode.None || !Cursor.visible) UiKit.ShowCursor(true);
            }
            else if (resumeRequested)
            {
                // Esc también lo leen PlayerInputReader / ProtagonistaOrbitCamera y liberan el cursor en este fotograma.
                resumeRequested = false;
                RestoreGameplayActions();
                UiKit.ShowCursor(false);
                SetGameplayInputModal(false); // después: el perfil de cursor del lector (p. ej. modo órbita) tiene la última palabra
            }
        }

        public void Pause()
        {
            if (IsPaused) return;
            IsPaused = true; resumeRequested = false;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            ShowMain(false);
            panel.SetActive(true);
            SetGameplayInputModal(true);
            SuspendGameplayActions();
            UiKit.ShowCursor(true);
        }

        public void Resume()
        {
            if (!IsPaused || radial.Folding) return;
            StartCoroutine(ResumeAfterFold());
        }

        System.Collections.IEnumerator ResumeAfterFold()
        {
            yield return radial.FoldOut();
            IsPaused = false;
            Time.timeScale = previousTimeScale;
            panel.SetActive(false);
            UiKit.ShowCursor(false);
            SetGameplayInputModal(false);
            resumeRequested = true;
        }

        public void Toggle() { if (IsPaused) Resume(); else Pause(); }

        void Restart()
        {
            LeavePause();
            BeforeRestart?.Invoke();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void GoToMenu()
        {
            LeavePause();
            BeforeRestart?.Invoke();
            SceneManager.LoadScene(MenuSceneName);
        }

        void LeavePause()
        {
            IsPaused = false; resumeRequested = false;
            Time.timeScale = 1f;
            panel.SetActive(false);
            RestoreGameplayActions();
            SetGameplayInputModal(false);
        }

        void Quit()
        {
            LeavePause();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static void SetGameplayInputModal(bool open)
        {
            foreach (var r in FindObjectsByType<PlayerInputReader>(FindObjectsInactive.Exclude))
                r.SetModalUi(open);
        }

        void SuspendGameplayActions()
        {
            suspendedActions.Clear();
            InputSystem.ListEnabledActions(suspendedActions);
            var uiAssets = new HashSet<InputActionAsset>();
            foreach (var module in FindObjectsByType<InputSystemUIInputModule>(FindObjectsInactive.Exclude))
                if (module.actionsAsset) uiAssets.Add(module.actionsAsset);
            // The current protagonist also has independent action maps (fists, sword, locomotion).
            // Keep the EventSystem's UI actions running while freezing those gameplay maps.
            suspendedActions.RemoveAll(a => a.actionMap != null && (a.actionMap.name == "UI" || uiAssets.Contains(a.actionMap.asset)));
            foreach (var action in suspendedActions) action.Disable();
        }

        void RestoreGameplayActions()
        {
            foreach (var action in suspendedActions)
            {
                try { action.Enable(); }
                catch (ObjectDisposedException) { } // Its owning actor was removed while the menu was open.
            }
            suspendedActions.Clear();
        }

        void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            RestoreGameplayActions();
            if (IsPaused) { IsPaused = false; Time.timeScale = previousTimeScale; SetGameplayInputModal(false); }
        }
    }
}
