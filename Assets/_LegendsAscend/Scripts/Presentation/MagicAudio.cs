using UnityEngine;

namespace LegendsAscend.Presentation
{
    // Un banco por héroe. La animación y los eventos de combate deciden cuándo suena cada parte.
    [DisallowMultipleComponent, DefaultExecutionOrder(13000)]
    public sealed class MagicAudio : MonoBehaviour
    {
        AudioClip gesture, shot, start, sustain, rise, blast, prelude, nova, spark;
        AudioSource hand, loop, rush, hit, wind, turbo, bolt;
        bool novaActive;
        Personajes.PhoenixFlight flight;
        bool charging, winding, boosting, paused;
        float elapsed, pitch;

        internal static MagicAudio For(Component owner)
        {
            if (!owner.TryGetComponent<MagicAudio>(out var bank))
                bank = owner.gameObject.AddComponent<MagicAudio>();
            return bank;
        }

        static AudioClip Clip(string id) => Resources.Load<AudioClip>("AudioMagia/" + id);

        AudioSource Channel(string id, AudioClip clip = null, bool repeat = false)
        {
            var node = new GameObject("Magia · " + id);
            node.transform.SetParent(transform, false);
            var source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = repeat;
            source.clip = clip;
            source.volume = 0;
            return source;
        }

        void Awake()
        {
            gesture = Clip("Gesto");
            shot = Clip("Disparo");
            start = Clip("Carga");
            sustain = Clip("Sosten");
            rise = Clip("Impulso");
            blast = Clip("Descarga");
            spark = Clip("Centella");
            bolt = Channel("Rayo", spark);
            hand = Channel("Inicio");
            loop = Channel("Carga", sustain, true);
            rush = Channel("Impulso");
            hit = Channel("Impacto");
        }

        internal void Track(Personajes.PhoenixFlight bird)
        {
            flight = bird;
            if (wind) return;
            prelude = Clip("Preludio");
            nova = Clip("Nova");
            wind = Channel("Vuelo", Resources.Load<AudioClip>("MenuAudio/VientoMenu"), true);
            turbo = Channel("Turbo", Clip("Turbo"));
        }

        static void Play(AudioSource source, AudioClip clip, float level, float rate)
        {
            if (!source || !clip) return;
            source.clip = clip;
            source.volume = level;
            source.pitch = rate;
            source.Play();
        }

        internal void LightningDash() => Play(bolt, spark, .68f, 1.18f);

        // Cada contacto de la ráfaga reutiliza una sola voz para contener los picos.
        internal void LightningHit() => Play(bolt, spark, .46f, 1.84f);

        internal void BeginNova(float duration)
        {
            novaActive = true;
            if (prelude) Play(hand, prelude, .55f, prelude.length / duration);
        }

        internal void EndNova(bool impact)
        {
            novaActive = false;
            if (impact) Play(hit, nova, .74f, 1f);
        }

        internal void Gesture(bool lightning) =>
            Play(hand, gesture, lightning ? .62f : .52f, lightning ? 1.32f : 1.06f);

        internal void Shot(bool lightning) =>
            Play(hit, shot, lightning ? .71f : .65f, lightning ? .92f : 1f);

        internal void Charge(bool lightning)
        {
            charging = true;
            winding = false;
            elapsed = 0;
            pitch = lightning ? 1.19f : 1;
            Play(hand, start, .39f, pitch);
        }

        internal void Release(float duration)
        {
            if (!charging) return;
            charging = false;
            winding = true;
            if (rise) Play(rush, rise, .48f, Mathf.Clamp(rise.length / Mathf.Max(.1f, duration), .75f, 1.65f));
        }

        internal void Blast(bool lightning)
        {
            CancelCharge();
            Play(hit, blast, lightning ? .64f : .58f, lightning ? 1.16f : 1f);
        }

        internal void CancelCharge() => charging = winding = false;

        static void Fade(AudioSource s, float target, float speed, float dt)
        {
            if (!s || !s.clip || (!s.isPlaying && target <= 0)) return;
            if (!s.isPlaying) { s.volume = 0; s.Play(); }
            s.volume = Mathf.MoveTowards(s.volume, target, dt * speed);
            if (s.volume <= 0 && target <= 0) s.Stop();
        }

        void LateUpdate()
        {
            bool freeze = Time.timeScale <= 0;
            if (paused != freeze)
            {
                paused = freeze;
                Pause(bolt); Pause(hand); Pause(loop); Pause(rush); Pause(hit); Pause(wind); Pause(turbo);
            }
            if (freeze) return;
            float dt = Time.unscaledDeltaTime;
            if (charging)
            {
                elapsed += dt * pitch;
                loop.pitch = pitch;
                if (elapsed > 1.23f) Fade(loop, .335f, 1.9f * pitch, dt);
            }
            else
            {
                if (hand.clip == start) Fade(hand, 0, 6, dt);
                Fade(loop, 0, 5, dt);
            }
            if (prelude && hand.clip == prelude && !novaActive) Fade(hand, 0, 8, dt);
            if (!winding) Fade(rush, 0, 9, dt);
            if (!wind) return;

            bool flying = flight && flight.Flying;
            bool boost = flying && flight.Boost;
            if (boost && !boosting) Play(turbo, turbo.clip, .86f, 1);
            boosting = boost;
            float speed = flying ? Mathf.Clamp01(flight.Speed / Mathf.Max(1, flight.turbo)) : 0;
            float volume = flying ? Mathf.Lerp(.44f, .79f, speed) : 0;
            // Reservar espacio al primer golpe del turbo.
            if (turbo.isPlaying) volume *= .74f;
            wind.pitch = Mathf.MoveTowards(wind.pitch, 1.16f + speed * .42f, dt * 2.6f);
            Fade(wind, volume, 2.35f, dt);
            if (!flying) Fade(turbo, 0, 6, dt);
        }

        void Pause(AudioSource s)
        {
            if (!s) return;
            if (paused) s.Pause(); else s.UnPause();
        }

        void OnDisable()
        {
            charging = winding = boosting = paused = false;
            novaActive = false;
            if (bolt) bolt.Stop();
            if (hand) hand.Stop();
            if (loop) loop.Stop();
            if (rush) rush.Stop();
            if (hit) hit.Stop();
            if (wind) wind.Stop();
            if (turbo) turbo.Stop();
        }
    }
}
