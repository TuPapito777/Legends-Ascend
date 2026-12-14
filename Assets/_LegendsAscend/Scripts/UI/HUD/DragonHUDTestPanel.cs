using UnityEngine;

namespace LegendsAscend.UI.HUD
{
    /// <summary>
    /// TEMPORARY test panel for Test_HUD_Dragon (IMGUI, right side of the Game view). It only calls the public methods
    /// of the HUD data components. It lives in the test scene, never in the HUD prefab.
    /// </summary>
    public sealed class DragonHUDTestPanel : MonoBehaviour
    {
        public HUDVitals vitals;
        public HUDLevel level;
        public DragonCharge charge;
        public DragonHUDEffects effects;
        public bool visible = true;

        private string hpCur = "100", hpMax = "100", mpCur = "100", mpMax = "100", lvl = "1";
        private float chargeSlider;
        private bool autoCharge;
        private float autoStep = 5f, autoTimer;
        private Vector2 scroll;
        private GUIStyle box;

        private void Update()
        {
            if (autoCharge && charge != null)
            {   // step by step: +autoStep % every 0.4 s up to 100 %
                autoTimer += Time.unscaledDeltaTime;
                if (autoTimer >= 0.4f) { autoTimer = 0f; charge.AddPercent(autoStep); if (charge.IsFull) autoCharge = false; }
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;   // the project uses the new Input System
            if (kb != null && kb.f1Key.wasPressedThisFrame) visible = !visible;
        }

        private void OnGUI()
        {
            if (!visible || vitals == null) return;
            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = 330f, x = Screen.width / scale - w - 16f;
            box ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14 };
            GUILayout.BeginArea(new Rect(x, 16f, w, 1080f - 32f), GUI.skin.window);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("<b>PANEL DE PRUEBAS HUD (temporal, F1)</b>", Rich());

            GUILayout.Label($"<b>Vida</b>  {vitals.CurrentHealth:0} / {vitals.MaxHealth:0}", Rich());
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Daño 25")) vitals.Damage(25f);
            if (GUILayout.Button("Curar 25")) vitals.Heal(25f);
            if (GUILayout.Button("Máximo")) vitals.RestoreHealth();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Actual", GUILayout.Width(48)); hpCur = GUILayout.TextField(hpCur, GUILayout.Width(60));
            GUILayout.Label("Máx", GUILayout.Width(32)); hpMax = GUILayout.TextField(hpMax, GUILayout.Width(60));
            if (GUILayout.Button("Aplicar")) vitals.SetHealth(Parse(hpCur, vitals.CurrentHealth), Parse(hpMax, vitals.MaxHealth));
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label($"<b>Maná</b>  {vitals.CurrentMana:0} / {vitals.MaxMana:0}", Rich());
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Gastar 20")) vitals.SpendMana(20f);
            if (GUILayout.Button("Recuperar 20")) vitals.RecoverMana(20f);
            if (GUILayout.Button("Máximo")) vitals.RestoreMana();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Actual", GUILayout.Width(48)); mpCur = GUILayout.TextField(mpCur, GUILayout.Width(60));
            GUILayout.Label("Máx", GUILayout.Width(32)); mpMax = GUILayout.TextField(mpMax, GUILayout.Width(60));
            if (GUILayout.Button("Aplicar")) vitals.SetMana(Parse(mpCur, vitals.CurrentMana), Parse(mpMax, vitals.MaxMana));
            GUILayout.EndHorizontal();

            if (charge != null)
            {
                GUILayout.Space(6);
                GUILayout.Label($"<b>Carga del dragón</b>  {charge.Percent:0.#} %" + (effects != null ? $"  (mostrada {effects.ShownCharge01 * 100f:0} %)" : ""), Rich());
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("+10 %")) charge.AddPercent(10f);
                if (GUILayout.Button("+25 %")) charge.AddPercent(25f);
                if (GUILayout.Button("0 %")) { autoCharge = false; charge.ResetCharge(); }
                if (GUILayout.Button("100 %")) charge.Complete();
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                chargeSlider = GUILayout.HorizontalSlider(chargeSlider, 0f, 100f, GUILayout.Width(190));
                GUILayout.Label($"{chargeSlider:0} %", GUILayout.Width(44));
                if (GUILayout.Button("Fijar")) charge.SetPercent(Mathf.Round(chargeSlider));
                GUILayout.EndHorizontal();
                autoCharge = GUILayout.Toggle(autoCharge, $" Carga paso a paso (+{autoStep:0} % cada 0,4 s)");
            }

            if (level != null)
            {
                GUILayout.Space(6);
                GUILayout.Label($"<b>Nivel</b>  LV. {HUDLevel.Format(level.Level)}", Rich());
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Subir")) level.LevelUp();
                if (GUILayout.Button("Bajar")) level.LevelDown();
                lvl = GUILayout.TextField(lvl, GUILayout.Width(50));
                if (GUILayout.Button("Fijar")) level.SetLevel((int)Parse(lvl, level.Level));
                GUILayout.EndHorizontal();
            }

            if (effects != null)
            {
                GUILayout.Space(6);
                GUILayout.Label("<b>Efectos</b>", Rich());
                effects.animationSpeed = Slider("Velocidad", effects.animationSpeed, 0f, 3f);
                effects.glowIntensity = Slider("Brillo", effects.glowIntensity, 0f, 2f);
                effects.particleIntensity = Slider("Partículas", effects.particleIntensity, 0f, 2f);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private static float Slider(string label, float v, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(80));
            v = GUILayout.HorizontalSlider(v, min, max);
            GUILayout.Label(v.ToString("0.00"), GUILayout.Width(40));
            GUILayout.EndHorizontal();
            return v;
        }

        private static GUIStyle rich;
        private static GUIStyle Rich() => rich ??= new GUIStyle(GUI.skin.label) { richText = true };

        private static float Parse(string s, float fallback) =>
            float.TryParse(s.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : fallback;
    }
}
