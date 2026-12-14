using LegendsAscend.Combat;
using LegendsAscend.Presentation.SwordInvocation;
using LegendsAscend.SwordCharge;
using LegendsAscend.SkillV;
using LegendsAscend.SwordFlash;
using LegendsAscend.SwordThrow;
using UnityEngine;

namespace LegendsAscend.Presentation.SwordCombo
{
    // Presentation only. One trigger per swing, independent of the number of receivers.
    [DisallowMultipleComponent]
    public sealed class SwordAttackAudio : MonoBehaviour
    {
        [Range(0,1)] public float cutVolume = .78f, impactVolume = .96f;
        [Range(0,1)] public float specialVolume = .94f, sustainVolume = .67f;
        SwordInvocationController invocation;
        SwordChargeState x;
        AudioSource activation, sustain, chargeV;
        AudioClip specialEnd;
        SwordComboDamage basics;
        SwordThrowAbility z;
        SwordFlashAbility c;
        SkillVAbility v;
        SkillVVfx vfx;
        AudioClip first, second, rush, impact, echo, burst;
        AudioSource windup;
        readonly AudioSource[] voices = new AudioSource[8];
        int cursor, flashIndex, rapidIndex;
        float nextRapid;

        void Awake()
        {
            first = CutClip(0);
            second = CutClip(1);
            rush = Clip("Impulso");
            impact = Clip("Impacto");
            echo = Clip("Eco");
            burst = Clip("Estallido");
            var bank = new GameObject("AudioEspada");
            bank.transform.SetParent(transform,false);
            windup = Source(bank);
            for (int i=0;i<voices.Length;i++) voices[i] = Source(bank);
            activation = Source(bank);
            activation.clip = Clip("EspecialInicio");
            sustain = Source(bank);
            sustain.clip = Clip("EspecialBucle");
            sustain.loop = true;
            chargeV = Source(bank);
            chargeV.clip = Clip("EspecialCargaV");
            specialEnd = Clip("EspecialFinal");
        }

        static AudioClip Clip(string name) => Resources.Load<AudioClip>("AudioEspada/"+name);
        static AudioSource Source(GameObject bank)
        {
            var s = bank.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0;
            return s;
        }

        void OnEnable()
        {
            invocation = GetComponent<SwordInvocationController>();
            x = GetComponent<SwordChargeState>();
            if (invocation) invocation.InvocationStarted += Summon;
            if (x)
            {
                x.Charged += ChargeX;
                x.Discharged += EndX;
                if (x.IsXCharged) ChargeX();
            }
            basics = GetComponent<SwordComboDamage>();
            z = GetComponent<SwordThrowAbility>();
            c = GetComponent<SwordFlashAbility>();
            v = GetComponent<SkillVAbility>();
            vfx = GetComponent<SkillVVfx>();
            if (basics) basics.BasicCut += Basic;
            if (z)
            {
                z.SwordReleased += Throw;
                z.FinalSwordGrabbed += ZWindup;
                z.FinalImpact += ZImpact;
                z.Aborted += StopWindup;
            }
            if (c)
            {
                c.DashStarted += ResetFlash;
                c.ThunderStarted += BeginThunder;
                c.ThunderStrike += Flash;
                c.HitImpact += Flash;
                c.ThunderDive += Dive;
                c.ThunderSlam += Slam;
                c.ThunderTick += Pulse;
                c.ThunderImpact += Explosion;
                c.ThunderEnded += StopWindup;
            }
            if (v)
            {
                v.Started += BeginV;
                v.Finished += StopV;
                v.Vanished += StartRapid;
                v.FinalSlash += FinishRapid;
            }
            if (vfx) vfx.RapidCut += Rapid;
        }

        void OnDisable()
        {
            if (invocation) invocation.InvocationStarted -= Summon;
            if (x)
            {
                x.Charged -= ChargeX;
                x.Discharged -= EndX;
            }
            if (activation) activation.Stop();
            if (sustain) sustain.Stop();
            StopV();
            if (basics) basics.BasicCut -= Basic;
            if (z)
            {
                z.SwordReleased -= Throw;
                z.FinalSwordGrabbed -= ZWindup;
                z.FinalImpact -= ZImpact;
                z.Aborted -= StopWindup;
            }
            if (c)
            {
                c.DashStarted -= ResetFlash;
                c.ThunderStarted -= BeginThunder;
                c.ThunderStrike -= Flash;
                c.HitImpact -= Flash;
                c.ThunderDive -= Dive;
                c.ThunderSlam -= Slam;
                c.ThunderTick -= Pulse;
                c.ThunderImpact -= Explosion;
                c.ThunderEnded -= StopWindup;
            }
            if (v)
            {
                v.Started -= BeginV;
                v.Finished -= StopV;
                v.Vanished -= StartRapid;
                v.FinalSlash -= FinishRapid;
            }
            if (vfx) vfx.RapidCut -= Rapid;
            StopWindup();
            foreach (var source in voices) if (source) source.Stop();
        }

        void Play(AudioClip sound,float volume,float pitch=1)
        {
            if (!sound || !isActiveAndEnabled) return;
            var s = voices[cursor];
            cursor = (cursor+1)%voices.Length;
            s.clip = sound;
            s.volume = volume;
            s.pitch = pitch;
            s.Play();
        }

        internal static AudioClip CutClip(int index) => Clip(index % 2 == 0 ? "Corte1" : "Corte2");
        internal void DragonCut(int index, bool finisher)
        {
            if (finisher)
            {
                Play(impact,impactVolume,.91f);
                Play(first,cutVolume*.72f,.74f);
                return;
            }
            Play(index%2 == 0 ? first : second,Mathf.Min(1,cutVolume*1.16f),index == 1 ? 1.04f : .91f);
        }

        void Basic(int blow) => Play(blow == 2 ? second : first,cutVolume);
        void Throw(Vector3 position,Vector3 direction) => Basic(1);

        void Windup(float seconds)
        {
            if (!rush || seconds <= 0) return;
            windup.clip = rush;
            windup.pitch = Mathf.Clamp(rush.length/seconds,.75f,2f);
            windup.volume = cutVolume*.82f;
            windup.Play();
        }
        void StopWindup() { if (windup) windup.Stop(); }
        void ZWindup()
        {
            var s = z.Settings;
            if (s) Windup((s.ImpactTime-s.GrabTime)/Mathf.Max(.1f,s.FinalPlaybackSpeed));
        }
        void ZImpact(Vector3 point,int count)
        {
            StopWindup();
            Play(impact,impactVolume);
        }

        void ResetFlash() => flashIndex = 0;
        void BeginThunder(Vector3 center) => ResetFlash();
        void Flash(int blow,Vector3 center,Vector3 direction,int count)
            => Play(flashIndex++%2 == 0 ? first : second,cutVolume*.88f,1.14f);
        void Dive(Vector3 start,Vector3 end)
        {
            var s = c.Sequence ? c.Sequence.Settings : null;
            Windup(s && c.Sequence.Finishing
                ? (s.FinalImpact-s.FinalStart)/Mathf.Max(.1f,s.FinalSpeed*s.FinalWindupPace) : .25f);
        }
        void Slam(Vector3 point,int count)
        {
            StopWindup();
            Play(impact,impactVolume*.85f,1.12f);
        }
        void Pulse(int number,int count) => Play(echo,impactVolume*.63f,number == 1 ? 1.17f : 1.06f);
        void Explosion(Vector3 point,int count) => Play(burst,impactVolume,.94f);

        void Summon()
        {
            activation.volume = specialVolume;
            activation.Play();
        }

        void ChargeX()
        {
            // Ambos clips comparten el reloj de audio. Cancelar X también cancela el inicio programado.
            activation.Stop();
            sustain.Stop();
            double start = AudioSettings.dspTime + .025;
            activation.volume = specialVolume;
            sustain.volume = sustainVolume;
            activation.PlayScheduled(start);
            sustain.PlayScheduled(start + activation.clip.length);
        }

        void EndX(bool consumed)
        {
            activation.Stop();
            sustain.Stop();
            Play(specialEnd,specialVolume);
        }

        void BeginV()
        {
            chargeV.volume = specialVolume;
            chargeV.Play();
        }
        void StopV() { if (chargeV) chargeV.Stop(); }
        void StartRapid() { StopV(); rapidIndex = 0; nextRapid = 0; }
        void Rapid()
        {
            // Several visual arcs can be emitted in the same frame. Keep the attack transients distinct.
            if (Time.time < nextRapid) return;
            nextRapid = Time.time+.052f;
            bool odd = rapidIndex++%2 == 0;
            Play(odd ? first : second,cutVolume*.55f,odd ? 1.48f : 1.68f);
        }
        void FinishRapid()
        {
            Play(first,Mathf.Min(1,cutVolume*1.65f),.69f);
            Play(specialEnd,specialVolume);
        }
    }
}
