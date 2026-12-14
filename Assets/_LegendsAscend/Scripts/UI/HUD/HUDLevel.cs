using System;
using UnityEngine;

namespace LegendsAscend.UI.HUD
{
    /// <summary>Current level shown in the dragon ring. No XP / level-up logic here (future progression system).</summary>
    public sealed class HUDLevel : MonoBehaviour
    {
        public const int MinLevel = 1;
        [SerializeField, Min(MinLevel)] private int level = 1;

        public event Action<int> LevelChanged;
        public int Level => level;

        public void SetLevel(int value)
        {
            level = Mathf.Max(MinLevel, value);
            LevelChanged?.Invoke(level);
        }
        public void LevelUp() => SetLevel(level + 1);
        public void LevelDown() => SetLevel(level - 1);

        /// <summary>"01".."99", then the full number ("100").</summary>
        public static string Format(int value) => Mathf.Max(MinLevel, value).ToString("00");

        private void OnValidate()
        {
            level = Mathf.Max(MinLevel, level);
            pendingNotify = Application.isPlaying;   // raised from Update (main thread)
        }

        private bool pendingNotify;
        private void Update()
        {
            if (!pendingNotify) return;
            pendingNotify = false; LevelChanged?.Invoke(level);
        }
    }
}
