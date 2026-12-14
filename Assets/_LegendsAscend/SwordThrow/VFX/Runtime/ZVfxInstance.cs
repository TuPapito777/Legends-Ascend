using UnityEngine;
namespace LegendsAscend.SwordThrow.Vfx
{
    public sealed class ZVfxInstance : MonoBehaviour
    {
        public ParticleSystem Particles;
        public TrailRenderer Trail;
        public Renderer Quad;
        public bool Wave, Billboard, Continuous;
        public int BurstCount=20;
        public bool Busy { get; private set; }
        public Transform Follow;
        public Vector3 FollowOffset;
        float age, life, strength, baseRate; MaterialPropertyBlock block; Camera view;
        ParticleSystemRenderer particleRenderer;
        ParticleSystem.MinMaxCurve baseSpeed, baseLifetime;
        ParticleSystemShapeType baseShape;
        float baseRadius;
        float baseWidth;
        static readonly int Energy=Shader.PropertyToID("_Energy"), Core=Shader.PropertyToID("_Core"), Dark=Shader.PropertyToID("_Dark"), Intensity=Shader.PropertyToID("_Intensity"), Progress=Shader.PropertyToID("_Progress");
        public void Initialize()
        {
            block=new MaterialPropertyBlock(); view=Camera.main;
            if(Trail) { baseWidth=Trail.widthMultiplier; Trail.minVertexDistance=.015f; Trail.numCornerVertices=4; Trail.numCapVertices=4;
                Trail.widthCurve=AnimationCurve.EaseInOut(0,1,1,0);
                var gradient=new Gradient(); gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(.7f,0),new GradientAlphaKey(.35f,.6f),new GradientAlphaKey(0,1)}); Trail.colorGradient=gradient; }
            if(Particles) { baseRate=Particles.emission.rateOverTimeMultiplier; baseSpeed=Particles.main.startSpeed; baseLifetime=Particles.main.startLifetime; baseShape=Particles.shape.shapeType; baseRadius=Particles.shape.radius; particleRenderer=Particles.GetComponent<ParticleSystemRenderer>(); }
        }
        public void Begin(Vector3 point,Quaternion rotation,float duration,float scale,Color energy,Color core,Color dark,float intensity,float quantity)
        {
            age=0; life=Mathf.Max(.02f,duration); strength=intensity; Follow=null; FollowOffset=Vector3.zero;
            transform.SetPositionAndRotation(point,rotation); transform.localScale=Vector3.one*Mathf.Max(.001f,scale);
            block.Clear(); block.SetColor(Energy,energy); block.SetColor(Core,core); block.SetColor(Dark,dark); block.SetFloat(Intensity,intensity); block.SetFloat(Progress,0);
            if(Quad)Quad.SetPropertyBlock(block);
            if(Trail) { Trail.widthMultiplier=baseWidth*scale; Trail.SetPropertyBlock(block); Trail.emitting=false; Trail.Clear(); }
            Busy=true; gameObject.SetActive(true);
            if(Particles)
            {
                Particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=Particles.main; main.startColor=Color.white; main.startSpeed=baseSpeed; main.startLifetime=baseLifetime; main.loop=Continuous;
                if(particleRenderer)particleRenderer.SetPropertyBlock(block);
                var shape=Particles.shape; shape.enabled=true; shape.shapeType=baseShape; shape.radius=baseRadius;
                var emission=Particles.emission; emission.rateOverTimeMultiplier=baseRate*Mathf.Max(0,quantity);
                if(Continuous)Particles.Play(true); else Particles.Emit(Mathf.RoundToInt(BurstCount*Mathf.Max(0,quantity)));
            }
            if(Trail)Trail.emitting=true;
        }
        public void SetStrength(float intensity) { strength=intensity; block.SetFloat(Intensity,intensity); if(Trail)Trail.SetPropertyBlock(block); }
        public void SetShape(SkinnedMeshRenderer skin,Mesh baked=null)
        {
            if(!Particles)return; var shape=Particles.shape; shape.enabled=true;
            if(baked) { shape.shapeType=ParticleSystemShapeType.Mesh; shape.mesh=baked; }
            else { shape.shapeType=ParticleSystemShapeType.SkinnedMeshRenderer; shape.skinnedMeshRenderer=skin; }
        }
        public void EmitShape(SkinnedMeshRenderer skin,Mesh baked,int count)
        {
            if(!Particles || !skin)return;
            Particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation); transform.localScale=skin.transform.lossyScale;
            SetShape(skin,baked); Particles.Emit(count);
        }
        public void Tail(float seconds)
        { Follow=null; if(Trail)Trail.emitting=false; if(Particles)Particles.Stop(true,ParticleSystemStopBehavior.StopEmitting); life=age+Mathf.Max(.02f,seconds); }
        public void Tick(float dt)
        {
            age+=dt; if(age>=life) { Return(); return; }
            if(Follow)transform.position=Follow.TransformPoint(FollowOffset);
            if(Billboard && view)transform.rotation=view.transform.rotation;
            if(Quad) { block.SetFloat(Progress,age/life); block.SetFloat(Intensity,strength*(1-age/life)); Quad.SetPropertyBlock(block); }
        }
        public void Return()
        {
            Follow=null; Busy=false;
            if(Trail) { Trail.emitting=false; Trail.Clear(); }
            if(Particles) { Particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear); var s=Particles.shape; s.enabled=false; s.skinnedMeshRenderer=null; s.mesh=null; }
            gameObject.SetActive(false);
        }
    }
}

