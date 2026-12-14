using LegendsAscend.Menu;
using LegendsAscend.Personajes;
using LegendsAscend.Story;
using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.UI.HUD
{
    // La ventana de 64 m queda dentro del radio explorado de 75 m incluso al redondear celdas.
    [DefaultExecutionOrder(11000)]
    public sealed class Minimapa : MonoBehaviour
    {
        const float Radius = 108, Units = Radius/64f;
        static readonly Color[] Tints = { new Color(.44f,1,.55f),new Color(.57f,.89f,1),new Color(1,.47f,.18f) };
        AtlasMundos atlas;
        Camera view;
        RectTransform frame, compass, surface;
        RawImage image, rim;
        Texture2D disc, arrow, cave, glow;
        LineaGuia route;
        readonly RectTransform[] pins = new RectTransform[AtlasExploracion.MaxDestinations];
        readonly RawImage[] elements = new RawImage[AtlasExploracion.MaxDestinations];
        readonly RectTransform[] quests=new RectTransform[AtlasExploracion.MaxDestinations];
        readonly RawImage[] rescue=new RawImage[3];
        readonly RawImage[] sparks = new RawImage[16];
        int zone = -1;
        float lookup;

        static RectTransform Box(Transform parent,string name,float diameter)
        {
            var half = Vector2.one*(diameter*.5f);
            return UiKit.Rect(parent,name,Vector2.one*.5f,Vector2.one*.5f,-half,half);
        }

        static RawImage Paint(RectTransform r,Texture texture,Color tint)
        {
            var img = r.gameObject.AddComponent<RawImage>();
            img.texture = texture;
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        static Texture2D Circle(int n,bool soft)
        {
            var t = new Texture2D(n,n,TextureFormat.RGBA32,false);
            var pixels = new Color32[n*n];
            for (int i=0;i<pixels.Length;i++)
            {
                float d = new Vector2(i%n+.5f-n*.5f,i/n+.5f-n*.5f).magnitude;
                float a = soft ? Mathf.Pow(Mathf.Clamp01(1-2*d/n),2) : Mathf.Clamp01(n*.5f-d);
                pixels[i] = new Color(1,1,1,a);
            }
            t.SetPixels32(pixels); t.Apply(false,true);
            return t;
        }

        void Awake()
        {
            disc = Circle(256,false);
            glow = Circle(32,true);
            cave = AtlasMundos.Icon(false);
            arrow = AtlasMundos.Icon(true);
            frame = Box(transform,"Borde",226);
            Paint(frame,disc,new Color(.02f,.02f,.03f,.9f));
            rim = Paint(Box(frame,"Aro",222),disc,Color.white);
            var mask = Box(frame,"Recorte",216);
            Paint(mask,disc,Color.black);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            compass = Box(mask,"Rumbo",216);
            surface = Box(compass,"Terreno",1400*Units);
            image = Paint(surface,null,Color.white);
            route = Box(compass,"Guía",216).gameObject.AddComponent<LineaGuia>();
            route.raycastTarget = false;
            for (int i=0;i<pins.Length;i++)
            {
                pins[i] = Box(mask,"Entrada",26);
                Paint(pins[i],cave,Color.white);
                elements[i]=Paint(Box(pins[i],"Elemento",21),null,Color.white);
                if(AtlasExploracion.IsYeti(1,i))AtlasMundos.QuestIcon(pins[i],20);
                if(i<AtlasExploracion.Entrances[1].Length)
                {
                    quests[i]=Box(pins[i],"Rescate",22);
                    AtlasMundos.QuestIcon(quests[i],20);
                }
            }
            for(int i=0;i<rescue.Length;i++)
            {
                var dot=Box(mask,"Objetivo de rescate",14);
                Paint(dot,disc,Color.black);
                rescue[i]=Paint(Box(dot,"Centro",10),disc,Color.white);
            }
            Paint(Box(mask,"Jugador",38),arrow,Color.white);
            for (int i=0;i<sparks.Length;i++)
                sparks[i] = Paint(Box(frame,"Mota",16),glow,Color.white);
            frame.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!atlas && Time.unscaledTime >= lookup)
            {
                atlas = FindAnyObjectByType<AtlasMundos>();
                lookup = Time.unscaledTime+1;
            }
            var data = atlas ? atlas.Data : null;
            bool show = data != null && data.Ready && Time.timeScale>0 && !RuedaMapas.Abierta
                && !CambioPersonaje.RuedaAbierta && !CambioPersonaje.Volando
                && !(HistoriaDirector.Instance && HistoriaDirector.Instance.Awakening);
            if (frame.gameObject.activeSelf != show) frame.gameObject.SetActive(show);
            if (!show) return;
            if (!view || !view.isActiveAndEnabled) view = Camera.main;
            if (zone != data.Current)
            {
                zone = data.Current;
                image.texture = AtlasMundos.Surface(zone);
                for(int i=0;i<elements.Length;i++)
                {
                    var symbol=atlas.Element(zone,i);
                    elements[i].texture=symbol;
                    elements[i].gameObject.SetActive(symbol);
                }
                rim.color = Color.Lerp(Tints[zone],Color.black,.17f);
            }
            var spin = Quaternion.Euler(0,0,view ? view.transform.eulerAngles.y : 0);
            compass.localRotation = spin;
            surface.anchoredPosition = -data.Position*Units;
            var guide = data.Guide;
            route.Draw(guide.Zone == zone ? guide : null,surface.anchoredPosition,Units);
            var entrances = data.Destinations[zone];
            var story=HistoriaDirector.Instance;
            bool approaching=story && story.RescueCount>0 && story.RescueLabel=="ZONA DE YETIS";
            for (int i=0;i<pins.Length;i++)
            {
                var p = i<entrances.Length ? (entrances[i]-data.Position)*Units : Vector2.zero;
                bool target = guide.Zone == zone && guide.Target == i;
                bool distant = p.sqrMagnitude >= Radius*Radius;
                bool visible = i<entrances.Length && (zone == 0 || target || !distant);
                bool quest=data.IsObjective(zone,i);
                if(quests[i] && quests[i].gameObject.activeSelf!=quest)quests[i].gameObject.SetActive(quest);
                if(quest)visible=true;
                if(AtlasExploracion.IsYeti(zone,i))visible=approaching;
                if (pins[i].gameObject.activeSelf != visible) pins[i].gameObject.SetActive(visible);
                if (!visible) continue;
                // Referencias lejanas de Asteria más pequeñas que la entrada local o el destino.
                pins[i].localScale = Vector3.one*(distant && !target ? .73f : 1f);
                if (target && pins[i].GetSiblingIndex()!=pins[i].parent.childCount-1) pins[i].SetAsLastSibling();
                if (target && p.sqrMagnitude > Radius*Radius)
                {
                    // La marca del borde señala por dónde continúa la línea, incluso en una curva.
                    var path = guide.Points;
                    for (int j=1;j<path.Count;j++)
                    {
                        var b = (path[j]-data.Position)*Units;
                        float radius = Radius-14;
                        if (b.sqrMagnitude < radius*radius) continue;
                        var a = (path[j-1]-data.Position)*Units;
                        var dir = (b-a).normalized;
                        float along = Vector2.Dot(a,dir);
                        p = a + dir*(Mathf.Sqrt(Mathf.Max(0,along*along+radius*radius-a.sqrMagnitude))-along);
                        break;
                    }
                }
                Vector2 local = spin * Vector2.ClampMagnitude(p,Radius-(distant && !target ? 10 : 14));
                pins[i].anchoredPosition = local.sqrMagnitude<26*26 ? Vector2.up*26 : local;
                pins[i].GetComponent<RawImage>().color = target ? new Color(1,.86f,.3f)
                    : i == AtlasExploracion.Entrances[zone].Length ? new Color(.43f,.81f,1) : data.Visited(zone,i+1) ? new Color(.35f,.94f,.77f) : new Color(1,.62f,.23f);
            }
            int count=story && !approaching?story.RescueCount:0;
            for(int i=0;i<rescue.Length;i++)
            {
                var dot=rescue[i].rectTransform.parent as RectTransform;
                if(dot.gameObject.activeSelf!=(i<count))dot.gameObject.SetActive(i<count);
                if(i>=count)continue;
                var pos=story.RescuePoints[i];
                var delta=(new Vector2(pos.x,pos.z)-data.Position)*Units;
                dot.anchoredPosition=spin*Vector2.ClampMagnitude(delta,Radius-9);
                rescue[i].color=story.RescueLabel=="REN"?new Color(.36f,1,.7f):
                    story.RescueLabel=="PORTAL"?Color.cyan:new Color(1,.5f,.15f);
            }
            AnimateRim();
        }

        void AnimateRim()
        {
            float t = Time.unscaledTime;
            for (int i=0;i<sparks.Length;i++)
            {
                var s = sparks[i];
                float phase = Mathf.Repeat(i*.618f + t*(.27f+.03f*(i%5)),1);
                float a = i*2.4f+.04f*Mathf.Sin(t+i);
                var d = new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                var p = d*(110+phase*14);
                float size = 15+i%5;
                if (zone == 1) { p.y -= phase*8; size=11; }
                if (zone == 2) { p.y += phase*17; size=8+i%4; }
                s.rectTransform.anchoredPosition = p;
                s.rectTransform.sizeDelta = new Vector2(size,zone == 2 ? size*1.6f : size);
                var tint = zone == 2 && i%3==0 ? new Color(.86f,.79f,.7f) : Tints[zone];
                tint.a = .86f*Mathf.Sin(phase*Mathf.PI);
                s.color = tint;
            }
        }

        void OnDestroy()
        {
            Destroy(disc); Destroy(glow); Destroy(arrow); Destroy(cave);
        }
    }
}
