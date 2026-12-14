using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Hielo
{
    // Una malla por sala. Cada cara visible coincide con la caja que usa el motor.
    public sealed class CavePlatforms : MonoBehaviour
    {
        public Material surface;
        Mesh mesh;
        void Awake()
        {
            var vertices=new List<Vector3>();
            var triangles=new List<int>();
            var colors=new List<Color32>();
            var axis=new[]{Vector3.right,Vector3.up,Vector3.forward};
            bool ice=surface.shader.name.Contains("Hielo");
            foreach(var box in GetComponentsInChildren<BoxCollider>(true))
            {
                var m=transform.worldToLocalMatrix*box.transform.localToWorldMatrix*Matrix4x4.Scale(box.size*.5f);
                for(int i=0;i<3;i++)for(int sign=-1;sign<=1;sign+=2)
                {
                    var normal=axis[i]*sign;
                    var a=axis[(i+1)%3]*sign;
                    var b=axis[(i+2)%3];
                    int j=vertices.Count;
                    void Corner(Vector3 p)
                    {
                        vertices.Add(m.MultiplyPoint3x4(p));
                        float k=p.y>0 ? (normal.y>0?1f:.64f) : .17f;
                        colors.Add((Color32)(ice?new Color(.055f*k,.19f*k,.39f*k,.9f):new Color(.23f*k,.16f*k,.075f*k,.9f)));
                    }
                    Corner(normal-a-b);Corner(normal+a-b);Corner(normal+a+b);Corner(normal-a+b);
                    triangles.Add(j);triangles.Add(j+1);triangles.Add(j+2);
                    triangles.Add(j);triangles.Add(j+2);triangles.Add(j+3);
                }
            }
            mesh=new Mesh{name="Caras de los bloques"};
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial=surface;
        }

        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
