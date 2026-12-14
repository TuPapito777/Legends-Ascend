using System;
using LegendsAscend.Combat;
using LegendsAscend.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LegendsAscend.Tower
{
    /// <summary>
    /// Interfaz provisional del piso: cartel de título, objetivo, mensajes, barra del guardián, pausa (Esc) y
    /// pantallas de derrota/victoria. Solo presenta estado; las reglas las decide FloorDirector.
    /// </summary>
    public sealed class TowerHud : MonoBehaviour
    {
        public event Action RestartRequested, MenuRequested, ContinueRequested;
        public bool Paused { get; private set; }

        Canvas canvas;
        Text title, subtitle, objective, progress, message, bossName, streakText, echoText;
        CanvasGroup echoGroup; float streakUntil, echoUntil;
        CanvasGroup banner, messageGroup;
        RectTransform bossBar; Image bossFill; Health boss;
        GameObject pausePanel, endPanel; Text endTitle, endBody; Button endContinue;
        float bannerUntil, messageUntil;
        bool ended;

        void Awake()
        {
            canvas = UiKit.Canvas("TowerHud", 50);
            var root = canvas.transform;

            // cartel de título del piso
            var b = UiKit.Rect(root, "Cartel", new Vector2(0, 0.62f), new Vector2(1, 0.82f), Vector2.zero, Vector2.zero);
            banner = b.gameObject.AddComponent<CanvasGroup>();
            UiKit.Image(b, "Franja", new Color(0, 0, 0, 0.55f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            title = UiKit.Text(b, "Titulo", "", 64, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0, 0.42f), Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
            subtitle = UiKit.Text(b, "Subtitulo", "", 30, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1, 0.45f), Vector2.zero, Vector2.zero);

            // objetivo (arriba a la izquierda)
            var o = UiKit.Image(root, "Objetivo", UiKit.Panel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-560, -170), new Vector2(-24, -24));
            objective = UiKit.Text(o.transform, "Mision", "", 26, UiKit.Gold, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(18, 10), new Vector2(-18, -12), FontStyle.Bold);
            progress = UiKit.Text(o.transform, "Progreso", "", 24, Color.white, TextAnchor.LowerLeft, Vector2.zero, Vector2.one, new Vector2(18, 14), new Vector2(-18, -12));

            // racha (debajo del objetivo)
            streakText = UiKit.Text(root, "Racha", "", 34, UiKit.Ember, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-560, -230), new Vector2(-24, -180), FontStyle.Bold);
            // frases de los hermanos / narración (abajo, encima de los controles)
            var e = UiKit.Rect(root, "Ecos", new Vector2(0.15f, 0.1f), new Vector2(0.85f, 0.2f), Vector2.zero, Vector2.zero);
            echoGroup = e.gameObject.AddComponent<CanvasGroup>(); echoGroup.alpha = 0;
            UiKit.Image(e, "Fondo", new Color(0, 0, 0, 0.55f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            echoText = UiKit.Text(e, "Texto", "", 30, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(20, 6), new Vector2(-20, -6), FontStyle.Italic);

            // mensajes centrales
            var m = UiKit.Rect(root, "Mensaje", new Vector2(0, 0.45f), new Vector2(1, 0.58f), Vector2.zero, Vector2.zero);
            messageGroup = m.gameObject.AddComponent<CanvasGroup>();
            message = UiKit.Text(m, "Texto", "", 44, UiKit.Ember, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);

            // barra del guardián
            bossBar = UiKit.Rect(root, "BarraGuardian", new Vector2(0.25f, 1), new Vector2(0.75f, 1), new Vector2(0, -96), new Vector2(0, -60));
            UiKit.Image(bossBar, "Fondo", new Color(0, 0, 0, 0.7f), Vector2.zero, Vector2.one, new Vector2(-4, -4), new Vector2(4, 4));
            bossFill = UiKit.Image(bossBar, "Vida", new Color(0.9f, 0.25f, 0.05f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bossName = UiKit.Text(bossBar, "Nombre", "", 26, UiKit.Gold, TextAnchor.LowerCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 2), new Vector2(0, 40), FontStyle.Bold);
            bossBar.gameObject.SetActive(false);

            UiKit.Text(root, "Controles", "R espada · Clic combo · C / Z / X habilidades · I inventario · Espacio saltar · Corre hacia una pared: escálala · Salta junto a un muro: corre por él · Esc pausa",
                              20, new Color(1, 1, 1, 0.7f), TextAnchor.LowerCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 14), new Vector2(0, 44));

            pausePanel = BuildPause(root);
            endPanel = BuildEnd(root);
            stones = gameObject.AddComponent<StoneFragmentPanel>();
            stones.Build(root, () => { if (ended) endPanel.SetActive(true); else if (Paused) pausePanel.SetActive(true); });
            pausePanel.SetActive(false); endPanel.SetActive(false);
            banner.alpha = 0; messageGroup.alpha = 0;
        }

        GameObject BuildPause(Transform root)
        {
            var p = UiKit.Image(root, "Pausa", new Color(0, 0, 0, 0.72f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Text(p.transform, "Titulo", "PAUSA", 80, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0, 0.66f), new Vector2(1, 0.82f), Vector2.zero, Vector2.zero, FontStyle.Bold);
            UiKit.Button(p.transform, "Continuar", 0, () => SetPaused(false), top: 120f);
            UiKit.Button(p.transform, "Reiniciar piso", 1, () => { SetPaused(false); RestartRequested?.Invoke(); }, top: 120f);
            UiKit.Button(p.transform, "Piedras mágicas", 2, () => { pausePanel.SetActive(false); stones.Show(true); }, top: 120f);
            UiKit.Button(p.transform, "Menú principal", 3, () => { SetPaused(false); MenuRequested?.Invoke(); }, top: 120f);
            return p.gameObject;
        }

        GameObject BuildEnd(Transform root)
        {
            var p = UiKit.Image(root, "Final", new Color(0.05f, 0, 0, 0.8f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            endTitle = UiKit.Text(p.transform, "Titulo", "", 84, UiKit.Ember, TextAnchor.MiddleCenter, new Vector2(0, 0.62f), new Vector2(1, 0.8f), Vector2.zero, Vector2.zero, FontStyle.Bold);
            endBody = UiKit.Text(p.transform, "Cuerpo", "", 32, Color.white, TextAnchor.UpperCenter, new Vector2(0.15f, 0.42f), new Vector2(0.85f, 0.62f), Vector2.zero, Vector2.zero);
            endContinue = UiKit.Button(p.transform, "Continuar", 0, () => ContinueRequested?.Invoke(), top: -40f);
            UiKit.Button(p.transform, "Piedras mágicas", 1, () => { endPanel.SetActive(false); stones.Show(true); }, top: -40f);
            UiKit.Button(p.transform, "Menú principal", 2, () => MenuRequested?.Invoke(), top: -40f);
            return p.gameObject;
        }

        public void ShowBanner(string t, string s, float seconds = 4.5f) { title.text = t; subtitle.text = s; bannerUntil = Time.unscaledTime + seconds; }
        public void ShowMessage(string t, float seconds = 3f) { message.text = t; messageUntil = Time.unscaledTime + seconds; }
        public void SetStreak(int n)
        {
            streakText.text = n >= 2 ? $"Racha x{n}" : "";
            streakText.fontSize = 30 + Mathf.Min(n, 10) * 2;
            streakUntil = Time.unscaledTime + 4f;
        }

        /// <summary>Muestra frases una tras otra en el cuadro inferior (voces de los hermanos, narración).</summary>
        public void ShowSequence(string[] lines, float secondsEach, float startDelay)
        {
            StartCoroutine(Sequence(lines, secondsEach, startDelay));
        }

        System.Collections.IEnumerator Sequence(string[] lines, float each, float delay)
        {
            yield return new WaitForSeconds(delay);   // tiempo de juego: en pausa no avanza
            foreach (var l in lines)
            {
                echoText.text = l;
                for (float t = 0f; t < each; t += Time.deltaTime) { echoUntil = Time.unscaledTime + 0.2f; yield return null; }
                yield return new WaitForSeconds(0.4f);
            }
        }

        StoneFragmentPanel stones;
        public void SetProgression(LegendsAscend.Progression.PlayerProgression p) { if (stones) stones.Progression = p; }

        // solo al cambiar: asignar Text.text cada cuadro obligaba a uGUI a regenerar la malla del panel (30-11-2026)
        public void SetObjective(string mission, string detail)
        {
            if (objective.text != mission) objective.text = mission;
            if (progress.text != detail) progress.text = detail;
        }

        public void TrackBoss(Health h, string name)
        {
            boss = h; bossName.text = name; bossBar.gameObject.SetActive(h);
        }

        /// <summary>Pantalla final. continueLabel null oculta el botón Continuar.</summary>
        public void ShowEnd(string t, string body, string continueLabel, Color color)
        {
            ended = true; endPanel.SetActive(true); pausePanel.SetActive(false);
            Paused = false; Time.timeScale = 1f;   // si se pausó en el mismo fotograma, la pantalla final no queda congelada
            endTitle.text = t; endTitle.color = color; endBody.text = body;
            endContinue.gameObject.SetActive(continueLabel != null);
            if (continueLabel != null) endContinue.GetComponentInChildren<Text>().text = continueLabel;
            UiKit.ShowCursor(true);
        }

        public void SetPaused(bool on)
        {
            if (ended) return;
            Paused = on; pausePanel.SetActive(on);
            Time.timeScale = on ? 0f : 1f;
            UiKit.ShowCursor(on);
        }

        void Update()
        {
            var k = Keyboard.current;
            // I = inventario (GDD): abre el panel de piedras y pausa; I o Esc lo cierran
            if (k != null && k.iKey.wasPressedThisFrame && !ended && stones)
            {
                if (stones.Visible) { stones.Show(false); SetPaused(false); }
                else { SetPaused(true); pausePanel.SetActive(false); stones.Show(true); }
            }
            else if (k != null && k.escapeKey.wasPressedThisFrame && !ended)
            {
                if (stones && stones.Visible) { stones.Show(false); pausePanel.SetActive(Paused); }
                else SetPaused(!Paused);
            }
            banner.alpha = Mathf.MoveTowards(banner.alpha, Time.unscaledTime < bannerUntil ? 1f : 0f, Time.unscaledDeltaTime * 2f);
            echoGroup.alpha = Mathf.MoveTowards(echoGroup.alpha, Time.unscaledTime < echoUntil ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
            if (Time.unscaledTime > streakUntil) streakText.text = "";
            messageGroup.alpha = Mathf.MoveTowards(messageGroup.alpha, Time.unscaledTime < messageUntil ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            if (boss)
            {
                float f = boss.MaximumHealth > 0 ? boss.CurrentHealth / boss.MaximumHealth : 0f;
                bossFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(f), 1f);
                if (!boss.IsAlive) bossBar.gameObject.SetActive(false);
            }
        }

        void OnDestroy() { if (Paused) Time.timeScale = 1f; if (canvas) Destroy(canvas.gameObject); }
    }
}
