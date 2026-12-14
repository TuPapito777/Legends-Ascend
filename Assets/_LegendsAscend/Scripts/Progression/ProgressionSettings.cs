using UnityEngine;

namespace LegendsAscend.Progression
{
    /// <summary>Shared, read-only configuration asset. Runtime state never lives here.</summary>
    [CreateAssetMenu(menuName = "Legends Ascend/Progression Settings", fileName = "ProgressionSettings")]
    public sealed class ProgressionSettings : ScriptableObject
    {
        public ProgressionTuning Tuning = new ProgressionTuning();

        /// <summary>Sanitised copy, so runtime code can never mutate the asset.</summary>
        public ProgressionTuning CreateRuntimeCopy()
        {
            var copy = JsonUtility.FromJson<ProgressionTuning>(JsonUtility.ToJson(Tuning));
            copy.Sanitize();
            return copy;
        }

        public static ProgressionTuning RuntimeTuning(ProgressionSettings settings)
        {
            if (settings) return settings.CreateRuntimeCopy();
            var t = ProgressionTuning.Default(); t.Sanitize(); return t;
        }

        void OnValidate() { Tuning ??= new ProgressionTuning(); Tuning.Sanitize(); }
    }
}
