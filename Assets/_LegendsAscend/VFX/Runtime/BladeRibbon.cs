using UnityEngine;
using UnityEngine.Rendering;
namespace LegendsAscend.Vfx
{
    // Two actual blade edges sampled after animation and grip alignment. No physical authority.
    [DefaultExecutionOrder(11500)]
    public sealed class BladeRibbon : MonoBehaviour
    {
        public Transform Blade;
        public Vector3 Hilt=new Vector3(0,.1f,0), Tip=new Vector3(0,1.1f,0);
        public Material Material;
        [Range(.025f,.3f)] public float Lifetime=.085f;
        public bool Emitting;
        [System.NonSerialized] public float QualityMultiplier=1;
        const int Samples=48;
        readonly Vector3[] vertices=new Vector3[Samples*2]; readonly Vector2[] uv=new Vector2[Samples*2];
        readonly Color[] colors=new Color[Samples*2]; readonly float[] times=new float[Samples];
        Mesh mesh; MeshRenderer view; GameObject visual; int count;
        void Awake()
        {
            visual=new GameObject("Blade ribbon (world space)"); visual.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            mesh=new Mesh { name="Pooled blade ribbon" }; mesh.MarkDynamic();
            visual.AddComponent<MeshFilter>().sharedMesh=mesh; view=visual.AddComponent<MeshRenderer>(); view.sharedMaterial=Material;
            view.shadowCastingMode=ShadowCastingMode.Off; view.receiveShadows=false;
            var indices=new int[(Samples-1)*6]; for(int i=0;i<Samples;i++) { uv[i*2]=new Vector2((float)i/(Samples-1),0); uv[i*2+1]=new Vector2((float)i/(Samples-1),1); if(i==Samples-1)continue; int j=i*6,a=i*2; indices[j]=a; indices[j+1]=a+1; indices[j+2]=a+2; indices[j+3]=a+2; indices[j+4]=a+1; indices[j+5]=a+3; }
            mesh.vertices=vertices; mesh.uv=uv; mesh.colors=colors; mesh.triangles=indices;
        }
        public void Clear() { count=0; if(view)view.enabled=false; }
        /// <summary>Swap the ribbon material at runtime (e.g. a variant without air distortion).</summary>
        public void SetMaterial(Material m) { Material=m; if(view)view.sharedMaterial=m; }
        void LateUpdate()
        {
            if(!mesh)return;
            if(Emitting && Blade && Material)
            {
                for(int i=Samples-1;i>0;i--) { vertices[i*2]=vertices[(i-1)*2]; vertices[i*2+1]=vertices[(i-1)*2+1]; times[i]=times[i-1]; }
                vertices[0]=Blade.TransformPoint(Hilt); vertices[1]=Blade.TransformPoint(Tip); times[0]=Time.time; count=Mathf.Min(count+1,Samples);
            }
            bool visible=false;
            for(int i=0;i<Samples;i++) { float a=i<count && QualityMultiplier>0?Mathf.Clamp01(1-(Time.time-times[i])/Mathf.Max(.001f,Lifetime*QualityMultiplier)):0; colors[i*2]=colors[i*2+1]=new Color(1,1,1,a*.65f); if(a>0)visible=true; }
            // Collapse unused vertices; prevents a spurious triangle to the world origin.
            for(int i=count;i<Samples;i++)if(count>0) { vertices[i*2]=vertices[(count-1)*2]; vertices[i*2+1]=vertices[(count-1)*2+1]; }
            visual.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity); visual.transform.localScale=Vector3.one;
            mesh.vertices=vertices; mesh.colors=colors; mesh.RecalculateBounds(); view.enabled=visible;
        }
        void OnDisable() { Clear(); }
        void OnDestroy() { if(mesh)Destroy(mesh); if(visual)Destroy(visual); }
    }
}

