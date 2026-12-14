using UnityEngine;
using UnityEngine.Rendering;
namespace LegendsAscend.Vfx.Cine
{
    internal static class CineGeometry
    {
        public static Mesh Quad()
        {
            var m=new Mesh { name="Cine reusable quad" };
            m.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(.5f,.5f,0),new Vector3(-.5f,.5f,0)};
            m.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up}; m.triangles=new[]{0,2,1,0,3,2}; m.RecalculateBounds(); return m;
        }
        // 02-12-2026: roca low-poly irregular (octaedro subdividido y deformado con semilla fija, caras planas) en vez del
        // tetraedro, que se leía como triángulos negros planos. Mismo tamaño aproximado (~1 unidad); 32 caras.
        public static Mesh Rock()
        {
            var basis=new[]{Vector3.up,Vector3.down,Vector3.left,Vector3.right,Vector3.forward,Vector3.back};
            int[] tri={0,4,3, 0,3,5, 0,5,2, 0,2,4, 1,3,4, 1,5,3, 1,2,5, 1,4,2};
            var verts=new System.Collections.Generic.List<Vector3>(); var idx=new System.Collections.Generic.List<int>();
            uint seed=2026u; System.Func<float> rnd=()=>{seed=seed*1664525u+1013904223u;return (seed>>8)/16777216f;};
            var cache=new System.Collections.Generic.Dictionary<Vector3,Vector3>();
            System.Func<Vector3,Vector3> shape=v=>{ v=v.normalized; if(!cache.TryGetValue(v,out var o)){o=Vector3.Scale(v,new Vector3(.55f,.42f,.5f))*(0.8f+rnd()*0.4f);cache[v]=o;} return o; };
            for(int t=0;t<tri.Length;t+=3)
            {
                Vector3 a=basis[tri[t]],b=basis[tri[t+1]],c=basis[tri[t+2]],ab=(a+b)*.5f,bc=(b+c)*.5f,ca=(c+a)*.5f;
                foreach(var f in new[]{new[]{a,ab,ca},new[]{ab,b,bc},new[]{ca,bc,c},new[]{ab,bc,ca}})
                    for(int k=0;k<3;k++){verts.Add(shape(f[k]));idx.Add(verts.Count-1);}   // vértices sin compartir: facetas planas
            }
            var m=new Mesh { name="Cine procedural rock" };
            m.SetVertices(verts); m.SetTriangles(idx,0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        public static Mesh Sphere()
        {
            const int rings=6,sides=10; var vertices=new Vector3[(rings+1)*(sides+1)]; var indices=new int[rings*sides*6]; int n=0;
            for(int y=0;y<=rings;y++)for(int x=0;x<=sides;x++) { float phi=y*Mathf.PI/rings,a=x*Mathf.PI*2/sides;
                vertices[y*(sides+1)+x]=new Vector3(Mathf.Sin(phi)*Mathf.Cos(a),Mathf.Cos(phi),Mathf.Sin(phi)*Mathf.Sin(a)); }
            for(int y=0;y<rings;y++)for(int x=0;x<sides;x++) { int a=y*(sides+1)+x,b=a+sides+1;
                indices[n++]=a; indices[n++]=b; indices[n++]=a+1; indices[n++]=a+1; indices[n++]=b; indices[n++]=b+1; }
            var mesh=new Mesh { name="Cine low resolution sphere" }; mesh.vertices=vertices; mesh.triangles=indices; mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
        public static MeshRenderer Surface(string name,Transform parent,Mesh mesh,Material material)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)); go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh; var r=go.GetComponent<MeshRenderer>(); r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off; r.receiveShadows=false; return r;
        }
        public static ParticleSystem Emitter(string name,Transform parent,Material mat,Mesh mesh,int capacity)
        {
            var go=new GameObject(name,typeof(ParticleSystem)); go.transform.SetParent(parent,false); var p=go.GetComponent<ParticleSystem>();
            p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=p.main; main.playOnAwake=false; main.loop=false; main.maxParticles=capacity; main.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=p.emission; emission.enabled=false; var shape=p.shape; shape.enabled=false;
            var r=p.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial=mat; r.shadowCastingMode=ShadowCastingMode.Off; r.receiveShadows=false;
            if(mesh) { r.renderMode=ParticleSystemRenderMode.Mesh; r.mesh=mesh; }
            return p;
        }
    }
}
