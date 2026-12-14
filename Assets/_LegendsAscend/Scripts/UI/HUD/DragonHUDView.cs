using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.UI.HUD
{
    /// <summary>
    /// Presentation of HP / MP and the active character crest: reads HUDVitals and animates the bar materials
    /// (HUDEnergyBar shader: _Fill, _Trail, _Flash, _Heal). Never decides game rules.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // instances its materials before DragonHUDEffects reads them
    public sealed class DragonHUDView : MonoBehaviour
    {
        [Header("Datos")]
        public HUDVitals vitals;
        public HUDLevel level;

        [Header("Barras (Image con material HUDEnergyBar)")]
        public Image healthFill;
        public Image manaFill;

        [Header("Textos")]
        public TMP_Text healthText;
        public TMP_Text manaText;
        public TMP_Text levelNumberText;
        public string healthFormat = "HP {0} / {1}";
        public string manaFormat = "MP {0} / {1}";

        [Header("Animación de las barras (s)")]
        [Tooltip("Tiempo de bajada del relleno al recibir daño o gastar maná.")]
        public float decreaseTime = 0.12f;
        [Tooltip("Tiempo de subida del relleno al recuperar.")]
        public float increaseTime = 0.45f;
        [Tooltip("La franja clara del daño espera este tiempo antes de alcanzar al relleno.")]
        public float trailDelay = 0.35f;
        [Tooltip("Velocidad de la franja de daño (fracción de barra por segundo).")]
        public float trailSpeed = 0.9f;
        public float flashDuration = 0.22f;
        public float healDuration = 0.9f;

        private sealed class Bar
        {
            public Image image; public Material mat; public TMP_Text text; public string format;
            public float target, display, vel, trail, trailHold, flash, heal, max, lastShownCur = -1f, lastShownMax = -1f;
        }
        private Bar hp, mp;
        private static readonly int FillId = Shader.PropertyToID("_Fill"), TrailId = Shader.PropertyToID("_Trail"),
            FlashId = Shader.PropertyToID("_Flash"), HealId = Shader.PropertyToID("_Heal");

        private void Awake()
        {
            if (levelNumberText)
            {
                levelNumberText.gameObject.SetActive(true);
                levelNumberText.alignment = TextAlignmentOptions.Midline;
                levelNumberText.raycastTarget = false;
                // Ambos emblemas usan la misma máscara. Centrar las cifras entre los dos adornos.
                var ring = transform.Find("Level_Back") as RectTransform;
                if (ring)
                {
                    var number = levelNumberText.rectTransform;
                    var inset = (ring.anchorMax - ring.anchorMin) * .16f;
                    number.anchorMin = ring.anchorMin + inset;
                    number.anchorMax = ring.anchorMax - inset;
                    number.offsetMin = number.offsetMax = Vector2.zero;
                }
                var label = levelNumberText.transform.parent.Find("Level_Label");
                if (label) label.gameObject.SetActive(false);
            }
            hp = MakeBar(healthFill, healthText, healthFormat);
            mp = MakeBar(manaFill, manaText, manaFormat);
        }

        private static Bar MakeBar(Image img, TMP_Text text, string format)
        {
            var b = new Bar { image = img, text = text, format = format };
            if (img != null && img.material != null)
            {   // own instance: animating it never touches the shared material asset
                b.mat = new Material(img.material) { name = img.material.name + " (HUD)" };
                img.material = b.mat;
            }
            return b;
        }

        // the sources actually subscribed (the public fields may be reassigned in the Inspector)
        private HUDVitals boundVitals;
        private FlightFeathers feathers;
        private Transform scales;
        private RawImage phoenix;
        private PhoenixFrameCut[] cuts;

        private void ShowCrest(Personajes.PersonajeJugable player)
        {
            nextBind = 0f;
            lastLevel = -1;
            bool show = player && player.Nombre == "Zoe";
            if (show && !phoenix)
            {
                var art = Resources.Load<Texture2D>("HUD/HUD_Phoenix");
                var frame = transform.Find("Frame");
                if (!art || !frame) return;
                var layers = new[] { frame, transform.Find("Dragon_Glow"), transform.Find("Dragon_Aura (detras)") };
                cuts = new PhoenixFrameCut[layers.Length];
                for (int i = 0; i < layers.Length; i++)
                    if (layers[i]) cuts[i] = layers[i].gameObject.AddComponent<PhoenixFrameCut>();

                // La textura comparte la plantilla completa. Dibujar solo el tercio ilustrado.
                phoenix = new GameObject("Fénix de Zoe", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                var rect = phoenix.rectTransform;
                rect.SetParent(transform, false);
                rect.SetSiblingIndex(frame.GetSiblingIndex()+1);
                rect.anchorMin = new Vector2(.01f, -.01f);
                rect.anchorMax = new Vector2(.4f, .99f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                phoenix.texture = art;
                phoenix.uvRect = new Rect(0, 0, .39f, 1);
                phoenix.raycastTarget = false;
                scales=transform.Find("Scales_Charge");
                feathers=new GameObject("Plumas",typeof(RectTransform),typeof(CanvasRenderer),typeof(FlightFeathers)).GetComponent<FlightFeathers>();
                feathers.rectTransform.SetParent(transform,false);
                feathers.rectTransform.anchorMin=new Vector2(.333f,.59f);
                feathers.rectTransform.anchorMax=new Vector2(.818f,.759f);
                feathers.rectTransform.offsetMin=feathers.rectTransform.offsetMax=Vector2.zero;
                feathers.raycastTarget=false;
            }
            if (!phoenix) return;
            feathers.flight=show?player.GetComponent<Personajes.PhoenixFlight>():null;
            feathers.gameObject.SetActive(show);
            if(scales)scales.gameObject.SetActive(!show);
            phoenix.gameObject.SetActive(show);
            foreach (var cut in cuts) if (cut) cut.enabled = show;
        }

        private void OnEnable()
        {
            Bind(vitals, level);
            Personajes.PersonajeJugable.AlCambiar += ShowCrest;
            ShowCrest(Personajes.PersonajeJugable.Activo);
        }
        private void OnDisable()
        {
            Personajes.PersonajeJugable.AlCambiar -= ShowCrest;
            Unbind();
        }

        /// <summary>Connects the view to other data components (unsubscribes the previous ones) and shows their values.</summary>
        public void Bind(HUDVitals newVitals, HUDLevel newLevel)
        {
            Unbind();
            vitals = newVitals; level = newLevel;
            lastLevel = -1;
            if (level) level.LevelChanged += ShowPreviewLevel;
            ShowPreviewLevel(level ? level.Level : HUDLevel.MinLevel);
            if (vitals != null) { vitals.HealthChanged += OnHealth; vitals.ManaChanged += OnMana; boundVitals = vitals; }
            SnapAll();
        }
        private void ShowPreviewLevel(int value)
        {
            if (levelNumberText && !resources) levelNumberText.text = HUDLevel.Format(value);
        }
        private void Unbind()
        {
            if (level) level.LevelChanged -= ShowPreviewLevel;
            if (boundVitals != null) { boundVitals.HealthChanged -= OnHealth; boundVitals.ManaChanged -= OnMana; boundVitals = null; }
        }
        private void OnDestroy()
        {
            if (hp?.mat != null) Destroy(hp.mat);
            if (mp?.mat != null) Destroy(mp.mat);
        }

        /// <summary>Shows the current values without animation (scene start, rebinding).</summary>
        public void SnapAll()
        {
            if (vitals != null)
            {
                Snap(hp, vitals.CurrentHealth, vitals.MaxHealth);
                Snap(mp, vitals.CurrentMana, vitals.MaxMana);
            }
        }

        private void Snap(Bar b, float cur, float max)
        {
            if (b == null) return;
            b.max = max; b.target = b.display = b.trail = cur / max; b.vel = 0f; b.flash = b.heal = b.trailHold = 0f;
            Apply(b); WriteText(b, true);
        }

        private void OnHealth(float cur, float max, float delta) => Change(hp, cur, max, delta);
        private void OnMana(float cur, float max, float delta) => Change(mp, cur, max, delta);

        private void Change(Bar b, float cur, float max, float delta)
        {
            if (b == null) return;
            float t = cur / max;
            if (!Mathf.Approximately(max, b.max) && b.max > 0f)
            {   // new capacity: keep what is drawn proportional to the new maximum (no false damage / heal effect)
                float k = b.max / max;
                b.display = Mathf.Clamp01(b.display * k); b.trail = Mathf.Clamp01(b.trail * k);   // never outside the bar (250/400 -> 0/100 gave 1.25)
            }
            b.max = max;
            if (delta < 0f)
            {
                b.trail = Mathf.Max(b.trail, b.display);
                b.trailHold = trailDelay; b.flash = 1f;
            }
            else if (delta > 0f) b.heal = 1f;
            b.target = t;
        }

        private TMP_Text status;
        private Progression.HeroResources resources;
        private float nextBind;
        private int lastLevel=-1,lastXP=-1,lastMode=-1;
        private void UpdateProgress()
        {
            if(!manaText)return;
            var active=Personajes.PersonajeJugable.TransformActivo;
            if(!resources||!resources.isActiveAndEnabled||(active&&resources.transform!=active)){
                if(Time.unscaledTime<nextBind)return;
                nextBind=Time.unscaledTime+.45f;
                var root=active?active:Story.HistoriaDirector.Instance?Story.HistoriaDirector.Instance.Player:null;
                resources=root?root.GetComponent<Progression.HeroResources>():null;
                if(!resources)
                {
                    if(status)status.enabled=false;
                    ShowPreviewLevel(level ? level.Level : HUDLevel.MinLevel);
                    return;
                }
                resources.Mana.SetHud(vitals);
                lastLevel=-1;
            }
            if(!status){
                status=Instantiate(manaText,manaText.transform.parent);
                status.name="Progreso";
                status.rectTransform.anchoredPosition+=Vector2.down*(manaText.rectTransform.rect.height*1.08f);
                status.fontSize=manaText.fontSize*.82f;
                status.raycastTarget=false;
            }
            var xp=resources.Level;
            int mode=Time.time<resources.LowManaUntil?2:Time.time<resources.LevelNoticeUntil?1:0;
            if(xp.Level==lastLevel&&xp.TotalXp==lastXP&&mode==lastMode)return;
            if(levelNumberText && xp.Level!=lastLevel) levelNumberText.text=HUDLevel.Format(xp.Level);
            lastLevel=xp.Level;lastXP=xp.TotalXp;lastMode=mode;status.enabled=true;
            status.color=mode==2?new Color(1,.51f,.56f):new Color(1,.9f,.64f);
            status.text=mode==2?"Maná insuficiente":mode==1?"¡Subiste de nivel!  +12 HP  +8 MP":
                xp.IsMaxLevel?"NIVEL MÁX.":xp.XpIntoLevel+" / "+xp.XpToNextLevel+" XP";
        }
        private void Update()
        {
            UpdateProgress();
            float dt = Time.unscaledDeltaTime;   // HUD animates also with the game paused
            Step(hp, dt); Step(mp, dt);
        }

        private void Step(Bar b, float dt)
        {
            if (b == null) return;
            float time = b.target < b.display ? decreaseTime : increaseTime;
            b.display = Mathf.SmoothDamp(b.display, b.target, ref b.vel, Mathf.Max(0.01f, time), Mathf.Infinity, dt);
            if (Mathf.Abs(b.display - b.target) < 0.0005f) { b.display = b.target; b.vel = 0f; }
            if (b.trailHold > 0f) b.trailHold -= dt;
            else b.trail = Mathf.MoveTowards(b.trail, b.display, Mathf.Max(0.01f, trailSpeed) * dt);
            if (b.trail < b.display) b.trail = b.display;
            b.flash = Mathf.MoveTowards(b.flash, 0f, dt / Mathf.Max(0.01f, flashDuration));
            b.heal = Mathf.MoveTowards(b.heal, 0f, dt / Mathf.Max(0.01f, healDuration));
            Apply(b); WriteText(b, false);
        }

        private static void Apply(Bar b)
        {
            if (b.mat == null) return;
            DragonHUDEffects.Set(b.image, b.mat, FillId, b.display);
            DragonHUDEffects.Set(b.image, b.mat, TrailId, b.trail);
            DragonHUDEffects.Set(b.image, b.mat, FlashId, b.flash);
            DragonHUDEffects.Set(b.image, b.mat, HealId, b.heal);
        }

        // numbers count with the bar; the text mesh is rebuilt only when the shown numbers change
        private static void WriteText(Bar b, bool force)
        {
            if (b.text == null) return;
            float cur = Mathf.Round(b.display * b.max), max = Mathf.Round(b.max);
            if (!force && cur == b.lastShownCur && max == b.lastShownMax) return;
            b.lastShownCur = cur; b.lastShownMax = max;
            b.text.text = string.Format(System.Globalization.CultureInfo.InvariantCulture, b.format, (int)cur, (int)max);
        }

        /// <summary>For QA: what the bars currently draw (0..1).</summary>
        public float HealthShown => hp != null ? hp.display : 0f;
        public float ManaShown => mp != null ? mp.display : 0f;
        public Material HealthMaterial => hp?.mat;
        public Material ManaMaterial => mp?.mat;
    }
}
