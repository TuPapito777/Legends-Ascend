using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LegendsAscend.Hielo.Editor
{
    // La galería cambia de posición al cargar. Conservar las mallas locales en la copia
    // de Play/Build para que los renderers sigan a los colliders al conectar la entrada.
    public sealed class AsteriaCaveSceneProcessor : IProcessSceneWithReport
    {
        public int callbackOrder => -10000;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (scene.name != "Asteria_Mundo") return;
            foreach(var root in scene.GetRootGameObjects())
            foreach(var zone in root.GetComponentsInChildren<HieloCaveZone>(true))
                AddPlatforms(zone);
            foreach (var root in scene.GetRootGameObjects())
            foreach (var passage in root.GetComponentsInChildren<AsteriaCavePassage>(true))
            {
                if (!passage.destinationContent) continue;
                foreach (var renderer in passage.destinationContent.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var go = renderer.gameObject;
                    const StaticEditorFlags baked = StaticEditorFlags.BatchingStatic |
                        StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic;
                    var flags = GameObjectUtility.GetStaticEditorFlags(go);
                    if ((flags & baked) != 0)
                        GameObjectUtility.SetStaticEditorFlags(go, flags & ~baked);
                }
            }
        }

        static void AddPlatforms(HieloCaveZone zone)
        {
            var content=zone.transform.Find("Contenido");
            if(!content || content.GetComponentInChildren<CavePlatforms>(true))return;
            var stone=content.Find("Roca");
            if(!stone)return;
            foreach(Transform entry in content)
            {
                const string prefix="Llegada_Sala_";
                if(!entry.name.StartsWith(prefix) || !int.TryParse(entry.name.Substring(prefix.Length),out int id))continue;
                var heart=content.Find("Corazon_Hielo_"+id);
                var exit=zone.transform.Find("Salida_Cueva_"+id);
                if(!heart || !exit)continue;
                var layout=LegendsAscend.Hielo.EditorTools.HieloCaveLayout.RestoreHall(id,entry.position,heart.position,exit.position.y);
                var root=new GameObject("Plataformas lisas");
                root.SetActive(false);
                root.transform.SetParent(content,false);
                var rock=stone.GetComponentInChildren<MeshRenderer>(true);
                void Block(string role,Vector3 top,Vector3 axis,float rx,float rz,float height)
                {
                    var obj=new GameObject(role){layer=rock.gameObject.layer};
                    obj.transform.SetParent(root.transform,false);
                    obj.transform.SetPositionAndRotation(top-Vector3.up*(height*.5f),
                        Quaternion.LookRotation(Vector3.Cross(axis,Vector3.up)));
                    obj.AddComponent<BoxCollider>().size=new Vector3(2*rx,height,2*rz);
                }
                foreach(var p in layout.Solids)
                {
                    if(p.Box || p.Role=="screen")continue;
                    var axis=Quaternion.AngleAxis(-p.Rot*Mathf.Rad2Deg,Vector3.up)*layout.Axis;
                    float pad=p.Role=="stair" ? .56f : .82f;
                    var top=layout.ToWorld(p.Cu,p.Cw,p.Top+.17f);
                    Block(p.Role,top,axis,p.Rx+pad,p.Rz+pad,top.y-layout.F+layout.PitDepth+1.5f);
                }
                foreach(var step in layout.ReturnLedges())
                    Block("Retorno",step+Vector3.up*.12f,layout.Axis,1.1f,2.05f,layout.DropHeight+.65f);
                root.AddComponent<CavePlatforms>().surface=rock.sharedMaterial;
                root.SetActive(true);
                return;
            }
        }
    }
}
