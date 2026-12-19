using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Sprites;

// Reuse the visible sprite's atlas region, including its alpha. No texture readback.
public sealed class ClearDissolve : MaskableGraphic
{
    Sprite picture;
    Vector4 uv;
    bool scatter, sparks;
    ClearDissolve embers;
    float progress;
    public override Texture mainTexture => picture ? picture.texture : base.mainTexture;

    public static ClearDissolve Begin(Image actor)
    {
        if(!actor || !actor.sprite)return null;
        var layer=new GameObject("Drift",typeof(RectTransform),typeof(ClearDissolve)).GetComponent<ClearDissolve>();
        layer.raycastTarget=false;
        layer.picture=actor.sprite;
        layer.uv=DataUtility.GetOuterUV(layer.picture);
        layer.color=actor.color;
        layer.scatter=LivingLayer.Enabled;
        var src=actor.rectTransform;
        var rect=layer.rectTransform;
        rect.SetParent(src.parent,false);
        rect.SetSiblingIndex(src.GetSiblingIndex()+1);
        rect.anchoredPosition=src.anchoredPosition;
        rect.localRotation=src.localRotation;
        rect.localScale=src.localScale;
        Vector2 size=layer.picture.rect.size;
        rect.sizeDelta=size*Mathf.Min(src.rect.width/size.x,src.rect.height/size.y);
        if(layer.scatter)
        {
            var dust=SalvageLayout.Box(rect,"Embers",0,0,rect.sizeDelta.x,rect.sizeDelta.y);
            layer.embers=dust.gameObject.AddComponent<ClearDissolve>();
            layer.embers.raycastTarget=false;
            layer.embers.picture=CardMotes.SoftSprite();
            layer.embers.sparks=true;
        }
        actor.gameObject.SetActive(false);
        return layer;
    }

    public void Advance(float value)
    {
        progress=Mathf.Clamp01(value);
        if(embers)embers.Advance(progress);
        SetVerticesDirty();
    }

    static float Noise(int index)
    {
        unchecked
        {
            uint a=(uint)index+0x9e3779b9u;
            a=(a^(a>>16))*0x7feb352du;
            a=(a^(a>>15))*0x846ca68bu;
            return (a^(a>>16))/4294967296f;
        }
    }

    void Embers(VertexHelper vh)
    {
        var size=rectTransform.rect.size;
        for(int i=0;i<92;i++)
        {
            float x=Noise(i)-.5f,y=Noise(i+217)-.5f;
            float age=(progress-.1f-(.5f-y)*.34f-Noise(i+410)*.13f)/.43f;
            if(age<=0 || age>=1)continue;
            float k=Mathf.Sin(Mathf.PI*age);
            float drift=Noise(i+870);
            var position=new Vector2(x*size.x*.7f+age*age*(drift-.32f)*119,
                y*size.y*.68f+age*(48+drift*112));
            float r=(5+drift*14)*k;
            var col=Color.Lerp(SalvageLayout.Gold,SalvageLayout.Green,drift*drift);
            col.a=k;
            int n=vh.currentVertCount;
            vh.AddVert(position+new Vector2(-r,-r),col,Vector2.zero);
            vh.AddVert(position+new Vector2(-r,r),col,Vector2.up);
            vh.AddVert(position+new Vector2(r,r),col,Vector2.one);
            vh.AddVert(position+new Vector2(r,-r),col,Vector2.right);
            vh.AddTriangle(n,n+1,n+2);
            vh.AddTriangle(n,n+2,n+3);
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if(sparks){ Embers(vh);return; }
        int n=scatter?92:1;
        Vector2 size=rectTransform.rect.size;
        Vector2 step=size/n;
        Vector2 duv=new Vector2(uv.z-uv.x,uv.w-uv.y)/n;
        for(int y=0;y<n;y++)
        for(int x=0;x<n;x++)
        {
            // Fixed grain per tile so opening a reward consumes no gameplay random numbers.
            float grain=Noise(y*n+x);
            float delay=.48f*(1-(float)y/n)+.07f*grain+.045f*Mathf.Sin(x*.16f+y*.08f);
            float f=scatter?Mathf.Clamp01((progress-delay)/.37f):progress;
            if(f>=1)continue;
            Vector2 a=new Vector2((x+.5f)*step.x,(y+.5f)*step.y)-size*.5f;
            if(scatter)a+=new Vector2((grain-.29f)*88,44+96*grain)*f*f;
            Vector2 h=step*(scatter?.5f*(1-f*f):.5f);
            Vector2 tex=new Vector2(uv.x+x*duv.x,uv.y+y*duv.y);
            var col=Color.Lerp(color,new Color32(255,215,146,255),f);
            col.a*=scatter?(1-f)*(1-f):1-f;
            int k=vh.currentVertCount;
            vh.AddVert(a-h,col,tex);
            vh.AddVert(a+new Vector2(-h.x,h.y),col,tex+new Vector2(0,duv.y));
            vh.AddVert(a+h,col,tex+duv);
            vh.AddVert(a+new Vector2(h.x,-h.y),col,tex+new Vector2(duv.x,0));
            vh.AddTriangle(k,k+1,k+2);
            vh.AddTriangle(k,k+2,k+3);
        }
    }
}
