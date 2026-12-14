using LegendsAscend.Menu;
using LegendsAscend.UI.HUD;
using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.Progression
{
    /// <summary>
    /// Provisional uGUI readout, bottom left: thin XP bar, level, coins, fragments/stones and MP; centred notices for
    /// +XP, level up, fragments and "stone ready to forge"; plus floating damage numbers (<see cref="DamageNumbers"/>).
    /// Presentation only: reads PlayerProgression and PlayerMana, decides nothing. Texts change only on events (or when
    /// the rounded MP changes), so the steady state does not allocate or rebuild meshes. Replaces the old IMGUI version.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProgressionHud : MonoBehaviour
    {
        public PlayerProgression Progression;
        public PlayerMana Mana;
        public bool ShowMana = true;
        public bool ShowDamageNumbers = true;
        [Tooltip("Seconds the '+XP' / level-up notice stays on screen.")]
        public float NoticeSeconds = 2.5f;
        public int SortingOrder = 5;

        static readonly Color XpColor = new Color(1f, 0.8f, 0.2f);

        Canvas canvas;
        RectTransform xpFill;
        Text levelText, xpText, coinsText, stonesText, manaText, noticeText;
        CanvasRenderer noticeRenderer;
        float noticeUntil = -1f;
        bool noticeIsLevel;
        int lastMana = int.MinValue, lastManaMax = int.MinValue;
        bool forgeHinted;

        void Awake()
        {
            if (!Progression) Progression = GetComponentInParent<PlayerProgression>();
            if (!Mana) Mana = GetComponentInParent<PlayerMana>();
            Build();
        }

        void Build()
        {
            canvas = UiKit.Canvas("HUD_Progresion", SortingOrder);
            var ray = canvas.GetComponent<GraphicRaycaster>(); if (ray) Destroy(ray); // display only
            var root = canvas.transform;

            // bottom-left block, 1920x1080 reference
            var block = UiKit.Rect(root, "Progresion", Vector2.zero, Vector2.zero, new Vector2(28, 26), new Vector2(448, 150));
            levelText = UiKit.Text(block, "Nivel", "", 40, UiKit.Gold, TextAnchor.LowerLeft,
                                   new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -52), new Vector2(150, 0), FontStyle.Bold);
            xpText = UiKit.Text(block, "XP", "", 20, new Color(1, 1, 1, 0.85f), TextAnchor.LowerRight,
                                new Vector2(0, 1), new Vector2(1, 1), new Vector2(150, -52), new Vector2(0, -8));
            var bar = UiKit.Image(block, "BarraXP", new Color(0f, 0f, 0f, 0.6f), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -62), new Vector2(0, -56));
            var fill = UiKit.Image(bar.transform, "Relleno", XpColor, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            xpFill = fill.rectTransform;
            coinsText = UiKit.Text(block, "Monedas", "", 22, Color.white, TextAnchor.MiddleLeft,
                                   new Vector2(0, 1), new Vector2(0.4f, 1), new Vector2(0, -94), new Vector2(0, -66));
            stonesText = UiKit.Text(block, "Piedras", "", 22, Color.white, TextAnchor.MiddleLeft,
                                    new Vector2(0.4f, 1), new Vector2(1, 1), new Vector2(0, -94), new Vector2(0, -66));
            manaText = UiKit.Text(block, "Mana", "", 20, new Color(0.55f, 0.75f, 1f), TextAnchor.MiddleLeft,
                                  new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -122), new Vector2(0, -96));
            manaText.gameObject.SetActive(ShowMana && Mana);

            noticeText = UiKit.Text(root, "Aviso", "", 44, UiKit.Gold, TextAnchor.MiddleCenter,
                                    new Vector2(0, 0.74f), new Vector2(1, 0.80f), Vector2.zero, Vector2.zero, FontStyle.Bold);
            noticeRenderer = noticeText.canvasRenderer;
            noticeText.gameObject.SetActive(false);

            if (ShowDamageNumbers) DamageNumbers.Create(root, Progression ? Progression.transform : transform);
        }

        void OnEnable()
        {
            if (canvas) canvas.gameObject.SetActive(true);
            if (!Progression) return;
            Progression.XpGained += OnXp; Progression.LevelChanged += OnLevel; Progression.CoinsChanged += OnCoins;
            if (Progression.Fragments != null) Progression.Fragments.Changed += OnStones;
            RefreshAll();
        }

        void OnDisable()
        {
            if (canvas) canvas.gameObject.SetActive(false);
            if (!Progression) return;
            Progression.XpGained -= OnXp; Progression.LevelChanged -= OnLevel; Progression.CoinsChanged -= OnCoins;
            if (Progression.Fragments != null) Progression.Fragments.Changed -= OnStones;
        }

        void OnDestroy() { if (canvas) Destroy(canvas.gameObject); }

        void OnXp(int amount)
        {
            RefreshLevel();
            if (!(noticeIsLevel && Time.time < noticeUntil)) Show($"+{amount} XP", false);
        }
        void OnLevel(int oldLevel, int newLevel) { RefreshLevel(); Show($"¡Nivel {newLevel}!", true); }
        void OnCoins(int coins) { coinsText.text = $"Monedas  {coins}"; }

        void OnStones()
        {
            RefreshStones();
            var f = Progression.Fragments;
            if (f.CanForge && !forgeHinted && !(noticeIsLevel && Time.time < noticeUntil)) Show("Piedra mágica lista para forjar  [I]", false);
            forgeHinted = f.CanForge;
        }

        void RefreshAll()
        {
            RefreshLevel(); RefreshStones();
            OnCoins(Progression.Coins);
            forgeHinted = Progression.Fragments != null && Progression.Fragments.CanForge;
        }

        void RefreshLevel()
        {
            var lv = Progression.Level;
            if (lv == null) return;
            float fill = lv.IsMaxLevel ? 1f : lv.XpToNextLevel > 0 ? (float)lv.XpIntoLevel / lv.XpToNextLevel : 0f;
            xpFill.anchorMax = new Vector2(Mathf.Clamp01(fill), 1f);
            levelText.text = $"Nv {lv.Level}";
            xpText.text = lv.IsMaxLevel ? "MÁX" : $"{lv.XpIntoLevel} / {lv.XpToNextLevel} XP";
        }

        void RefreshStones()
        {
            var f = Progression.Fragments;
            if (f == null) return;
            stonesText.text = $"Fragmentos {f.Fragments}   Piedras {f.FreeStones}/{f.Stones}";
        }

        void Show(string text, bool isLevel)
        {
            noticeText.text = text;
            noticeText.color = isLevel ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.92f, 0.7f);
            noticeIsLevel = isLevel;
            noticeUntil = Time.time + NoticeSeconds;
            noticeText.gameObject.SetActive(true);
            noticeRenderer.SetAlpha(1f);
        }

        void Update()
        {
            if (noticeUntil >= 0f)
            {
                float left = noticeUntil - Time.time;
                if (left <= 0f) { noticeUntil = -1f; noticeIsLevel = false; noticeText.gameObject.SetActive(false); }
                else if (left < 0.5f) noticeRenderer.SetAlpha(left / 0.5f);
            }
            if (ShowMana && Mana)
            {
                int cur = Mathf.RoundToInt(Mana.Current), max = Mathf.RoundToInt(Mana.Maximum);
                if (cur != lastMana || max != lastManaMax)
                {
                    lastMana = cur; lastManaMax = max;
                    manaText.text = $"Maná {cur}/{max}";
                }
            }
        }
    }
}
