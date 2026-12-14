using LegendsAscend.Save;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Hielo
{
    /// <summary>
    /// The two things to win in a cave, both one-time and saved with a stable id in SaveData.World.CollectedPickups:
    /// the blue flame at the end of the parkour (press E next to it: the cave counts as completed and stays lit) and a hidden
    /// "ice echo" (touching it collects it). Provisional: no reward is attached to either yet.
    /// </summary>
    public sealed class HieloCaveGoals : MonoBehaviour
    {
        [SerializeField] private string flameId = "";          // "hielo.cueva.N.llama"
        [SerializeField] private string secretId = "";         // "hielo.cueva.N.secreto"
        [SerializeField] private Transform flameBase;
        [SerializeField] private GameObject flame;             // visual of the lit flame
        [SerializeField] private GameObject secret;            // visual of the hidden echo
        [SerializeField] private float flameReach = 4f;
        [SerializeField] private float secretReach = 1.8f;

        public string FlameId => flameId;
        public Vector3 FlamePosition => flameBase.position;
        bool MissionLocked => flameId.StartsWith("hielo.cueva.",System.StringComparison.Ordinal) &&
            Story.HistoriaDirector.Instance && Story.HistoriaDirector.Instance.Mission<5 &&
            !SaveService.Current.Story.GetFlag("hist.rescue.boss");
        public string SecretId => secretId;
        public bool Completed => SaveService.Current.World.IsCollected(flameId);
        public bool SecretFound => SaveService.Current.World.IsCollected(secretId);

        public string flameLabel = "azul";
        public string secretLabel = "hielo";
        private bool near, litShown;
        private string message = "";
        private float messageUntil;

        public void Configure(string flameKey, string secretKey, Transform brazier, GameObject flameVisual, GameObject secretVisual)
        {
            flameId = flameKey; secretId = secretKey; flameBase = brazier; flame = flameVisual; secret = secretVisual;
        }

        private void OnEnable() { litShown = false; SaveService.Loaded += Apply; Apply(SaveService.Current); }
        private void OnDisable() { SaveService.Loaded -= Apply; near = false; }

        private void Apply(SaveData data)
        {
            bool lit = data.World.IsCollected(flameId);
            if (flame) flame.SetActive(lit);
            if (!lit) litShown = false;
            if (secret) secret.SetActive(!data.World.IsCollected(secretId));
        }

        private void Update()
        {
            Transform player = HieloCaveZone.Player;
            near = false;
            if (flame && flame.activeSelf && !litShown && flameBase && HieloReveal.Instance)
            {
                HieloReveal.Instance.Keep(flameBase.position + Vector3.up * 7f, 130f, 0.75f);
                litShown = true;
            }
            if (!player) return;
            Vector3 chest = player.position + Vector3.up;
            if (secret && secret.activeSelf && (chest - secret.transform.position).sqrMagnitude < secretReach * secretReach) TakeSecret();
            if (!flameBase || Completed || MissionLocked || Time.timeScale<=0) return;
            Vector3 d = chest - flameBase.position;
            if (new Vector2(d.x, d.z).sqrMagnitude > flameReach * flameReach || Mathf.Abs(d.y) > 3f) return;
            near = true;
            var kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame) Light();
        }

        public bool Light()
        {
            if (MissionLocked || !SaveService.Current.World.MarkCollected(flameId)) return false;
            SaveService.Save();
            if (flame) flame.SetActive(true);
            if (HieloReveal.Instance && flameBase) HieloReveal.Instance.Emit(flameBase.position + Vector3.up * 2f, 1.2f, 80f, 5f);
            Say($"Cueva completada: la llama {flameLabel} queda encendida");
            return true;
        }

        public bool TakeSecret()
        {
            if (!SaveService.Current.World.MarkCollected(secretId)) return false;
            SaveService.Save();
            if (HieloReveal.Instance && secret) HieloReveal.Instance.Emit(secret.transform.position, 1f, 18f, 2f);
            if (secret) secret.SetActive(false);
            Say($"Secreto encontrado: Eco de {secretLabel}");
            return true;
        }

        private void Say(string text) { message = text; messageUntil = Time.unscaledTime + 4f; }

        private void OnGUI()
        {
            string text = Time.unscaledTime < messageUntil ? message : near ? $"Presiona la tecla E para encender la llama {flameLabel}" : null;
            if (text == null) return;
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Max(16, Screen.height / 40), fontStyle = FontStyle.Bold };
            var rect = new Rect(0f, Screen.height * 0.72f, Screen.width, Screen.height * 0.08f);
            style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
            style.normal.textColor = new Color(0.7f, 0.95f, 1f);
            GUI.Label(rect, text, style);
        }
    }
}
