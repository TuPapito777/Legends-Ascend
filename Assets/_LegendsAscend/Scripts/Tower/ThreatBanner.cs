using LegendsAscend.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.Tower
{
    /// <summary>
    /// Aviso de amenaza en pantalla (emboscada, cazador, jefe temporal). Funciona en la torre y en Asteria, sin depender
    /// del HUD de cada escena. Solo presentación: un título y una línea, con fundido.
    /// </summary>
    public sealed class ThreatBanner : MonoBehaviour
    {
        static ThreatBanner instance;
        Text title, line;
        float until, shownAt;

        public static void Show(string t, string sub, Color color, float seconds = 3.5f)
        {
            if (!instance) instance = Create();
            instance.title.text = t; instance.title.color = color;
            instance.line.text = sub;
            instance.shownAt = Time.unscaledTime; instance.until = Time.unscaledTime + seconds;
        }

        /// <summary>Cambia solo la línea inferior (cuenta atrás) manteniendo el aviso visible.</summary>
        public static void SetLine(string sub, float keepSeconds = 1.2f)
        {
            if (!instance) return;
            instance.line.text = sub;
            instance.until = Mathf.Max(instance.until, Time.unscaledTime + keepSeconds);
        }

        static ThreatBanner Create()
        {
            var canvas = UiKit.Canvas("AvisoAmenaza", 45);
            var b = canvas.gameObject.AddComponent<ThreatBanner>();
            b.title = UiKit.Text(canvas.transform, "Titulo", "", 40, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.82f), new Vector2(-600, -30), new Vector2(600, 30), FontStyle.Bold);
            b.line = UiKit.Text(canvas.transform, "Linea", "", 24, new Color(1f, 0.92f, 0.8f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.82f), new Vector2(-600, -70), new Vector2(600, -34));
            foreach (var t in new[] { b.title, b.line })
            {
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(2, -2);
            }
            b.SetAlpha(0f);
            return b;
        }

        void SetAlpha(float a) { title.canvasRenderer.SetAlpha(a); line.canvasRenderer.SetAlpha(a); }

        void Update()
        {
            float now = Time.unscaledTime;
            float a = now >= until ? 0f : Mathf.Min(Mathf.Clamp01((now - shownAt) / 0.2f), Mathf.Clamp01((until - now) / 0.5f));
            SetAlpha(a);
        }

        void OnDestroy() { if (instance == this) instance = null; }
    }
}
