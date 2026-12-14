using UnityEngine;
using LegendsAscend.Enemies;
using LegendsAscend.Testing;
using LegendsAscend.Combat;
using LegendsAscend.Presentation.SwordCombo;
using LegendsAscend.Vfx.ReferenceEfectos;

namespace LegendsAscend.Story
{
    // La IA y la autoridad de contacto siguen en la criatura. El elfo solo presenta sus eventos.
    public sealed class FrostElf : MonoBehaviour
    {
        ForestCreatureBrain brain;
        ForestCreatureCombo combo;
        Animation anim;
        TrailRenderer trail;
        Transform model;
        Vector3 last;
        float attackUntil, fade;
        ParticleSystem chips;
        AudioSource cuts;
        AudioClip first,second;
        static Mesh blade;
        static Material ice;
        static readonly string[] names={"Idle","FastRun","SwordA1","SwordA2","SwordA3","HitA","HitB","Launch","Recover"};
        public void Setup(ForestCreatureBrain source,ProtagonistaTestLocomotion player)
        {
            brain=source;combo=source.Combo;
            gameObject.AddComponent<Enemies.Beasts.BeastAttackFx>().Bind(Demo.DemoBeasts.Kind.Common);
            var stats=Instantiate(brain.Settings);
            ownedStats=stats;
            brain.Settings=stats;
            stats.Throws=false;stats.PreferThrower=false;
            stats.MatchTargetSpeed=true;stats.FollowSpeedFactor=1;
            stats.Speed=stats.MaxFollowSpeed=player.runSpeed;
            stats.Detection=46;stats.AlertOnHit=true;stats.ReactionTime=.12f;
            stats.AttackDistance=1.82f;stats.FollowDistance=1.25f;
            stats.BetweenCombos=1.05f;stats.RetreatChance=.08f;stats.Repath=.12f;
            stats.TokenGap=.32f;stats.PunishWindow=.36f;
            brain.MeleeHeightTolerance=.85f;
            combo.Settings=Instantiate(combo.Settings);
            ownedChain=combo.Settings;
            combo.Settings.AttackPrefix="Elf.Frost";
            combo.Settings.LaunchOnLast=true;
            combo.Settings.MaxAttackersPerTarget=2;
            combo.Settings.Range=2.18f;combo.Settings.Cooldown=.8f;
            combo.Settings.PlaybackSpeed*=1.12f;
            for(int i=0;i<combo.Settings.Damage.Length;i++)combo.Settings.Damage[i]*=1.12f;
            foreach(var r in source.GetComponentsInChildren<Renderer>(true))
                if(r is SkinnedMeshRenderer || r is MeshRenderer)r.forceRenderingOff=true;
            model=Instantiate(Resources.Load<GameObject>("Rescue/FrostElf"),transform,false).transform;
            model.localPosition=Vector3.zero;model.localRotation=Quaternion.identity;
            var old=model.GetComponent<Animator>();if(old)old.enabled=false;
            anim=model.gameObject.AddComponent<Animation>();
            foreach(string id in names)anim.AddClip(Resources.Load<AnimationClip>("Rescue/Elf"+id),id);
            anim.Play("Idle");
            var hand=System.Array.Find(model.GetComponentsInChildren<Transform>(),b=>b.name=="Right_Hand");
            var weapon=new GameObject("Escarcha",typeof(MeshFilter),typeof(MeshRenderer));
            weapon.transform.SetParent(hand,false);
            weapon.transform.localRotation=Quaternion.Inverse(hand.rotation)*transform.rotation*Quaternion.Euler(-18,0,6);
            if(!blade){
                blade=new Mesh{name="Filo de hielo"};
                blade.vertices=new[]{new Vector3(0,0,-.14f),new Vector3(-.09f,0,.07f),new Vector3(0,.036f,.1f),new Vector3(.09f,0,.07f),new Vector3(0,-.036f,.1f),new Vector3(-.04f,0,.61f),new Vector3(0,.018f,.64f),new Vector3(.04f,0,.61f),new Vector3(0,-.018f,.64f),new Vector3(0,0,.86f)};
                var ids=new System.Collections.Generic.List<int>();
                for(int i=1;i<=4;i++){int j=i%4+1;ids.AddRange(new[]{0,i,j,i,i+4,j,j,i+4,j+4,i+4,9,j+4});}
                blade.triangles=ids.ToArray();blade.RecalculateNormals();
            }
            if(!ice){
                ice=new Material(Resources.Load<Material>("Rescue/FrostElf"));ice.mainTexture=null;
                ice.color=new Color(.13f,.71f,1);ice.SetFloat("_Cull",0);ice.EnableKeyword("_EMISSION");
                ice.SetColor("_EmissionColor",new Color(.12f,.52f,1.4f));
            }
            weapon.GetComponent<MeshFilter>().sharedMesh=blade;
            weapon.GetComponent<MeshRenderer>().sharedMaterial=ice;
            var tip=new GameObject("Punta").transform;tip.SetParent(weapon.transform,false);tip.localPosition=Vector3.forward*.78f;
            trail=tip.gameObject.AddComponent<TrailRenderer>();trail.time=.135f;trail.startWidth=.114f;trail.endWidth=0;trail.sharedMaterial=ice;trail.emitting=false;
            combo.Claws=new[]{tip,weapon.transform};
            chips=new GameObject("Cristales").AddComponent<ParticleSystem>();chips.transform.SetParent(transform,false);
            chips.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=chips.main;main.loop=false;main.startSize=.044f;main.maxParticles=26;main.startLifetime=.32f;main.startSpeed=3;main.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=chips.emission;emission.enabled=false;chips.GetComponent<ParticleSystemRenderer>().sharedMaterial=ice;
            cuts=model.gameObject.AddComponent<AudioSource>();
            cuts.playOnAwake=false;cuts.spatialBlend=1;cuts.dopplerLevel=0;
            cuts.rolloffMode=AudioRolloffMode.Linear;cuts.minDistance=3;cuts.maxDistance=22;
            first=SwordAttackAudio.CutClip(0);second=SwordAttackAudio.CutClip(1);
            brain.Health.Damaged+=Hit;
            combo.Cut+=Cut;combo.Swing+=Swing;combo.Struck+=Strike;last=transform.position;
        }
        float staggerUntil;
        string reaction;
        bool alternate;
        void Hit(DamageReport report){
            if(!brain.Health.IsAlive)return;
            staggerUntil=Time.time+.32f;
            alternate=!alternate;
            React(alternate?"HitA":"HitB",.42f,true);
        }
        void React(string state,float duration,bool restart=false){
            attackUntil=0;trail.emitting=false;
            if(!restart && reaction==state)return;
            reaction=state;
            var clip=anim[state];clip.time=0;clip.speed=clip.length/duration;
            anim.CrossFade(state,.045f);
        }
        void Swing(int index){
            if(Time.time<staggerUntil || (brain.Reaction && brain.Reaction.Locked))return;
            string key=names[2+index];var s=anim[key];
            float seconds=combo.Settings.ChainAt[index]/Mathf.Max(.1f,combo.Settings.PlaybackSpeed);
            s.speed=s.length/Mathf.Max(.1f,seconds);s.time=0;
            anim.CrossFade(key,.06f);attackUntil=Time.time+seconds;
        }
        void Cut(int index)
        {
            var clip=index%2==0?first:second;
            if(clip)cuts.PlayOneShot(clip,.78f);
            Vector3 fwd=transform.forward;
            var plane=transform.rotation*Quaternion.Euler(0,0,index==0?-30:index==1?35:-80);
            using(RefFx.Tint(new Color(.2f,1.35f,2f),new Color(.02f,.2f,1.2f)))
                RefFx.Slash(transform.position+Vector3.up*.96f+fwd*.15f,plane,.32f,index==2?1.8f:1.48f,.21f,fwd*.28f,1.15f);
        }
        void Strike(int index,Vector3 at){chips.transform.position=at;chips.Emit(19);}
        void LateUpdate(){
            if(!brain||!model)return;
            if(!brain.Health.IsAlive){
                trail.emitting=false;fade=Mathf.MoveTowards(fade,1,Time.deltaTime*2.6f);
                model.localRotation=Quaternion.Euler(-86*Mathf.SmoothStep(0,1,fade),0,0);return;
            }
            var body=brain.Reaction;
            if(body && body.Locked || Time.time<staggerUntil){
                last=transform.position;
                if(body && body.State==CombatReaction.Phase.Recover)React("Recover",.65f);
                else if(body && (body.IsLaunched||body.IsJuggled||body.IsSliding))React("Launch",.42f);
                else if(reaction==null)React("HitA",.42f);
                return;
            }
            reaction=null;
            bool swinging=combo.IsAttacking&&Time.time<attackUntil;
            trail.emitting=swinging;
            float v=(transform.position-last).magnitude/Mathf.Max(Time.deltaTime,.001f);last=transform.position;
            if(!swinging){
                string state=v>.28f?"FastRun":"Idle";
                if(!anim.IsPlaying(state))anim.CrossFade(state,.13f);
                anim["FastRun"].speed=Mathf.Clamp(v/6,.64f,1.6f);
            }
        }
        UnityEngine.Object ownedStats,ownedChain;
        void OnDestroy(){
            if(brain && brain.Health)brain.Health.Damaged-=Hit;
            if(combo){combo.Cut-=Cut;combo.Swing-=Swing;combo.Struck-=Strike;}
            if(ownedStats)Destroy(ownedStats);
            if(ownedChain)Destroy(ownedChain);
        }
    }
}
