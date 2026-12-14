using UnityEngine;
using LegendsAscend.Demo;
using LegendsAscend.Vfx.ReferenceEfectos;

namespace LegendsAscend.Enemies.Beasts
{
    public sealed class BeastAttackFx : MonoBehaviour
    {
        ForestCreatureCombo combo;
        GlacialGuardian guardian;
        DemoBeasts.Kind kind;
        AudioSource strike, voice;
        AudioClip cut, finish, roar, thunder;
        float nextVoice;
        Transform jaw;
        static float nextLaugh;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLaugh()=>nextLaugh=0;
        AudioSource Channel()
        {
            var a=gameObject.AddComponent<AudioSource>();
            a.playOnAwake=false;a.spatialBlend=1;a.dopplerLevel=0;
            a.minDistance=5;a.maxDistance=40;a.rolloffMode=AudioRolloffMode.Linear;
            return a;
        }
        public void Bind(DemoBeasts.Kind type)
        {
            kind=type;
            combo=GetComponent<ForestCreatureCombo>();
            if(!combo)return;
            voice=Channel();
            if(type==DemoBeasts.Kind.Common)
            {
                roar=Resources.Load<AudioClip>("Bestias/laugh-evil-1_0");
                combo.Swing+=Laugh;
                return;
            }
            strike=Channel();
            var visual=transform.Find("Bestia (visual)");
            if(visual && kind==DemoBeasts.Kind.Dragon)
                jaw=System.Array.Find(visual.GetComponentsInChildren<Transform>(true),t=>t.name=="Head");
            guardian=GetComponent<GlacialGuardian>();
            roar=Resources.Load<AudioClip>("Bestias/monster_roar");
            cut=Resources.Load<AudioClip>(guardian?"AudioEspada/Corte1":type==DemoBeasts.Kind.Dragon?"AudioMagia/Impulso":"AudioEspada/Corte2");
            finish=Resources.Load<AudioClip>("AudioEspada/Estallido");
            thunder=Resources.Load<AudioClip>("AudioMagia/Descarga");
            combo.Cut+=Cut;
            if(guardian)guardian.Roar+=Roar;
            var yeti=GetComponent<YetiFrostSpecial>();
            if(yeti)yeti.IceReleased+=Ice;
        }
        void Laugh(int i)
        {
            if(i!=0 || Time.time<nextLaugh || !roar)return;
            nextLaugh=Time.time+8;
            voice.pitch=Random.Range(.88f,1.07f);
            voice.PlayOneShot(roar,.49f);
        }
        void Ice()
        {
            strike.pitch=.86f;
            if(thunder)strike.PlayOneShot(thunder,.77f);
        }
        void Roar(bool lightning)
        {
            if(lightning){Ice();return;}
            voice.pitch=1.14f;
            if(roar)voice.PlayOneShot(roar,.92f);
        }
        void Cut(int i)
        {
            strike.pitch=(guardian ? .7f : kind==DemoBeasts.Kind.Wolf ? 1.16f : .89f)+i*.035f;
            if(cut)strike.PlayOneShot(cut,guardian ? .9f : .56f);
            if(i==2 && finish)strike.PlayOneShot(finish,.63f);
            if(kind!=DemoBeasts.Kind.Dragon)return;
            if(roar && Time.time>=nextVoice){voice.pitch=1.48f;voice.PlayOneShot(roar,.48f);nextVoice=Time.time+6;}
            Vector3 dir=transform.forward;
            Vector3 p=jaw?jaw.position+dir*.17f:transform.position+Vector3.up*.74f+dir*1.04f;
            dir=(dir+Vector3.up*.075f).normalized;
            using(RefFx.Tint(new Color(2f,.56f,.08f),new Color(1.25f,.08f,.01f),new Color(2,1.5f,.5f)))
            {
                RefFx.Flash(p,4,7,.22f);
                RefFx.Beam(p,p+dir*2.65f,.28f,.44f,1.6f);
                RefFx.Sparks(p,32,5,14,.42f,dir,.46f,.065f);
                for(int j=0;j<6;j++)
                {
                    var q=p+dir*j*.45f;
                    float r=(.42f+j*.14f)*(i==2?1.32f:1);
                    RefFx.Glow(q,r*.5f,r*1.6f,.29f+j*.034f,1.2f);
                    RefFx.Smoke(q,5,r,.52f,dir*3+Vector3.up*1.45f,r);
                }
            }
        }
        void OnDestroy()
        {
            if(combo){combo.Cut-=Cut;combo.Swing-=Laugh;}
            if(guardian)guardian.Roar-=Roar;
            var yeti=GetComponent<YetiFrostSpecial>();
            if(yeti)yeti.IceReleased-=Ice;
        }
    }
}
