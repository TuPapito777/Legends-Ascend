using System.Collections.Generic;
using LegendsAscend.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LegendsAscend.UI
{
    /// <summary>
    /// Aviso de peligro fuera de cámara (28-11-2026, provisional). Con la IA de escuadra las criaturas atacan por la
    /// espalda y lanzan rocas desde lejos; para que sea difícil pero justo, una flecha en el borde de la pantalla señala
    /// a cada criatura que prepara un zarpazo (rojo) o una roca (naranja) contra el jugador fuera del encuadre.
    /// Solo presentación: lee ForestPack/ForestCreatureCombo/ForestRockThrow y no decide nada del juego.
    /// Se instala solo en las escenas de juego (las mismas que el minimapa).
    /// </summary>
    public sealed class ThreatIndicator : MonoBehaviour
    {
        public static bool Enabled = true;
        [Tooltip("Distancia máxima (m) a la que se avisa.")] public float MaxDistance = 25f;
        [Tooltip("Radio de las flechas respecto a la mitad del lado corto de la pantalla.")] public float RadiusFactor = 0.78f;

        readonly List<Image> pool = new List<Image>();
        Canvas canvas; Camera cam; static Sprite arrow;
        static readonly Color Claw = new Color(1f, 0.12f, 0.08f), Rock = new Color(1f, 0.55f, 0.1f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded;
            OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnLoaded(Scene s, LoadSceneMode m)
        {
            if (!Enabled || !s.IsValid() || !MinimapBootstrap.IsGameplayScene(s.name) || FindAnyObjectByType<ThreatIndicator>()) return;
            var go = new GameObject("ThreatIndicator");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<ThreatIndicator>();
        }

        void Awake()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
            if (!arrow) arrow = MakeArrow();
        }

        Image Get(int i)
        {
            while (pool.Count <= i)
            {
                var go = new GameObject("Flecha", typeof(RectTransform));
                go.transform.SetParent(transform, false);
                var img = go.AddComponent<Image>(); img.sprite = arrow; img.raycastTarget = false;
                var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(70f, 56f);
                pool.Add(img);
            }
            return pool[i];
        }

        void LateUpdate()
        {
            int used = 0;
            if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam && Time.timeScale > 0f)
            {
                float radius = Mathf.Min(Screen.width, Screen.height) * 0.5f * RadiusFactor;
                var members = ForestPack.Members;
                for (int i = 0; i < members.Count; i++)
                {
                    var b = members[i];
                    if (!b || !b.isActiveAndEnabled || !b.Target || !b.Health || !b.Health.IsAlive) continue;
                    bool claw = b.Combo && b.Combo.IsAnticipating;
                    var rock = claw ? null : b.Rock;
                    bool throwing = rock && rock.Busy;
                    if (!claw && !throwing) continue;
                    Vector3 p = b.transform.position + Vector3.up;
                    if ((p - b.Target.position).sqrMagnitude > MaxDistance * MaxDistance) continue;
                    Vector3 v = cam.WorldToViewportPoint(p);
                    if (v.z > 0f && v.x > 0.06f && v.x < 0.94f && v.y > 0.08f && v.y < 0.92f) continue;   // ya se ve en pantalla
                    Vector3 local = cam.transform.InverseTransformDirection(p - cam.transform.position);
                    float ang = Mathf.Atan2(local.x, local.z);
                    var img = Get(used++);
                    img.gameObject.SetActive(true);
                    img.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * radius;
                    img.rectTransform.localRotation = Quaternion.Euler(0, 0, -ang * Mathf.Rad2Deg);
                    var c = claw ? Claw : Rock; c.a = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 18f);
                    img.color = c;
                    img.rectTransform.localScale = Vector3.one * (claw ? 1.15f : 0.95f);
                }
            }
            for (int i = used; i < pool.Count; i++) if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }

        /// <summary>Galón (chevron) blanco con borde suave, apuntando hacia arriba; se tiñe por código.</summary>
        static Sprite MakeArrow()
        {
            const int W = 64, H = 52;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "ThreatArrow", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W * 2f - 1f, t = (y + 0.5f) / H;
                    // galón: banda entre dos "V" invertidas
                    float outer = 1f - Mathf.Abs(u) * 0.95f, inner = outer - 0.38f;
                    float a = Mathf.Clamp01((outer - t) * 14f) * Mathf.Clamp01((t - inner) * 14f);
                    px[y * W + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
