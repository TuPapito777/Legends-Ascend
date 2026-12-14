using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.World
{
    // La envolvente lisa de las paredes deja libres los aleros al escalar.
    // Añadimos solo la superficie superior de las tejas, sin caras inferiores que bloqueen la subida.
    public sealed class AsteriaRoofs : MonoBehaviour
    {
        readonly Dictionary<Mesh,Mesh> caps=new();
        void Awake()
        {
            foreach(Transform house in transform)
            {
                var smooth=house.Find("Colision_Lisa");
                if(!smooth)continue;
                foreach(var source in house.GetComponentsInChildren<MeshCollider>(true))
                {
                    if(source.enabled || !source.sharedMesh || !source.name.EndsWith("_COL") ||
                       !source.gameObject.activeInHierarchy)continue;
                    if(!caps.TryGetValue(source.sharedMesh,out var cap))
                    {
                        source.enabled=true;
                        try { cap=Sample(source,smooth); }
                        finally { source.enabled=false; }
                        caps[source.sharedMesh]=cap;
                    }
                    if(!cap)continue;
                    var roof=new GameObject("Cubierta transitable"){layer=smooth.gameObject.layer};
                    roof.transform.SetParent(source.transform,false);
                    roof.AddComponent<MeshCollider>().sharedMesh=cap;
                }
            }
        }

        static Mesh Sample(MeshCollider source, Transform frame)
        {
            // Un muestreo por modelo en el espacio de su colisión. También funciona sin Read/Write en build.
            var bounds=source.bounds;
            float span=Mathf.Max(bounds.size.x,bounds.size.z)*.75f;
            const float step=.17f;
            int n=Mathf.CeilToInt(span/step)*2+1;
            var points=new List<Vector3>();
            var indices=new List<int>();
            var grid=new int[n*n];
            var origin=bounds.center+Vector3.up*(bounds.extents.y+1f);
            var inv=source.transform.worldToLocalMatrix;
            int centre=n/2;
            void Face(int i,int j,int k)
            {
                if(grid[i]!=0 && grid[j]!=0 && grid[k]!=0)
                {
                    indices.Add(grid[i]-1);indices.Add(grid[j]-1);indices.Add(grid[k]-1);
                }
            }
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                var ray=new Ray(origin+frame.rotation*new Vector3((x-centre)*step,0,(z-centre)*step),Vector3.down);
                int i=z*n+x;
                if(source.Raycast(ray,out var hit,1f+bounds.size.y*.58f) && hit.normal.y>.12f)
                {
                    points.Add(inv.MultiplyPoint3x4(hit.point+Vector3.up*.07f));
                    grid[i]=points.Count;
                }
            }
            // Extender la última muestra hasta el canto para no dejar huecos de una celda.
            int measured=points.Count;
            for(int z=1;z<n-1;z++)for(int x=1;x<n-1;x++)
            {
                int i=z*n+x;
                if(grid[i]!=0)continue;
                float y=float.NegativeInfinity;
                for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
                {
                    int other=grid[i+dz*n+dx];
                    if(other>0 && other<=measured)y=Mathf.Max(y,source.transform.TransformPoint(points[other-1]).y);
                }
                if(float.IsNegativeInfinity(y))continue;
                var edge=origin+frame.rotation*new Vector3((x-centre)*step,0,(z-centre)*step);
                edge.y=y;
                points.Add(inv.MultiplyPoint3x4(edge));
                grid[i]=points.Count;
            }
            for(int z=1;z<n;z++)for(int x=1;x<n;x++)
            {
                int i=z*n+x;
                if(grid[i-1]!=0 && grid[i-n]!=0)
                {
                    Face(i-n-1,i-1,i-n);Face(i,i-n,i-1);
                }
                else { Face(i-n-1,i-1,i);Face(i-n-1,i,i-n); }
            }
            if(indices.Count==0)return null;
            var cap=new Mesh{name="Tejas "+source.sharedMesh.name};
            cap.SetVertices(points);
            cap.SetTriangles(indices,0);
            return cap;
        }
        void OnDestroy(){foreach(var mesh in caps.Values)if(mesh)Destroy(mesh);}
    }
}
