using UnityEngine;
using UnityEngine.Rendering;

namespace LegendsAscend.Personajes
{
    // Dos bandas de luz deformadas con los mismos huesos del aleteo. Un solo envío a la GPU.
    internal sealed class PhoenixWake
    {
        const int Columns=13, Rows=6, Side=Columns*Rows;
        const int HaloPoints=24;
        readonly Vector3[] vertices=new Vector3[Side*2+HaloPoints*4];
        readonly Mesh mesh;
        readonly Material material;
        static readonly int Surge=Shader.PropertyToID("_Surge");

        internal PhoenixWake()
        {
            mesh=new Mesh{name="Fénix · Corrientes"};
            mesh.MarkDynamic();
            material=new Material(Resources.Load<Shader>("ZoeMagic/WingFire"));
            var uv=new Vector3[vertices.Length];
            var triangles=new int[(Rows-1)*(Columns-1)*12+HaloPoints*6];
            int index=0;
            for(int s=0;s<2;s++)
                for(int j=0;j<Rows;j++)
                    for(int i=0;i<Columns;i++)
                    {
                        int a=s*Side+j*Columns+i;
                        uv[a]=new Vector3(i/(Columns-1f),j/(Rows-1f),s);
                        if(i==Columns-1||j==Rows-1)continue;
                        triangles[index++]=a;triangles[index++]=a+1;triangles[index++]=a+Columns;
                        triangles[index++]=a+1;triangles[index++]=a+Columns+1;triangles[index++]=a+Columns;
                    }
            // El mismo lote dibuja halos orientados a la cámara a lo largo de la silueta.
            for(int i=0;i<HaloPoints;i++)
            {
                int a=Side*2+4*i;
                float id=i+2;
                uv[a]=new Vector3(-1,-1,id);
                uv[a+1]=new Vector3(-1,1,id);
                uv[a+2]=new Vector3(1,1,id);
                uv[a+3]=new Vector3(1,-1,id);
                triangles[index++]=a;triangles[index++]=a+1;triangles[index++]=a+2;
                triangles[index++]=a;triangles[index++]=a+2;triangles[index++]=a+3;
            }
            mesh.vertices=vertices;
            mesh.SetUVs(0,uv);
            mesh.triangles=triangles;
        }

        internal void Draw(Transform bird,Transform[] bones,float boost,float motion)
        {
            for(int s=0;s<2;s++)
            {
                int k=1+s*3;
                float sign=s==0?1:-1;
                var a=bird.InverseTransformPoint(bones[k].position);
                var b=bird.InverseTransformPoint(bones[k+1].position);
                var c=bird.InverseTransformPoint(bones[k+2].position);
                var d=bird.InverseTransformPoint(bones[k+2].TransformPoint(.105f*sign,0,0));
                for(int i=0;i<Columns;i++)
                {
                    float u=i/(Columns-1f);
                    Vector3 origin=i<5?Vector3.Lerp(a,b,i*.2f):i<10?Vector3.Lerp(b,c,(i-5)*.2f):Vector3.Lerp(c,d,(i-10)*.5f);
                    float span=.21f+.17f*motion+boost*(.34f+.48f*u);
                    for(int j=0;j<Rows;j++)
                    {
                        float t=j/(Rows-1f);
                        float curl=Mathf.Sin(Time.time*6-5*t+u*7);
                        var offset=new Vector3(sign*t*(.03f+.105f*boost)*u,
                            .019f+t*(.045f+.047f*curl),.045f-t*span);
                        vertices[s*Side+j*Columns+i]=origin+offset;
                    }
                }
            }
            for(int i=0;i<14;i++)
            {
                int column=2*(i%7);
                Vector3 joint=vertices[(i/7)*Side+column];
                Halo(i,joint-Vector3.forward*.035f);
            }
            Halo(14,new Vector3(0,.086f,.204f));
            Halo(15,new Vector3(0,.04f,.096f));
            Halo(16,Vector3.zero);
            Halo(17,new Vector3(0,0,-.12f));
            for(int i=0;i<6;i++)
            {
                int joint=8+(i/2)*3+i%2;
                var p=joint<bones.Length?bird.InverseTransformPoint(bones[joint].position):Vector3.back*.28f;
                Halo(18+i,p-Vector3.forward*(i%2==1?.09f:.025f));
            }
            mesh.SetVertices(vertices);
            var bounds=mesh.bounds;
            bounds.Expand(.7f);
            mesh.bounds=bounds;
            material.SetFloat(Surge,boost);
            var rp=new RenderParams(material) {shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,
                lightProbeUsage=LightProbeUsage.Off};
            Graphics.RenderMesh(rp,mesh,0,bird.localToWorldMatrix);
        }

        void Halo(int id,Vector3 center)
        {
            int a=Side*2+id*4;
            vertices[a]=vertices[a+1]=vertices[a+2]=vertices[a+3]=center;
        }

        internal void Dispose()
        {
            Object.Destroy(material);
            Object.Destroy(mesh);
        }
    }
}
