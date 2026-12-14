using UnityEngine;
using LegendsAscend.Vfx.Extra;
using LegendsAscend.Vfx.Screen;
namespace LegendsAscend.Vfx.Cine
{
    [DisallowMultipleComponent]
    public sealed class CinematicHitVfx : MonoBehaviour
    {
        public CineLookProfile Profile;
        public VfxQualityProfile Quality;
        public Material EnergyMaterial,SmokeMaterial,RockMaterial,CrackMaterial;
        public Camera ViewCamera;
        public CameraFxController CameraFx;
        public ScreenFxOverlay Screen;
        public ImpactFrameService ImpactFrames;
        sealed class Slot { public MeshRenderer crack,glint; public LineRenderer slash; public ParticleSystem sparks,rocks,smoke; public float born,life; public bool active,heavy; }
        Slot[] slots; Mesh quad,rock; MaterialPropertyBlock block; int cursor;
        static readonly int Tint=Shader.PropertyToID("_Tint"), Age=Shader.PropertyToID("_Age"), Mode=Shader.PropertyToID("_Mode");
        void Awake()
        {
            block=new MaterialPropertyBlock(); quad=CineGeometry.Quad(); rock=CineGeometry.Rock();
            slots=new Slot[Mathf.Clamp(Profile?Profile.HitSlots:6,2,16)];
            for(int i=0;i<slots.Length;i++)
            {
                var s=new Slot(); slots[i]=s;
                s.crack=CineGeometry.Surface("Cooling ground cracks",transform,quad,CrackMaterial);
                s.glint=CineGeometry.Surface("Four point glint",transform,quad,EnergyMaterial);
                s.sparks=CineGeometry.Emitter("Cine sparks",transform,EnergyMaterial,null,32);
                s.rocks=CineGeometry.Emitter("Dark debris",transform,RockMaterial,rock,12);
                var main=s.rocks.main; main.gravityModifier=1;
                s.smoke=CineGeometry.Emitter("Opening smoke",transform,SmokeMaterial,null,12);
                var go=new GameObject("Thin cinematic cut",typeof(LineRenderer)); go.transform.SetParent(transform,false);
                s.slash=go.GetComponent<LineRenderer>(); s.slash.sharedMaterial=EnergyMaterial; s.slash.positionCount=2;
                s.slash.useWorldSpace=true; s.slash.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                Hide(s);
            }
        }
        bool Allowed => isActiveAndEnabled && Profile && slots!=null;
        Slot Acquire(float life)
        {
            var s=slots[cursor]; cursor=(cursor+1)%slots.Length; Hide(s); s.active=true; s.born=Time.time; s.life=life; return s;
        }
        public void PlayThinSlash(Vector3 start,Vector3 end,Color color)
        {
            if(!Allowed || (Quality && !Quality.Combat))return;
            var s=Acquire(.1f); s.slash.enabled=true; s.slash.SetPosition(0,start); s.slash.SetPosition(1,end);
                s.slash.widthMultiplier=1; s.slash.startWidth=.012f; s.slash.endWidth=.003f; s.slash.startColor=color; s.slash.endColor=color;
        }
        public void PlayLightHit(Vector3 position,Vector3 normal,float scale,Color color)
        { if(Quality && !Quality.Combat)return; Play(position,normal,Mathf.Clamp(scale,.15f,3),color,false,false); }
        public void PlayHeavyHit(Vector3 position,Vector3 normal,float scale,Color color)
        { Play(position,normal,Mathf.Clamp(scale,.15f,3),color,true,true); }
        public void PlayLanding(Vector3 position,Vector3 normal)
        { if(Quality && !Quality.Locomotion)return; Play(position,normal,.45f,Profile?Profile.Energy:Color.white,true,false); }
        void Play(Vector3 position,Vector3 normal,float scale,Color color,bool heavy,bool screen)
        {
            if(!Allowed || (screen && Quality && !Quality.Abilities))return;
            if(normal.sqrMagnitude<.001f)normal=Vector3.up; normal.Normalize();
            var s=Acquire(heavy?1.5f:.45f); s.heavy=heavy;
            s.glint.transform.position=position+normal*.04f; s.glint.transform.localScale=Vector3.one*scale*1.4f; s.glint.enabled=true;
            block.Clear(); block.SetColor(Tint,Color.Lerp(color,new Color(3,2.1f,4,1),.7f)); block.SetFloat(Mode,1); s.glint.SetPropertyBlock(block);
            Vector3 groundPoint = position;
            if(heavy && Physics.Raycast(position+normal*.4f,-normal,out var ground,1.5f,~0,QueryTriggerInteraction.Ignore))
            {
                groundPoint = ground.point + ground.normal*.03f;
                s.crack.enabled=true; s.crack.transform.SetPositionAndRotation(ground.point+ground.normal*.018f,Quaternion.LookRotation(ground.normal));
                s.crack.transform.localScale=Vector3.one*scale*4;
                block.Clear(); block.SetColor(Tint,color); block.SetFloat(Age,0); s.crack.SetPropertyBlock(block);
            }
            float q=Quality?Mathf.Clamp01(Quality.Particles):1;
            Emit(s.sparks,position,normal,color,Mathf.RoundToInt((heavy?24:9)*q),scale,false,false);
            if(heavy) { Emit(s.rocks,groundPoint,normal,new Color(.045f,.025f,.065f,1),Mathf.RoundToInt(9*q),scale,true,false);
                Emit(s.smoke,groundPoint,normal,new Color(.055f,.045f,.075f,.15f),Mathf.RoundToInt(8*q),scale,false,true); }
            if(screen && (!Quality || Quality.ImpactFrames)) { if(Screen)Screen.PlayColorWash(color,.16f,.095f);
                if(ImpactFrames)ImpactFrames.Play(position,.035f,.25f); if(CameraFx)CameraFx.Impact(normal); }
        }
        static void Emit(ParticleSystem ps,Vector3 origin,Vector3 normal,Color color,int count,float scale,bool debris,bool smoke)
        {
            for(int i=0;i<count;i++)
            {
                Vector3 radial=Vector3.ProjectOnPlane(Random.onUnitSphere,normal).normalized;
                var e=new ParticleSystem.EmitParams { position=origin+radial*(smoke?.5f:0)*scale,
                    velocity=(radial*(smoke?1.8f:3)+normal*(smoke?.15f:Random.Range(1,4)))*scale,
                    startColor=color,startSize=(smoke?1.3f:debris?.15f:.045f)*scale,
                    startLifetime=smoke?1.1f:debris?1.05f:.32f,rotation3D=Random.insideUnitSphere*180 };
                ps.Emit(e,1);
            }
        }
        void LateUpdate()
        {
            if(slots==null)return;
            for(int i=0;i<slots.Length;i++) { var s=slots[i]; if(!s.active)continue;
                float age=Time.time-s.born; if(age>=s.life) { Hide(s); continue; }
                s.glint.enabled=age<.09f; if(ViewCamera)s.glint.transform.rotation=ViewCamera.transform.rotation;
                if(s.crack.enabled) { s.crack.GetPropertyBlock(block); block.SetFloat(Age,age/1.5f); s.crack.SetPropertyBlock(block); }
                if(s.slash.enabled)s.slash.widthMultiplier=Mathf.Max(0,1-age/.1f);
            }
        }
        static void Hide(Slot s) { s.active=false; s.crack.enabled=s.glint.enabled=s.slash.enabled=false;
            s.sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear); s.rocks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear); s.smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear); }
        public void Clear() { if(slots!=null)for(int i=0;i<slots.Length;i++)Hide(slots[i]); }
        void OnDisable() { Clear(); }
        void OnDestroy() { if(quad)Destroy(quad); if(rock)Destroy(rock); }
    }
}
