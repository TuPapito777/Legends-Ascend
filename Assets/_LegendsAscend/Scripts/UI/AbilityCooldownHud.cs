using System.Collections.Generic;
using LegendsAscend.FistC;
using LegendsAscend.FistX;
using LegendsAscend.FistZ;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SkillV;
using LegendsAscend.Story;
using LegendsAscend.SwordCharge;
using LegendsAscend.SwordFlash;
using LegendsAscend.SwordThrow;
using UnityEngine;

namespace LegendsAscend.UI
{
    /// <summary>
    /// Barra de habilidades Z, X, C, V en estilo tinta negra (referencia del usuario, 12-12-2026: placas de pincel negras,
    /// salpicaduras de tinta y rojo al resaltar; misma paleta que el menú radial).
    /// Estados por ranura:
    ///  · bloqueada (la historia aún no la desbloquea en <see cref="StoryControls"/>, o no existe): gris apagado y candado;
    ///  · recargando: placa oscura y relleno rojo que avanza de arriba abajo con un filo brillante y los segundos;
    ///  · lista: halo rojo que late, letra más brillante y partículas de tinta; estallido al terminar de cargar;
    ///  · activa: placa roja encendida.
    /// Modos (decisión del usuario 12-12-2026): 1 = combate (puños, 3 habilidades Z X C), 2 = poder (espada del dragón,
    /// Z X C V). Cada modo muestra sus propias habilidades y cooldowns, que siguen corriendo aunque se esté en el otro.
    /// Solo presentación: lee CooldownRemaining/estado de las habilidades y nunca decide reglas. IMGUI, texturas en código.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AbilityCooldownHud : MonoBehaviour
    {
        public SwordThrowAbility Z;
        public SwordChargeState X;
        public SwordFlashAbility C;
        public SkillVAbility V;
        [Header("Combate (puños)")]
        public FistZAbility PZ;
        public FistXAbility PX;
        public FistCAbility PC;
        public SwordInvocationController Espada;
        [Min(32f)] public float SlotSize = 64f;
        [Tooltip("Relleno de recarga de arriba abajo (si no, de abajo arriba).")]
        public bool RellenoDesdeArriba = true;
        [Tooltip("Solo para revisar el diseño: muestra lista, recargando (en bucle), bloqueada y activa sin habilidades reales.")]
        public bool VistaPrevia;

        static readonly Color Tinta = new Color(.025f, .022f, .032f, .94f);
        static readonly Color Rojo = new Color(.65f, .025f, .055f, 1f);
        static readonly Color Acento = new Color(1f, .17f, .22f, 1f);
        static readonly Color Texto = new Color(.96f, .92f, .88f, 1f);
        static readonly Color Apagado = new Color(.32f, .30f, .32f, .78f);
        static readonly string[] Letras = { "Z", "X", "C", "V" };
        static readonly StoryKeys[] Claves = { StoryKeys.Throw, StoryKeys.Charge, StoryKeys.Flash, StoryKeys.PowerSlash };

        enum Estado { Bloqueada, Recargando, Lista, Activa }

        struct Gota { public Vector2 pos, vel; public float vida, total, tam; public bool roja; }

        readonly Estado[] estado = new Estado[4];
        readonly Estado[] anterior = { Estado.Lista, Estado.Lista, Estado.Lista, Estado.Lista };
        readonly float[] progreso = new float[4], restante = new float[4], destello = new float[4], acumulado = new float[4];
        readonly Rect[] ranura = new Rect[4];
        readonly List<Gota> gotas = new List<Gota>(128);
        Personajes.PhoenixFlight vuelo;
        Personajes.ZoeMagic magia;
        bool eraMaga, estabaVolando;
        bool poder = true, poderAnterior = true;
        bool EnVuelo => vuelo && vuelo.Flying;
        bool MagaEnTierra => magia && !EnVuelo;
        int Cuantas => poder || MagaEnTierra ? 4 : 3;
        string Tecla(int i) => MagaEnTierra ? (i == 0 ? "M1" : Letras[i-1]) : Letras[i];

        StoryControls controles;
        float siguienteBusqueda;
        GUIStyle sLetra, sTiempo, sPestana;
        Texture2D texPlaca, texHalo, texGota, texCandado, texTrazo;

        void Awake()
        {
            if (!Z) Z = FindAnyObjectByType<SwordThrowAbility>();
            if (!X) X = FindAnyObjectByType<SwordChargeState>();
            if (!C) C = FindAnyObjectByType<SwordFlashAbility>();
            if (!V) V = FindAnyObjectByType<SkillVAbility>();
            if (!PZ) PZ = FindAnyObjectByType<FistZAbility>();
            if (!PX) PX = FindAnyObjectByType<FistXAbility>();
            if (!PC) PC = FindAnyObjectByType<FistCAbility>();
            if (!Espada) Espada = FindAnyObjectByType<SwordInvocationController>();
        }

        void Start()
        {
            // Los puños se instalan en sceneLoaded, después de Awake del HUD.
            if (!Espada) return;
            if (!PZ) PZ = Espada.GetComponent<FistZAbility>();
            if (!PX) PX = Espada.GetComponent<FistXAbility>();
            if (!PC) PC = Espada.GetComponent<FistCAbility>();
        }

        void Update()
        {
            // StoryControls lo crea el director de historia en tiempo de ejecución; se busca con poca frecuencia.
            if (!controles && Time.unscaledTime >= siguienteBusqueda)
            {
                controles = FindAnyObjectByType<StoryControls>();
                siguienteBusqueda = Time.unscaledTime + 1f;
            }

            var activo = Personajes.PersonajeJugable.Activo;
            magia = activo && !VistaPrevia ? activo.GetComponent<Personajes.ZoeMagic>() : null;
            vuelo=magia?magia.GetComponent<Personajes.PhoenixFlight>():null;
            if(vuelo && vuelo.Flying){
                poder=false;
                Leer(0,vuelo,0,1,true);
                Leer(1,vuelo,0,1,vuelo.Fast);
                Leer(2,vuelo,0,1,vuelo.Boost);
            }
            else if (magia)
            {
                poder = false;
                Leer(0, magia, 0f, 1f, magia.Current == Personajes.ZoeMagic.Spell.Basic);
                Leer(1, vuelo, 0f, 1f, false);
                Leer(2, magia, magia.XRemaining, magia.xCooldown, magia.Current == Personajes.ZoeMagic.Spell.Twin);
                Leer(3, magia, magia.CRemaining, magia.cCooldown, magia.Current == Personajes.ZoeMagic.Spell.Nova);
            }
            else if (VistaPrevia)
            {
                float ciclo = Time.unscaledTime % 4f;
                poder = Time.unscaledTime % 16f < 8f;   // alterna poder (4) y combate (3)
                Leer(0, this, 0f, 1f, false);
                Leer(1, this, ciclo < 3f ? 3f - ciclo : 0f, 3f, false);
                Leer(2, null, 0f, 0f, false);
                Leer(3, this, 0f, 1f, true);
            }
            else if (Espada && !Espada.IsEquipped && !Espada.IsInvoking)
            {   // 1 · combate: puños
                poder = false;
                Leer(0, PZ, PZ ? PZ.CooldownRemaining : 0f, PZ && PZ.Settings ? PZ.Settings.Cooldown : 0f, PZ && PZ.State != FistZAbility.Phase.Ready);
                Leer(1, PX, PX ? PX.CooldownRemaining : 0f, PX && PX.Settings ? PX.Settings.Cooldown : 0f, PX && PX.State != FistXAbility.Phase.Ready);
                Leer(2, PC, PC ? PC.CooldownRemaining : 0f, PC && PC.Settings ? PC.Settings.Cooldown : 0f, PC && PC.Active);
            }
            else
            {   // 2 · poder: espada del dragón
                poder = true;
                Leer(0, Z, Z ? Z.CooldownRemaining : 0f, Z && Z.Settings ? Z.Settings.Cooldown : 0f, Z && Z.State != SwordThrowAbility.ZState.Equipped);
                Leer(1, X, X ? X.CooldownRemaining : 0f, X ? X.Cooldown : 0f, X && X.IsXCharged);
                Leer(2, C, C ? C.CooldownRemaining : 0f, C ? C.Cooldown : 0f, C && C.State != SwordFlashAbility.Phase.Ready);
                Leer(3, V, V ? V.CooldownRemaining : 0f, V && V.Settings ? V.Settings.Cooldown : 0f, V && V.IsActive);
            }

            float dt = Time.unscaledDeltaTime;
            if (poder != poderAnterior || eraMaga != (magia != null) || estabaVolando != EnVuelo)
            {   // Al cambiar de modo no se celebra nada: solo cambian las placas.
                poderAnterior = poder;
                eraMaga = magia != null;
                estabaVolando = EnVuelo;
                for (int i = 0; i < 4; i++) { anterior[i] = estado[i]; acumulado[i] = 0f; destello[i] = 0f; }
                gotas.Clear();
            }
            for (int i = 0; i < Cuantas; i++)
            {
                if (estado[i] == Estado.Lista && anterior[i] == Estado.Recargando) Estallido(i);
                anterior[i] = estado[i];
                destello[i] = Mathf.Max(0f, destello[i] - dt * 2.2f);
                if (estado[i] == Estado.Lista && ranura[i].width > 0f)
                {
                    acumulado[i] += dt * 7f;   // goteo continuo de tinta mientras está lista
                    while (acumulado[i] >= 1f) { acumulado[i] -= 1f; Soltar(i, false); }
                }
            }
            for (int k = gotas.Count - 1; k >= 0; k--)
            {
                var g = gotas[k];
                g.vida -= dt;
                if (g.vida <= 0f) { gotas.RemoveAt(k); continue; }
                g.vel += new Vector2(0f, -30f) * dt * Escala();   // suben y se frenan
                g.vel *= 1f - 1.6f * dt;
                g.pos += g.vel * dt;
                gotas[k] = g;
            }
        }

        void Leer(int i, Object habilidad, float rest, float total, bool activa)
        {
            bool bloqueada = !habilidad || (!magia && controles && !controles.Allows(Claves[i])) ||
                (!magia && !poder && habilidad is Behaviour skill && !skill.isActiveAndEnabled);
            rest = Mathf.Max(0f, rest);
            restante[i] = rest;
            progreso[i] = total > 0f ? 1f - Mathf.Clamp01(rest / total) : 1f;
            estado[i] = bloqueada ? Estado.Bloqueada : activa ? Estado.Activa : rest > 0f ? Estado.Recargando : Estado.Lista;
        }

        float Escala() => Screen.height / 1080f;

        void Estallido(int i)
        {
            destello[i] = 1f;
            for (int k = 0; k < 22; k++) Soltar(i, true);
        }

        void Soltar(int i, bool fuerte)
        {
            if (gotas.Count >= 160) return;
            var r = ranura[i];
            float s = Escala();
            // Punto al azar en el borde de la placa; sale hacia fuera.
            float a = Random.value * Mathf.PI * 2f;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var borde = r.center + new Vector2(dir.x * r.width * .5f, dir.y * r.height * .5f) * Random.Range(.85f, 1.05f);
            float rapidez = (fuerte ? Random.Range(140f, 320f) : Random.Range(25f, 70f)) * s;
            gotas.Add(new Gota
            {
                pos = borde,
                vel = dir * rapidez + new Vector2(0f, -Random.Range(10f, 40f) * s),
                total = fuerte ? Random.Range(.45f, .9f) : Random.Range(.7f, 1.3f),
                tam = (fuerte ? Random.Range(6f, 15f) : Random.Range(4f, 10f)) * s,
                roja = Random.value < (fuerte ? .55f : .35f),
            });
            var g = gotas[gotas.Count - 1]; g.vida = g.total; gotas[gotas.Count - 1] = g;
        }

        void OnGUI()
        {
            if (HistoriaDirector.Defeated || RuedaMapas.Abierta || Personajes.CambioPersonaje.RuedaAbierta) return;
            if (HistoriaDirector.Instance && (HistoriaDirector.Instance.Awakening ||
                HistoriaDirector.Instance.Phase=="fuego.aparicion")) return;
            Preparar();
            float s = Escala();
            float lado = SlotSize * 1.35f * s, hueco = 20f * s;
            int n = Cuantas;
            float ancho = lado * n + hueco * (n - 1);
            float x0 = Screen.width * .5f - ancho * .5f, y = Screen.height - lado - 38f * s;
            for (int i = 0; i < 4; i++) ranura[i] = i < n ? new Rect(x0 + i * (lado + hueco), y, lado, lado) : default;
            if (Event.current.type != EventType.Repaint) return;

            var previo = GUI.color;
            // Trazo de pincel detrás de la barra.
            GUI.color = new Color(0f, 0f, 0f, .55f);
            GUI.DrawTexture(new Rect(x0 - lado * .55f, y + lado * .18f, ancho + lado * 1.1f, lado * .78f), texTrazo);

            sLetra.fontSize = Mathf.Max(14, Mathf.RoundToInt(lado * .46f));
            sTiempo.fontSize = Mathf.Max(10, Mathf.RoundToInt(lado * .2f));
            for (int i = 0; i < n; i++) Dibujar(i, ranura[i], s);
            if (!magia) Pestanas(x0, y, ancho, s);

            foreach (var g in gotas)
            {
                float t = g.vida / g.total;
                var c = g.roja ? Acento : new Color(.02f, .015f, .025f, 1f);
                c.a = Mathf.Clamp01(t * 1.6f) * (g.roja ? .95f : .85f);
                GUI.color = c;
                float tam = g.tam * (0.6f + 0.4f * t);
                GUI.DrawTexture(new Rect(g.pos.x - tam * .5f, g.pos.y - tam * .5f, tam, tam), texGota);
            }
            GUI.color = previo;
        }

        void Dibujar(int i, Rect r, float s)
        {
            var e = estado[i];
            float t = Time.unscaledTime;

            if (e == Estado.Lista || e == Estado.Activa)
            {   // Halo: late cuando está lista y destella al terminar de cargar.
                float pulso = .55f + .25f * Mathf.Sin(t * 3.2f + i * 1.3f);
                float fuerza = e == Estado.Activa ? 1f : pulso + destello[i] * .6f;
                var c = Acento; c.a = Mathf.Clamp01(fuerza);
                GUI.color = c;
                float m = r.width * (.32f + .12f * destello[i]);
                GUI.DrawTexture(new Rect(r.x - m, r.y - m, r.width + m * 2f, r.height + m * 2f), texHalo);
            }

            // Placa de tinta. Al terminar de cargar «salta» un poco.
            float pop = 1f + .1f * destello[i] * destello[i];
            var placa = Escalar(r, pop);
            if (e == Estado.Lista)
            {   // Borde rojo de tinta encendido detrás de la placa.
                var borde = Acento; borde.a = .75f + .25f * Mathf.Sin(t * 3.2f + i * 1.3f) + .3f * destello[i];
                GUI.color = borde;
                GUI.DrawTexture(Escalar(placa, 1.1f), texPlaca);
            }
            GUI.color = e == Estado.Bloqueada ? Apagado : e == Estado.Activa ? Rojo : Tinta;
            GUI.DrawTexture(placa, texPlaca);

            if (e == Estado.Recargando)
            {   // Relleno rojo que avanza siguiendo la forma de la placa.
                float k = progreso[i];
                var c = Rojo; c.a = .78f;
                GUI.color = c;
                Rect destino, coords;
                if (RellenoDesdeArriba)
                {
                    destino = new Rect(placa.x, placa.y, placa.width, placa.height * k);
                    coords = new Rect(0f, 1f - k, 1f, k);
                }
                else
                {
                    destino = new Rect(placa.x, placa.yMax - placa.height * k, placa.width, placa.height * k);
                    coords = new Rect(0f, 0f, 1f, k);
                }
                if (k > .001f) GUI.DrawTextureWithTexCoords(destino, texPlaca, coords);
                // Filo brillante en el frente de carga.
                float fy = RellenoDesdeArriba ? destino.yMax : destino.y;
                var filo = Acento; filo.a = .9f;
                GUI.color = filo;
                GUI.DrawTexture(new Rect(placa.x + placa.width * .08f, fy - 1.5f * s, placa.width * .84f, Mathf.Max(2f, 3f * s)), Texture2D.whiteTexture);
                GUI.color = new Color(filo.r, filo.g, filo.b, .35f);
                GUI.DrawTexture(new Rect(placa.x, fy - 7f * s, placa.width, 14f * s), texHalo);
            }

            // Letra con halo oscuro.
            Color letra = e == Estado.Bloqueada ? new Color(Texto.r, Texto.g, Texto.b, .5f)
                        : e == Estado.Recargando ? new Color(Texto.r, Texto.g, Texto.b, .55f)
                        : Color.Lerp(Texto, Color.white, .6f + .4f * destello[i]);
            var zonaLetra = e == Estado.Recargando ? new Rect(placa.x, placa.y - placa.height * .08f, placa.width, placa.height)
                          : e == Estado.Bloqueada ? new Rect(placa.x, placa.y + placa.height * .04f, placa.width, placa.height * .3f) : placa;
            int tamLetra = sLetra.fontSize;
            if (e == Estado.Bloqueada) sLetra.fontSize = Mathf.Max(10, Mathf.RoundToInt(placa.height * .22f));
            if (e != Estado.Bloqueada)
            {
                sLetra.normal.textColor = new Color(0f, 0f, 0f, .7f * letra.a);
                GUI.color = Color.white;
                GUI.Label(new Rect(zonaLetra.x + 2f * s, zonaLetra.y + 2f * s, zonaLetra.width, zonaLetra.height), Tecla(i), sLetra);
            }
            sLetra.normal.textColor = letra;
            GUI.color = Color.white;
            GUI.Label(zonaLetra, Tecla(i), sLetra);
            sLetra.fontSize = tamLetra;

            if (e == Estado.Recargando)
            {
                sTiempo.normal.textColor = Texto;
                GUI.Label(new Rect(placa.x, placa.yMax - placa.height * .34f, placa.width, placa.height * .3f), restante[i].ToString("0.0"), sTiempo);
            }
            else if (e == Estado.Bloqueada)
            {
                float lc = r.width * .46f;
                GUI.color = new Color(.85f, .82f, .8f, .9f);
                GUI.DrawTexture(new Rect(r.center.x - lc * .5f, r.center.y - lc * .5f + r.height * .12f, lc, lc), texCandado);
            }
        }

        /// <summary>Pestañas «1 COMBATE» y «2 PODER» sobre la barra; la del modo activo, en rojo encendido.</summary>
        void Pestanas(float x0, float y, float ancho, float s)
        {
            float alto = 30f * s, w = 132f * s, hueco = 10f * s;
            float px = Screen.width * .5f - w - hueco * .5f, py = y - alto - 14f * s;
            sPestana.fontSize = Mathf.Max(10, Mathf.RoundToInt(16f * s));
            for (int k = 0; k < 2; k++)
            {
                bool activa = (k == 1) == poder;
                var r = new Rect(px + k * (w + hueco), py, w, alto);
                GUI.color = activa ? Rojo : new Color(Tinta.r, Tinta.g, Tinta.b, .8f);
                GUI.DrawTexture(Escalar(r, 1f), texPlaca);
                if (activa)
                {
                    GUI.color = new Color(Acento.r, Acento.g, Acento.b, .35f);
                    GUI.DrawTexture(new Rect(r.x - 10f * s, r.y - 10f * s, r.width + 20f * s, r.height + 20f * s), texHalo);
                }
                sPestana.normal.textColor = activa ? Color.white : new Color(Texto.r, Texto.g, Texto.b, .55f);
                GUI.color = Color.white;
                GUI.Label(r, k == 0 ? "1  COMBATE" : "2  PODER", sPestana);
            }
        }

        static Rect Escalar(Rect r, float k)
        {
            float w = r.width * k, h = r.height * k;
            return new Rect(r.center.x - w * .5f, r.center.y - h * .5f, w, h);
        }

        // ── Texturas generadas ───────────────────────────────────────
        void Preparar()
        {
            if (sLetra != null) return;
            sLetra = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow };
            sTiempo = new GUIStyle(sLetra) { fontStyle = FontStyle.Bold };
            sPestana = new GUIStyle(sLetra);
            texPlaca = Placa(128);
            texHalo = Halo(128);
            texGota = GotaTex(32);
            texCandado = Candado(64);
            texTrazo = Trazo(256, 64);
        }

        static Texture2D Nueva(int w, int h)
            => new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave };

        static float Hash(float x, float y) { float h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f; return h - Mathf.Floor(h); }
        static float Ruido(float x, float y)
        {
            float ix = Mathf.Floor(x), iy = Mathf.Floor(y), fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
        static float Fbm(float x, float y) => Ruido(x, y) * .55f + Ruido(x * 2.1f, y * 2.1f) * .3f + Ruido(x * 4.3f, y * 4.3f) * .15f;

        /// <summary>Distancia con signo a un cuadrado redondeado centrado (negativa dentro), en unidades de 0..1.</summary>
        static float CuadradoRedondeado(float u, float v, float medio, float radio)
        {
            float qx = Mathf.Abs(u - .5f) - medio + radio, qy = Mathf.Abs(v - .5f) - medio + radio;
            float fuera = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return fuera + Mathf.Min(Mathf.Max(qx, qy), 0f) - radio;
        }

        /// <summary>Placa de tinta: cuadrado con bordes de pincel irregulares y vetas horizontales de brocha.</summary>
        static Texture2D Placa(int n)
        {
            var t = Nueva(n, n); var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n, v = (y + .5f) / n;
                    float d = CuadradoRedondeado(u, v, .44f, .1f);
                    d += (Fbm(u * 9f, v * 9f) - .5f) * .07f + (Fbm(u * 26f + 3f, v * 26f) - .5f) * .025f;
                    float a = Mathf.Clamp01(-d * n * .9f + .5f);
                    // Vetas de brocha: más claras en franjas horizontales.
                    float veta = .82f + .18f * Fbm(u * 2.5f, v * 30f);
                    float centro = 1f - .12f * Mathf.Clamp01(1f - Mathf.Abs(u - .5f) * 2f) * Mathf.Clamp01(1f - Mathf.Abs(v - .5f) * 2f);
                    float l = veta * centro;
                    px[y * n + x] = new Color(l, l, l, a);
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        static Texture2D Halo(int n)
        {
            var t = Nueva(n, n); var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n, v = (y + .5f) / n;
                    float d = Mathf.Max(0f, CuadradoRedondeado(u, v, .22f, .18f));
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d / .28f), 2.2f);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        static Texture2D GotaTex(int n)
        {
            var t = Nueva(n, n); var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n - .5f, v = (y + .5f) / n - .5f;
                    float ang = Mathf.Atan2(v, u);
                    float radio = .36f + .08f * Mathf.Sin(ang * 5f + 1.3f) + .04f * Mathf.Sin(ang * 9f);
                    float d = new Vector2(u, v).magnitude - radio;
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(-d * n + .5f));
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        /// <summary>Candado: cuerpo redondeado con ojo de cerradura y arco superior.</summary>
        static Texture2D Candado(int n)
        {
            var t = Nueva(n, n); var px = new Color[n * n];
            float f = 1f / n;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) * f, v = (y + .5f) * f;   // v crece hacia arriba
                    // Cuerpo
                    float qx = Mathf.Abs(u - .5f) - .3f + .07f, qy = Mathf.Abs(v - .32f) - .22f + .07f;
                    float cuerpo = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - .07f;
                    // Arco
                    float dx = u - .5f, dy = v - .56f;
                    float arco = Mathf.Abs(new Vector2(dx, dy).magnitude - .17f) - .055f;
                    if (dy < 0f) arco = Mathf.Abs(Mathf.Abs(dx) - .17f) - .055f;   // patas rectas hasta el cuerpo
                    float forma = Mathf.Min(cuerpo, arco);
                    // Ojo de cerradura
                    float ojo = Mathf.Min(new Vector2(u - .5f, v - .36f).magnitude - .05f, Mathf.Max(Mathf.Abs(u - .5f) - .022f, Mathf.Abs(v - .27f) - .07f));
                    forma = Mathf.Max(forma, -ojo);
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(-forma * n + .5f));
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        /// <summary>Trazo de pincel horizontal con extremos deshilachados.</summary>
        internal static Texture2D Trazo(int w, int h)
        {
            var t = Nueva(w, h); var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + .5f) / w, v = (y + .5f) / h;
                    float grosor = .36f * Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI * .98f + .03f);
                    grosor += (Fbm(u * 7f, 1.7f) - .5f) * .1f;
                    float d = Mathf.Abs(v - .5f) - grosor;
                    float a = Mathf.Clamp01(-d * h * .6f + .5f);
                    a *= .55f + .45f * Fbm(u * 3f, v * 18f);                          // vetas
                    a *= Mathf.Clamp01(Fbm(u * 40f, v * 6f) * 2.2f - (Mathf.Abs(u - .5f) > .4f ? .9f : .1f)); // fibras en las puntas
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        void OnDestroy()
        {
            foreach (var tx in new[] { texPlaca, texHalo, texGota, texCandado, texTrazo })
                if (tx) Destroy(tx);
        }
    }
}
