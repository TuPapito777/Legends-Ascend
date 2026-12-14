using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.UI;
using LegendsAscend.Enemies;

namespace LegendsAscend.Story
{
    // Escena local, sin registrar enemigos, bajas, objetivos ni recompensas.
    [DefaultExecutionOrder(25000)]
    public sealed class IceAmbush : MonoBehaviour
    {
        sealed class Performer
        {
            readonly Transform root;
            readonly Transform spine, neck;
            readonly AnimationMixerPlayable mixer;
            readonly AnimationClipPlayable[] motions;
            readonly float[] lengths;
            readonly float[] weights;
            readonly Vector3 home;
            int current = -1;
            float local;

            internal Performer(GameObject model, Transform stage, Vector3 start, float scale,
                PlayableGraph graph, params AnimationClip[] clips)
            {
                home = start;
                root = new GameObject("Intérprete").transform;
                root.SetParent(stage,false);
                root.position = home;
                var visual = Instantiate(model, root, false);
                visual.transform.localScale *= scale;
                visual.SetActive(true);
                var animator = visual.GetComponentInChildren<Animator>(true);
                foreach(var bone in animator.GetComponentsInChildren<Transform>(true))
                {
                    if(bone.name=="Spine")spine=bone;
                    if(bone.name=="Neck")neck=bone;
                }
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.runtimeAnimatorController = null;
                mixer = AnimationMixerPlayable.Create(graph,clips.Length);
                AnimationPlayableOutput.Create(graph,model.name,animator).SetSourcePlayable(mixer);
                motions = new AnimationClipPlayable[clips.Length];
                lengths = new float[clips.Length];
                weights = new float[clips.Length];
                for (int i=0;i<clips.Length;i++)
                {
                    lengths[i]=clips[i].length;
                    motions[i]=AnimationClipPlayable.Create(graph,clips[i]);
                    motions[i].SetSpeed(0);
                    graph.Connect(motions[i],0,mixer,i);
                }
            }

            // Inclinarse hacia Ren desde la columna, manteniendo el apoyo de los pies.
            internal void Lean(float amount)
            {
                if(spine)spine.rotation=Quaternion.AngleAxis(36*amount,root.right)*spine.rotation;
                if(neck)neck.rotation=Quaternion.AngleAxis(14*amount,root.right)*neck.rotation;
            }

            internal void Pose(int pose,float dt,float rate,Vector3 offset,Vector3 target)
            {
                root.position=home+offset;
                Vector3 dir=Vector3.ProjectOnPlane(target-root.position,Vector3.up);
                if(dir.sqrMagnitude>.0001f)
                    root.rotation=Quaternion.Slerp(root.rotation,Quaternion.LookRotation(dir),current<0?1:1-Mathf.Exp(-dt*14));
                if(current!=pose)
                {
                    if(current<0) weights[pose]=1;
                    current=pose; local=0;
                }
                local+=dt*rate;
                motions[pose].SetTime(pose==0?Mathf.Repeat(local,lengths[pose]):Mathf.Min(local,lengths[pose]));
                for(int i=0;i<weights.Length;i++)
                {
                    weights[i]=Mathf.Lerp(weights[i],i==pose?1:0,1-Mathf.Exp(-dt*18));
                    mixer.SetInputWeight(i,weights[i]);
                }
            }
        }

        Camera eye;
        Vector3 origin, savedPosition;
        Quaternion savedRotation;
        float savedFov,clock;
        RenderTexture view,previous;
        Material lens;
        PlayableGraph graph;
        Performer brute, second, guard, flank, friend;
        AudioSource rescue, cry, rumble;
        Light glint;
        readonly List<Behaviour> suspended=new List<Behaviour>();
        readonly List<Renderer> hidden=new List<Renderer>();
        bool captured;
        public int AnimatedFrames { get; private set; }
        public bool VoicesStarted { get; private set; }

        static AnimationClip Find(Animator model,string name)
        {
            foreach(var clip in model.runtimeAnimatorController.animationClips)
                if(clip && clip.name==name)return clip;
            return null;
        }

        AudioSource Sound(string id,float pan,float volume,float cutoff)
        {
            var node=new GameObject(id);
            node.transform.SetParent(transform,false);
            var source=node.AddComponent<AudioSource>();
            source.playOnAwake=false;
            source.clip=Resources.Load<AudioClip>("Story/Combate/Portal"+id);
            source.spatialBlend=0;
            source.panStereo=pan;
            source.priority=50;
            source.volume=volume * StoryVoice.Volume;
            node.AddComponent<AudioLowPassFilter>().cutoffFrequency=cutoff;
            return source;
        }

        void Suspend(Behaviour b)
        {
            if(b && b.enabled){suspended.Add(b);b.enabled=false;}
        }

        public IEnumerator Play(Transform hero,StoryControls controls,HistoriaAssets assets,Vector3 at)
        {
            eye=Camera.main;
            var beast=Resources.Load<GameObject>("Demo/Demo_Yeti_V2");
            var shader=Resources.Load<Shader>("Story/PortalAturdimiento");
            if(!eye || !beast || !shader || !assets.Cast.TryGet("Kota",out var soldier)) yield break;
            origin=at;
            savedPosition=eye.transform.position; savedRotation=eye.transform.rotation;
            savedFov=eye.fieldOfView;previous=eye.targetTexture;
            captured=true;
            controls.Apply(StoryKeys.None);
            foreach(var b in hero.GetComponentsInChildren<MonoBehaviour>(true))
                if(b!=controls && !(b is Personajes.PersonajeJugable) && !(b is Combat.Health) &&
                    b.GetType().Namespace!="LegendsAscend.Progression" && b.GetType().Namespace!="LegendsAscend.Save") Suspend(b);
            foreach(var b in FindObjectsByType<UI.RuedaMapas>()) Suspend(b);
            foreach(var b in FindObjectsByType<Demo.DemoPauseMenu>()) Suspend(b);
            foreach(var r in hero.GetComponentsInChildren<Renderer>(true))
                if(!r.forceRenderingOff){hidden.Add(r);r.forceRenderingOff=true;}
            var h=Mathf.Clamp(Screen.height,360,900);
            view=RenderTexture.GetTemporary(Mathf.RoundToInt(h*eye.aspect),h,24,RenderTextureFormat.Default);
            eye.targetTexture=view;
            var screen=new GameObject("Visión de Ren",typeof(RectTransform),typeof(Canvas));
            screen.transform.SetParent(transform,false);
            var canvas=screen.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32760;
            var surface=new GameObject("Párpados",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            surface.transform.SetParent(screen.transform,false);
            surface.rectTransform.anchorMin=Vector2.zero;surface.rectTransform.anchorMax=Vector2.one;
            surface.rectTransform.offsetMin=surface.rectTransform.offsetMax=Vector2.zero;
            lens=new Material(shader);surface.material=lens;surface.texture=view;surface.raycastTarget=false;
            var fx=new GameObject("Reflejo de hielo");
            fx.transform.SetParent(transform,false);
            glint=fx.AddComponent<Light>();glint.range=9;glint.color=new Color(.44f,.8f,1);
            glint.transform.position=at+new Vector3(0,2,3.6f);
            glint.intensity=0;
            graph=PlayableGraph.Create("Emboscada del portal");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var monster=beast.GetComponentInChildren<Animator>(true);
            var claws=beast.GetComponent<ForestCreatureCombo>().Settings.Clips;
            var idle=Find(monster,"Yeti_Idle_G");
            var spell=beast.GetComponent<Enemies.Beasts.YetiFrostSpecial>().Clip;
            var man=soldier.Prefab.GetComponentInChildren<Animator>(true);
            var clips=new[]{Find(man,"Protagonista_BlockIdle"),Find(man,"Protagonista_FistZPunch"),
                Find(man,"Protagonista_BlockReact"),Find(man,"Protagonista_CritBackFall_G"),Find(man,"Fast Run V2")};
            float size=soldier.Scale>0?soldier.Scale:1;
            brute=new Performer(monster.gameObject,transform,at+new Vector3(-.7f,0,6.2f),beast.transform.localScale.y,graph,idle,claws[0],claws[1],spell);
            second=new Performer(monster.gameObject,transform,at+new Vector3(2.7f,0,8.2f),beast.transform.localScale.y,graph,idle,claws[1],claws[2]);
            guard=new Performer(soldier.Prefab,transform,at+new Vector3(-1.22f,0,4.67f),size,graph,clips);
            flank=new Performer(soldier.Prefab,transform,at+new Vector3(2.28f,0,6.55f),size,graph,clips);
            friend=new Performer(soldier.Prefab,transform,at+new Vector3(-3,0,5),size,graph,clips);
            graph.Play();
            rumble=Sound("Aturdimiento",0,.76f,11500);
            rescue=Sound("Refugio",.38f,.85f,3400);
            cry=Sound("Despierta",-.22f,.96f,7100);
            // Preparar un fotograma negro antes de arrancar el reloj del mezclador.
            Animate(0,0);
            graph.Evaluate(0);
            yield return null;
            double begin=AudioSettings.dspTime+.10;
            rumble.PlayScheduled(begin);
            rescue.PlayScheduled(begin+1.16);
            cry.PlayScheduled(begin+4.92);
            float fallback=-.10f;
            while(clock<10.7f)
            {
                fallback+=Time.unscaledDeltaTime;
                float old=clock;
                // Con audio desactivado o dispositivo suspendido el reloj DSP puede quedar fijo.
                float audioTime=(float)(AudioSettings.dspTime-begin);
                clock=Mathf.Max(old,Mathf.Max(audioTime,fallback-.35f));
                if(clock>=4.92f) VoicesStarted=cry.clip && rescue.clip && rumble.clip;
                Animate(clock,clock-old);
                graph.Evaluate(0);
                friend.Lean(Ease(clock,5.22f,5.88f)*(.95f+.05f*Mathf.Sin(clock*6)));
                AnimatedFrames++;
                yield return null;
            }
        }

        static float Ease(float t,float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Pulse(float t,float point,float span) => Mathf.Exp(-Mathf.Abs(t-point)/span);

        void Animate(float t,float dt)
        {
            float near=Ease(t,3.55f,5.4f);
            Vector3 front=origin+new Vector3(-1,0,4),back=origin+new Vector3(2.28f,0,6.55f);
            brute.Pose(t<1.7f?3:t<3.15f?1:t<4.5f?0:t<6?2:t<6.35f?0:3,dt,1.04f,
                Vector3.back*(.68f*Pulse(t,2.43f,.42f)+.65f*Pulse(t,5.17f,.45f)),front);
            second.Pose(t<1.65f?2:t<3?0:t<4.6f?1:t<5.3f?0:2,dt,1,
                Vector3.back*(.6f*Pulse(t,3.72f,.45f)),back);
            guard.Pose(t<1.45f?0:t<2.28f?1:t<3?2:t<3.92f?0:t<5.08f?1:3,dt,1,
                Vector3.forward*(.6f*Pulse(t,1.86f,.31f)+.66f*Pulse(t,4.35f,.31f)-.9f*Ease(t,5.12f,5.66f)),front+Vector3.forward*2);
            flank.Pose(t<1?0:t<1.64f?2:t<2.6f?1:t<3.65f?0:t<4.5f?2:t<5.35f?1:0,dt,1,
                Vector3.forward*(.5f*Pulse(t,2.1f,.35f)+.5f*Pulse(t,4.88f,.4f)),back+Vector3.forward*2);
            friend.Pose(t<2?1:t<3.55f?0:t<5.36f?4:0,dt,1.1f,
                new Vector3(2.35f*near,0,-3.7f*near),t<3.55f?front+Vector3.forward*2:origin);
        }

        void LateUpdate()
        {
            if(!captured || !lens || !eye)return;
            float t=clock, fall=Ease(t,.61f,1.42f), near=Ease(t,4.56f,6.1f);
            float blow=Pulse(t,.69f,.11f)+Pulse(t,1.43f,.14f)*.55f+Pulse(t,6.98f,.21f)*.6f;
            float open=Ease(t,.05f,.48f)*(1-.96f*Pulse(t,1.46f,.34f))*(1-.93f*Pulse(t,3.3f,.34f))*(1-Ease(t,7.27f,9.22f));
            float blur=.49f+.47f*Mathf.Sin(t*2.5f)+blow+.52f*fall+.89f*Ease(t,6.3f,8.62f);
            var pos=origin+new Vector3(-.15f*fall,Mathf.Lerp(1.57f,.34f,fall)+.03f*Mathf.Sin(t*4),-.38f*fall);
            pos+=new Vector3(Mathf.Sin(t*63),Mathf.Sin(t*75),0)*(.062f*blow);
            var look=origin+Vector3.Lerp(new Vector3(.38f*Mathf.Sin(t*2),1.62f,5.4f),new Vector3(-.41f,1.28f,2.65f),near);
            eye.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(look-pos)*Quaternion.Euler(0,0,fall*(11+3*Mathf.Sin(t*1.6f))+blow*7));
            eye.fieldOfView=57+blow*9-4*near;
            float contact=Pulse(t,1.9f,.09f)+Pulse(t,2.43f,.11f)+Pulse(t,3.72f,.08f)+Pulse(t,5.17f,.13f);
            glint.intensity=1.2f+blow*18+contact*10;
            lens.SetVector("_Pulse",new Vector4(blur,open,blow,t));
        }

        void OnDisable()
        {
            if(!captured)return;
            captured=false;
            if(eye){eye.targetTexture=previous;eye.fieldOfView=savedFov;eye.transform.SetPositionAndRotation(savedPosition,savedRotation);}
            if(graph.IsValid())graph.Destroy();
            if(view)RenderTexture.ReleaseTemporary(view);
            if(lens)Destroy(lens);
            foreach(var r in hidden)if(r)r.forceRenderingOff=false;
            foreach(var b in suspended)if(b)b.enabled=true;
        }
    }
}
