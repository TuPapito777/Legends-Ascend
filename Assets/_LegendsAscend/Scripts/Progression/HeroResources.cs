using LegendsAscend.Combat;
using LegendsAscend.Personajes;
using LegendsAscend.Save;
using LegendsAscend.Story;
using LegendsAscend.UI.HUD;
using UnityEngine;

namespace LegendsAscend.Progression
{
    [DisallowMultipleComponent]
    public sealed class HeroResources : MonoBehaviour
    {
        public const int StoryLevelCap=100;
        public LevelProgress Level { get; private set; }
        public PlayerMana Mana { get; private set; }
        public bool IsMage { get; private set; }
        public float LevelNoticeUntil {get;private set;}
        public float LowManaUntil {get;private set;}
        Health health;
        PersonajeJugable hero;
        AudioSource voice;
        AudioClip[] clips;
        AudioClip readyLine,flightLine,woundedLine,levelLine;
        PhoenixFlight flight;
        bool greeted,celebratedFlight;
        float airborneSince=-1,levelLineUntil;
        bool Dialogue => StoryVoice.Playing || (HistoriaDirector.Instance && HistoriaDirector.Instance.HasDialogue);
        float hp,mp,regenAt,hitAt,warningAt,tick;
        int hit;
        bool storyScene;

        public static HeroResources Install(GameObject actor,bool mage)
        {
            if(actor.TryGetComponent<HeroResources>(out var old))return old;
            var h=actor.AddComponent<HeroResources>();
            h.IsMage=mage;
            h.storyScene=actor.scene.name=="Asteria_Mundo";
            h.hero=actor.GetComponent<PersonajeJugable>();
            h.health=actor.GetComponentInChildren<Health>(true);
            h.Mana=actor.GetComponent<PlayerMana>()??actor.AddComponent<PlayerMana>();
            h.hp=h.health.MaximumHealth;h.mp=h.Mana.Maximum;
            var tuning=new ProgressionTuning();
            if(h.storyScene)tuning.MaxLevel=StoryLevelCap;
            h.Level=new LevelProgress(tuning);
            h.Level.LevelChanged+=h.Grew;
            h.voice=actor.AddComponent<AudioSource>();h.voice.playOnAwake=false;h.voice.spatialBlend=0;
            h.voice.volume=.84f;h.voice.priority=72;
            Presentation.GananciaAudio.Aplicar(h.voice);
            h.clips=new AudioClip[7];
            // Conservar los índices de las reacciones sin cargar voces de ataque ni el anuncio del fénix.
            for(int i=mage?5:3;i<h.clips.Length;i++)h.clips[i]=Resources.Load<AudioClip>("Story/Combate/"+(mage?"Zoe":"Ren")+i);
            if(mage){
                h.readyLine=Resources.Load<AudioClip>("Story/Combate/ZoeLista");
                h.flightLine=Resources.Load<AudioClip>("Story/Combate/ZoeVuelo");
                h.woundedLine=Resources.Load<AudioClip>("Story/Combate/ZoeVida");
                h.levelLine=Resources.Load<AudioClip>("Story/Combate/ZoeNivel");
                h.flight=actor.GetComponent<PhoenixFlight>();
            }
            h.Bind();
            return h;
        }

        void OnEnable(){if(Level!=null)Bind();}
        void Bind()
        {
            health.Damaged+=Hurt;
            PersonajeJugable.AlCambiar+=Select;
            if(storyScene){SaveService.Loaded+=Load;Load(SaveService.Current);}
            Select(PersonajeJugable.Activo);
        }
        void OnDisable()
        {
            if(health)health.Damaged-=Hurt;
            PersonajeJugable.AlCambiar-=Select;
            SaveService.Loaded-=Load;
            if(Mana)Mana.SetHud(null);
            if(voice)voice.Stop();
        }
        void Select(PersonajeJugable active)
        {
            if(hero && hero!=active){Mana.SetHud(null);return;}
            var view=FindAnyObjectByType<DragonHUDView>(FindObjectsInactive.Include);
            if(view)Mana.SetHud(view.vitals);
            if(IsMage && active==hero && !greeted && gameObject.scene.name=="Estilos_Combate")
                greeted=Comment(readyLine);
        }
        void Load(SaveData data)
        {
            Level.Restore(IsMage?data.Player.ZoeTotalXp:data.Player.TotalXp);
            Resize(Level.Level);LevelNoticeUntil=0;
        }
        void Resize(int level)
        {
            health.SetLevelMaximum(hp+(level-1)*12);
            Mana.SetLevelMaximum(mp+(level-1)*8);
        }
        void Grew(int oldLevel,int level){Resize(level);LevelNoticeUntil=Time.time+2.3f;}
        public void Reward(int xp)
        {
            if(Level.AddXp(xp)>0 && IsMage)levelLineUntil=Time.time+7;
            if(!storyScene)return;
            var p=SaveService.Current.Player;
            if(IsMage)p.ZoeTotalXp=Level.TotalXp;else p.TotalXp=Level.TotalXp;
        }
        void Update()
        {
            if(hero&&!hero.Controlado)return;
            if(voice.isPlaying && Dialogue)voice.Stop();
            if(IsMage){
                if(!flight || !flight.Flying)airborneSince=-1;
                else if(airborneSince<0)airborneSince=Time.time;
                else if(!celebratedFlight && Time.time-airborneSince>=3.2f && flight.Speed>6)
                    celebratedFlight=Comment(flightLine);
                if(Time.time<levelLineUntil && health.CurrentHealth>health.MaximumHealth*.4f && Comment(levelLine))
                    levelLineUntil=0;
            }
            if(Time.time<regenAt||Mana.Current>=Mana.Maximum||!health.IsAlive)return;
            tick+=Time.deltaTime;
            if(tick>=.1f){Mana.Restore(tick*(IsMage?3.6f:6));tick=0;}
        }
        public bool Spend(float cost)
        {
            if(!Mana.TrySpend(cost)){
                LowManaUntil=Time.time+.7f;
                if(IsMage && Time.time>=warningAt){Speak(6);warningAt=Time.time+8;}
                return false;
            }
            regenAt=Time.time+(IsMage?2.4f:1.35f);tick=0;
            return true;
        }
        public static bool Ren(Component move,float cost,bool transform=false)
        {
            var h=move.GetComponentInParent<HeroResources>();
            if(!h||h.IsMage)return true;
            if(cost>0&&!h.Spend(cost))return false;
            if(transform)h.Speak(6);
            return true;
        }
        bool Comment(AudioClip line)
        {
            if(!line||!voice||voice.isPlaying||Dialogue||!health.IsAlive)return false;
            voice.clip=line;voice.pitch=1;voice.Play();return true;
        }
        public void Speak(int id)
        {
            if(!voice||!clips[id]||Dialogue||!health.IsAlive)return;
            voice.clip=clips[id];voice.pitch=1;voice.Play();
        }
        void Hurt(DamageReport damage)
        {
            if(Time.time<hitAt||!health.IsAlive||voice.isPlaying)return;
            bool low=health.CurrentHealth<=health.MaximumHealth*.32f&&Time.time>=warningAt;
            if(low&&IsMage)Comment(woundedLine);
            else Speak(IsMage?5:low?5:3+hit++%2);
            if(low)warningAt=Time.time+20;
            hitAt=Time.time+1.3f;
        }
    }
}
