using UnityEngine;
using UnityEngine.UI;

// 操作台上的铜饰、卡框和玻璃罐。只绘图，不参与点击和战斗计时。
public sealed class InstrumentFace : MaskableGraphic
{
    public enum Style { Dial, Back, Card, Vessel, Readout, Charge }
    Style style;
    Color tone;
    bool focused, available=true, low;
    int cells, lit, spending;
    float level=1, trail=1, nextFrame;
    VertexHelper mesh;
    static readonly Color Ink = new Color32(7,18,23,255);
    static readonly Color Dark = new Color32(14,35,39,255);
    static readonly Color Brass = new Color32(172,126,69,255);
    static readonly Color Light = new Color32(255,221,157,255);
    static readonly Color Oxide = new Color32(69,50,37,255);
    static readonly Color Glass = new Color32(187,255,247,255);

    public static InstrumentFace Add(Transform parent,Style kind,Color color)
    {
        var go=new GameObject(kind+"Trim",typeof(RectTransform),typeof(CanvasRenderer),typeof(InstrumentFace));
        go.transform.SetParent(parent,false);
        UiSpecApply.Stretch(go);
        var f=go.GetComponent<InstrumentFace>();
        f.raycastTarget=false;
        f.style=kind;
        f.tone=color;
        return f;
    }

    public void Card(Color c,bool hot,bool ready)
    {
        if (tone==c && focused==hot && available==ready) return;
        tone=c; focused=hot; available=ready;
        SetVerticesDirty();
    }
    public void Charge(int count,int current,int expense)
    {
        if (cells==count && lit==current && spending==expense) return;
        cells=count;lit=current;spending=expense;
        SetVerticesDirty();
    }
    public void Fill(float current,bool first)
    {
        if (!first && Mathf.Approximately(level,current)) return;
        if (first || current>level || !LivingLayer.Enabled) trail=current;
        level=current;
        low=level<=.25f && level>0;
        SetVerticesDirty();
    }

    void Update()
    {
        if (style!=Style.Vessel) return;
        if (trail>level)
        {
            trail=LivingLayer.Enabled ? Mathf.MoveTowards(trail,level,Time.unscaledDeltaTime*.62f) : level;
            SetVerticesDirty();
        }
        if (!LivingLayer.Enabled)
        {
            if (nextFrame>0) { nextFrame=0; SetVerticesDirty(); }
            return;
        }
        if (Time.time<nextFrame) return;
        nextFrame=Time.time+.042f;
        SetVerticesDirty();
    }

    static Color Alpha(Color c,float a) { c.a=a; return c; }
    void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color bottom,Color top)
    {
        int i=mesh.currentVertCount;
        mesh.AddVert(a,bottom,Vector2.zero);mesh.AddVert(b,top,Vector2.zero);
        mesh.AddVert(c,top,Vector2.zero);mesh.AddVert(d,bottom,Vector2.zero);
        mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
    }
    void Bar(float x,float y,float w,float h,Color c)
    {
        Quad(new Vector2(x,y),new Vector2(x,y+h),new Vector2(x+w,y+h),new Vector2(x+w,y),c,c);
    }
    void Bevel(float x,float y,float w,float h,float cut,Color bottom,Color top)
    {
        float l=x-w*.5f,r=x+w*.5f,b=y-h*.5f,t=y+h*.5f;
        var a=Color.Lerp(bottom,top,cut/h);
        var z=Color.Lerp(top,bottom,cut/h);
        Quad(new Vector2(l+cut,b),new Vector2(l,b+cut),new Vector2(r,b+cut),new Vector2(r-cut,b),bottom,a);
        Quad(new Vector2(l,b+cut),new Vector2(l,t-cut),new Vector2(r,t-cut),new Vector2(r,b+cut),a,z);
        Quad(new Vector2(l,t-cut),new Vector2(l+cut,t),new Vector2(r-cut,t),new Vector2(r,t-cut),z,top);
    }
    void Disk(float x,float y,float rx,float ry,Color center,Color edge,int n=16)
    {
        int k=mesh.currentVertCount;
        mesh.AddVert(new Vector2(x,y),center,Vector2.zero);
        for (int i=0;i<n;++i)
        {
            float a=i*2*Mathf.PI/n;
            mesh.AddVert(new Vector2(x+rx*Mathf.Cos(a),y+ry*Mathf.Sin(a)),edge,Vector2.zero);
            if(i>0) mesh.AddTriangle(k,k+i+1,k+i);
        }
        mesh.AddTriangle(k,k+1,k+n);
    }
    void Stud(float x,float y)
    {
        Disk(x,y,3.8f,3.8f,Ink,Ink,8);
        Disk(x,y,2.7f,2.7f,Light,Brass,8);
        Bar(x-1.6f,y-.5f,3.2f,1,Oxide);
    }
    void Panel(float w,float h)
    {
        Bevel(0,0,w,h,13,Oxide,Brass);
        Bevel(0,0,w-3,h-3,12,Alpha(Ink,.97f),Dark);
        Bar(-w/2+20,h/2-2,w-40,1.3f,Alpha(Light,.6f));
        Stud(-w/2+12,h/2-13); Stud(w/2-12,h/2-13);
        Bar(-w/2+15,-h/2+6,w-30,1,Alpha(tone,.48f));
        Disk(0,-h/2+6,5,3,Light,Brass,4);
    }

    void Print()
    {
        Color trim=available ? tone : Color.Lerp(tone,Dim,.66f);
        if(style==Style.Back)
        {
            if (focused)
            {
                Bevel(0,0,184,244,14,trim,Light);
                Bevel(0,0,181,241,13,Ink,Ink);
            }
            Bevel(0,0,176,236,12,Oxide,Light);
            Bevel(0,0,173,233,11,Ink,Dark);
            Bevel(0,0,166,226,9,Color.Lerp(Ink,trim,.28f),trim);
            Bevel(0,0,163,223,8,Ink,Ink);
            Bevel(0,-65,162,92,7,Ink,Color.Lerp(Ink,trim,.17f));
            return;
        }
        Bar(-80,-24,160,1.6f,trim);
        Bar(-64,-60,128,1,Alpha(trim,.5f));
        Disk(0,-60,9,4,Ink,Ink,4);
        Disk(0,-60,5,3,Light,trim,4);
        for (int side=-1;side<=1;side+=2)
        {
            Stud(76*side,-105);
            Bar(83*side-1,-44,2,68,trim);
        }
        // 上角的费用和类型各有独立底色，和插画亮度无关。
        Bevel(52,94,58,27,6,Ink,Brass);
        Bevel(52,94,55,24,5,Ink,Dark);
        Disk(-64,95,25,25,Ink,Oxide,32);
        Disk(-64,95,23,23,Light,Brass,32);
        Disk(-64,95,21,21,Ink,Dark,32);
        Disk(-64,95,18,18,Color.Lerp(trim,Color.white,.58f),trim,32);
        Disk(-64,107,9,3,Alpha(Color.white,.52f),Alpha(Color.white,0));
    }
    static readonly Color Dim=new Color32(131,151,154,255);
    void Meter()
    {
        if (cells<=0) return;
        float step=Mathf.Min(42,rectTransform.rect.width/cells);
        for (int i=0;i<cells;++i)
        {
            bool on=i<lit;
            bool pending=on && i>=lit-spending;
            Color c=pending ? Light : tone;
            float x=(i-(cells-1)*.5f)*step;
            if(on) Disk(x,0,step*.8f,26,Alpha(c,.21f),Alpha(c,0));
            Disk(x,0,step*.46f,16,Brass,Brass,4);
            Disk(x,0,step*.41f,14,Ink,Ink,4);
            Disk(x,0,step*.33f,11,on?Color.white:Dark,on?c:Dim,4);
            if (pending) Bar(x-step*.24f,-1,step*.48f,2,Oxide);
        }
    }

    void Cylinder()
    {
        float t=LivingLayer.Enabled ? Time.time : 0;
        const float bottom=-140, span=280;
        float top=bottom+span*level;
        Color fluid=low ? Color.Lerp(tone,Light,.24f) : tone;
        Bevel(0,0,84,310,11,Brass,Oxide);
        Bevel(0,0,80,304,10,Ink,Dark);
        if (trail>level) Bar(-34,top,68,(trail-level)*span,Alpha(Light,.72f));
        if (level>0)
        {
            Quad(new Vector2(-34,bottom),new Vector2(-34,top),new Vector2(34,top),new Vector2(34,bottom),
                Color.Lerp(Ink,fluid,.36f),fluid);
            for (int i=0;i<13;i++)
            {
                float p=Mathf.Repeat(i*.681f+t*(.09f+.017f*(i%4)),1);
                float y=bottom+span*p;
                if (y>top-6 || y<bottom+4) continue;
                float x=(i*17%47)-23+Mathf.Sin(t*1.6f+i)*2.5f;
                float r=1.5f+i%3;
                Disk(x,y,r,r,Alpha(fluid,.06f),Alpha(Color.white,.56f),9);
                Disk(x-.6f,y+.7f,.8f,.8f,Glass,Glass,6);
            }
            Disk(0,top,34,4,Glass,fluid,32);
            Bar(-34,top-1,68,2,Alpha(Color.white,.8f));
        }
        for(int s=-1;s<=1;s+=2)
        {
            Bar(s*36-1,-142,2,284,Alpha(Glass,.52f));
            Bar(s*31-3,-141,6,282,Alpha(Ink,.27f));
            Bar(s*44-1,-148,3,296,Brass);
            Bar(s*44,-145,1,290,Light);
            float y=s*149;
            Bevel(0,y,101,21,5,Oxide,Light);
            Bevel(0,y,98,17,4,Oxide,Brass);
            Bar(-47,y+4,94,1.5f,Light);
            Bar(-47,y-6,94,2,Ink);
            Stud(-37,y);Stud(37,y);
            Bevel(0,y,45,11,4,Oxide,Ink);
            Bar(-16,y-1.5f,32,3,low?Light:tone);
        }
        Bar(-26,-137,6,274,Alpha(Color.white,.15f));
        Bar(-24,-130,1.4f,258,Alpha(Color.white,.44f));
        for(int i=1;i<20;i++)
        {
            float w=i%5==0?22:i%2==0?12:7;
            float y=bottom+span*i/20;
            Bar(32-w,y-1,w,2,Alpha(Ink,.69f));
            Bar(32-w,y,w,1.25f,Alpha(Light,.84f));
        }
        if (low) Disk(0,-149,35,18,Alpha(new Color(1,.24f,.1f),.5f+.25f*Mathf.Sin(t*5)),Alpha(Brass,0));
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();mesh=vh;
        switch(style)
        {
            case Style.Back:
            case Style.Card: Print();break;
            case Style.Dial:
                Disk(0,0,58,58,Light,Oxide,64);
                Disk(0,0,55,55,Oxide,Light,64);
                Disk(0,0,52,52,Dark,Ink,64);
                for (int i=0;i<50;i++)
                {
                    float a=2*Mathf.PI*i/50;
                    float r=i%5==0?1.8f:.9f;
                    Disk(47*Mathf.Sin(a),47*Mathf.Cos(a),r,r,Light,Brass,6);
                }
                Disk(0,0,32,32,Dark,Brass,48);
                Disk(0,0,31,31,Dark,Ink,48);
                break;
            case Style.Charge: Meter();break;
            case Style.Readout: Panel(rectTransform.rect.width,rectTransform.rect.height);break;
            case Style.Vessel: Cylinder();break;
        }
        mesh=null;
    }
}
