using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LegendsAscend.Menu
{
    /// <summary>Construcción de interfaz provisional por código (uGUI), sin prefabs ni arte final.</summary>
    public static class UiKit
    {
        public static readonly Color Gold = new Color(1f, 0.78f, 0.32f);
        public static readonly Color Ember = new Color(1f, 0.42f, 0.12f);
        public static readonly Color Panel = new Color(0.06f, 0.03f, 0.04f, 0.82f);
        static Font font;
        public static Font Font => font ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static Canvas Canvas(string name, int order)
        {
            EnsureEventSystem();
            var go = new GameObject(name, typeof(RectTransform));
            var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var s = go.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>()) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>();
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform; r.SetParent(parent, false);
            r.anchorMin = anchorMin; r.anchorMax = anchorMax; r.offsetMin = offsetMin; r.offsetMax = offsetMax;
            return r;
        }

        public static RectTransform Stretch(Transform parent, string name) => Rect(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        public static Image Image(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var r = Rect(parent, name, anchorMin, anchorMax, offsetMin, offsetMax);
            var i = r.gameObject.AddComponent<Image>(); i.color = color; return i;
        }

        public static Text Text(Transform parent, string name, string content, int size, Color color, TextAnchor align,
                                Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, FontStyle style = FontStyle.Normal)
        {
            var r = Rect(parent, name, anchorMin, anchorMax, offsetMin, offsetMax);
            var t = r.gameObject.AddComponent<Text>();
            t.font = Font; t.text = content; t.fontSize = size; t.color = color; t.alignment = align; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var o = r.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.85f); o.effectDistance = new Vector2(2, -2);
            return t;
        }

        /// <summary>Botón vertical apilable: se coloca por índice dentro de una columna centrada.</summary>
        public static Button Button(Transform parent, string label, int index, Action onClick, float width = 460f, float height = 74f, float top = 0f)
        {
            float y = top - index * (height + 18f);
            var r = Rect(parent, "Boton_" + label, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                         new Vector2(-width / 2, y - height), new Vector2(width / 2, y));
            var img = r.gameObject.AddComponent<Image>(); img.color = new Color(0.12f, 0.05f, 0.05f, 0.9f);
            var b = r.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(1.6f, 1.1f, 0.7f); colors.pressedColor = new Color(0.8f, 0.6f, 0.4f);
            colors.selectedColor = new Color(1.4f, 1f, 0.7f); colors.colorMultiplier = 1.4f; b.colors = colors;
            b.targetGraphic = img;
            var border = r.gameObject.AddComponent<Outline>(); border.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.6f); border.effectDistance = new Vector2(2, -2);
            Text(r, "Texto", label, 32, Gold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
            b.onClick.AddListener(() => onClick?.Invoke());
            return b;
        }

        public static void ShowCursor(bool visible)
        {
            Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = visible;
        }
    }
}
