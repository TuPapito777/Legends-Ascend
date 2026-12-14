using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LineaGuia : MaskableGraphic
    {
        GuiaCuevas guide;
        Vector2 origin;
        float scale;
        internal void Draw(GuiaCuevas value,Vector2 zero,float units)
        {
            if (guide == null && value == null) return;
            guide = value;
            origin = zero;
            scale = units;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (guide == null) return;
            var points = guide.Points;
            for (int layer=0; layer<2; layer++)
            {
                Color32 tint = layer == 0 ? new Color32(45,21,6,215) : new Color32(255,211,91,255);
                for (int i=1;i<points.Count;i++)
                {
                    var a = origin + points[i-1]*scale;
                    var b = origin + points[i]*scale;
                    var u = (b-a).normalized;
                    if (u == Vector2.zero) continue;
                    var v = new Vector2(-u.y,u.x) * (layer == 0 ? 3.4f : 1.8f);
                    a -= u; b += u;
                    int k = vh.currentVertCount;
                    vh.AddVert(a-v,tint,Vector2.zero); vh.AddVert(a+v,tint,Vector2.zero);
                    vh.AddVert(b+v,tint,Vector2.zero); vh.AddVert(b-v,tint,Vector2.zero);
                    vh.AddTriangle(k,k+1,k+2); vh.AddTriangle(k,k+2,k+3);
                }
            }
        }
    }
}
