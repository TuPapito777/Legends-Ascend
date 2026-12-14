using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.UI.HUD
{
    // Recorte del marco original en coordenadas de la plantilla 2172 x 724.
    // Las barras, sus máscaras y las escamas de carga mantienen sus UV originales.
    [DisallowMultipleComponent]
    public sealed class PhoenixFrameCut : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount != 4) return;
            var lo = new UIVertex();
            var hi = new UIVertex();
            mesh.PopulateUIVertex(ref lo, 0);
            mesh.PopulateUIVertex(ref hi, 2);
            mesh.Clear();
            Strip(mesh, lo, hi, 548, 301, 592);
            Strip(mesh, lo, hi, 740, 0, 301);
            Strip(mesh, lo, hi, 792, 592, 724);
        }

        static void Strip(VertexHelper mesh, UIVertex lo, UIVertex hi, float left, float top, float bottom)
        {
            int start = mesh.currentVertCount;
            for (int i = 0; i < 4; i++)
            {
                float u = i < 2 ? left / 2172f : 1;
                float v = 1 - (i == 0 || i == 3 ? bottom : top) / 724f;
                var vertex = lo;
                vertex.position.x = Mathf.Lerp(lo.position.x, hi.position.x, u);
                vertex.position.y = Mathf.Lerp(lo.position.y, hi.position.y, v);
                vertex.uv0.x = Mathf.Lerp(lo.uv0.x, hi.uv0.x, u);
                vertex.uv0.y = Mathf.Lerp(lo.uv0.y, hi.uv0.y, v);
                mesh.AddVert(vertex);
            }
            mesh.AddTriangle(start, start+1, start+2);
            mesh.AddTriangle(start+2, start+3, start);
        }
    }
}
