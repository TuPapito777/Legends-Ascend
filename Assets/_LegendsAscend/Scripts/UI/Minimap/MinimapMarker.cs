using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.UI
{
    public enum MinimapIcon { Dot, Diamond, Square, Ring }

    /// <summary>
    /// Marca de objetivo para el minimapa (altares, fragmentos, portal...). Solo presentación: se registra
    /// en una lista estática al activarse, así el radar no busca objetos por frame (MAP01, 28-11-2026).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MinimapMarker : MonoBehaviour
    {
        public MinimapIcon Icon = MinimapIcon.Diamond;
        public Color Color = new Color(0.35f, 0.9f, 1f, 1f);
        [Tooltip("Texto que se muestra en el mapa grande (M). Vacío = sin etiqueta.")]
        public string Label = "";
        [Min(4f)] public float SizePx = 14f;
        [Tooltip("Fuera del radio se dibuja en el borde del radar.")]
        public bool ShowWhenOutOfRange = true;

        static readonly List<MinimapMarker> active = new List<MinimapMarker>();
        public static IReadOnlyList<MinimapMarker> Active => active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => active.Clear();

        void OnEnable() { if (!active.Contains(this)) active.Add(this); }
        void OnDisable() => active.Remove(this);

        /// <summary>Añade (o reutiliza) la marca de <paramref name="target"/> y la configura.</summary>
        public static MinimapMarker Attach(GameObject target, MinimapIcon icon, Color color, string label = "", float sizePx = 14f)
        {
            if (!target) return null;
            var m = target.GetComponent<MinimapMarker>();
            if (!m) m = target.AddComponent<MinimapMarker>();
            m.Icon = icon; m.Color = color; m.Label = label ?? ""; m.SizePx = Mathf.Max(4f, sizePx);
            return m;
        }
    }
}
