using UnityEngine;
using UnityEngine.UI;

// 原图的暗部作为远景。近景按自身比例排版，和它的雨、灯火、气泡共享坐标。
[RequireComponent(typeof(Image))]
public sealed class LayeredScenery : BaseMeshEffect
{
    enum Part { Hall, Shaft, Tank, West, East }
    Part part;
    RectTransform west, east;
    Vector2 previous;

    public static bool Attach(Image background, bool menu)
    {
        if (background.GetComponent<LayeredScenery>()) return true;
        var right = Resources.Load<Sprite>(menu ? "Art/UI/night_contact" : "Art/UI/shaft_east");
        var left = menu ? null : Resources.Load<Sprite>("Art/UI/shaft_west");
        if (!right || (!menu && !left)) return false;

        var layer = background.gameObject.AddComponent<LayeredScenery>();
        layer.part = menu ? Part.Hall : Part.Shaft;
        if (left) layer.west = layer.Create(left,Part.West);
        layer.east = layer.Create(right,menu ? Part.Tank : Part.East);
        layer.Fit();
        background.SetVerticesDirty();
        return true;
    }

    RectTransform Create(Sprite sprite, Part side)
    {
        var image = UiSkin.CreatePanel(transform,sprite.name,Color.white);
        image.sprite = sprite;
        image.raycastTarget = false;
        image.gameObject.AddComponent<LayeredScenery>().part = side;
        var rt = image.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(.5f,.5f);
        if (side == Part.Tank) ShiftRain.Attach(rt,72);
        LivingLayer.Add(rt,sprite.name);
        return rt;
    }

    void LateUpdate()
    {
        if (east) Fit();
    }

    void Fit()
    {
        Vector2 size = graphic.rectTransform.rect.size;
        if (size == previous || size.x < 1 || size.y < 1) return;
        previous = size;
        if (part == Part.Hall)
        {
            float side = Mathf.Max(size.y,Mathf.Min(size.y*1.14f,size.x*.565f));
            east.sizeDelta = new Vector2(side,side);
            east.anchoredPosition = new Vector2(Mathf.Max((size.x-side)*.5f,size.x*.29f-side*.30f),0);
            return;
        }
        // 两侧各占约三分之一，窄屏只裁掉外缘，不挤压中间的关卡。
        var sprite = west.GetComponent<Image>().sprite;
        float aspect = sprite.rect.width / sprite.rect.height;
        float width = Mathf.Max(size.y*aspect,size.x*.33f);
        west.sizeDelta = east.sizeDelta = new Vector2(width,width/aspect);
        west.anchoredPosition = new Vector2(-size.x*.17f-width*.5f,0);
        east.anchoredPosition = -west.anchoredPosition;
    }

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || mesh.currentVertCount != 4) return;
        var a = UIVertex.simpleVert;
        var b = UIVertex.simpleVert;
        mesh.PopulateUIVertex(ref a,0);
        mesh.PopulateUIVertex(ref b,2);
        mesh.Clear();
        // 横向分段插值只需要几对顶点，交接处不需要新材质或全屏遮罩。
        void Column(float x, float u, float opacity)
        {
            int k = mesh.currentVertCount;
            float px = Mathf.Lerp(a.position.x,b.position.x,x);
            float uv = Mathf.Lerp(a.uv0.x,b.uv0.x,u);
            Color tint = a.color;
            tint.a *= opacity;
            mesh.AddVert(new Vector3(px,a.position.y),tint,new Vector2(uv,a.uv0.y));
            mesh.AddVert(new Vector3(px,b.position.y),tint,new Vector2(uv,b.uv0.y));
            if (k==0) return;
            mesh.AddTriangle(k-2,k-1,k+1);
            mesh.AddTriangle(k+1,k,k-2);
        }
        switch(part)
        {
            case Part.Hall:
                Column(0,0,1); Column(.59f,.354f,1); Column(1,.36f,1);
                break;
            case Part.Shaft:
                Column(0,.35f,1); Column(.3f,.36f,1); Column(.7f,.63f,1); Column(1,.64f,1);
                break;
            case Part.Tank:
                Column(0,0,0); Column(.045f,.045f,.16f); Column(.13f,.13f,.9f);
                Column(.19f,.19f,1); Column(1,1,1);
                break;
            case Part.West:
                Column(0,0,1); Column(.95f,.95f,1); Column(1,1,0);
                break;
            case Part.East:
                Column(0,0,0); Column(.09f,.09f,1); Column(1,1,1);
                break;
        }
    }
}
