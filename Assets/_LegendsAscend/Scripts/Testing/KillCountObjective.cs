using System.Collections.Generic;
using LegendsAscend.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Testing
{
    // Test level objective (25-11-2026, user request): defeat Required enemies; the top label shows how many are
    // left. When all are defeated (or the player falls) the level restarts from the beginning after RestartDelay
    // (the scene is reloaded: enemies, player and abilities back to their initial state). Only reads Health; it never
    // changes damage, AI or the player. Temporary IMGUI label (no HUD art, no rewards, no save).
    [DisallowMultipleComponent]
    public sealed class KillCountObjective : MonoBehaviour
    {
        public List<Health> Targets = new List<Health>();
        [Tooltip("Protagonist's Health: if it reaches 0 the level also restarts.")]
        public Health Player;
        [Min(1)] public int Required = 10;
        [Min(0f)] public float RestartDelay = 3f;
        public bool RestartOnComplete = true, RestartOnPlayerDeath = true;

        public int Defeated { get; private set; }
        public int Remaining => Mathf.Max(0, Goal - Defeated);
        public bool Completed { get; private set; }
        public bool PlayerDown { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public float CompletedAt { get; private set; }
        public event System.Action ObjectiveCompleted;

        int Goal => Mathf.Min(Required, Mathf.Max(1, Targets.Count));
        float restartAt = -1f;
        GUIStyle style;

        void Update()
        {
            int dead = 0;
            foreach (var h in Targets) if (h && !h.IsAlive) dead++;
            Defeated = Mathf.Min(dead, Goal);
            if (!Completed && !PlayerDown) ElapsedSeconds += Time.deltaTime;
            if (!Completed && !PlayerDown && Defeated >= Goal)
            {
                Completed = true; CompletedAt = ElapsedSeconds;
                Debug.Log($"KillCountObjective: completado — {Defeated}/{Goal} en {CompletedAt:0.0} s", this);
                ObjectiveCompleted?.Invoke();
                if (RestartOnComplete) restartAt = Time.time + RestartDelay;
            }
            if (!Completed && !PlayerDown && Player && !Player.IsAlive)
            {
                PlayerDown = true;
                Debug.Log($"KillCountObjective: el protagonista cayó con {Defeated}/{Goal}", this);
                if (RestartOnPlayerDeath) restartAt = Time.time + RestartDelay;
            }
            if (restartAt >= 0f && Time.time >= restartAt) { restartAt = -1f; Restart(); }
        }

        /// <summary>Reloads the current scene (in the Editor it does not need to be in Build Settings).</summary>
        public void Restart()
        {
            var scene = gameObject.scene;
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(scene.path))
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else Debug.LogWarning("KillCountObjective: la escena no está en Build Settings; no se puede reiniciar en una build.", this);
        }

        void OnGUI()
        {
            if (style == null) style = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            float left = restartAt >= 0f ? Mathf.Max(0f, restartAt - Time.time) : 0f;
            string text = Completed ? $"¡Nivel completado en {CompletedAt:0.0} s!  Reiniciando en {left:0}…"
                        : PlayerDown ? $"Has caído ({Defeated}/{Goal}).  Reiniciando en {left:0}…"
                        : $"Faltan {Remaining} enemigos por derrotar  ·  {Defeated}/{Goal}  ·  {ElapsedSeconds:0} s";
            GUI.Box(new Rect(Screen.width * .5f - 300f, 16f, 600f, 44f), text, style);
        }
    }
}
