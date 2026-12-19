using UnityEngine;
using UnityEngine.UI;

// 一张动态网格。不生成逐滴的 GameObject，也不占用战斗的随机序列。
public sealed class ShiftRain : MaskableGraphic
{
    private int count;
    public static void Attach(RectTransform parent, int count)
    {
        if (parent.Find("ShiftRain") != null) return;
        var go = new GameObject("ShiftRain", typeof(RectTransform), typeof(CanvasRenderer), typeof(ShiftRain));
        var rain = go.GetComponent<ShiftRain>();
        rain.count = count;
        rain.raycastTarget = false;
        var rt = rain.rectTransform;
        rt.SetParent(parent,false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    bool visible = true;
    private void Update()
    {
        bool change = visible != LivingLayer.Enabled;
        visible = LivingLayer.Enabled;
        if (change || visible && Time.timeScale > .001f) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (!LivingLayer.Enabled) return;
        Rect r = rectTransform.rect;
        if (r.width < 1f || r.height < 1f) return;
        for (int i = 0; i < count; i++)
        {
            float depth = Mathf.Repeat(i * .319f, 1f);
            float fall = Mathf.Repeat(i * .7567f + Time.time * (.46f + depth * .62f), 1f);
            float x = Mathf.Repeat(i * .618034f - fall * .061f, 1f);
            Vector3 p = new Vector3(r.xMin + x * r.width, r.yMax - fall * r.height);
            Vector3 top = p + new Vector3(2f + depth * 2f, 16f + depth * 20f);
            Color32 c = new Color(.71f,.94f,1f, (.055f + depth * .16f) * Mathf.Sin(fall * Mathf.PI));
            var right = Vector3.right * (1f + .7f * depth);
            int k = mesh.currentVertCount;
            mesh.AddVert(p,c,Vector2.zero);
            mesh.AddVert(p+right,c,Vector2.zero);
            c.a = 0;
            mesh.AddVert(top+right,c,Vector2.zero);
            mesh.AddVert(top,c,Vector2.zero);
            mesh.AddTriangle(k,k+1,k+2); mesh.AddTriangle(k,k+2,k+3);
        }
    }
}
