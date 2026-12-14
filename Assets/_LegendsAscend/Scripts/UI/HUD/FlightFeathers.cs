using UnityEngine;
using UnityEngine.UI;
namespace LegendsAscend.UI.HUD
{
 public sealed class FlightFeathers:MaskableGraphic
 {
    public Personajes.PhoenixFlight flight;
    int previous=-1;
    void Update()
    {
        int amount=flight?Mathf.RoundToInt(flight.Energy):0;
        if(amount!=previous){previous=amount;SetVerticesDirty();}
    }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var rect=rectTransform.rect;
        float unit=rect.width/10f;
        for(int j=0;j<10;j++)
        {
            Vector2 p=new Vector2(rect.xMin+j*unit,rect.yMin+rect.height*.13f);
            float k=Mathf.Clamp01(previous*.1f-j);
            Color baseColor=Color.Lerp(new Color(.16f,.09f,.24f),new Color(.63f,.19f,.97f),k);
            Color edge=Color.Lerp(new Color(.37f,.33f,.49f),new Color(.65f,.94f,1),k);
            int start=mesh.currentVertCount;
            for(int i=0;i<=10;i++){
                float t=i*.1f;
                float width=Mathf.Sin(t*Mathf.PI)*.285f;
                Vector2 q=p+new Vector2(unit*(.05f+.97f*t),rect.height*(.72f*t+.095f*Mathf.Sin(t*Mathf.PI)));
                mesh.AddVert(q+Vector2.up*rect.height*width,edge,Vector2.zero);
                mesh.AddVert(q,baseColor,Vector2.zero);
                mesh.AddVert(q-Vector2.up*rect.height*width*(i==4||i==7?.26f:.82f),edge,Vector2.zero);
                if(i==0)continue;
                for(int b=0;b<2;b++){
                    int a=start+(i-1)*3+b;
                    mesh.AddTriangle(a,a+3,a+1);mesh.AddTriangle(a+1,a+3,a+4);
                }
            }
        }
    }
 }
}
