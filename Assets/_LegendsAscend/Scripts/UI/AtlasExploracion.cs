using System;
using LegendsAscend.Hielo;
using LegendsAscend.Mundo;
using LegendsAscend.Personajes;
using LegendsAscend.Save;
using LegendsAscend.Story;
using UnityEngine;

namespace LegendsAscend.UI
{
    // Las tres superficies de Asteria_Mundo abarcan de -700 a 700 en X/Z.
    internal sealed class AtlasExploracion
    {
        public const int Size = 280;
        const int Radius = 15; // 75 m, provisional
        readonly byte[][] areas = new byte[3][];
        readonly MundoZonas world;
        Transform player;
        SaveData slot;
        int last = -1;
        bool dirty;
        float saveAt;
        public int Current => world ? world.Actual : -1;
        public Vector2 Position { get; private set; }
        public int Cave { get; private set; }
        public bool Ready => player && world && !world.Viajando && Current >= 0 && Current < areas.Length;
        public Vector3 PlayerPosition => player.position;
        public readonly GuiaCuevas Guide = new GuiaCuevas();
        public static readonly Vector2[][] Entrances = {
            new [] { new Vector2(30,286.63f), new Vector2(-272.78f,284.08f), new Vector2(304.02f,51.11f) },
            new [] { new Vector2(-460.25f,210.25f), new Vector2(425.25f,125.75f), new Vector2(-429.75f,-393.25f),
                     new Vector2(443.25f,-275.75f), new Vector2(Hielo.HieloCaveGate.ZoeEntrance.x,Hielo.HieloCaveGate.ZoeEntrance.z) },
            FireVaults.Mouths
        };

        // Índices base cero del atlas de Asteria. Coinciden con CuevaNW y CuevaE.
        internal const int IceEntrance=1, FireEntrance=2;

        // El último destino de cada zona es una referencia, nunca una cueva visitable.
        public readonly Vector2[][] Destinations = new Vector2[3][];
        // El marcador de misión va después del portal, fuera de los índices de exploración.
        internal const int MaxDestinations=7;
        internal static bool IsYeti(int zone,int i)=>zone==1 && i==Entrances[1].Length+1;
        Vector2[] iceBase,iceRescue;
        int questZone=-1,objectives;
        internal bool IsObjective(int zone,int index) => zone==questZone && (objectives & (1<<index))!=0;
        internal bool HasObjectives(int zone)=>zone==questZone && objectives!=0;
        void UpdateObjectives(HistoriaDirector story)
        {
            int zone=-1,active=0;
            if(story && story.Mission==3)
            {
                zone=1;
                if(HistoriaProgress.IceObjective(slot.Story,3))active|=1<<2;
                if(HistoriaProgress.IceObjective(slot.Story,5))active|=1<<4;
            }
            else if(story && story.Mission==4 && slot.Story.GetFlag("hist.rescue.boss"))
            {
                zone=1;
                for(int i=1;i<=5;i++)
                    if(!slot.World.IsCollected(HistoriaDirector.IceFlames[i]))active|=1<<(i-1);
            }
            else if(story && story.Mission==5 && slot.Story.GetFlag("hist.fire.held") && !slot.Story.GetFlag("hist.fire.cores"))
            {
                zone=2;
                for(int i=0;i<FireVaults.Flags.Length;i++)
                    if(!slot.Story.GetFlag("hist."+FireVaults.Flags[i]))active|=1<<i;
            }
            if(Guide.Target>=0 && IsObjective(Guide.Zone,Guide.Target) &&
                (zone!=questZone || (active & (1<<Guide.Target))==0))Guide.Clear();
            questZone=zone;
            objectives=active;
        }
        void UpdateYetiMarker(HistoriaDirector story)
        {
            bool show=Current==1 && story && story.Mission==4 && story.Phase=="rescate.tres_yetis";
            if(show && Destinations[1]==iceBase)
            {
                var at=story.RescueArena;
                iceRescue[iceRescue.Length-1]=new Vector2(at.x,at.z);
                Destinations[1]=iceRescue;
            }
            else if(!show && Destinations[1]!=iceBase)
            {
                if(IsYeti(Guide.Zone,Guide.Target))Guide.Clear();
                Destinations[1]=iceBase;
            }
        }
        public bool HasRoute(int zone, bool landmark) => Guide.Zone == zone && Guide.Target >= 0 &&
            (landmark ? Guide.Target == Entrances[zone].Length : Guide.Target < Entrances[zone].Length && (zone!=1 || !HasObjectives(1) || IsObjective(zone,Guide.Target)));
        void Register(int zone, Vector3 point)
        {
            var list = new Vector2[Entrances[zone].Length+1];
            Entrances[zone].CopyTo(list,0);
            list[list.Length-1] = new Vector2(point.x,point.z);
            Destinations[zone] = list;
        }

        public AtlasExploracion(MundoZonas zones)
        {
            world = zones;
            for (int i=0;i<3;i++) Destinations[i]=Entrances[i];
            var config=AsteriaOpeningConfig.Load();
            if(config) Register(0,config.CityGate);
            foreach(var portal in UnityEngine.Object.FindObjectsByType<PortalMundo>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(portal.name!="Portal_a_Asteria")continue;
                for(var parent=portal.transform.parent;parent;parent=parent.parent)
                {
                    if(parent.name=="Portales_Hielo"){Register(1,portal.transform.position);break;}
                    if(parent.name=="Portales_Fuego"){Register(2,portal.transform.position);break;}
                }
            }
            iceBase=Destinations[1];
            iceRescue=new Vector2[Entrances[1].Length+2];
            iceBase.CopyTo(iceRescue,0);
            Load(SaveService.Current);
            SaveService.Loaded += Load;
            SaveService.Saving += Encode;
        }
        public void Dispose()
        {
            SaveService.Loaded -= Load;
            SaveService.Saving -= Encode;
        }
        void Load(SaveData data)
        {
            slot = data;
            Guide.Clear();
            last = -1; dirty = false;
            string[] encoded = { data.World.AtlasAsteria, data.World.AtlasHielo, data.World.AtlasFuego };
            for (int i = 0; i < areas.Length; i++)
            {
                areas[i] = new byte[Size * Size / 8];
                string s = encoded[i];
                if (string.IsNullOrEmpty(s)) continue;
                if (s.Length > 13100 || !Convert.TryFromBase64String(s, areas[i], out int count) || count != areas[i].Length)
                    Array.Clear(areas[i], 0, areas[i].Length);
            }
        }
        void Encode(SaveData data)
        {
            if (data != slot) return;
            data.World.AtlasAsteria = Convert.ToBase64String(areas[0]);
            data.World.AtlasHielo = Convert.ToBase64String(areas[1]);
            data.World.AtlasFuego = Convert.ToBase64String(areas[2]);
        }
        public static Vector2 UV(Vector2 p) => p / 1400f + Vector2.one * .5f;
        public bool Visited(int zone, int id) => slot.Story.GetFlag($"atlas.{zone}.{id}") ||
            (zone == 1 && slot.Story.GetFlag("hist.cave." + id));

        public void Tick()
        {
            if (!world || world.Viajando || Current < 0 || Current >= areas.Length || Time.timeScale <= 0) return;
            var story = HistoriaDirector.Instance;
            UpdateObjectives(story);
            UpdateYetiMarker(story);
            if (story && story.Awakening) return;
            if (PersonajeJugable.TransformActivo) player = PersonajeJugable.TransformActivo;
            else if (story && story.Player) player = story.Player;
            else if (!player) player = GameObject.FindWithTag("Player")?.transform;
            if (!player) return;
            var p = player.position;
            Position = new Vector2(p.x, p.z);
            Cave = 0;
            if(Current==2)
                for(int i=0;i<FireVaults.Mouths.Length;i++)
                    if((Position-FireVaults.Mouths[i]).sqrMagnitude<25 && !Visited(2,i+1))
                    {slot.Story.SetFlag($"atlas.2.{i+1}",true);Changed();}
            var interior = HieloCaveZone.Current;
            if (interior && int.TryParse(interior.name.Substring(interior.name.LastIndexOf('_') + 1), out int id)
                && id > 0 && id <= Entrances[Current].Length)
            {
                Cave = id;
                Position = Entrances[Current][id-1];
                if (!Visited(Current, id))
                {
                    slot.Story.SetFlag($"atlas.{Current}.{id}", true);
                    Changed();
                }
            }
            // Los interiores de Asteria usan coordenadas bajo otra parte del mapa.
            if (Cave == 0 && p.y < -100) return;
            var uv = UV(Position) * Size;
            int x = Mathf.FloorToInt(uv.x), y = Mathf.FloorToInt(uv.y);
            int key = (Current * Size + y) * Size + x;
            if (key != last && x >= 0 && x < Size && y >= 0 && y < Size)
            {
                last = key;
                var bits = areas[Current];
                for (int j = Mathf.Max(0,y-Radius); j <= Mathf.Min(Size-1,y+Radius); j++)
                for (int i = Mathf.Max(0,x-Radius); i <= Mathf.Min(Size-1,x+Radius); i++)
                {
                    if ((i-x)*(i-x)+(j-y)*(j-y)>Radius*Radius) continue;
                    int k = j*Size+i;
                    byte mask = (byte)(1 << (k & 7));
                    if ((bits[k>>3] & mask) != 0) continue;
                    bits[k>>3] |= mask;
                    Changed();
                }
            }
            if (dirty && Time.unscaledTime >= saveAt) Flush();
        }
        void Changed()
        {
            if (!dirty) saveAt = Time.unscaledTime + 15f;
            dirty = true;
        }
        public void Flush()
        {
            if (!dirty || slot != SaveService.Current || !world) return;
            saveAt = Time.unscaledTime + 15f;
            if (SaveService.Save()) dirty = false;
        }
        public int Paint(int zone, Texture2D fog)
        {
            int known = 0;
            var pixels = new Color32[Size*Size];
            for (int i=0; i<pixels.Length; i++)
            {
                bool seen = (areas[zone][i>>3] & (1 << (i&7))) != 0;
                if (seen) known++;
                pixels[i] = new Color32(0,0,0,seen ? (byte)0 : (byte)255);
            }
            fog.SetPixels32(pixels);
            fog.Apply(false);
            return known;
        }
    }
}
