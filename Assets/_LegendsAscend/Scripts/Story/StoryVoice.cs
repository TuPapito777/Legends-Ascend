using UnityEngine;

namespace LegendsAscend.Story
{
    /// <summary>Banco v2 prioritario, reserva Cap1. Un emisor 2D; ningún diálogo bloquea entrada.</summary>
    public static class StoryVoice
    {
        static StoryVoiceBank bank, legacy;
        static bool loaded;
        static AudioSource source;
        public static float Volume = 1f;
        public static string LastId { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { bank = legacy = null; loaded = false; source = null; LastId = null; }
        static void Load()
        {
            if (loaded) return;
            loaded = true;
            bank = Resources.Load<StoryVoiceBank>("Story/VO_Historia_Banco");
            legacy = Resources.Load<StoryVoiceBank>("Story/VO_Cap1_Banco");
        }
        public static bool TryGetId(string id, out StoryVoiceBank.Line line)
        {
            Load();
            foreach (var b in new[] { bank, legacy })
                if (b) foreach (var l in b.Lines) if (l.Id == id) { line = l; return true; }
            foreach (var l in HistoriaGuion.Lines) if (l.Id == id)
            {
                line = l;
                if (l.Id.StartsWith("FIRE_"))line.Clip=Resources.Load<AudioClip>("ActoFuego/"+id.Substring(5));
                if (l.Id.StartsWith("VO_"))
                    line.Clip = Resources.Load<AudioClip>("Story/Combate/" + id.Substring(3));
                if (l.Id.StartsWith("TRAIN_"))
                    line.Clip = Resources.Load<AudioClip>("Story/Entrenamiento/" + id.Substring(6));
                return true;
            }
            line = default; return false;
        }
        public static float PlayId(string id)
        {
            Stop();
            if (!TryGetId(id, out var line)) return 0f;
            LastId = id;
            return PlayLine(line);
        }
        public static float Play(string who, string text)
        {
            Stop(); Load();
            if (bank && bank.TryFind(who, text, out var line)) return PlayLine(line);
            if (legacy && legacy.TryFind(who, text, out line)) return PlayLine(line);
            return 0f;
        }
        static float PlayLine(StoryVoiceBank.Line line)
        {
            LastId = line.Id;
            if (!line.Clip) return 0f;
            if (!source)
            {
                var go = new GameObject("Voces del guion");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false; source.spatialBlend = 0; source.ignoreListenerPause = true;
                Presentation.GananciaAudio.Aplicar(source);
            }
            source.volume = Volume; source.clip = line.Clip; source.Play();
            return line.Clip.length;
        }
        public static bool Playing => source && source.isPlaying;
        public static void Stop() { if (source) source.Stop(); }
    }
}
