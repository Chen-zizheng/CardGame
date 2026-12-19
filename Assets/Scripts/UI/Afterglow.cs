using UnityEngine;
using UnityEngine.UI;

// Keep the room visible around the heading. The soft ends have no rectangular frame.
public sealed class Afterglow : MaskableGraphic
{
    static readonly Color32 Ink=new Color32(3,14,18,255);

    public static void Behind(Transform parent,float w,float h)
    {
        var box=SalvageLayout.Box(parent,"Shadow",0,0,w,h);
        box.gameObject.AddComponent<Afterglow>().raycastTarget=false;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var size=rectTransform.rect.size;
        const int steps=24;
        for(int y=0;y<=steps;y++)
        for(int x=0;x<=steps;x++)
        {
            float u=(float)x/steps-.5f,v=(float)y/steps-.5f;
            float a=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,.5f,Mathf.Abs(u)));
            float b=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.21f,.5f,Mathf.Abs(v)));
            Color c=Ink;
            c.a=.88f*a*b;
            int k=mesh.currentVertCount;
            mesh.AddVert(new Vector2(u*size.x,v*size.y),c,Vector2.zero);
            if(x==0 || y==0)continue;
            mesh.AddTriangle(k-steps-2,k-1,k);
            mesh.AddTriangle(k-steps-2,k,k-steps-1);
        }
    }
}
