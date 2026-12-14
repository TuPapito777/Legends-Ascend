using UnityEngine;
using UnityEngine.Rendering;
using LegendsAscend.Presentation.SwordInvocation;

namespace LegendsAscend.Vfx.Invocation
{
    // Presentation only. Observes the existing invocation clock after the hand poser.
    [DefaultExecutionOrder(13000), DisallowMultipleComponent]
    public sealed class SwordInvocationWaves : MonoBehaviour
    {
        public SwordInvocationController Source;
        public Material WaveMaterial;
        public Shader RevealShader;
        [ColorUsage(true,true)] public Color Violet = new Color(2.2f,.18f,5.5f,1);
        [ColorUsage(true,true)] public Color Core = new Color(3.2f,2.1f,4.4f,1);
        [Range(.05f,.5f)] public float WaveRadius=.13f;
        [Range(.1f,1.5f)] public float ResidueSeconds=.65f;
        [Range(.002f,.03f)] public float CoreWidth=.008f;
        public Light HandLight;
        public GameObject EasyImpactPrefab;
        GameObject impactInstance;
        ParticleSystem[] impactParticles;
        public int CompletedPulses { get; private set; }
        public float Reveal { get; private set; } = 1;
        public bool IsActive => active;
        public int VisibleStrands { get; private set; }
        const int Count=5, Points=48;
        LineRenderer[] halos, cores;
        Vector3[] points=new Vector3[Points];
        Renderer[] renderers;
        Material[][] originals, revealed;
        ShadowCastingMode[] shadows;
        GameObject pool;
        int sequence, interruptions;
        bool active, delivered, moving, swapped;
        float residue, minY, maxY;

        void Awake()
        {
            if(!Source || !Source.Weapon || !Source.Weapon.Visual || !WaveMaterial || !RevealShader)
            { Debug.LogError("Sword invocation waves: missing references",this); enabled=false; return; }
            renderers=Source.Weapon.Visual.GetComponentsInChildren<Renderer>(true);
            originals=new Material[renderers.Length][]; revealed=new Material[renderers.Length][];
            shadows=new ShadowCastingMode[renderers.Length];
            minY=float.PositiveInfinity;maxY=float.NegativeInfinity;
            for(int i=0;i<renderers.Length;i++)
            {
                var r=renderers[i]; originals[i]=r.sharedMaterials;shadows[i]=r.shadowCastingMode;
                revealed[i]=new Material[originals[i].Length];
                for(int j=0;j<originals[i].Length;j++)
                {
                    var m=new Material(RevealShader);m.CopyPropertiesFromMaterial(originals[i][j]);
                    m.shader=RevealShader;m.name="Invocation temporary / "+originals[i][j].name;
                    revealed[i][j]=m;
                }
                var mf=r.GetComponent<MeshFilter>();
                if(mf && mf.sharedMesh)
                {
                    var b=mf.sharedMesh.bounds;
                    for(int k=0;k<8;k++)
                    {
                        var p=b.center+Vector3.Scale(b.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1));
                        float y=Source.Weapon.Visual.InverseTransformPoint(r.transform.TransformPoint(p)).y;
                        minY=Mathf.Min(minY,y);maxY=Mathf.Max(maxY,y);
                    }
                }
            }
            if(float.IsInfinity(minY)){ minY=-.15f;maxY=.7f; }
            pool=new GameObject("Invocation waves (reused)");pool.transform.SetParent(transform,false);
            if(EasyImpactPrefab)
            {
                impactInstance=Instantiate(EasyImpactPrefab,pool.transform);
                impactInstance.name="Easy Impact Frames / invocation (reused)";
                impactParticles=impactInstance.GetComponentsInChildren<ParticleSystem>(true);
                foreach(var ps in impactParticles)ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            halos=new LineRenderer[Count];cores=new LineRenderer[Count];
            for(int i=0;i<Count;i++){halos[i]=MakeLine("Wave halo "+i);cores[i]=MakeLine("Wave core "+i);}
            sequence=Source.InvocationCount;interruptions=Source.InterruptedCount;
            Clear();
        }
        LineRenderer MakeLine(string label)
        {
            var go=new GameObject(label);go.transform.SetParent(pool.transform,false);
            var line=go.AddComponent<LineRenderer>();line.sharedMaterial=WaveMaterial;line.positionCount=Points;
            line.useWorldSpace=true;line.textureMode=LineTextureMode.Stretch;
            line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;
            line.numCapVertices=3;line.numCornerVertices=2;line.enabled=false;
            line.widthCurve=new AnimationCurve(new Keyframe(0,0),new Keyframe(.15f,1),new Keyframe(.72f,.8f),new Keyframe(1,0));
            return line;
        }
        void LateUpdate()
        {
            if(halos==null)return;
            if(!Source || !Source.isActiveAndEnabled || !Source.Settings || Source.ExternalLock){Clear();return;}
            if(sequence!=Source.InvocationCount)
            {
                Clear();sequence=Source.InvocationCount;interruptions=Source.InterruptedCount;
                moving=Source.IsMovingInvocation || (!Source.IsInvoking && Source.InvocationTime<Source.Settings.GrabTime);
                active=true;delivered=false;residue=0;
            }
            if(!active)return;
            if(interruptions!=Source.InterruptedCount || (!Source.IsInvoking && !Source.IsEquipped)) {Clear();return;}
            float grab=moving?Source.Settings.MovingGrabTime:Source.Settings.GrabTime;
            float appear=moving?Source.Settings.MovingAppearanceTime:Source.Settings.AppearanceTime;
            float t=Source.InvocationTime;
            if(Source.IsEquipped && !delivered)
            {
                delivered=true;residue=0;CompletedPulses++;
                if(impactInstance)
                {
                    impactInstance.transform.position=Source.Weapon.GripSocket.position;
                    foreach(var ps in impactParticles)ps.Play(false);
                }
            }
            if(delivered)residue+=Time.deltaTime;
            if(delivered && residue>=ResidueSeconds){Clear();return;}
            // The motor's scale-in is replaced only while materializing; the actual model stays full size.
            if(!delivered && t>=appear && Source.Weapon.IsVisible)
            {
                Source.Weapon.Visual.localScale=Vector3.one;
                Reveal=Mathf.SmoothStep(0,1,Mathf.InverseLerp(appear,grab,t));
                ApplyReveal(Reveal);
            }
            else if(delivered)RestoreMaterials();
            float charge=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/Mathf.Max(.01f,appear)));
            float fade=delivered?Mathf.Pow(1-Mathf.Clamp01(residue/ResidueSeconds),2):1;
            float flash=delivered?Mathf.Exp(-residue*20):0;
            var weapon=Source.Weapon;
            var grip=weapon.GripSocket;
            if(impactInstance)impactInstance.transform.position=grip.position;
            Vector3 origin=(!delivered && t<appear)?grip.position:weapon.Visual.position;
            Vector3 axis=(!delivered && t<appear)?grip.up:weapon.Visual.up;
            Vector3 right=(!delivered && t<appear)?grip.right:weapon.Visual.right;
            Vector3 forward=Vector3.Cross(axis,right).normalized;
            float length=Mathf.Max(.2f,maxY);
            float clock=t+(delivered?residue:0);
            VisibleStrands=0;
            for(int i=0;i<Count;i++)
            {
                // Open, asymmetric wavelets, never closed rings or spheres. Different wave speeds create depth.
                float phase=i*2.399963f;
                float pulse=.65f+.35f*Mathf.Sin(clock*(10+i*.6f)+phase);
                float strength=(.2f+charge*.8f)*fade*pulse;
                bool on=strength>.008f && (i<6 || t>appear*.7f);
                halos[i].enabled=cores[i].enabled=on;if(!on)continue;VisibleStrands++;
                float reach=delivered?length*(1+residue*.35f):Mathf.Lerp(.18f,length,Mathf.Clamp01((t-appear*.65f)/Mathf.Max(.05f,grab-appear*.65f)));
                for(int j=0;j<Points;j++)
                {
                    float u=j/(float)(Points-1);
                    float a=phase+u*(3.3f+i*.17f)-clock*(3.8f+i*.31f);
                    float taper=Mathf.Sin(u*Mathf.PI);
                    float radius=WaveRadius*(.42f+.58f*taper)*(delivered?1+residue*2.4f:1-.4f*charge);
                    float ripple=Mathf.Sin(u*17-clock*13+phase)*.014f*taper;
                    float y=Mathf.Lerp(-.13f,reach,u)+Mathf.Sin(a*1.7f)*.035f*taper;
                    points[j]=origin+axis*y+right*(Mathf.Cos(a)*(radius+ripple))+forward*(Mathf.Sin(a)*radius);
                }
                halos[i].SetPositions(points);cores[i].SetPositions(points);
                float width=CoreWidth*(.65f+pulse*.5f)*(1+flash*1.8f);
                halos[i].widthMultiplier=width*4.5f;cores[i].widthMultiplier=width;
                Color halo=Violet;halo.a=strength*.32f;
                Color core=Color.Lerp(Violet,Core,.7f+flash*.3f);core.a=strength;
                halos[i].startColor=halos[i].endColor=halo;cores[i].startColor=cores[i].endColor=core;
            }
            if(HandLight)
            {
                HandLight.transform.position=grip.position+axis*.1f;HandLight.enabled=true;
                HandLight.color=new Color(.62f,.16f,1);HandLight.range=1.6f;
                HandLight.intensity=(charge*.75f+flash*2.6f)*fade;
            }
        }
        void ApplyReveal(float value)
        {
            var visual=Source.Weapon.Visual;
            if(!swapped)
            {
                for(int i=0;i<renderers.Length;i++){renderers[i].sharedMaterials=revealed[i];renderers[i].shadowCastingMode=ShadowCastingMode.Off;}
                swapped=true;
            }
            for(int i=0;i<renderers.Length;i++)
            {
                // Properties belong to our temporary material, leaving existing renderer property blocks untouched.
                foreach(var m in revealed[i])
                {
                    m.SetVector("_SummonOrigin",visual.position);
                    m.SetVector("_SummonAxis",visual.up);
                    m.SetFloat("_SummonFront",Mathf.Lerp(minY-.09f,maxY+.09f,value));
                    m.SetColor("_SummonColor",Core);
                }
            }
        }
        void RestoreMaterials()
        {
            Reveal=1;if(!swapped)return;
            for(int i=0;i<renderers.Length;i++)if(renderers[i]){renderers[i].sharedMaterials=originals[i];renderers[i].shadowCastingMode=shadows[i];}
            swapped=false;
        }
        void Clear()
        {
            active=false;VisibleStrands=0;RestoreMaterials();
            if(halos!=null)for(int i=0;i<Count;i++){if(halos[i])halos[i].enabled=false;if(cores[i])cores[i].enabled=false;}
            if(HandLight){HandLight.intensity=0;HandLight.enabled=false;}
            if(impactParticles!=null)foreach(var ps in impactParticles)if(ps)ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        void OnDisable(){Clear();}
        void OnDestroy()
        {
            Clear();if(revealed!=null)foreach(var set in revealed)if(set!=null)foreach(var m in set)if(m)Destroy(m);
            if(pool)Destroy(pool);
        }
    }
}
