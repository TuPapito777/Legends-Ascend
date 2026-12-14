using UnityEngine;
using UnityEngine.Rendering;
namespace LegendsAscend.Vfx.AuraDark
{
    // Visual envelope only. All instances and buffers are created once in Awake.
    [DefaultExecutionOrder(12500), DisallowMultipleComponent]
    public sealed class DarkAuraVfx : MonoBehaviour
    {
        [HideInInspector] public int GenerationVersion;
        public Transform Hip;
        public Mesh AuraCage, SpikeBurst;
        public Material Flame, Energy, ParticleFlame, Silhouette, BoltEdge, BoltCore;
        public SkinnedMeshRenderer[] Sources;
        [Range(0, 1)] public float Quality = 1;
        [Min(.1f)] public float HeightScale = 1;
        public bool Wind = true;
        [Range(0,1)] public float ChargeLevel;
        public Material Orb, OrbViolet;
        [Tooltip("Keeps the dark aura and lightning while suppressing floating energy spheres.")]
        public bool UseOrbs = false;
        Renderer[] orbRenderers;
        Transform[] orbs;
        Mesh orbMesh, flameMesh;
        Camera viewCamera;
        float boltLife;
        Transform envelope, spike;
        Renderer front, rear, burstRenderer;
        SkinnedMeshRenderer[] shells;
        ParticleSystem flames, sparks;
        LineRenderer[] edges, cores;
        Vector3[] vertices;
        MaterialPropertyBlock block;
        float level, target, pulse, boltClock;
        bool requested;
        int intensityId, strengthId;
        uint seed;

        void OnEnable() { if (block == null) block = new MaterialPropertyBlock(); }

        void Awake()
        {
            intensityId = Shader.PropertyToID("_Intensity"); strengthId = Shader.PropertyToID("_Strength");
            seed = 74013; block = new MaterialPropertyBlock(); vertices = new Vector3[11];
            envelope = new GameObject("Dark aura envelope").transform; envelope.SetParent(transform, false);
            flameMesh=BuildFlameMesh(); front = Surface("Black flame curtain", flameMesh, Flame, envelope);
            rear = Surface("Energy curtain", flameMesh, Energy, envelope);
            rear.transform.localScale = new Vector3(1.08f,1,1.08f); rear.transform.localRotation = Quaternion.Euler(0,9,0);
            burstRenderer = Surface("Spike ignition", SpikeBurst, BoltEdge, envelope); spike = burstRenderer.transform;
            edges = new LineRenderer[3]; cores = new LineRenderer[3];
            for (int k=0;k<3;k++) { edges[k]=Bolt("Lightning border",BoltEdge,.018f); cores[k]=Bolt("Lightning core",BoltCore,.004f); }
            flames = Particles("Ascending cut flames", ParticleFlame, false);
            sparks = Particles("Ignition flash and sparks", BoltCore, true);
            shells = new SkinnedMeshRenderer[Sources == null ? 0 : Sources.Length];
            for(int k=0;k<shells.Length;k++) {
                var src=Sources[k]; if(!src || !src.sharedMesh || !Silhouette)continue;
                var go=new GameObject("Dark silhouette shell"); go.transform.SetParent(src.transform,false);
                var dst=go.AddComponent<SkinnedMeshRenderer>(); shells[k]=dst;
                dst.sharedMesh=src.sharedMesh; dst.bones=src.bones; dst.rootBone=src.rootBone; dst.localBounds=src.localBounds;
                var mats=new Material[src.sharedMesh.subMeshCount]; for(int j=0;j<mats.Length;j++)mats[j]=Silhouette;
                dst.sharedMaterials=mats; dst.shadowCastingMode=ShadowCastingMode.Off; dst.receiveShadows=false; dst.enabled=false;
            }
            if (UseOrbs && Orb)
            {
                orbMesh=BuildOrbMesh();
                orbs=new Transform[12];orbRenderers=new Renderer[12];
                for(int k=0;k<orbs.Length;k++){
                    orbRenderers[k]=Surface("Converging energy orb",orbMesh,k%3==0&&OrbViolet?OrbViolet:Orb,envelope);
                    orbs[k]=orbRenderers[k].transform;
                }
            }
            viewCamera=Camera.main;
            Clear();
        }
        static Mesh BuildFlameMesh(){
            const int count=18, steps=40;var v=new Vector3[count*(steps+1)*2];var uv=new Vector2[v.Length];var tri=new int[count*steps*6];int idx=0;
            for(int k=0;k<count;k++)for(int j=0;j<=steps;j++){
                float t=(float)j/steps;float a=k*Mathf.PI*2/count;
                float radius=.63f+.12f*Mathf.Sin(t*4+k*1.7f);
                for(int side=0;side<2;side++){
                    float theta=a+((side-.5f)*.62f+.08f*Mathf.Sin(t*8+k))/radius;
                    int n=(k*(steps+1)+j)*2+side;
                    v[n]=new Vector3(Mathf.Cos(theta)*radius,-.9f+t*(2.05f+.2f*Mathf.Sin(k*7)),Mathf.Sin(theta)*radius);uv[n]=new Vector2(side,t);
                    if(j<steps&&side==0){tri[idx++]=n;tri[idx++]=n+1;tri[idx++]=n+3;tri[idx++]=n;tri[idx++]=n+3;tri[idx++]=n+2;}
                }
            }
            var mesh=new Mesh{name="Organic aura curved ribbons"};mesh.vertices=v;mesh.uv=uv;mesh.triangles=tri;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static Mesh BuildOrbMesh() {
            const int rings=24, segments=40;
            var v=new Vector3[(rings+1)*(segments+1)];var n=new Vector3[v.Length];var uv=new Vector2[v.Length];
            var triangles=new int[rings*segments*6];int idx=0;
            for(int y=0;y<=rings;y++)for(int x=0;x<=segments;x++){
                float lat=Mathf.PI*y/rings, lon=2*Mathf.PI*x/segments;int j=y*(segments+1)+x;
                n[j]=new Vector3(Mathf.Sin(lat)*Mathf.Cos(lon),Mathf.Cos(lat),Mathf.Sin(lat)*Mathf.Sin(lon));v[j]=n[j]*.5f;uv[j]=new Vector2((float)x/segments,(float)y/rings);
                if(y<rings&&x<segments){int b=j+segments+1;triangles[idx++]=j;triangles[idx++]=j+1;triangles[idx++]=b;triangles[idx++]=j+1;triangles[idx++]=b+1;triangles[idx++]=b;}
            }
            var mesh=new Mesh{name="Aura smooth sphere 40x24"};mesh.vertices=v;mesh.normals=n;mesh.uv=uv;mesh.triangles=triangles;mesh.RecalculateBounds();return mesh;
        }
        Renderer Surface(string label, Mesh mesh, Material mat, Transform parent) {
            var go=new GameObject(label);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;return r;
        }
        LineRenderer Bolt(string label, Material mat,float width) {
            var go=new GameObject(label);go.transform.SetParent(envelope,false);var r=go.AddComponent<LineRenderer>();
            r.sharedMaterial=mat;r.useWorldSpace=false;r.positionCount=11;r.widthMultiplier=width;r.numCornerVertices=0;r.numCapVertices=0;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;return r;
        }
        ParticleSystem Particles(string label,Material mat,bool flash) {
            var go=new GameObject(label);go.transform.SetParent(envelope,false);go.transform.localPosition=Vector3.down*.85f;
            var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.playOnAwake=false;main.loop=true;main.maxParticles=flash?16:48;
            main.scalingMode=ParticleSystemScalingMode.Hierarchy;main.simulationSpace=ParticleSystemSimulationSpace.Local;main.startLifetime=flash?.12f:.48f;main.startSpeed=flash?1.2f:.9f;
            main.startSize=flash?.025f:.4f; main.startColor=Color.white;
            if(!flash){main.startSize3D=true;main.startSizeX=new ParticleSystem.MinMaxCurve(.16f,.3f);main.startSizeY=new ParticleSystem.MinMaxCurve(.25f,.7f);main.startSizeZ=1;main.startRotation=new ParticleSystem.MinMaxCurve(-.22f,.22f);
                var size=ps.sizeOverLifetime;size.enabled=true;size.separateAxes=true;size.x=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,.45f));size.y=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.75f,1,1));size.z=1;
                var color=ps.colorOverLifetime;color.enabled=true;var g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.8f,.2f),new GradientAlphaKey(0,1)});color.color=g;}
            var emission=ps.emission;emission.rateOverTime=0;
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=.48f;shape.radiusThickness=.12f;shape.angle=flash?75:8;
            go.transform.localRotation=Quaternion.Euler(-90,0,0);
            if(!flash){var sheet=ps.textureSheetAnimation;sheet.enabled=true;sheet.numTilesX=6;sheet.numTilesY=6;sheet.frameOverTime=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,0,1,1));sheet.cycleCount=2;sheet.startFrame=new ParticleSystem.MinMaxCurve(0,1);}
            var forces=ps.externalForces;forces.enabled=Wind;forces.multiplier=.2f;
            var r=ps.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=mat;r.renderMode=ParticleSystemRenderMode.Billboard;
            r.flip=new Vector3(.5f,0,0);r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            return ps;
        }
        float Random01(){seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;return (seed&0xffffff)/16777216f;}
        public void SetActive(bool active,float intensity=1) { requested=active;target=active?Mathf.Clamp01(intensity):0; }
        public void Burst() { if(!isActiveAndEnabled || sparks==null || Quality<=0)return;pulse=.32f;sparks.Play();sparks.Emit(Mathf.RoundToInt(8*Quality));boltClock=0; }
        void LateUpdate() {
            if(!envelope)return;
            // World upright; compensate inherited scale, never rotate or move the player.
            envelope.position=Hip?Hip.position:transform.position+Vector3.up*.9f;envelope.rotation=Quaternion.identity;
            var s=transform.lossyScale;envelope.localScale=new Vector3(HeightScale/Mathf.Max(.001f,Mathf.Abs(s.x)),HeightScale/Mathf.Max(.001f,Mathf.Abs(s.y)),HeightScale/Mathf.Max(.001f,Mathf.Abs(s.z)));
            pulse=Mathf.Max(0,pulse-Time.deltaTime);level=Mathf.MoveTowards(level,requested?target:0,Time.deltaTime*7);
            float power=Quality>0?Mathf.Clamp01(level):0;bool on=power>.001f;
            SetRenderer(front,on,power);SetRenderer(rear,on,power*.55f);
            SetRenderer(flames.GetComponent<ParticleSystemRenderer>(),on,power);
            SetRenderer(sparks.GetComponent<ParticleSystemRenderer>(),on,power*.35f);
            // No broad opaque/additive spike in front of the torso. Ignition uses small sparks only.
            burstRenderer.enabled=false;
            var emission=flames.emission;emission.rateOverTime=on?26*Quality*power:0;
            if(on && !flames.isPlaying)flames.Play();else if(!on && flames.isEmitting)flames.Stop(false,ParticleSystemStopBehavior.StopEmitting);
            boltClock-=Time.deltaTime;boltLife-=Time.deltaTime;
            if(on && boltClock<=0){
                boltClock=Mathf.Lerp(.95f,.42f,power)+Random01()*.35f;boltLife=.065f;
                if(!viewCamera)viewCamera=Camera.main;
                var view=viewCamera?Vector3.ProjectOnPlane(viewCamera.transform.position-envelope.position,Vector3.up).normalized:Vector3.forward;
                var side=Vector3.Cross(Vector3.up,view);
                for(int k=0;k<3;k++) {
                    // Short segments outside the body, below shoulder/face height.
                    var radial=side*(k%2==0?1:-1)*(.62f+Random01()*.12f)-view*.12f;
                    float bottom=-.75f+Random01()*.6f;
                    for(int j=0;j<vertices.Length;j++)vertices[j]=radial+Vector3.up*(bottom+j*.045f)+side*((Random01()-.5f)*.06f);
                    edges[k].SetPositions(vertices);cores[k].SetPositions(vertices);
                }
            }
            int count=on&&boltLife>0?Mathf.Clamp(Mathf.CeilToInt(power*Quality*2),1,2):0;
            for(int k=0;k<3;k++){edges[k].enabled=cores[k].enabled=k<count;SetRenderer(edges[k],k<count,power*.7f);SetRenderer(cores[k],k<count,power*.6f);}
            if(!viewCamera)viewCamera=Camera.main;
            if (orbs == null) { UpdateSilhouette(power,on); return; }
            float orbPower=Mathf.Max(ChargeLevel,power*.72f);
            int orbCount=Quality>0?Mathf.RoundToInt(orbPower*12*Quality):0;
            for(int k=0;k<orbs.Length;k++){
                var o=orbs[k];bool active=k<orbCount && Orb;
                if(!active){o.gameObject.SetActive(false);continue;}o.gameObject.SetActive(true);
                float t=Mathf.Repeat(Time.time*.25f+k*.08333f,1);
                float a=Time.time*.7f+k*2.39996f;
                float radius=ChargeLevel>.05f?Mathf.Lerp(1.14f,.42f,t):.9f+.14f*Mathf.Sin(Time.time+k);
                var view=viewCamera?Vector3.ProjectOnPlane(viewCamera.transform.position-envelope.position,Vector3.up).normalized:Vector3.forward;
                var side=Vector3.Cross(Vector3.up,view);
                float lateral=(k%2==0?1:-1)*(.48f+radius*(.5f+.5f*Mathf.Cos(a)));
                if(Mathf.Abs(lateral)<.48f)lateral=(lateral<0?-1:1)*.48f;
                o.localPosition=side*lateral+view*(Mathf.Sin(a)*radius*.6f)+Vector3.up*(-.55f+(k%5)*.28f+.12f*Mathf.Sin(Time.time*1.3f+k));
                o.localRotation=Quaternion.Euler(k*31+Time.time*12,k*57+Time.time*18,k*17);
                float diameter=Mathf.Lerp(.08f,.35f,(k%5)/4f)*(ChargeLevel>.05f?Mathf.Lerp(1,.7f,t):1);
                o.localScale=Vector3.one*Mathf.Clamp(diameter,.08f,.35f)/HeightScale;
                SetRenderer(orbRenderers[k],true,Mathf.Clamp01(orbPower*2));
            }
            UpdateSilhouette(power,on);
        }
        void UpdateSilhouette(float power,bool on)
        {
            block.Clear();block.SetFloat(strengthId,power);
            for(int k=0;k<shells.Length;k++)if(shells[k]) {
                var src=Sources[k];shells[k].enabled=on && src && src.enabled && src.gameObject.activeInHierarchy;
                if(!shells[k].enabled)continue;shells[k].SetPropertyBlock(block);
                for(int j=0;j<src.sharedMesh.blendShapeCount;j++)shells[k].SetBlendShapeWeight(j,src.GetBlendShapeWeight(j));
            }
        }
        void SetRenderer(Renderer r,bool on,float power){r.enabled=on;block.Clear();block.SetFloat(intensityId,power);block.SetVector("_BodyCenter",new Vector4(envelope.position.x,envelope.position.y+.05f*HeightScale,envelope.position.z,HeightScale));r.SetPropertyBlock(block);}
        void Clear(){requested=false;level=target=pulse=0;ChargeLevel=0;if(!envelope)return;front.enabled=rear.enabled=burstRenderer.enabled=false;
            flames.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            for(int k=0;k<3;k++)edges[k].enabled=cores[k].enabled=false;
            if(orbs!=null)foreach(var o in orbs)if(o)o.gameObject.SetActive(false);
            if(shells!=null)foreach(var s in shells)if(s)s.enabled=false;
        }
        void OnDisable(){Clear();}
        void OnDestroy(){if(flameMesh)Destroy(flameMesh);if(orbMesh)Destroy(orbMesh);if(shells!=null)foreach(var s in shells)if(s)Destroy(s.gameObject);if(envelope)Destroy(envelope.gameObject);}
    }
}
