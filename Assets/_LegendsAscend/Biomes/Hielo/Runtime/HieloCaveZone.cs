using UnityEngine;

namespace LegendsAscend.Hielo
{
    /// <summary>
    /// Volume of one cave interior. Knows whether the player is deep inside and, while that is true, dims the sky light of the
    /// scene and hides the snowfall; everything is restored on the way out. Presentation only.
    /// </summary>
    public sealed class HieloCaveZone : MonoBehaviour
    {
        [SerializeField] private Bounds volume;
        [SerializeField] private float surface;       // terrain level at the mouth (m)
        [SerializeField] private float darkDepth = 7f;

        public void Configure(Bounds bounds, float surfaceLevel) { volume = bounds; surface = surfaceLevel; }

        public static HieloCaveZone Current { get; private set; }
        public static Transform Player { get; private set; }

        private static HieloCaveZone owner;           // zone that is darkening the scene right now
        private static float blend, nextPlayerSearch;
        private static float ambient, sunIntensity, fogDensity;
        private static Color sky, equator, ground, fog;
        private static GameObject[] snow;
        private static Terrain[] terrains;            // not drawn while deep underground: they cannot be seen from there
        private static LightShadows sunShadows;
        private static bool hidden;
        private const float HideDepth = 20f;          // m below the mouth; the way down is no longer in sight of the outside

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Current = null; Player = null; owner = null; blend = 0f; nextPlayerSearch = 0f; snow = null; terrains = null; hidden = false; }

        private static void FindPlayer()
        {
            var hero=Personajes.PersonajeJugable.TransformActivo;
            if(hero && hero.gameObject.activeInHierarchy){ Player=hero;return; }
            if (Player && Player.gameObject.activeInHierarchy) return;
            if (Time.unscaledTime < nextPlayerSearch) return;
            nextPlayerSearch = Time.unscaledTime + 0.5f;
            var tagged = GameObject.FindWithTag("Player");
            if (tagged) { Player = tagged.transform; return; }
            var body = FindFirstObjectByType<CharacterController>();
            Player = body ? body.transform : null;
        }

        private void Update()
        {
            FindPlayer();
            bool inside = Player && volume.Contains(Player.position + Vector3.up * 0.5f) && Player.position.y < surface - 1.5f;
            if (inside) Current = this;
            else if (Current == this) Current = null;

            if (inside && owner == null) Capture();
            if (owner != this) return;
            float depth = Player ? Mathf.Clamp01((surface - 1.5f - Player.position.y) / darkDepth) : 0f;
            blend = Mathf.MoveTowards(blend, inside ? depth : 0f, Time.deltaTime * 1.5f);
            Apply(blend);
            HideOutside(inside && Player.position.y < surface - HideDepth);
            if (!inside && blend <= 0f) Release();
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
            if (owner == this) { blend = 0f; Apply(0f); HideOutside(false); Release(); }
        }

        private void Capture()
        {
            owner = this;
            ambient = RenderSettings.ambientIntensity; fogDensity = RenderSettings.fogDensity; fog = RenderSettings.fogColor;
            sky = RenderSettings.ambientSkyColor; equator = RenderSettings.ambientEquatorColor; ground = RenderSettings.ambientGroundColor;
            sunIntensity = RenderSettings.sun ? RenderSettings.sun.intensity : 0f;
            var found = FindObjectsByType<HieloNevada>(FindObjectsSortMode.None);
            snow = new GameObject[found.Length];
            for (int i = 0; i < found.Length; i++) snow[i] = found[i].gameObject;
            terrains = FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        }

        private static void HideOutside(bool hide)
        {
            if (hide == hidden || terrains == null) return;
            hidden = hide;
            foreach (var t in terrains) if (t) { t.drawHeightmap = !hide; t.drawTreesAndFoliage = !hide; }
            if (!RenderSettings.sun) return;
            if (hide) { sunShadows = RenderSettings.sun.shadows; RenderSettings.sun.shadows = LightShadows.None; }
            else RenderSettings.sun.shadows = sunShadows;
        }

        private static void Apply(float k)
        {
            const float dim = 0.07f;
            RenderSettings.ambientSkyColor = Color.Lerp(sky, sky * dim, k);
            RenderSettings.ambientEquatorColor = Color.Lerp(equator, equator * dim, k);
            RenderSettings.ambientGroundColor = Color.Lerp(ground, ground * dim, k);
            RenderSettings.fogColor = Color.Lerp(fog, new Color(0.004f, 0.008f, 0.02f), k);
            if (RenderSettings.sun) RenderSettings.sun.intensity = Mathf.Lerp(sunIntensity, 0f, k);
            if (snow != null) foreach (var s in snow) if (s && s.activeSelf != k < 0.35f) s.SetActive(k < 0.35f);
        }

        private static void Release() { HideOutside(false); owner = null; snow = null; terrains = null; }
    }
}
