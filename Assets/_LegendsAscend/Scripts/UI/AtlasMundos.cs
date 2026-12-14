using System;
using LegendsAscend.Menu;
using LegendsAscend.Mundo;
using LegendsAscend.UI.Radial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LegendsAscend.UI
{
    public sealed class AtlasMundos : MonoBehaviour
    {
        static readonly string[] Names = { "Asteria", "Hielo", "Fuego" };
        static readonly Vector2 Center = Vector2.one * .5f;
        static readonly Color Mint = new Color(.35f,.94f,.77f);
        static readonly Color Amber = new Color(1f,.69f,.24f);
        const float Width = 920;
        const float LocalZoom = 2.5f;
        internal RadialMenuTheme Theme { private get; set; }
        Texture2D brush, ice, fire;
        static readonly Color QuestGold=new Color(1,.78f,.2f);
        internal static void QuestIcon(RectTransform parent,int size)
        {
            var diamond=Box(parent,"Encuentro",0,0,size,size);
            diamond.localRotation=Quaternion.Euler(0,0,45);
            var rim=diamond.gameObject.AddComponent<Image>();
            rim.color=QuestGold;rim.raycastTarget=false;
            var inner=Box(diamond,"Fondo",0,0,size-5,size-5).gameObject.AddComponent<Image>();
            inner.color=new Color(.14f,.046f,.014f);inner.raycastTarget=false;
            UiKit.Text(parent,"Interrogación","?",size,QuestGold,TextAnchor.MiddleCenter,Center,Center,
                -Vector2.one*size,Vector2.one*size,FontStyle.Bold);
        }
        readonly RawImage[] elements=new RawImage[AtlasExploracion.MaxDestinations];
        readonly RectTransform[] quests=new RectTransform[AtlasExploracion.MaxDestinations];
        readonly Text[] signs=new Text[AtlasExploracion.MaxDestinations];
        RectTransform legend;
        internal Texture2D Element(int biome,int index)
        {
            if(biome!=0)return null;
            if(index==AtlasExploracion.IceEntrance)return ice ? ice : (ice=ElementIcon(true));
            if(index==AtlasExploracion.FireEntrance)return fire ? fire : (fire=ElementIcon(false));
            return null;
        }
        readonly RectTransform[] markers = new RectTransform[AtlasExploracion.MaxDestinations];
        readonly RectTransform[] bearings = new RectTransform[AtlasExploracion.MaxDestinations];
        readonly bool[] done = new bool[AtlasExploracion.MaxDestinations];
        AtlasExploracion data;
        internal AtlasExploracion Data => data;
#if UNITY_EDITOR
        internal bool QaObjective(int i)=>quests[i] && quests[i].gameObject.activeInHierarchy;
        internal Vector2 QaMarker(int i)=>RectTransformUtility.WorldToScreenPoint(null,markers[i].position);
#endif
        internal static Texture2D Surface(int index) => Resources.Load<Texture2D>("Atlas/" + Names[index]);
        LineaGuia route;
        RectTransform selected;
        Text hint, landmark;
        int pressed = -1;
        Vector2 clickStart;
        RectTransform root, viewport, map, hero, locationIcon;
        RawImage terrain;
        Texture2D fog, pin, arrow;
        Text title, status, count, location;
        int zone;
        float zoom;
        Vector2 offset, previous;
        bool dragging;
        Canvas canvas;
        float ExitProgress;
        RadialMenuView actions;
        internal void PlegarOpciones() => actions.BeginFold();
        internal void AnimarEntrada(float t)
        {
            ExitProgress = (1-t)*(1-t);
            terrain.color = new Color(1,1,1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,1,t)));
        }
        internal void AnimarSalida(float t)
        {
            actions.Fold(t);
            ExitProgress = t*t;
            terrain.color = new Color(1,1,1,1 - Mathf.SmoothStep(0,1,t/.35f));
        }

        void OnEnable()
        {
            // Al recompilar durante Play Mode Unity descarta el estado no serializado.
            data ??= new AtlasExploracion(FindAnyObjectByType<MundoZonas>());
        }
        void OnDestroy()
        {
            data?.Dispose();
            if (fog) Destroy(fog);
            if (pin) Destroy(pin);
            if (arrow) Destroy(arrow);
            if (brush) Destroy(brush);
            if (ice) Destroy(ice);
            if (fire) Destroy(fire);
        }
        void OnApplicationQuit() => data?.Flush();
        void OnApplicationPause(bool paused) { if (paused) data?.Flush(); }
        public void Ocultar()
        {
            if (root) root.gameObject.SetActive(false);
            dragging = false;
            data.Flush();
        }
        public void Mostrar(Transform parent, int index, Action back, Action close)
        {
            if (!root) Build(parent, back, close);
            root.gameObject.SetActive(true);
            ExitProgress = 0;
            terrain.color = Color.white;
            root.localRotation = Quaternion.identity;
            zone = index;
            legend.gameObject.SetActive(zone==0);
            terrain.texture = Surface(zone);
            pressed = -1;
            landmark.text=zone==0?"A · Asteria":"P · Portal";
            title.text = Names[zone].ToUpperInvariant();
            int known = data.Paint(zone, fog);
            status.text = known == 0 ? "Sin explorar" : (100f * known / (fog.width*fog.height)).ToString("0.0") + " % explorado";
            int visited = 0;
            int caveCount=AtlasExploracion.Entrances[zone].Length;
            var entrances = data.Destinations[zone];
            for (int i=0; i<markers.Length; i++)
            {
                markers[i].gameObject.SetActive(i < entrances.Length);
                if (i >= entrances.Length) continue;
                if(AtlasExploracion.IsYeti(zone,i))
                {
                    done[i]=false;
                    continue;
                }
                bool quest=data.IsObjective(zone,i);
                if(quests[i])quests[i].gameObject.SetActive(quest);
                signs[i].gameObject.SetActive(!quest);
                var symbol=Element(zone,i);
                elements[i].texture=symbol;
                elements[i].gameObject.SetActive(symbol);
                signs[i].rectTransform.anchoredPosition=symbol?new Vector2(16,-16):Vector2.down*4;
                if(i==caveCount)
                {
                    done[i]=false;
                    markers[i].GetComponent<RawImage>().color=Color.cyan;
                    signs[i].text=zone==0?"A":"P";
                    continue;
                }
                done[i] = data.Visited(zone,i+1);
                if (done[i]) visited++;
                markers[i].GetComponent<RawImage>().color = done[i] ? Mint : Amber;
                signs[i].text = done[i] ? "✓" : zone!=0 ? "·" : "?";
            }
            count.text = $"Cuevas   {visited} / {caveCount}";
            if(AtlasExploracion.IsYeti(zone,entrances.Length-1))landmark.text="P · Portal     ? · Yetis";
            else if(zone==1 && data.HasObjectives(1))landmark.text="P · Portal     ? · Rescate";
            else if(zone==2 && data.HasObjectives(2))landmark.text="P · Salida     ? · Llama";
            hero.gameObject.SetActive(data.Current == zone && known > 0);
            locationIcon.gameObject.SetActive(hero.gameObject.activeSelf);
            location.text = !hero.gameObject.activeSelf ? "" : data.Cave > 0 ? "Estás en una cueva" : "Tu ubicación";
            zoom = hero.gameObject.activeSelf ? LocalZoom : 1;
            offset = (Center - AtlasExploracion.UV(data.Position)) * (Width * zoom);
            var camera = Camera.main;
            hero.localRotation = Quaternion.Euler(0,0,camera ? -camera.transform.eulerAngles.y : 0);
            dragging = false;
            Layout();
        }

        void Layout()
        {
            // Permite centrar al jugador incluso en la costa. Al alejar, vuelve al mapa completo.
            float edge = Width * .5f * (zoom - 1 + Mathf.Clamp01((zoom - 1)/(LocalZoom - 1)));
            offset = new Vector2(Mathf.Clamp(offset.x,-edge,edge),Mathf.Clamp(offset.y,-edge,edge));
            map.sizeDelta = Vector2.one * Width * zoom;
            map.anchoredPosition = offset;
            var entrances = data.Destinations[zone];
            hero.anchoredPosition = Point(data.Position);
            // Primero fijar las posiciones reales y después distribuir las indicaciones del borde.
            for (int pass=0;pass<2;pass++)
            for (int i=0; i<entrances.Length; i++)
            {
                var p = Point(entrances[i]);
                if (hero.gameObject.activeSelf && (p-hero.anchoredPosition).sqrMagnitude < 48*48)
                    p = hero.anchoredPosition + Vector2.up*48;
                const float limit = Width*.5f-52;
                float extent = Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.y));
                bool outside = extent > limit;
                if (outside != (pass == 1)) continue;
                bearings[i].gameObject.SetActive(outside);
                if (outside)
                {
                    var direction = p.normalized;
                    p *= limit/extent;
                    // Deja cada entrada accesible aunque las direcciones casi coincidan.
                    var tangent = Mathf.Abs(p.x)>Mathf.Abs(p.y) ? Vector2.up : Vector2.right;
                    var ideal = p;
                    for (int step=0;step<10;step++)
                    {
                        bool clear = true;
                        for (int j=0;j<entrances.Length;j++)
                        {
                            var other = Point(entrances[j]);
                            if (j == i || (j>i && Mathf.Max(Mathf.Abs(other.x),Mathf.Abs(other.y))>limit)) continue;
                            if ((markers[j].anchoredPosition-p).sqrMagnitude < 64*64) clear = false;
                        }
                        if (clear) break;
                        float offsetStep = (step/2+1)*68*(step%2==0 ? 1 : -1);
                        var next = ideal + tangent*offsetStep;
                        if (Mathf.Abs(Vector2.Dot(next,tangent))<=limit) p = next;
                    }
                    bearings[i].anchoredPosition = direction*31;
                    bearings[i].localRotation = Quaternion.Euler(0,0,Vector2.SignedAngle(Vector2.up,direction));
                }
                markers[i].anchoredPosition = p;
            }
            var guide = data.Guide;
            bool active = guide.Zone == zone;
            selected.gameObject.SetActive(active);
            if (active) selected.anchoredPosition = markers[guide.Target].anchoredPosition;
            route.Draw(active && zone == data.Current ? guide : null, offset, Width*zoom/1400f);
            hint.text = active ? "Clic de nuevo para quitar la guía" :
                zone==1 && data.HasObjectives(1) ? "Marca una ? para ir al rescate" :
                zone==2 && data.HasObjectives(2) ? "Marca una ? y enciende la llama con E" :
                zone==0 ? "Marca A para ir a Asteria" : "Marca una cueva o P para volver al portal";
        }
        Vector2 Point(Vector2 world) => offset + (AtlasExploracion.UV(world)-Center) * (Width*zoom);
        void Update()
        {
            data.Tick();
            if (Time.timeScale > 0) data.Guide.Refresh(data);
            if (!root || !root.gameObject.activeSelf) return;
            var rect = ((RectTransform)canvas.transform).rect;
            root.localScale = Vector3.one * (Mathf.Min(rect.width/1540f,rect.height/1020f) * (1-.23f*ExitProgress));
            root.localRotation = Quaternion.Euler(0,0,-4*ExitProgress);
            if (ExitProgress > 0)
            {
                return;
            }
            for (int i=0; i<data.Destinations[zone].Length; i++)
            {
                float pulse = Mathf.Sin(Time.unscaledTime*3.8f+i);
                if(AtlasExploracion.IsYeti(zone,i) || data.IsObjective(zone,i))
                {
                    markers[i].localScale=Vector3.one*(1.05f+.08f*pulse);
                    continue;
                }
                if(elements[i].gameObject.activeSelf)
                {
                    float t=Time.unscaledTime;
                    bool cold=i==AtlasExploracion.IceEntrance;
                    var symbol=elements[i].rectTransform;
                    symbol.localRotation=Quaternion.Euler(0,0,cold?12*t:4*Mathf.Sin(7*t));
                    symbol.localScale=cold?Vector3.one:new Vector3(1,1+.05f*Mathf.Sin(11*t),1);
                }
                markers[i].localScale = Vector3.one * (done[i] ? 1f : 1.08f+.12f*pulse);
                markers[i].GetComponent<RawImage>().color = i==AtlasExploracion.Entrances[zone].Length ? Color.Lerp(new Color(.16f,.7f,1f),Color.white,.23f+.16f*pulse) : done[i] ? Color.Lerp(Mint,Color.white,.12f+.12f*pulse) : Color.Lerp(Amber,Color.white,.2f+.2f*pulse);
            }
            var mouse = Mouse.current;
            if (mouse == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport,mouse.position.ReadValue(),null,out var point);
            if (viewport.rect.Contains(point))
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0)
                {
                    float before = zoom;
                    zoom = Mathf.Clamp(zoom * (scroll>0 ? 1.32f : 1/1.32f),1,7);
                    offset = point - (point-offset)*(zoom/before);
                    Layout();
                }
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    clickStart = previous = point;
                    pressed = -1;
                    float best = 30*30;
                    for (int i=0;i<data.Destinations[zone].Length;i++)
                    {
                        float d = (point-markers[i].anchoredPosition).sqrMagnitude;
                        if (bearings[i].gameObject.activeSelf)
                            d = Mathf.Min(d,(point-markers[i].anchoredPosition-bearings[i].anchoredPosition).sqrMagnitude);
                        if (d < best) { best = d; pressed = i; }
                    }
                    dragging = true;
                }
            }
            if (dragging && pressed >= 0)
            {
                if ((point-clickStart).sqrMagnitude > 49) pressed = -1;
                else if (mouse.leftButton.wasReleasedThisFrame && viewport.rect.Contains(point))
                {
                    data.Guide.Toggle(zone,pressed,data);
                    pressed = -1;
                    Layout();
                }
                else if (mouse.leftButton.isPressed) return;
            }
            if (!mouse.leftButton.isPressed) dragging = false;
            if (dragging) { offset += point-previous; previous = point; Layout(); }
        }

        static RectTransform Box(Transform parent,string name,float x,float y,float w,float h)
        {
            var rt = UiKit.Rect(parent,name,Center,Center,Vector2.zero,Vector2.zero);
            rt.sizeDelta = new Vector2(w,h); rt.anchoredPosition = new Vector2(x,y);
            return rt;
        }
        static RawImage Picture(RectTransform rt,Texture tex,Color color)
        {
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex; img.color = color; img.raycastTarget=false; return img;
        }
        static Text Label(Transform parent,string name,string value,float x,float y,int size,Color color)
        {
            var t = UiKit.Text(parent,name,value,size,color,TextAnchor.MiddleLeft,Center,Center,
                new Vector2(x,y-37),new Vector2(x+465,y+37),FontStyle.Bold);
            if (parent.name == "Atlas")
            {
                var shadow = t.gameObject.AddComponent<Shadow>();
                shadow.effectColor = Color.black;
                shadow.effectDistance = new Vector2(2,-2);
            }
            return t;
        }
        void Build(Transform parent, Action back, Action close)
        {
            canvas = parent.GetComponent<Canvas>();
            root = Box(parent,"Atlas",0,0,1540,1020);
            Box(root,"Fondo",0,0,6000,4000).gameObject.AddComponent<Image>().color = new Color(0,0,0,.72f);
            brush = AbilityCooldownHud.Trazo(512,96);
            var ink = Box(root,"Tinta",495,115,810,810).gameObject.AddComponent<RadialMenuInk>();
            ink.Configure(Theme);
            ink.Select(64,85);
            viewport = Box(root,"Ventana",-265,0,Width,Width);
            Picture(viewport,null,Color.black);
            viewport.gameObject.AddComponent<RectMask2D>();
            map = Box(viewport,"Relieve",0,0,Width,Width);
            terrain = Picture(map,null,Color.white);
            fog = new Texture2D(AtlasExploracion.Size,AtlasExploracion.Size,TextureFormat.RGBA32,false) {wrapMode=TextureWrapMode.Clamp};
            Picture(UiKit.Stretch(map,"Sin explorar"),fog,Color.white);
            route = UiKit.Stretch(viewport,"Guía").gameObject.AddComponent<LineaGuia>();
            route.raycastTarget = false;
            pin = Icon(false); arrow = Icon(true);
            selected = Box(viewport,"Destino",0,0,75,75);
            Picture(selected,pin,new Color(1,.82f,.29f));
            for (int i=0;i<markers.Length;i++)
            {
                var rt = markers[i] = Box(viewport,"Cueva "+(i+1),0,0,46,46);
                if(AtlasExploracion.IsYeti(1,i))
                {
                    QuestIcon(rt,36);
                    bearings[i]=Box(rt,"Dirección",0,0,21,21);
                    Picture(bearings[i],arrow,Color.white);
                    continue;
                }
                Picture(rt,pin,Amber);
                if(i<AtlasExploracion.Entrances[1].Length)
                {
                    quests[i]=Box(rt,"Rescate",0,0,42,42);
                    QuestIcon(quests[i],34);
                }
                elements[i]=Picture(Box(rt,"Elemento",0,0,37,37),null,Color.white);
                var sign = signs[i] = Label(rt,"Estado","?",0,0,18,Color.white);
                sign.alignment=TextAnchor.MiddleCenter;
                sign.rectTransform.sizeDelta=Vector2.one*36;
                sign.rectTransform.anchoredPosition=Vector2.down*4;
                bearings[i] = Box(rt,"Dirección",0,0,21,21);
                Picture(bearings[i],arrow,Color.white);
            }
            hero = Box(viewport,"Jugador",0,0,50,50);
            Picture(hero,arrow,Color.white);
            Label(root,"Seccion","ATLAS   /   MUNDOS",272,426,20,Theme.accent);
            Picture(Box(root,"Pincelada",440,349,490,116),brush,Theme.selected);
            title = Label(root,"Mundo","",270,353,62,Color.white);
            status = Label(root,"Exploracion","",274,291,26,Color.white);
            Picture(Box(root,"Filete",488,238,460,9),brush,Theme.accent);
            count = Label(root,"Cuevas","",274,199,30,Color.white);
            Picture(Box(root,"Pendiente",293,148,38,38),pin,Amber);
            Label(root,"Leyenda1","Por explorar",330,148,24,Amber);
            Picture(Box(root,"Visitada",293,101,38,38),pin,Mint);
            Label(root,"Leyenda2","Explorada",330,101,24,Mint);
            landmark = Label(root,"Referencia","",548,148,22,new Color(.43f,.81f,1f));
            legend=Box(root,"Portales de Asteria",565,101,36,36);
            Picture(Box(legend,"Cristal",0,0,38,38),Element(0,AtlasExploracion.IceEntrance),Color.white);
            Picture(Box(legend,"Llama",0,-47,38,38),Element(0,AtlasExploracion.FireEntrance),Color.white);
            Label(legend,"Hielo","Portal de Hielo",26,0,22,new Color(.55f,.9f,1));
            Label(legend,"Fuego","Portal de Fuego",26,-47,22,new Color(1,.66f,.28f));
            locationIcon = Box(root,"Posicion",293,54,40,40);
            Picture(locationIcon,arrow,Color.white);
            location = Label(root,"Ubicacion","",330,54,23,Color.white);
            Label(root,"Norte","NORTE ARRIBA",-725,-487,19,Theme.text);
            Label(root,"Ayuda","Rueda para acercar y alejar",-478,-487,19,Color.white);
            Label(root,"Arrastre","Arrastra para mover el mapa",-129,-487,19,Color.white);
            hint = Label(root,"Guía","",271,2,21,Theme.text);
            var circle = Box(root,"Opciones",478,-253,660,660);
            circle.localScale = Vector3.one * .62f;
            actions = circle.gameObject.AddComponent<RadialMenuView>();
            actions.theme = Theme;
            actions.compact = true;
            actions.closeOnSelection = false;
            var worlds = new RadialMenuOption { id="worlds", label="ELEGIR MUNDO" };
            var exit = new RadialMenuOption { id="exit", label="CERRAR  (I)" };
            worlds.onSelected.AddListener(()=>back());
            exit.onSelected.AddListener(()=>close());
            actions.options.Add(worlds);
            actions.options.Add(exit);
        }

        // Dos emblemas compartidos con el minimapa. El aro conserva el estado de exploración.
        static Texture2D ElementIcon(bool cold)
        {
            const int size=128;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,
                name=cold?"Cristal de hielo":"Llama de fuego"};
            var pixels=new Color32[size*size];
            var light=cold?new Color(.07f,.72f,1):new Color(1,.22f,.02f);
            for(int i=0;i<pixels.Length;i++)
            {
                float x=(i%size+.5f)/64-1,y=(i/size+.5f)/64-1;
                float r=Mathf.Sqrt(x*x+y*y);
                var col=Color.Lerp(new Color(.015f,.035f,.075f),light,.65f*Mathf.Clamp01(1-r*r));
                if(cold)
                {
                    // Seis brazos con dos facetas y una bifurcación en cada extremo.
                    float a=Mathf.Repeat(Mathf.Atan2(x,y)+Mathf.PI/6,Mathf.PI/3)-Mathf.PI/6;
                    float u=Mathf.Abs(Mathf.Sin(a))*r,v=Mathf.Cos(a)*r;
                    if((u<.073f && v+u<.91f) || (u<.26f && Mathf.Abs(v-u-.40f)<.088f) ||
                        Mathf.Abs(v+.57f*u-.31f)<.046f)
                        col=Color.Lerp(new Color(.44f,.94f,1),Color.white,Mathf.Clamp01(1.2f-u*6));
                }
                else
                {
                    float baseWidth=Mathf.Sqrt(Mathf.Max(0,.39f-(y+.16f)*(y+.16f)));
                    float bend=.16f*Mathf.Sin(5*y+.3f);
                    float flame=Mathf.Min(baseWidth, .63f-.51f*Mathf.Max(y+.25f,0));
                    bool tip=y>-.1f && y<.91f && Mathf.Abs(x-bend)<.49f*(.91f-y);
                    bool side=y>-.3f && y<.43f && Mathf.Abs(x+.48f+.13f*y)<(.43f-y)*.31f;
                    if(tip || side || Mathf.Abs(x)<flame && y<.23f)
                    {
                        col=Color.Lerp(new Color(1,.66f,.03f),new Color(1,.11f,.015f),Mathf.Clamp01(y+.55f));
                        if(Mathf.Abs(x-.09f*Mathf.Sin(y*7))<Mathf.Min(baseWidth,.43f*(.29f-y)))
                            col=Color.Lerp(Color.white,new Color(1,.86f,.16f),Mathf.Clamp01(y+.64f));
                    }
                }
                col.a=Mathf.Clamp01((1-r)*64);
                pixels[i]=col;
            }
            tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
        }

        internal static Texture2D Icon(bool player)
        {
            var tex = new Texture2D(96,96,TextureFormat.RGBA32,false);
            var pixels = new Color32[96*96];
            for(int y=0;y<96;y++) for(int x=0;x<96;x++)
            {
                float u=Mathf.Abs(x-47.5f), v=y-47.5f, r=Mathf.Sqrt(u*u+v*v);
                if (player)
                {
                    float edge = Mathf.Min((39-v)*.39f-u, v+16+u*.54f);
                    pixels[y*96+x] = edge>=0 ? Color.white : edge>=-3.5f ? Color.black : Color.clear;
                    continue;
                }
                bool mark =
                    (v>=-21 && v<23 && u<34 && u*u+(v+11)*(v+11)<1156 && (u>20 || v> -11 && u*u+(v+11)*(v+11)>400));
                pixels[y*96+x]=mark || (r>39 && r<43) ? Color.white : r<46 ? new Color(0.025f,.035f,.055f,.97f) : Color.clear;
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);return tex;
        }
    }
}
