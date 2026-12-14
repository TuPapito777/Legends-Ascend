using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LegendsAscend.UI.Radial
{
    [Serializable]
    public sealed class RadialMenuOption
    {
        public string id = "option";
        public string label = "OPCIÓN";
        [TextArea] public string description = "";
        public Sprite icon;
        public bool available = true;
        public UnityEvent onSelected = new UnityEvent();
    }

    [RequireComponent(typeof(RectTransform))]
    public sealed class RadialMenuView : MonoBehaviour
    {
        public RadialMenuTheme theme;
        public string title = "ELIGE TU CAMINO";
        public string subtitle = "LEGENDS ASCEND";
        public string closeLabel = "CERRAR";
        public bool closeOnSelection;
        [Tooltip("Sin límite de cinco. A partir de ocho se muestran páginas para conservar la legibilidad.")]
        [Range(2, 8)] public int optionsPerPage = 5;
        public List<RadialMenuOption> options = new List<RadialMenuOption>();
        public UnityEvent<string> onOptionSelected = new UnityEvent<string>();
        public UnityEvent onClose = new UnityEvent();
        [NonSerialized] public int initialOption = -1;
        public int SelectedIndex { get; private set; } = -1;
        public int Page { get; private set; }
        public int PageCount => Mathf.Max(1, Mathf.CeilToInt(options.Count / (float)Mathf.Clamp(optionsPerPage, 2, 8)));
        readonly List<RadialMenuSector> sectors = new List<RadialMenuSector>();
        [SerializeField, HideInInspector] RectTransform generated;
        RectTransform wheel;
        Text centerTitle, centerDescription, footer;
        CanvasGroup group;
        float openedAt;
        float selectionChangedAt;
        Vector2 tiltDirection, tiltVelocity;
        float[] emphasis, emphasisVelocity;
        RadialMenuInk ink;
        bool rebuildPending;
        bool openingSoundPending;
        AudioSource openingAudio;
        Font Font => theme.font ? theme.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Let all child Selectables finish OnEnable before retiring the previous tree.
        // Rebuilding inside parent OnEnable can corrupt uGUI's selectable registration order.
        public bool deferClose;
        [NonSerialized] public bool hideClose;
        public bool compact;
        AudioSource closingAudio;
        public bool Folding => closingElapsed >= 0;
        public System.Collections.IEnumerator FoldOut()
        {
            BeginFold();
            if (!closingAudio)
            {
                closingAudio = gameObject.AddComponent<AudioSource>();
                closingAudio.playOnAwake = false;
                closingAudio.ignoreListenerPause = true;
                closingAudio.clip = Resources.Load<AudioClip>("Atlas/CerrarMenu");
                Presentation.GananciaAudio.Aplicar(closingAudio);
            }
            closingAudio.volume = theme.openingVolume;
            if (closingAudio.clip) closingAudio.Play();
            float duration = closingAudio.clip ? closingAudio.clip.length : .6f;
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < duration)
            {
                Fold((Time.unscaledTime - start) / duration);
                yield return null;
            }
            Fold(1);
        }
        float closingElapsed = -1;
        void OnEnable() { rebuildPending = true; openingSoundPending = true; closingElapsed = -1; }
        void OnDisable() { if (openingAudio) openingAudio.Stop(); }
        public void Open()
        {
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            else if (theme) { openingSoundPending = true; Rebuild(); }
        }
        public void Close() { if (!deferClose) gameObject.SetActive(false); onClose.Invoke(); }
        public void BeginFold()
        {
            if (group) group.interactable = false;
            openingSoundPending = false;
            if (openingAudio) openingAudio.Stop();
            closingElapsed = Mathf.Clamp(Time.unscaledTime - openedAt, 0, theme.animationSeconds);
        }
        public void Fold(float progress) => closingElapsed = Mathf.Min(closingElapsed, theme.animationSeconds * (1 - progress));
        public void SetPage(int page) { Page = Mathf.Clamp(page, 0, PageCount - 1); Rebuild(); }

        public void Rebuild()
        {
            rebuildPending = false;
            if (!theme) return;
            if (!generated) generated = transform.Find("RadialMenu_Generated") as RectTransform;
            if (generated) { generated.gameObject.SetActive(false); if (Application.isPlaying) Destroy(generated.gameObject); else DestroyImmediate(generated.gameObject); }
            sectors.Clear(); SelectedIndex = -1;
            Page = Mathf.Clamp(Page, 0, PageCount - 1);
            generated = Rect(transform, "RadialMenu_Generated", Vector2.zero, Vector2.zero);
            generated.anchorMin = Vector2.zero; generated.anchorMax = Vector2.one; generated.offsetMin = generated.offsetMax = Vector2.zero;
            group = generated.gameObject.AddComponent<CanvasGroup>();
            if (!compact)
            {
                var bg = generated.gameObject.AddComponent<Image>(); bg.color = theme.backdrop;
                TextAt(generated, subtitle, new Vector2(0, 410), new Vector2(650, 25), 15, theme.muted);
                TextAt(generated, title, new Vector2(0, 370), new Vector2(800, 48), 30, theme.text);
            }
            wheel = Rect(generated, "Wheel", Vector2.zero, Vector2.one * (theme.radius * 2 + 70));
            var center = Rect(wheel, "Ink center", Vector2.zero, Vector2.one * theme.radius * 2);
            var disc = center.gameObject.AddComponent<RadialMenuSector>();
            disc.inner = 0; disc.outer = theme.radius * theme.holeRatio - 12; disc.sweep = 360;
            disc.roughness = theme.roughness; disc.color = compact ? Color.black : theme.panel; disc.edgeColor = theme.edge; disc.raycastTarget = false;
            TextAt(wheel, "✦", new Vector2(0, 43), new Vector2(150, 70), 44, new Color(.65f, .11f, .16f, .55f));
            centerTitle = TextAt(wheel, "SELECCIONAR", new Vector2(0, 6), new Vector2(180, 52), 19, theme.text);
            centerDescription = TextAt(wheel, "", new Vector2(0, -43), new Vector2(175, 45), 12, theme.muted);
            int first = Page * Mathf.Clamp(optionsPerPage, 2, 8);
            int count = Mathf.Min(Mathf.Clamp(optionsPerPage, 2, 8), options.Count - first);
            emphasis = new float[count]; emphasisVelocity = new float[count];
            tiltDirection = tiltVelocity = Vector2.zero;
            for (int i = 0; i < count; i++)
            {
                int index = first + i; var option = options[index];
                float angle = 90 - i * 360f / count;
                var r = Rect(wheel, "Option_" + index, Vector2.zero, Vector2.one * (theme.radius * 2 + 40));
                var sector = r.gameObject.AddComponent<RadialMenuSector>();
                sector.angle = angle; sector.sweep = 360f / count - Mathf.Min(theme.gapDegrees, 90f / count);
                sector.inner = theme.radius * theme.holeRatio; sector.outer = theme.radius; sector.roughness = theme.roughness;
                sector.color = theme.panel; sector.edgeColor = theme.edge;
                var selectable = r.gameObject.AddComponent<Selectable>(); selectable.targetGraphic = sector; selectable.transition = Selectable.Transition.None;
                // Al nacer durante el fundido, Selectable aplica su tinte deshabilitado (50 %).
                // Desde aquí la rueda controla el color y el CanvasGroup controla el fundido.
                sector.canvasRenderer.SetColor(Color.white);
                selectable.interactable = option != null && option.available;
                var nav = selectable.navigation; nav.mode = Navigation.Mode.None; selectable.navigation = nav;
                var item = r.gameObject.AddComponent<RadialMenuItem>(); item.owner = this; item.index = index;
                sectors.Add(sector);
                float radians = angle * Mathf.Deg2Rad;
                var pos = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * theme.radius * .70f;
                float width = Mathf.Min(185, theme.radius * .70f * 2 * Mathf.Sin(Mathf.PI / Mathf.Max(3, count)) - 20);
                var labelRoot = Rect(r, "Content", pos, new Vector2(width, 95));
                Color tint = option != null && option.available ? theme.text : theme.muted;
                if (option != null && option.icon)
                {
                    var ir = Rect(labelRoot, "Icon", new Vector2(0, 24), new Vector2(42, 42));
                    var im = ir.gameObject.AddComponent<Image>(); im.sprite = option.icon; im.preserveAspect = true; im.color = tint; im.raycastTarget = false;
                }
                TextAt(labelRoot, option == null ? "SIN OPCIÓN" : option.label, new Vector2(0, option != null && option.icon ? -12 : 0), new Vector2(compact ? 360 : width, 48), compact ? 38 : theme.fontSize, tint);
            }
            var inkRect = Rect(wheel, "Animated Ink", Vector2.zero, Vector2.one * (theme.radius * 2 + 200));
            ink = inkRect.gameObject.AddComponent<RadialMenuInk>(); ink.Configure(theme);
            // Explicit circular navigation avoids overlapping wedge bounds confusing automatic navigation.
            for (int i = 0; i < sectors.Count; i++)
            {
                var s = sectors[i].GetComponent<Selectable>(); var n = new Navigation { mode = Navigation.Mode.Explicit };
                for (int d = 1; d <= sectors.Count; d++) { var next = sectors[(i + d) % sectors.Count].GetComponent<Selectable>(); if (next.interactable) { n.selectOnRight = n.selectOnDown = next; break; } }
                for (int d = 1; d <= sectors.Count; d++) { var prev = sectors[(i - d + sectors.Count) % sectors.Count].GetComponent<Selectable>(); if (prev.interactable) { n.selectOnLeft = n.selectOnUp = prev; break; } }
                s.navigation = n;
            }
            if (!compact) footer = TextAt(generated, "SELECCIONA UNA OPCIÓN", new Vector2(0, -370), new Vector2(700, 30), 14, theme.muted);
            if (PageCount > 1)
            {
                ButtonAt(generated, "‹", new Vector2(-115, -420), () => SetPage(Page - 1));
                TextAt(generated, (Page + 1) + " / " + PageCount, new Vector2(0, -420), new Vector2(100, 40), 17, theme.text);
                ButtonAt(generated, "›", new Vector2(115, -420), () => SetPage(Page + 1));
            }
            if (!compact && !hideClose) ButtonAt(generated, closeLabel, new Vector2(0, -475), Close);
            openedAt = Time.unscaledTime;
            if (initialOption >= first && initialOption < first + count && options[initialOption]?.available == true)
                Select(initialOption);
            else
                for (int i = first; i < first + count; i++)
                    if (options[i] != null && options[i].available) { Select(i); break; }
        }

        void Update()
        {
            if (rebuildPending) Rebuild();
            if (!theme || !wheel) return;
            if (openingSoundPending) { openingSoundPending = false; PlayOpeningSound(); }
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            float elapsed = closingElapsed >= 0 ? closingElapsed : Time.unscaledTime - openedAt;
            float duration = Mathf.Max(.05f, theme.animationSeconds);
            float smooth = Mathf.Max(.05f, theme.selectionSmoothTime);
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1 - Mathf.Pow(1 - t, 3);
            group.alpha = eased; wheel.localScale = Vector3.one * Mathf.Lerp(.72f, 1, eased);
            int local = SelectedIndex - Page * Mathf.Clamp(optionsPerPage, 2, 8);
            Vector2 targetDirection = Vector2.zero;
            if (local >= 0 && local < sectors.Count)
            {
                float angle = sectors[local].angle * Mathf.Deg2Rad;
                targetDirection = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            tiltDirection = Vector2.SmoothDamp(tiltDirection, targetDirection, ref tiltVelocity, smooth, Mathf.Infinity, dt);
            wheel.localRotation = Quaternion.Euler(-tiltDirection.y * theme.wheelTilt, tiltDirection.x * theme.wheelTilt, Mathf.Lerp(-12, 0, eased));
            wheel.anchoredPosition = tiltDirection * theme.wheelParallax;
            for (int i = 0; i < sectors.Count; i++)
            {
                var s = sectors[i]; bool active = i + Page * Mathf.Clamp(optionsPerPage, 2, 8) == SelectedIndex;
                float a = s.angle * Mathf.Deg2Rad;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                emphasis[i] = Mathf.SmoothDamp(emphasis[i], active ? 1 : 0, ref emphasisVelocity[i], smooth, Mathf.Infinity, dt);
                float reveal = theme.OpeningProgress(elapsed, i, sectors.Count);
                float fold = Mathf.Pow(1 - reveal, 3) * theme.openingFold;
                s.rectTransform.anchoredPosition = d * (emphasis[i] * theme.selectedOffset + (1 - reveal) * 24);
                s.rectTransform.localRotation = Quaternion.AngleAxis(fold - emphasis[i] * theme.sectorTilt, new Vector3(-d.y, d.x, 0));
                s.rectTransform.localScale = Vector3.one * Mathf.Lerp(1, theme.selectedScale, emphasis[i]);
                var option = options[i + Page * Mathf.Clamp(optionsPerPage, 2, 8)];
                if (option == null || !option.available)
                {
                    s.color = new Color(.13f, .13f, .13f, .98f);
                    if (s.edgeColor != theme.muted) { s.edgeColor = theme.muted; s.SetVerticesDirty(); }
                    continue;
                }
                float flash = active ? Mathf.Exp(-(Time.unscaledTime - selectionChangedAt) * 9) * theme.selectionFlash : 0;
                s.color = Color.Lerp(Color.Lerp(compact ? Color.black : theme.panel, theme.selected, emphasis[i]), theme.accent, flash);
                Color nextEdge = Color.Lerp(theme.edge, theme.accent, emphasis[i]);
                if (s.edgeColor != nextEdge) { s.edgeColor = nextEdge; s.SetVerticesDirty(); }
            }
        }

        void PlayOpeningSound()
        {
            if (compact || !theme.openingSound) return;
            if (!openingAudio)
            {
                var existing = transform.Find("RadialMenuAudio");
                if (existing) openingAudio = existing.GetComponent<AudioSource>();
                if (!openingAudio)
                {
                    var audioObject = new GameObject("RadialMenuAudio");
                    audioObject.transform.SetParent(transform, false);
                    openingAudio = audioObject.AddComponent<AudioSource>();
                }
            }
            Presentation.GananciaAudio.Aplicar(openingAudio);
            openingAudio.Stop();
            openingAudio.playOnAwake = false; openingAudio.loop = false;
            openingAudio.spatialBlend = 0; openingAudio.ignoreListenerPause = true;
            openingAudio.volume = Mathf.Clamp01(theme.openingVolume);
            openingAudio.clip = theme.openingSound;
            openingAudio.Play();
        }

        public void Select(int index)
        {
            if (Folding || !centerTitle) return;
            if (index < 0 || index >= options.Count || options[index] == null || !options[index].available) return;
            bool changed = SelectedIndex != index;
            SelectedIndex = index;
            if (changed)
            {
                selectionChangedAt = Time.unscaledTime;
                int selectedLocal = index - Page * Mathf.Clamp(optionsPerPage, 2, 8);
                if (ink && selectedLocal >= 0 && selectedLocal < sectors.Count)
                    ink.Select(sectors[selectedLocal].angle, sectors[selectedLocal].sweep);
            }
            centerTitle.text = compact ? "ATLAS" : options[index].label;
            centerDescription.text = options[index].description;
            if (footer) footer.text = "CONFIRMAR  /  " + options[index].label;
            for (int i = 0; !Application.isPlaying && i < sectors.Count; i++)
            {
                bool selected = i + Page * Mathf.Clamp(optionsPerPage, 2, 8) == index;
                sectors[i].color = selected ? theme.selected : theme.panel;
                sectors[i].edgeColor = selected ? theme.accent : theme.edge;
                sectors[i].SetVerticesDirty();
            }
            if (EventSystem.current)
            {
                int local = index - Page * Mathf.Clamp(optionsPerPage, 2, 8);
                if (local >= 0 && local < sectors.Count && EventSystem.current.currentSelectedGameObject != sectors[local].gameObject)
                    EventSystem.current.SetSelectedGameObject(sectors[local].gameObject);
            }
        }

        public void Activate(int index)
        {
            if (Folding || rebuildPending || !centerTitle) return;
            if (index < 0 || index >= options.Count || options[index] == null || !options[index].available) return;
            var option = options[index]; Select(index); option.onSelected?.Invoke(); onOptionSelected.Invoke(option.id);
            if (closeOnSelection) Close();
        }

        static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false); r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.anchoredPosition = position; r.sizeDelta = size; return r;
        }
        Text TextAt(Transform parent, string value, Vector2 pos, Vector2 size, int fontSize, Color color)
        {
            var t = Rect(parent, value, pos, size).gameObject.AddComponent<Text>(); t.font = Font; t.text = value;
            t.fontSize = fontSize; t.color = color; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 10; t.resizeTextMaxSize = fontSize; return t;
        }
        void ButtonAt(Transform parent, string value, Vector2 position, UnityAction action)
        {
            var r = Rect(parent, value, position, new Vector2(150, 40)); var im = r.gameObject.AddComponent<Image>();
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.onClick.AddListener(action);
            var colors = b.colors;
            colors.normalColor = colors.selectedColor = theme.panel;
            colors.highlightedColor = theme.selected;
            colors.pressedColor = theme.accent;
            b.colors = colors;
            TextAt(r, value, Vector2.zero, r.sizeDelta, 15, theme.text);
        }
    }
}
