using System.Collections.Generic;
using LegendsAscend.Enemies;
using LegendsAscend.Menu;
using LegendsAscend.Story;
using LegendsAscend.Tower;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LegendsAscend.UI
{
    /// <summary>
    /// Radar circular de enemigos y objetivos (MAP01, 28-11-2026). Solo presenta: lee ForestPack.Members,
    /// MinimapMarker.Active, el jugador y la cámara; no decide reglas ni toca la IA.
    /// Arriba = forward de la cámara. Tecla M: radar pequeño ↔ mapa grande centrado (lectura directa de
    /// Keyboard.current, M no está en PlayerInputReader). Actualiza a ~15 Hz con iconos en pool y sin asignaciones por frame.
    /// </summary>
    public sealed class MinimapRadar : MonoBehaviour
    {
        // Valores provisionales (MAP01): ajustables desde el inspector en Play.
        [Header("Alcance")] public float RadarRadius = 40f;
        public float BigMapRadius = 100f;
        [Header("Tamaño (px a 1920×1080)")] public float SmallSizePx = 200f;
        public float BigSizePx = 760f;
        [Tooltip("Mapa grande: margen libre arriba y abajo (objetivo de capítulo, barra de habilidades). En pantallas anchas y bajas encoge.")]
        public float BigVerticalMarginPx = 170f;
        [Tooltip("Esquina superior derecha: margen derecho y distancia desde arriba (deja libre el panel de objetivo y la racha de TowerHud).")]
        public Vector2 SmallOffsetPx = new Vector2(24f, 244f);
        [Header("Ritmo")] [Range(5f, 60f)] public float UpdateHz = 15f;
        public Key ToggleKey = Key.M;

        public static MinimapRadar Current { get; private set; }
        public bool BigMap { get; private set; }
        public Transform Player { get; private set; }

        // Serializable: si Unity recompila en mitad del Play, el pool sobrevive a la recarga y no deja iconos huérfanos.
        [System.Serializable] struct Icon { public RectTransform Rect; public Image Image; public Text Label; public bool On; }

        readonly List<Icon> pool = new List<Icon>(48);
        // etiquetas ya colocadas en este redibujado (mapa grande): la primera gana y las que la pisan se ocultan
        const int MaxLabels = 24;
        readonly Vector2[] labelPos = new Vector2[MaxLabels];
        readonly float[] labelWidth = new float[MaxLabels];
        int labelCount;
        readonly Dictionary<ForestCreatureBrain, MinimapEnemyKind> kinds = new Dictionary<ForestCreatureBrain, MinimapEnemyKind>();
        Canvas canvas; CanvasGroup group; RectTransform frame, iconLayer, arrow, north;
        Image backdrop;
        TowerHud hud; Camera cam;
        // capítulos (solo lectura): se oculta con bandas de cine o diálogo que espera clic; los gritos en combate (sin «▼») no lo ocultan
        StoryUi story; RectTransform storyBar; Behaviour storyHint;
        int lastScreenW, lastScreenH;
        // contador de perseguidores (abajo a la izquierda del radar): oculto con 0, late al subir
        RectTransform threatBadge; Text threatText; int threatCount = -1; float threatPulseUntil;
        public const float ThreatPulseSeconds = 0.3f;
        float nextTick, nextLookup, nextHudLookup, hudLookupUntil, kindsResetAt;

        public void Bind(Transform player)
        {
            Player = player;
            hud = FindAnyObjectByType<TowerHud>();
            hudLookupUntil = Time.unscaledTime + 15f;
        }

        void Awake()
        {
            Current = this;
            canvas = UiKit.Canvas("MinimapCanvas", 45);
            canvas.transform.SetParent(transform, false);
            Object.Destroy(canvas.GetComponent<GraphicRaycaster>()); // el radar no recibe clics
            group = canvas.gameObject.AddComponent<CanvasGroup>(); group.interactable = false; group.blocksRaycasts = false;

            frame = UiKit.Rect(canvas.transform, "Radar", Vector2.one, Vector2.one, Vector2.zero, Vector2.zero);
            backdrop = AddImage(frame, "Fondo", MinimapSprites.Circle, new Color(0.04f, 0.03f, 0.05f, 0.62f));
            AddImage(UiKit.Stretch(frame, "MedioRadio"), "Anillo", MinimapSprites.Ring, new Color(1f, 1f, 1f, 0.12f)).rectTransform.localScale = Vector3.one * 0.5f;
            AddImage(frame, "Borde", MinimapSprites.Ring, new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.85f));
            iconLayer = UiKit.Stretch(frame, "Iconos");

            north = UiKit.Rect(frame, "Norte", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-12f, -12f), new Vector2(12f, 12f));
            var n = UiKit.Text(north, "N", "N", 20, UiKit.Gold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
            n.horizontalOverflow = HorizontalWrapMode.Overflow;

            arrow = UiKit.Rect(frame, "Jugador", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-9f, -9f), new Vector2(9f, 9f));
            var a = arrow.gameObject.AddComponent<Image>(); a.sprite = MinimapSprites.Arrow; a.color = Color.white; a.raycastTarget = false;
            arrow.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

            iconLayer.SetAsLastSibling(); // un enemigo pegado al jugador se ve encima de la flecha

            threatBadge = UiKit.Rect(frame, "Perseguidores", Vector2.zero, Vector2.zero, new Vector2(-14f, -6f), new Vector2(46f, 26f));
            AddImage(threatBadge, "Fondo", MinimapSprites.Circle, new Color(0.75f, 0.06f, 0.04f, 0.92f)); // óvalo 60×32
            threatText = UiKit.Text(threatBadge, "Numero", "", 22, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
            threatText.horizontalOverflow = HorizontalWrapMode.Overflow;
            threatBadge.gameObject.SetActive(false);
            ApplyLayout();
        }

        void OnDestroy() { if (Current == this) Current = null; }

        static Image AddImage(RectTransform parent, string name, Sprite sprite, Color color)
        {
            var i = UiKit.Image(parent, name, color, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            i.sprite = sprite; i.raycastTarget = false; return i;
        }

        void ApplyLayout()
        {
            if (BigMap)
            {
                frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f); frame.pivot = new Vector2(0.5f, 0.5f);
                float canvasH = ((RectTransform)canvas.transform).rect.height;
                float big = canvasH > 1f ? Mathf.Min(BigSizePx, canvasH - 2f * BigVerticalMarginPx) : BigSizePx;
                frame.sizeDelta = Vector2.one * Mathf.Max(SmallSizePx, big); frame.anchoredPosition = Vector2.zero;
                backdrop.color = new Color(0.04f, 0.03f, 0.05f, 0.78f);
            }
            else
            {
                frame.anchorMin = frame.anchorMax = Vector2.one; frame.pivot = Vector2.one;
                frame.sizeDelta = Vector2.one * SmallSizePx; frame.anchoredPosition = new Vector2(-SmallOffsetPx.x, -SmallOffsetPx.y);
                backdrop.color = new Color(0.04f, 0.03f, 0.05f, 0.62f);
            }
            nextTick = 0f; // redibujar ya
        }

        public void SetBigMap(bool big) { if (BigMap == big) return; BigMap = big; ApplyLayout(); }

        void Update()
        {
            float now = Time.unscaledTime;
            if (!Player && now >= nextLookup)
            {
                nextLookup = now + 1f;
                var p = MinimapBootstrap.FindPlayer();
                if (p) Bind(p);
            }
            if ((!hud && !story) && now < hudLookupUntil && now >= nextHudLookup)
            {
                nextHudLookup = now + 1f;
                hud = FindAnyObjectByType<TowerHud>();
                story = FindAnyObjectByType<StoryUi>();
                storyBar = story ? story.transform.Find("StoryCanvas/BandaSup") as RectTransform : null;
                var h = story ? story.transform.Find("StoryCanvas/Dialogo/Avance") : null;
                storyHint = h ? h.GetComponent<Text>() : null;
            }

            bool cinematic = story && ((story.DialogueOpen && (!storyHint || storyHint.enabled)) || (storyBar && storyBar.offsetMin.y < -1f));
            bool visible = Player && Player.gameObject.activeInHierarchy && Time.timeScale > 0f && !(hud && hud.Paused) && !cinematic;
            group.alpha = visible ? 1f : 0f;
            if (!visible) return;

            if (Screen.width != lastScreenW || Screen.height != lastScreenH) { lastScreenW = Screen.width; lastScreenH = Screen.height; ApplyLayout(); }

            var kb = Keyboard.current;
            if (kb != null && ToggleKey != Key.None && kb[ToggleKey].wasPressedThisFrame) SetBigMap(!BigMap);

            if (now < nextTick) return;
            nextTick = now + 1f / Mathf.Max(1f, UpdateHz);
            Redraw(now);
        }

        void Redraw(float now)
        {
            if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
            var camT = cam ? cam.transform : Player;
            float camYaw = MinimapMath.Yaw(camT.forward, camT.up);
            float half = frame.sizeDelta.x * 0.5f;
            float radiusPx = half * 0.86f; // los del borde quedan dentro del aro dorado
            float worldRadius = BigMap ? BigMapRadius : RadarRadius;
            Vector3 center = Player.position;

            arrow.localEulerAngles = new Vector3(0f, 0f, MinimapMath.ArrowAngle(MinimapMath.Yaw(Player.forward, Player.up), camYaw));
            north.anchoredPosition = MinimapMath.ToRadar(Vector3.forward * 1e4f, camYaw, worldRadius, half - 2f, out _);

            int used = 0; labelCount = 0;
            // dos pasadas: portal/altares (Ring, Diamond) primero, así su etiqueta gana a la de fragmentos y puntos
            var markers = MinimapMarker.Active;
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < markers.Count; i++)
            {
                var m = markers[i];
                if (!m || MinimapMath.IsPriorityIcon(m.Icon) != (pass == 0)) continue;
                var p = MinimapMath.ToRadar(m.transform.position - center, camYaw, worldRadius, radiusPx, out bool edge);
                if (edge && !m.ShowWhenOutOfRange) continue;
                var c = m.Color; float size = m.SizePx;
                if (edge) { size *= 0.75f; c.a *= 0.7f; }
                Place(used++, p, size, c, m.Icon, BigMap ? m.Label : null);
            }

            if (now >= kindsResetAt) { kinds.Clear(); kindsResetAt = now + 2f; } // reclasificar (élites marcados tarde, criaturas destruidas)
            var members = ForestPack.Members;
            int hunting = 0;
            for (int i = 0; i < members.Count; i++)
            {
                var b = members[i];
                if (!b || !b.isActiveAndEnabled || !MinimapMath.IsVisibleState(b.State)) continue;
                if (b.Health && !b.Health.IsAlive) continue;
                if (b.Target == Player && MinimapMath.IsHunting(b.State)) hunting++;
                if (!kinds.TryGetValue(b, out var kind)) { kind = MinimapMath.Classify(b.transform); kinds[b] = kind; }
                var p = MinimapMath.ToRadar(b.transform.position - center, camYaw, worldRadius, radiusPx, out bool edge);
                var c = MinimapMath.EnemyColor(b.State, kind, now);
                float size = MinimapMath.EnemySizePx(kind) * (BigMap ? 1.25f : 1f);
                if (edge) { size *= 0.7f; c.a *= 0.75f; }
                Place(used++, p, size, c, kind == MinimapEnemyKind.Boss ? MinimapIcon.Diamond : MinimapIcon.Dot, null);
            }

            SetThreat(hunting, now);

            // rocas en vuelo: aro naranja parpadeante donde caerán y punto pequeño en el disco (encima de todo)
            for (int i = 0; i < members.Count; i++)
            {
                var b = members[i];
                var rock = b ? b.Rock : null;
                if (!rock || rock.State != ForestRockThrow.Phase.Flight) continue;
                var land = MinimapMath.ToRadar(rock.Landing - center, camYaw, worldRadius, radiusPx, out bool landEdge);
                var lc = MinimapMath.RockWarning(now);
                // 30 px: más grande que la flecha (18 px), así una roca que cae sobre el jugador se ve rodeándola
                Place(used++, land, (landEdge ? 14f : 30f) * (BigMap ? 1.4f : 1f), lc, MinimapIcon.Ring, null);
                var disc = MinimapMath.ToRadar(rock.RockPosition - center, camYaw, worldRadius, radiusPx, out _);
                Place(used++, disc, 6f * (BigMap ? 1.4f : 1f), new Color(lc.r, lc.g, lc.b, 1f), MinimapIcon.Dot, null);
            }

            for (int i = used; i < pool.Count; i++)
                if (pool[i].On) { var ic = pool[i]; ic.On = false; ic.Rect.gameObject.SetActive(false); pool[i] = ic; }
        }

        void Place(int index, Vector2 pos, float size, Color color, MinimapIcon shape, string label)
        {
            while (pool.Count <= index) pool.Add(CreateIcon(pool.Count));
            var ic = pool[index];
            if (!ic.On) { ic.On = true; ic.Rect.gameObject.SetActive(true); }
            ic.Rect.anchoredPosition = pos;
            ic.Rect.sizeDelta = new Vector2(size, size);
            ic.Rect.localEulerAngles = shape == MinimapIcon.Diamond ? new Vector3(0f, 0f, 45f) : Vector3.zero;
            var sprite = shape == MinimapIcon.Dot ? MinimapSprites.Circle : shape == MinimapIcon.Ring ? MinimapSprites.RingThick : null;
            if (ic.Image.sprite != sprite) ic.Image.sprite = sprite;
            ic.Image.color = color;

            bool wantLabel = !string.IsNullOrEmpty(label) && ClaimLabel(pos, size, label);
            if (wantLabel && !ic.Label)
            {
                ic.Label = UiKit.Text(ic.Rect, "Etiqueta", "", 18, Color.white, TextAnchor.LowerCenter,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-120f, 2f), new Vector2(120f, 26f));
            }
            if (ic.Label)
            {
                if (ic.Label.gameObject.activeSelf != wantLabel) ic.Label.gameObject.SetActive(wantLabel);
                if (wantLabel && !ReferenceEquals(ic.Label.text, label)) ic.Label.text = label;
                if (wantLabel) ic.Label.rectTransform.localEulerAngles = shape == MinimapIcon.Diamond ? new Vector3(0f, 0f, -45f) : Vector3.zero;
            }
            pool[index] = ic;
        }

        void SetThreat(int count, float now)
        {
            if (count != threatCount)
            {
                if (count > threatCount && count > 0) threatPulseUntil = now + ThreatPulseSeconds;
                threatCount = count;
                threatBadge.gameObject.SetActive(count > 0);
                if (count > 0) threatText.text = MinimapMath.ThreatLabel(count);
            }
            float k = now < threatPulseUntil ? (threatPulseUntil - now) / ThreatPulseSeconds : 0f;
            threatBadge.localScale = Vector3.one * (1f + 0.35f * k);
        }

        /// <summary>Reserva sitio para la etiqueta (encima del icono); false si pisaría otra o ya no caben más.</summary>
        bool ClaimLabel(Vector2 iconPos, float iconSize, string label)
        {
            if (labelCount >= MaxLabels) return false;
            var center = iconPos + new Vector2(0f, iconSize * 0.5f + 2f + MinimapMath.LabelHeightPx * 0.5f);
            float w = MinimapMath.LabelWidthPx(label);
            for (int i = 0; i < labelCount; i++)
                if (MinimapMath.LabelsOverlap(center, w, labelPos[i], labelWidth[i])) return false;
            labelPos[labelCount] = center; labelWidth[labelCount] = w; labelCount++;
            return true;
        }

        Icon CreateIcon(int i)
        {
            var r = UiKit.Rect(iconLayer, "Icono_" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var img = r.gameObject.AddComponent<Image>(); img.raycastTarget = false;
            r.gameObject.SetActive(false);
            return new Icon { Rect = r, Image = img, On = false };
        }
    }
}
