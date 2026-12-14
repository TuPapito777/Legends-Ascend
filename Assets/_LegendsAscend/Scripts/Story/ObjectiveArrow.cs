using LegendsAscend.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.Story
{
    /// <summary>
    /// Flecha del HUD que señala un objetivo del mundo respecto a la cámara (arriba = de frente), con la distancia debajo.
    /// Solo presentación: no decide nada de la historia. <see cref="Target"/> null la oculta.
    /// </summary>
    public sealed class ObjectiveArrow : MonoBehaviour
    {
        public Transform Player;
        public Vector3? Target;
        public string Label = "";

        RectTransform arrow;
        Text distance, label;
        GameObject root;

        public static ObjectiveArrow Create(Transform player)
        {
            var a = new GameObject("FlechaObjetivo").AddComponent<ObjectiveArrow>();
            a.Player = player;
            a.Build();
            return a;
        }

        void Build()
        {
            var canvas = UiKit.Canvas("FlechaObjetivoCanvas", 49);
            canvas.transform.SetParent(transform, false);
            root = UiKit.Rect(canvas.transform, "Flecha", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-90, -290), new Vector2(90, -158)).gameObject;
            var arrowText = UiKit.Text(root.transform, "Punta", "▲", 64, UiKit.Gold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-40, -76), new Vector2(40, 0), FontStyle.Bold);
            arrow = arrowText.rectTransform;
            distance = UiKit.Text(root.transform, "Distancia", "", 24, Color.white, TextAnchor.UpperCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-60, 18), new Vector2(60, 50));
            label = UiKit.Text(root.transform, "Nombre", "", 22, UiKit.Gold, TextAnchor.UpperCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(-160, -12), new Vector2(160, 20));
            root.SetActive(false);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            bool show = Target.HasValue && Player && cam;
            if (root.activeSelf != show) root.SetActive(show);
            if (!show) return;
            arrow.localRotation = Quaternion.Euler(0f, 0f, -ScreenAngle(cam.transform.forward, Target.Value - Player.position));
            distance.text = $"{FlatDistance(Player.position, Target.Value):0} m";
            label.text = Label ?? "";
        }

        /// <summary>
        /// Ángulo (grados, positivo = a la derecha) entre la dirección horizontal de la cámara y la del objetivo.
        /// 0 = de frente, 180 = detrás. Sin dirección válida devuelve 0.
        /// </summary>
        public static float ScreenAngle(Vector3 cameraForward, Vector3 toTarget)
        {
            cameraForward.y = 0f; toTarget.y = 0f;
            if (cameraForward.sqrMagnitude < 1e-6f || toTarget.sqrMagnitude < 1e-6f) return 0f;
            return Vector3.SignedAngle(cameraForward, toTarget, Vector3.up);
        }

        public static float FlatDistance(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
    }
}
