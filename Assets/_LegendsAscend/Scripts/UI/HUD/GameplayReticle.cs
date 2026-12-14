using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.UI.HUD
{
    /// <summary>Mira alineada con el rayo de la cámara. No selecciona objetivos ni modifica ataques o cámara.</summary>
    [RequireComponent(typeof(CanvasRenderer)), DefaultExecutionOrder(11000)]
    public sealed class GameplayReticle : MaskableGraphic
    {
        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        void LateUpdate()
        {
            bool visible = Time.timeScale > 0f && !LegendsAscend.Demo.DemoPauseMenu.IsPaused
                && !LegendsAscend.UI.RuedaMapas.Abierta && !LegendsAscend.Personajes.CambioPersonaje.RuedaAbierta;
            var point = Testing.ProtagonistaOrbitCamera.AimViewport(Camera.main);
            Vector2 anchor = new Vector2(point.x, point.y);
            if (rectTransform.anchorMin != anchor)
                rectTransform.anchorMin = rectTransform.anchorMax = anchor;
            canvasRenderer.SetAlpha(visible ? 1f : 0f);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var centre = rectTransform.rect.center;
            Ring(vh, centre, 6.5f, 9f, new Color32(0, 0, 0, 150));
            Ring(vh, centre, 7f, 8f, new Color32(255, 255, 255, 180));
            Ring(vh, centre, 0f, 3f, new Color32(0, 0, 0, 180));
            Ring(vh, centre, 0f, 1.8f, new Color32(255, 255, 255, 230));
        }

        static void Ring(VertexHelper vh, Vector2 centre, float inner, float outer, Color32 tint)
        {
            const int segments = 40;
            int start = vh.currentVertCount;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var direction = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(centre + direction * inner, tint, Vector2.zero);
                vh.AddVert(centre + direction * outer, tint, Vector2.zero);
                if (i == segments) continue;
                int n = start + i * 2;
                vh.AddTriangle(n, n + 1, n + 3);
                vh.AddTriangle(n, n + 3, n + 2);
            }
        }
    }
}
