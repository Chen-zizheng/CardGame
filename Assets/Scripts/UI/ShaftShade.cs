using UnityEngine;
using UnityEngine.UI;

// 对应场景留白的渐隐遮光层，不盖住原画的光源。
public sealed class ShaftShade : MaskableGraphic
{
    bool map,busy;
    public static void Add(Transform parent,bool shaft=false,bool detailed=false)
    {
        var go=new GameObject("Shade",typeof(RectTransform),typeof(CanvasRenderer),typeof(ShaftShade));
        go.transform.SetParent(parent,false);
        var g=go.GetComponent<ShaftShade>();
        g.raycastTarget=false;g.map=shaft;g.busy=detailed;
        var t=g.rectTransform;
        t.anchorMin=Vector2.zero;t.anchorMax=Vector2.one;
        t.offsetMin=t.offsetMax=Vector2.zero;
    }
    protected override void OnPopulateMesh(VertexHelper v)
    {
        v.Clear();Rect r=rectTransform.rect;
        for(int i=0;i<=24;i++)for(int j=0;j<=12;j++){
            float u=i/24f,w=j/12f;
            float side=Mathf.Abs(.5f-u)*2;
            float edge=Mathf.Pow(Mathf.Abs(.5f-w)*2,4);
            float a=map?.12f+.23f*edge+.54f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,1,side)):
                .035f+(busy?.815f:.635f)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,busy?.515f:.60f,u))+.095f*edge;
            v.AddVert(new Vector2(r.xMin+u*r.width,r.yMin+w*r.height),new Color(.013f,.043f,.052f,a),Vector2.zero);
            if(i==0||j==0)continue;
            int k=v.currentVertCount-1;
            v.AddTriangle(k-14,k-13,k);v.AddTriangle(k-14,k,k-1);
        }
    }
}
