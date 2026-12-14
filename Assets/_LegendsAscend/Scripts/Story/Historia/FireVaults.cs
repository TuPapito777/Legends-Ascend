using System.Collections.Generic;
using LegendsAscend.Tower;
using UnityEngine;

namespace LegendsAscend.Story
{
    // Galerías a escala del terreno. Una malla por galería y dos santuarios en la llanura.
    public sealed class FireVaults : MonoBehaviour
    {
        public static readonly Vector2[] Mouths={new Vector2(-38,-373),new Vector2(38,-373),new Vector2(-184,-238),new Vector2(198,-324)};
        internal static readonly string[] Flags={"fire.west","fire.east","fire.ash","fire.embers"};
        internal static int Guards(int i)=>i==2?5:i==3?10:0;
        public Vector3 Site(int i)=>altars[i].position;
        public static Vector3 Entrance(int i)=>new Vector3(Mouths[i].x,5,Mouths[i].y);
        public static Vector3 Core(int i)=>Entrance(i)+Vector3.right*(i==0?-15:15);
        readonly Transform[] altars=new Transform[4];
        readonly GameObject[] flames=new GameObject[4];
        readonly Light[] lamps=new Light[4];
        Material flame;
        Mesh plume;
        public bool Lit(int i)=>flames[i] && flames[i].activeSelf && altars[i].gameObject.activeSelf;
        readonly Mesh[] tunnels=new Mesh[2];
        Material rock,ember;
        Mesh shard;
        public static FireVaults Install(Transform parent)
        {
            var root=new GameObject("Galerías de obsidiana");
            root.transform.SetParent(parent,false);
            var v=root.AddComponent<FireVaults>();
            v.Build();
            return v;
        }
        public void ShowBraziers(bool west,bool east,bool ash=true,bool embers=true)
        {
            for(int i=0;i<4;i++)
            {
                altars[i].gameObject.SetActive(true);
                flames[i].SetActive(false);
                lamps[i].intensity=4;
                if(i==0?west:i==1?east:i==2?ash:embers)Ignite(i);
            }
        }
        public void Ignite(int i)
        {
            flames[i].SetActive(true);
            lamps[i].intensity=8;
        }
        public void HideBraziers()
        {
            for(int i=0;i<4;i++)
            {
                altars[i].gameObject.SetActive(false);
                lamps[i].intensity=4;
            }
        }
        void BuildBrazier(Transform gallery,int i)
        {
            var baseRoot=altars[i]=new GameObject("Brasero de contención").transform;
            baseRoot.SetParent(gallery,false);
            baseRoot.localPosition=i<2?Vector3.forward*15:Vector3.zero;
            baseRoot.gameObject.SetActive(false);
            var box=baseRoot.gameObject.AddComponent<BoxCollider>();
            box.center=Vector3.up*.57f;
            box.size=new Vector3(1.48f,1.14f,1.48f);
            void Layer(string name,float y,float radius,float height,Material surface)
            {
                var layer=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                layer.name=name;
                Destroy(layer.GetComponent<Collider>());
                layer.transform.SetParent(baseRoot,false);
                layer.transform.localPosition=Vector3.up*y;
                layer.transform.localScale=new Vector3(radius*2,height*.5f,radius*2);
                layer.GetComponent<Renderer>().sharedMaterial=surface;
            }
            Layer("Base",.12f,.86f,.32f,rock);
            Layer("Sello",.32f,.61f,.08f,ember);
            Layer("Pilar",.6f,.53f,.5f,rock);
            Layer("Borde",.87f,.79f,.12f,ember);
            Layer("Cuenco",1f,.85f,.19f,rock);
            var fire=flames[i]=new GameObject("Llama");
            fire.transform.SetParent(baseRoot,false);
            fire.transform.localPosition=Vector3.up*1.04f;
            fire.AddComponent<MeshFilter>().sharedMesh=plume;
            var mesh=fire.AddComponent<MeshRenderer>();
            mesh.sharedMaterial=flame;
            mesh.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            fire.SetActive(false);
        }
        void BuildFlame()
        {
            // Reutilizar la hoja animada de 36 cuadros con una paleta de brasa.
            flame=new Material(Resources.Load<Material>("ActoFuego/SombraFlame"));
            flame.SetColor("_Black",new Color(.93f,.045f,.002f));
            flame.SetColor("_Violet",new Color(1.6f,.32f,.01f));
            flame.SetColor("_Crimson",new Color(2,1.15f,.24f));
            flame.SetColor("_Rim",new Color(1,.63f,.19f));
            var vertices=new List<Vector3>();
            var uv=new List<Vector2>();
            var triangles=new List<int>();
            for(int j=0;j<3;j++)
            {
                var r=Quaternion.Euler(0,60*j,0)*Vector3.right*(j==0?1.12f:.78f);
                var bottom=Vector3.down*.38f;
                var top=Vector3.up*(j==0?2.35f:1.7f);
                int k=vertices.Count;
                vertices.AddRange(new[]{bottom-r,bottom+r,top-r,top+r});
                uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one});
                triangles.AddRange(new[]{k,k+2,k+1,k+1,k+2,k+3});
            }
            plume=new Mesh{name="Fuego de contención"};
            plume.SetVertices(vertices);plume.SetUVs(0,uv);plume.SetTriangles(triangles,0);plume.RecalculateNormals();
        }
        void Build()
        {
            var lit=Resources.Load<Material>("ActoFuego/Hermano");
            rock=new Material(lit){mainTexture=null,color=new Color(.17f,.12f,.15f)};
            ember=new Material(rock){color=new Color(1,.4f,.08f)};
            ember.EnableKeyword("_EMISSION");
            ember.SetColor("_EmissionColor",new Color(3.2f,.62f,.08f));
            BuildFlame();
            var random=new System.Random(726);
            shard=LowPolyMesh.Rock(random,.13f);
            var terrain=transform.parent.GetComponentInChildren<Terrain>(true);
            for(int i=2;i<4;i++)
            {
                var altar=new GameObject(i==2?"Santuario de ceniza":"Santuario de las brasas").transform;
                altar.SetParent(transform,false);
                var p=Entrance(i);
                if(terrain)p.y=terrain.SampleHeight(p)+terrain.transform.position.y;
                altar.position=p;
                BuildBrazier(altar,i);
                var lamp=lamps[i]=new GameObject("Luz del santuario").AddComponent<Light>();
                lamp.transform.SetParent(altars[i],false);lamp.transform.localPosition=Vector3.up*2;
                lamp.range=13;lamp.color=new Color(1,.37f,.08f);
                for(int k=0;k<6;k++)
                {
                    var stone=new GameObject("Basalto");
                    stone.transform.SetParent(altar,false);
                    stone.transform.localPosition=Quaternion.Euler(0,k*60f,0)*Vector3.forward*4.5f;
                    stone.transform.localScale=new Vector3(.68f,1.25f,.68f);
                    stone.AddComponent<MeshFilter>().sharedMesh=shard;
                    stone.AddComponent<MeshRenderer>().sharedMaterial=rock;
                }
            }
            for(int i=0;i<2;i++)
            {
                Transform gallery=new GameObject(i==0?"Cueva del rescoldo":"Cueva de la caldera").transform;
                gallery.SetParent(transform,false);
                gallery.SetPositionAndRotation(Entrance(i),Quaternion.Euler(0,i==0?-90:90,0));
                var parts=new List<CombineInstance>(75);
                void Stone(Vector3 p,Vector3 size)
                {
                    parts.Add(new CombineInstance{mesh=shard,transform=Matrix4x4.TRS(p,
                        Quaternion.Euler(random.Next(-6,7),random.Next(-12,13),random.Next(-10,11)),size)});
                }
                for(int j=0;j<10;j++)
                {
                    float z=j*2.1f;
                    float h=(float)random.NextDouble();
                    for(int side=-1;side<=1;side+=2)
                    {
                        Stone(new Vector3(side*5.9f,1.3f,z),new Vector3(3.65f,6.4f,4));
                        Stone(new Vector3(side*8.6f,0,z),new Vector3(5.1f,3.7f+h,4.4f));
                        Stone(new Vector3(side*4.2f,5.65f,z),new Vector3(2.45f,3.5f,4));
                    }
                    Stone(new Vector3(0,8.3f+h,z),new Vector3(7,3.75f,4.6f));
                }
                Stone(new Vector3(0,2,21),new Vector3(9,8,4.1f));
                var mesh=tunnels[i]=new Mesh{name="Basalto"};
                mesh.CombineMeshes(parts.ToArray());
                gallery.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                gallery.gameObject.AddComponent<MeshRenderer>().sharedMaterial=rock;
                gallery.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh;
                for(int j=0;j<7;j++)
                {
                    var stone=new GameObject("Veta");
                    stone.transform.SetParent(gallery,false);
                    stone.transform.localPosition=new Vector3(j%2==0?2.65f:-2.65f,.42f,j*2.1f);
                    stone.transform.localScale=new Vector3(.17f,.68f,.18f);
                    stone.transform.localRotation=Quaternion.Euler(7*j,25*j,18);
                    stone.AddComponent<MeshFilter>().sharedMesh=shard;
                    stone.AddComponent<MeshRenderer>().sharedMaterial=ember;
                }
                BuildBrazier(gallery,i);
                var lamp=lamps[i]=new GameObject("Reflejos de lava").AddComponent<Light>();
                lamp.transform.SetParent(gallery,false);lamp.transform.localPosition=new Vector3(0,2,11);
                lamp.range=12;lamp.intensity=4;lamp.color=new Color(1,.28f,.06f);
            }
        }
        void OnDestroy()
        {
            foreach(var m in tunnels)if(m)Destroy(m);
            if(shard)Destroy(shard);
            if(rock)Destroy(rock);
            if(ember)Destroy(ember);
            if(flame)Destroy(flame);
            if(plume)Destroy(plume);
        }
    }
}
