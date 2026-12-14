using LegendsAscend.Rendimiento;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LegendsAscend.Menu
{
    /// <summary>
    /// Barrita de ajustes del menú de inicio: una píldora con engranaje en la esquina superior derecha que abre
    /// un panel con volumen general, calidad gráfica y pantalla completa. Solo presenta y guarda ajustes del
    /// jugador (PlayerPrefs); no decide reglas del juego. Esc o «Cerrar» lo pliega.
    /// Texturas generadas en código para no depender de assets; colores a juego con «PRESIONA ENTER».
    /// </summary>
    public sealed class MenuAjustes : MonoBehaviour
    {
        private static readonly Color Crema = new Color(1f, 0.95f, 0.84f, 1f);
        private static readonly Color Oro = new Color(1f, 0.78f, 0.42f, 1f);
        private static readonly Color Fondo = new Color(0.07f, 0.03f, 0.12f, 0.62f);
        private static readonly Color FondoPanel = new Color(0.06f, 0.025f, 0.1f, 0.82f);

        public bool Abierto { get; private set; }

        /// <summary>Opacidad global de la barrita (0–1): la intro del menú la hace aparecer poco a poco.</summary>
        [Range(0f, 1f)] public float Opacidad = 1f;

        private Color Op(Color c) { c.a *= Opacidad; return c; }

        private float apertura;          // 0 plegado … 1 desplegado (animación suave)
        private float giro;              // ángulo del engranaje
        private bool hover;

        private Texture2D texPildora, texPanel, texEngranaje, texRiel, texRielLleno, texPomo, texBoton, texBotonActivo;
        private GUIStyle sTexto, sTitulo, sEtiqueta, sValor, sBoton, sBotonActivo;

        private void Update()
        {
            var teclado = Keyboard.current;
            if (Abierto && teclado != null && teclado.escapeKey.wasPressedThisFrame) Cerrar();
            apertura = Mathf.MoveTowards(apertura, Abierto ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            float velocidad = Abierto ? 90f : hover ? 60f : 8f;
            giro = (giro + velocidad * Time.unscaledDeltaTime) % 360f;
        }

        private void Cerrar()
        {
            Abierto = false;
            AjustesJuego.Guardar();
        }

        private void OnGUI()
        {
            if (Opacidad <= 0.001f) return;
            Preparar();
            float s = Screen.height / 1080f;
            AjustarFuentes(s);
            var anterior = GUI.color;

            // ── Barrita ──────────────────────────────────────────
            float margen = 30f * s, alto = 54f * s, ancho = 214f * s;
            var barra = new Rect(Screen.width - margen - ancho, margen, ancho, alto);
            hover = barra.Contains(Event.current.mousePosition);

            GUI.color = Op(Abierto || hover ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0.85f));
            NueveCortes(barra, texPildora, 32, alto * 0.5f);
            float lado = alto * 0.62f;
            var icono = new Rect(barra.x + alto * 0.32f, barra.y + (alto - lado) * 0.5f, lado, lado);
            var matriz = GUI.matrix;
            GUIUtility.RotateAroundPivot(giro, icono.center);
            GUI.color = Op(Abierto ? Oro : hover ? Color.Lerp(Crema, Oro, 0.5f) : Crema);
            GUI.DrawTexture(icono, texEngranaje);
            GUI.matrix = matriz;
            sTexto.normal.textColor = GUI.color;
            GUI.color = Op(Color.white);
            GUI.Label(new Rect(icono.xMax + 10f * s, barra.y, barra.xMax - icono.xMax - 22f * s, alto), "A J U S T E S", sTexto);
            if (GUI.Button(barra, GUIContent.none, GUIStyle.none))
            {
                if (Abierto) Cerrar(); else Abierto = true;
            }

            // ── Panel ───────────────────────────────────────────
            if (apertura > 0.001f)
            {
                float e = 1f - Mathf.Pow(1f - apertura, 3f);   // salida suave
                float anchoPanel = 420f * s, altoPanel = 432f * s;
                var panel = new Rect(Screen.width - margen - anchoPanel, barra.yMax + 12f * s - (1f - e) * 16f * s, anchoPanel, altoPanel);
                GUI.color = Op(new Color(1f, 1f, 1f, e));
                NueveCortes(panel, texPanel, 20, 20f * s);
                if (e > 0.6f) DibujarContenido(panel, s);
                // Bloquea clics que atraviesen el panel.
                if (Abierto && Event.current.type == EventType.MouseDown && panel.Contains(Event.current.mousePosition)) Event.current.Use();
            }
            GUI.color = anterior;
        }

        private void DibujarContenido(Rect panel, float s)
        {
            float pad = 30f * s, x = panel.x + pad, w = panel.width - pad * 2f, y = panel.y + 22f * s;
            float fila = 34f * s;

            GUI.Label(new Rect(x, y, w, 40f * s), "AJUSTES", sTitulo);
            y += 46f * s;
            GUI.color = Op(new Color(Oro.r, Oro.g, Oro.b, 0.35f));
            GUI.DrawTexture(new Rect(x, y, w, Mathf.Max(1f, 2f * s)), Texture2D.whiteTexture);
            GUI.color = Op(Color.white);
            y += 18f * s;

            // Volumen
            float vol = AjustesJuego.Volumen;
            GUI.Label(new Rect(x, y, w * 0.6f, fila), "Volumen general", sEtiqueta);
            GUI.Label(new Rect(x, y, w, fila), Mathf.RoundToInt(vol * 100f) + " %", sValor);
            y += fila + 4f * s;
            float nuevo = Deslizador(new Rect(x, y, w, 22f * s), vol, s);
            if (!Mathf.Approximately(nuevo, vol)) AjustesJuego.Volumen = nuevo;
            y += 40f * s;

            // Gráficos
            GUI.Label(new Rect(x, y, w, fila), "Gráficos", sEtiqueta);
            y += fila + 4f * s;
            var actual = CalidadGrafica.Seleccion;
            string[] nombres = { "Auto", "Bajo", "Alto" };
            float bw = (w - 16f * s) / 3f, bh = 40f * s;
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(x + i * (bw + 8f * s), y, bw, bh);
                bool activo = (int)actual == i;
                if (GUI.Button(r, nombres[i], activo ? sBotonActivo : sBoton) && !activo) CalidadGrafica.Establecer((CalidadGrafica.Nivel)i);
            }
            y += bh + 22f * s;

            GUI.Label(new Rect(x, y, w, fila), "Límite de FPS", sEtiqueta);
            y += fila + 4f * s;
            int actualFps = CalidadGrafica.LimiteFps;
            for (int i = 0; i < 3; i++)
            {
                int fps = 60 + 30 * i;
                var r = new Rect(x + i * (bw + 8f * s), y, bw, bh);
                bool activo = actualFps == fps;
                if (GUI.Button(r, i == 0 ? "60" : i == 1 ? "90" : "120", activo ? sBotonActivo : sBoton) && !activo)
                    CalidadGrafica.EstablecerFps(fps);
            }
            y += bh + 22f * s;

            // Pantalla completa
            GUI.Label(new Rect(x, y, w * 0.6f, bh), "Pantalla completa", sEtiqueta);
            bool completa = AjustesJuego.PantallaCompleta;
            float tw = 74f * s;
            var si = new Rect(x + w - tw * 2f - 8f * s, y, tw, bh);
            var no = new Rect(x + w - tw, y, tw, bh);
            if (GUI.Button(si, "Sí", completa ? sBotonActivo : sBoton) && !completa) AjustesJuego.PantallaCompleta = true;
            if (GUI.Button(no, "No", completa ? sBoton : sBotonActivo) && completa) AjustesJuego.PantallaCompleta = false;
        }

        private float Deslizador(Rect r, float valor, float s)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            var ev = Event.current;
            float altoRiel = 6f * s;
            var riel = new Rect(r.x, r.center.y - altoRiel * 0.5f, r.width, altoRiel);
            switch (ev.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (r.Contains(ev.mousePosition)) { GUIUtility.hotControl = id; valor = Mathf.InverseLerp(riel.x, riel.xMax, ev.mousePosition.x); ev.Use(); }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) { valor = Mathf.InverseLerp(riel.x, riel.xMax, ev.mousePosition.x); ev.Use(); }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; ev.Use(); }
                    break;
                case EventType.Repaint:
                    NueveCortes(riel, texRiel, 4, riel.height * 0.5f);
                    if (valor > 0.001f) NueveCortes(new Rect(riel.x, riel.y, Mathf.Max(riel.height, riel.width * valor), riel.height), texRielLleno, 4, riel.height * 0.5f);
                    float p = 22f * s;
                    GUI.DrawTexture(new Rect(riel.x + riel.width * valor - p * 0.5f, r.center.y - p * 0.5f, p, p), texPomo);
                    break;
            }
            return Mathf.Clamp01(valor);
        }

        /// <summary>Dibuja una textura en 9 partes: las esquinas (<paramref name="bordeTex"/> píxeles de textura) ocupan
        /// <paramref name="bordePantalla"/> píxeles de pantalla y no se deforman al estirar.</summary>
        private static void NueveCortes(Rect r, Texture2D t, int bordeTex, float bordePantalla)
        {
            if (Event.current.type != EventType.Repaint) return;
            float d = Mathf.Min(bordePantalla, r.width * 0.5f, r.height * 0.5f);
            float u = bordeTex / (float)t.width, v = bordeTex / (float)t.height;
            float[] xs = { r.x, r.x + d, r.xMax - d, r.xMax };
            float[] ys = { r.y, r.y + d, r.yMax - d, r.yMax };
            float[] us = { 0f, u, 1f - u, 1f };
            float[] vs = { 1f, 1f - v, v, 0f };   // la Y de la textura crece hacia arriba
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    var destino = new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]);
                    if (destino.width <= 0f || destino.height <= 0f) continue;
                    var coords = new Rect(us[i], vs[j + 1], us[i + 1] - us[i], vs[j] - vs[j + 1]);
                    GUI.DrawTextureWithTexCoords(destino, t, coords);
                }
        }

        // ── Estilos y texturas ───────────────────────────────────
        private void Preparar()
        {
            if (sTexto != null) return;
            texPildora = Redondeado(64, 64, 31, Fondo, new Color(Oro.r, Oro.g, Oro.b, 0.55f), 2);
            texPanel = Redondeado(64, 64, 19, FondoPanel, new Color(Oro.r, Oro.g, Oro.b, 0.4f), 2);
            texRiel = Redondeado(16, 8, 3, new Color(1f, 1f, 1f, 0.18f), Color.clear, 0);
            texRielLleno = Redondeado(16, 8, 3, Oro, Color.clear, 0);
            texPomo = Redondeado(32, 32, 15, Crema, Oro, 3);
            texBoton = Redondeado(32, 32, 10, new Color(1f, 1f, 1f, 0.07f), new Color(Crema.r, Crema.g, Crema.b, 0.25f), 1);
            texBotonActivo = Redondeado(32, 32, 10, new Color(Oro.r, Oro.g, Oro.b, 0.85f), Oro, 1);
            texEngranaje = Engranaje(96);

            sTexto = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            sTitulo = new GUIStyle(sTexto) { alignment = TextAnchor.MiddleLeft };
            sTitulo.normal.textColor = Oro;
            sEtiqueta = new GUIStyle(sTexto) { fontStyle = FontStyle.Normal };
            sEtiqueta.normal.textColor = Crema;
            sValor = new GUIStyle(sEtiqueta) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
            sValor.normal.textColor = Oro;
            sBoton = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold, border = new RectOffset(12, 12, 12, 12) };
            sBoton.normal.background = texBoton; sBoton.hover.background = texBotonActivo; sBoton.active.background = texBotonActivo;
            sBoton.normal.textColor = Crema; sBoton.hover.textColor = new Color(0.08f, 0.03f, 0.12f); sBoton.active.textColor = sBoton.hover.textColor;
            sBotonActivo = new GUIStyle(sBoton);
            sBotonActivo.normal.background = texBotonActivo;
            sBotonActivo.normal.textColor = sBoton.hover.textColor;
        }

        private void AjustarFuentes(float s)
        {
            sTexto.fontSize = Mathf.Max(11, Mathf.RoundToInt(19f * s));
            sTitulo.fontSize = Mathf.Max(14, Mathf.RoundToInt(28f * s));
            sEtiqueta.fontSize = Mathf.Max(11, Mathf.RoundToInt(20f * s));
            sValor.fontSize = sEtiqueta.fontSize;
            sBoton.fontSize = Mathf.Max(11, Mathf.RoundToInt(18f * s));
            sBotonActivo.fontSize = sBoton.fontSize;
        }

        /// <summary>Rectángulo redondeado con borde y antialias; se estira con <see cref="GUI.DrawTexture"/> sin deformar mucho
        /// porque los usos mantienen proporciones parecidas (la píldora es 64×64 con radio máximo).</summary>
        private static Texture2D Redondeado(int w, int h, float radio, Color relleno, Color borde, float grosor)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var px = new Color[w * h];
            radio = Mathf.Min(radio, Mathf.Min(w, h) * 0.5f - 0.5f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radio, w - radio), cy = Mathf.Clamp(y + 0.5f, radio, h - radio);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - radio; // <0 dentro
                    float dentro = Mathf.Clamp01(0.5f - d);
                    float enBorde = grosor > 0f ? Mathf.Clamp01(d + grosor + 0.5f) : 0f;
                    var c = Color.Lerp(relleno, borde, enBorde);
                    c.a *= dentro;
                    px[y * w + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        private static Texture2D Engranaje(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave };
            var px = new Color[n * n];
            float c = n * 0.5f, escala = n / 96f;
            const int dientes = 8;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                    // Diente trapezoidal: coseno recortado para cantos firmes.
                    float onda = Mathf.Clamp01(Mathf.Cos(a * dientes) * 2.2f + 0.35f);
                    float exterior = (34f + 10f * onda) * escala;
                    float alfa = Mathf.Clamp01(exterior - r + 0.5f) * Mathf.Clamp01(r - 14f * escala + 0.5f);
                    px[y * n + x] = new Color(1f, 1f, 1f, alfa);
                }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        private void OnDestroy()
        {
            foreach (var t in new[] { texPildora, texPanel, texEngranaje, texRiel, texRielLleno, texPomo, texBoton, texBotonActivo })
                if (t) Destroy(t);
        }
    }
}
