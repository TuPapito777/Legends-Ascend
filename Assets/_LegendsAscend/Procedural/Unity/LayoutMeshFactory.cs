using LegendsAscend.Procedural.Core;
using UnityEngine;
using UnityEngine.Rendering;
namespace LegendsAscend.Procedural
{
    public static class LayoutMeshFactory
    {
        public static Vector3 Vector(Point p)=>new Vector3(p.X,p.Y,p.Z);
        public static Mesh Create(MeshData data,string name)
        {
            var mesh=new Mesh { name=name,indexFormat=data.Vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16 };
            var vertices=new Vector3[data.Vertices.Count];var uv=new Vector2[vertices.Length];
            for(int i=0;i<vertices.Length;i++)vertices[i]=Vector(data.Vertices[i]);
            // Per-face world-scale projection; handles walls as well as flat floors.
            for(int i=0;i<vertices.Length;i+=4)
            {
                var u=(vertices[i+1]-vertices[i]).normalized;var v=(vertices[i+3]-vertices[i]).normalized;
                for(int j=0;j<4;j++) { var d=vertices[i+j]-vertices[i];uv[i+j]=new Vector2(Vector3.Dot(d,u),Vector3.Dot(d,v)); }
            }
            mesh.vertices=vertices;mesh.uv=uv;mesh.SetTriangles(data.Triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }
    }
}
