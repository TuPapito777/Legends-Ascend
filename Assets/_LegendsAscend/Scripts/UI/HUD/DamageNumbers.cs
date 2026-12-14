using LegendsAscend.Combat;
using LegendsAscend.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.UI.HUD
{
    /// <summary>
    /// Floating damage numbers (uGUI, screen space). Presentation only: listens to <see cref="Health.AnyDamaged"/>.
    /// Fixed pool of Text labels created up front; the oldest label is reused when all are busy. Steady state allocates
    /// nothing: number strings are cached, text is set only on spawn, and motion/fade use anchoredPosition and
    /// CanvasRenderer alpha (no mesh rebuild). Gold = damage dealt by the player, red = damage taken by the player.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DamageNumbers : MonoBehaviour
    {
        [Min(4)] public int PoolSize = 24;
        public float Lifetime = 0.9f;
        public float RisePixels = 90f;
        [Tooltip("Hits from other sources on other targets (enemy vs enemy) are hidden.")]
        public bool OnlyPlayerRelated = true;

        static readonly Color Dealt = new Color(1f, 0.86f, 0.35f);
        static readonly Color Crit = new Color(1f, 0.45f, 0.12f);
        static readonly Color Taken = new Color(1f, 0.25f, 0.22f);
        const int CachedNumbers = 2000;
        static string[] numberCache;

        struct Item { public RectTransform Rect; public Text Text; public CanvasRenderer Renderer; public Vector3 World; public Vector2 Drift; public float Born; public float Scale; public bool Live; }

        Item[] items;
        int next;
        Transform player;
        Camera cam;
        RectTransform area;

        /// <summary>Creates the pool under <paramref name="canvasRoot"/> (a screen-space canvas). Player may be null.</summary>
        public static DamageNumbers Create(Transform canvasRoot, Transform playerRoot)
        {
            var r = UiKit.Stretch(canvasRoot, "NumerosDeDano");
            var d = r.gameObject.AddComponent<DamageNumbers>();
            d.player = playerRoot; d.area = r;
            return d;
        }

        public void SetPlayer(Transform playerRoot) { player = playerRoot; }

        void Awake()
        {
            if (!area) area = (RectTransform)transform;
            items = new Item[Mathf.Max(4, PoolSize)];
            for (int i = 0; i < items.Length; i++)
            {
                var t = UiKit.Text(area, "Num", "", 34, Dealt, TextAnchor.MiddleCenter,
                                   new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-120, -30), new Vector2(120, 30), FontStyle.Bold);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                items[i] = new Item { Rect = t.rectTransform, Text = t, Renderer = t.canvasRenderer };
                t.gameObject.SetActive(false);
            }
        }

        void OnEnable() { Health.AnyDamaged += OnDamaged; }
        void OnDisable() { Health.AnyDamaged -= OnDamaged; }

        void OnDamaged(DamageReport report)
        {
            float amount = report.Change.Applied;
            if (amount <= 0f || report.Target == null) return;
            Transform target = report.Target.DamageRoot;
            if (!target) return;
            bool taken = player && target.IsChildOf(player);
            bool dealt = player && report.Request.Source && report.Request.Source.transform.IsChildOf(player);
            if (OnlyPlayerRelated && player && !taken && !dealt) return;

            Vector3 world = report.Request.Point;
            if (world == Vector3.zero || (world - target.position).sqrMagnitude > 25f) world = target.position + Vector3.up * 1.8f;

            ref Item it = ref items[next];
            next = (next + 1) % items.Length;
            it.World = world;
            it.Drift = new Vector2(Random.Range(-28f, 28f), 0f);
            it.Born = Time.time;
            it.Live = true;
            bool crit = report.Request.IsCritical;
            it.Scale = crit ? 1.35f : 1f;
            it.Text.text = Number(Mathf.Max(1, Mathf.RoundToInt(amount)));
            it.Text.color = taken ? Taken : crit ? Crit : Dealt;
            if (!it.Rect.gameObject.activeSelf) it.Rect.gameObject.SetActive(true);
            Place(ref it, 0f);
        }

        void LateUpdate()
        {
            float now = Time.time;
            for (int i = 0; i < items.Length; i++)
            {
                ref Item it = ref items[i];
                if (!it.Live) continue;
                float t = (now - it.Born) / Mathf.Max(0.05f, Lifetime);
                if (t >= 1f) { it.Live = false; it.Rect.gameObject.SetActive(false); continue; }
                Place(ref it, t);
            }
        }

        void Place(ref Item it, float t)
        {
            if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
            if (!cam) return;
            Vector3 sp = cam.WorldToScreenPoint(it.World);
            if (sp.z <= 0f) { it.Renderer.SetAlpha(0f); return; }
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, sp, null, out local)) return;
            float ease = 1f - (1f - t) * (1f - t);
            it.Rect.anchoredPosition = local + it.Drift * ease + new Vector2(0f, RisePixels * ease);
            float pop = t < 0.12f ? Mathf.Lerp(1.6f, 1f, t / 0.12f) : 1f;
            float s = it.Scale * pop;
            it.Rect.localScale = new Vector3(s, s, 1f);
            it.Renderer.SetAlpha(t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f);
        }

        static string Number(int n)
        {
            if (n >= CachedNumbers) return n.ToString();
            numberCache ??= new string[CachedNumbers];
            return numberCache[n] ??= n.ToString();
        }
    }
}
