using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Hielo
{
    // Retain serialized links as alignment markers. Players traverse the actual gallery.
    public sealed class AsteriaCavePassage : MonoBehaviour
    {
        public Transform destination;
        public GameObject destinationContent;
        public Vector3 Threshold { get; private set; }
        public bool IceRoute => transform.parent.parent.name=="CuevaNW";
        readonly List<Object> temporary=new List<Object>();
        static readonly List<AsteriaCavePassage> galleries=new List<AsteriaCavePassage>(3);

        // Sólo en el descenso. Al girar hacia la salida se recupera el encuadre normal.
        internal static float Descent(Vector3 point, Vector3 look)
        {
            foreach(var g in galleries)
            {
                if(!g || !g.isActiveAndEnabled || !g.destinationContent.activeInHierarchy) continue;
                var delta=point-g.Threshold;
                float z=Vector3.Dot(delta,g.transform.forward);
                if(z<0 || z>50 || Mathf.Abs(Vector3.Dot(delta,g.transform.right))>6 ||
                   delta.y>1.8f || delta.y< -32f) continue;
                return Mathf.SmoothStep(0,1,z/6)*Mathf.SmoothStep(0,1,(50-z)/10)*
                       Mathf.SmoothStep(0,1,Vector3.Dot(g.transform.forward,look));
            }
            return 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register(){galleries.Clear();SceneManager.sceneLoaded-=Install;SceneManager.sceneLoaded+=Install;}
        static void Install(Scene scene,LoadSceneMode mode)
        {
            if(scene.name!="Asteria_Mundo")return;
            var scope=FindAnyObjectByType<AsteriaCaveParkourScope>(FindObjectsInactive.Include);
            Terrain terrain=null;
            foreach(var t in FindObjectsByType<Terrain>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(t.name=="Terreno_Exterior" && t.gameObject.scene==scene)terrain=t;
            if(!scope||!terrain){Debug.LogError("Falta el terreno o el ámbito de las cuevas de Asteria");return;}
            var copy=Instantiate(terrain.terrainData);
            terrain.terrainData=copy;terrain.GetComponent<TerrainCollider>().terrainData=copy;
            bool owned=false;
            var sea=FindAnyObjectByType<World.Sea.AsteriaSea>(FindObjectsInactive.Include);
            var cuts=new Vector4[3];
            int count=0;
            foreach(var p in FindObjectsByType<AsteriaCavePassage>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
                if(!p.destinationContent||p.gameObject.scene!=scene)continue;
                if(!owned){p.temporary.Add(copy);owned=true;}
                p.Connect(terrain,scope);
                galleries.Add(p);
                Vector3 centre=p.Threshold+p.transform.forward*26;
                if(count<cuts.Length) cuts[count++]=new Vector4(centre.x,centre.z,32*32,0);
            }
            if(sea && sea.TryGetComponent<MeshRenderer>(out var ocean))
            {
                sea.Galleries=scope.volumes;
                var block=new MaterialPropertyBlock();
                ocean.GetPropertyBlock(block);
                block.SetVectorArray("_AsteriaTunnels",cuts);
                ocean.SetPropertyBlock(block);
            }
            Physics.SyncTransforms();
        }
        void Connect(Terrain terrain,AsteriaCaveParkourScope scope)
        {
            var group=transform.parent;var mountain=group.parent;
            var exit=group.Find("Salida a Asteria");
            var anchor=mountain.Find("PortalAnchor");
            var old=anchor.position;
            int index=old.x< -100?0:old.x>100?2:1;
            var origin=exit.position-exit.forward*.4f+Vector3.up*.06f;
            var forward=transform.forward;
            Threshold=transform.position;
            var start=Threshold+forward*1.4f+Vector3.up*.045f;
            var rotate=Quaternion.LookRotation(forward)*Quaternion.Inverse(exit.rotation);
            Vector3 Map(Vector3 p)=>start+rotate*(p-origin);
            var before=scope.volumes[index];
            var bounds=new Bounds(Map(before.center),Vector3.zero);
            for(int i=0;i<8;i++)bounds.Encapsulate(Map(before.center+Vector3.Scale(before.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
            scope.volumes[index]=bounds;
            foreach(Transform t in group){
                if(t==transform||t.name=="Regreso a la boca")continue;
                t.SetPositionAndRotation(Map(t.position),rotate*t.rotation);
                if(t.name=="Fondo del umbral")t.gameObject.SetActive(false);
            }
            var outside=terrain.SampleHeight(Threshold-forward*6.2f)+terrain.transform.position.y;
            anchor.SetPositionAndRotation(Map(old),rotate*anchor.rotation);
            foreach(var portal in FindObjectsByType<Mundo.PortalMundo>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
                if(portal.transform.parent.name!="Portales_Asteria")continue;
                foreach(Transform t in portal.transform.parent)
                    if((t.position-old).sqrMagnitude<900)t.SetPositionAndRotation(Map(t.position),rotate*t.rotation);
                break;
            }
            GetComponent<Collider>().enabled=false;exit.GetComponent<Collider>().enabled=false;
            foreach(var gate in group.GetComponentsInChildren<HieloCaveGate>(true))gate.Configure(destinationContent,bounds);
            foreach(var zone in group.GetComponentsInChildren<HieloCaveZone>(true))zone.Configure(bounds,start.y);
            var data=terrain.terrainData;
            float unit=data.size.x/data.holesResolution;
            Vector3 centre=start+forward*10-terrain.transform.position;
            int n=Mathf.CeilToInt(30/unit),x=Mathf.FloorToInt(centre.x/unit)-n/2,z=Mathf.FloorToInt(centre.z/unit)-n/2;
            var holes=data.GetHoles(x,z,n,n);
            for(int j=0;j<n;j++)for(int i=0;i<n;i++){
                var local=Quaternion.Inverse(transform.rotation)*(terrain.transform.position+new Vector3((x+i+.5f)*unit,0,(z+j+.5f)*unit)-start);
                if(local.z> -2.3f&&local.z<20&&Mathf.Abs(local.x)<3.2f)holes[j,i]=false;
            }
            data.SetHoles(x,z,holes);
            var collision=mountain.Find("Collision").GetComponent<MeshCollider>();
            // The original collision FBX has no CPU data. Use the same cut rock as the visible surface.
            foreach(Transform t in mountain)if(t.name.StartsWith("Rock_L")){
                foreach(var filter in t.GetComponentsInChildren<MeshFilter>(true)){
                    filter.sharedMesh=Open(filter.sharedMesh,filter.transform,start);
                    if(t.name=="Rock_L0"&&filter.sharedMesh&&filter.sharedMesh.isReadable){
                        var floor=filter.gameObject.AddComponent<MeshCollider>();
                        floor.sharedMesh=filter.sharedMesh;
                        collision.enabled=false;
                    }
                }
            }
            // Unir la roca exterior al umbral. En el norte la laguna está más de un metro por debajo.
            var sill=group.Find("Umbral");
            var approach=new GameObject("Rampa del umbral"){layer=sill.gameObject.layer};
            var lower=Threshold-forward*6.2f;
            lower.y=outside;
            if(Physics.Raycast(lower+Vector3.up*2,Vector3.down,out var rock,4,~0,QueryTriggerInteraction.Ignore))
                lower.y=Mathf.Max(lower.y,rock.point.y);
            lower.y-=.06f;
            var upper=Threshold+forward*.42f+Vector3.up*.025f;
            var slope=Quaternion.LookRotation(upper-lower,Vector3.up);
            approach.transform.SetPositionAndRotation((lower+upper)*.5f-slope*Vector3.up*.18f,slope);
            approach.transform.localScale=new Vector3(6.8f,.36f,Vector3.Distance(lower,upper));
            approach.transform.SetParent(group,true);
            approach.AddComponent<MeshFilter>().sharedMesh=sill.GetComponent<MeshFilter>().sharedMesh;
            approach.AddComponent<MeshRenderer>().sharedMaterial=sill.GetComponent<MeshRenderer>().sharedMaterial;
            approach.AddComponent<BoxCollider>();
        }
        Mesh Open(Mesh mesh,Transform t,Vector3 start)
        {
            if(!mesh||!mesh.isReadable)return mesh;
            var points=mesh.vertices;
            var inv=Matrix4x4.TRS(start,transform.rotation,Vector3.one).inverse*t.localToWorldMatrix;
            for(int i=0;i<points.Length;i++)points[i]=inv.MultiplyPoint3x4(points[i]);
            var result=Instantiate(mesh);temporary.Add(result);
            for(int sub=0;sub<mesh.subMeshCount;sub++){
                var ids=mesh.GetTriangles(sub);int end=0;
                for(int i=0;i<ids.Length;i+=3){
                    var a=points[ids[i]];var b=points[ids[i+1]];var c=points[ids[i+2]];
                    var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
                    if(hi.z> -5f && lo.z<19 && lo.x<3.28f && hi.x> -3.28f && lo.y<4.46f && hi.y> -10)continue;
                    for(int k=0;k<3;k++)ids[end++]=ids[i+k];
                }
                result.SetTriangles(ids,0,end,sub,false);
            }
            return result;
        }
        void OnDestroy(){galleries.Remove(this);foreach(var asset in temporary)if(asset)Destroy(asset);}
    }
}
