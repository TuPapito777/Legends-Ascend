using LegendsAscend.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.UI
{
    /// <summary>
    /// Small health bar above an enemy's head (presentation only: reads <see cref="Health"/>, never writes it).
    /// Builds its own tiny world-space canvas at runtime, kept outside the enemy hierarchy so the enemy's scale and
    /// rotation never distort it; it follows the enemy and faces the camera in LateUpdate.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyHealthBar : MonoBehaviour
    {
        public Health Target;
        [Header("Placement (provisional)")]
        [Tooltip("Metres above the top of the enemy's visible mesh.")]
        public float HeadClearance = 0.08f;
        [Tooltip("Bar size in metres.")]
        public Vector2 Size = new Vector2(0.6f, 0.06f);
        [Header("Look")]
        public Color Fill = new Color(0.86f, 0.12f, 0.16f, 1f);
        public Color Trail = new Color(1f, 0.85f, 0.55f, 0.9f);
        public Color Back = new Color(0f, 0f, 0f, 0.65f);
        [Tooltip("Seconds the light 'lost life' segment waits before shrinking.")]
        public float TrailDelay = 0.35f;
        public float TrailSpeed = 1.2f;
        public bool HideWhenFull;
        public bool HideOnDeath = true;

        const float PixelsPerMetre = 200f;
        GameObject root; RectTransform fillRect, trailRect; Canvas canvas;
        float shown = 1f, trail = 1f, trailHold; float height = 2f;
        Camera cam; Health subscribed; Transform head; bool headIsTop;

        void Awake()
        {
            if (!Target) Target = GetComponent<Health>();
            Build();
        }

        void OnEnable()
        {
            if (Target && subscribed != Target) { Target.Changed += OnChanged; subscribed = Target; }
            MeasureHeight();
            Refresh(true);
        }

        void OnDisable()
        {
            if (subscribed) subscribed.Changed -= OnChanged;
            subscribed = null;
            if (root) root.SetActive(false);
        }

        void OnDestroy() { if (root) Destroy(root); }

        Text guardHint;
        void GuardHint(float pct)
        {
            bool active=Target.BasicGuardFraction>0 && pct<=Target.BasicGuardFraction+.0001f && pct>0;
            if(active && !guardHint)
            {
                var hint=new GameObject("Guardia",typeof(RectTransform),typeof(Text),typeof(Outline));
                hint.transform.SetParent(root.transform,false);
                guardHint=hint.GetComponent<Text>();
                guardHint.raycastTarget=false;
                guardHint.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                guardHint.fontSize=31;
                guardHint.alignment=TextAnchor.MiddleCenter;
                guardHint.color=new Color(1,.86f,.5f);
                guardHint.text="Usa habilidades";
                guardHint.rectTransform.sizeDelta=new Vector2(320,52);
                guardHint.rectTransform.anchoredPosition=Vector2.up*(Size.y*PixelsPerMetre*.5f+25);
                hint.GetComponent<Outline>().effectDistance=new Vector2(2,-2);
            }
            if(guardHint)guardHint.enabled=active;
        }
        void OnChanged(Health h) => Refresh(false);

        void Refresh(bool snap)
        {
            if (!Target || !root) return;
            float pct = Target.MaximumHealth > 0f ? Mathf.Clamp01(Target.CurrentHealth / Target.MaximumHealth) : 0f;
            GuardHint(pct);
            if (pct < shown) trailHold = TrailDelay; else trail = pct;   // heal: no trail
            shown = pct;
            if (snap) trail = pct;
            SetWidth(fillRect, shown); SetWidth(trailRect, Mathf.Max(trail, shown));
            bool visible = !(HideOnDeath && !Target.IsAlive) && !(HideWhenFull && pct >= 0.999f);
            if (root.activeSelf != visible) root.SetActive(visible);
        }

        void LateUpdate()
        {
            if (!root || !root.activeSelf) return;
            if (trail > shown)
            {
                if (trailHold > 0f) trailHold -= Time.deltaTime;
                else { trail = Mathf.MoveTowards(trail, shown, TrailSpeed * Time.deltaTime); SetWidth(trailRect, trail); }
            }
            if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
            // follows the animated head (root x/z keeps it steady); rigs without a head use the measured height
            Vector3 anchor = head ? head.position + Vector3.up * (headIsTop ? 0f : 0.15f) : transform.position + Vector3.up * height;
            root.transform.position = anchor + Vector3.up * HeadClearance;
            if (cam) root.transform.rotation = cam.transform.rotation;   // billboard: parallel to the view plane
        }

        // Top of the visible body (meshes only; particles/trails ignored), relative to the root, measured once per enable.
        void MeasureHeight()
        {
            head = null; headIsTop = false;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.EndsWith("HeadTop_End")) { head = t; headIsTop = true; break; }
                if (!head && (n == "Head" || n.EndsWith(":Head") || n.EndsWith("_Head"))) head = t;
            }
            float top = float.NegativeInfinity;
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r is SkinnedMeshRenderer || r is MeshRenderer) top = Mathf.Max(top, r.bounds.max.y);
            if (float.IsNegativeInfinity(top)) { var c = GetComponent<Collider>(); top = c ? c.bounds.max.y : transform.position.y + 2f; }
            height = Mathf.Max(0.5f, top - transform.position.y);
        }

        void Build()
        {
            root = new GameObject(name + " HealthBar");
            root.SetActive(false);
            canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = Size * PixelsPerMetre;
            rt.localScale = Vector3.one / PixelsPerMetre;
            Image(root.transform, "Back", Back, -2f);
            trailRect = Image(root.transform, "Trail", Trail, 0f);
            fillRect = Image(root.transform, "Fill", Fill, 0f);
        }

        // inset < 0 grows the rect (border around the bar)
        static RectTransform Image(Transform parent, string n, Color c, float inset)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
            var img = go.GetComponent<Image>(); img.color = c; img.raycastTarget = false;
            return rt;
        }

        static void SetWidth(RectTransform rt, float pct)
        {
            if (!rt) return;
            rt.anchorMax = new Vector2(Mathf.Clamp01(pct), 1f);
        }
    }
}
