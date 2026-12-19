using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 时间轴那条「嵌在台面里的玻璃带」—— 整块用一个 mesh 画。
///
/// 为什么不用几十个 Image 拼：
///   RectTransform 只能平移 / 旋转 / 缩放，切不出「上窄下宽」的梯形；
///   相机又是 Screen Space Overlay，没有透视投影，绕 X 轴转也变不出透视。
/// 所以这里直接生成顶点：v = 0 是底边（宽），v = 1 是顶边（宽 × taper）。
/// 槽底 / 十格玻璃 / 斜划线 / 槽口上唇 / 「现在」线 / 双方占位方块，全在这一个 mesh 里。
/// 方块的颜色每帧由 CombatView.FillTrack 塞进 SetBlocks。
/// </summary>
public class BandMesh : MaskableGraphic
{
    public int slotCount = 10;
    public float slotW = 150f;

    /// <summary>顶边宽 / 底边宽。参考图量出来是 1448 / 1528 ≈ 0.948：幅度很小，读起来是「俯视」而不是「歪」。</summary>
    public float taper = 0.948f;


    public Color nowColor = new Color(0.86f, 1f, 0.97f, 0.92f);

    /// <summary>命中格（-1 = 没有）。带子里被方块和字占满了，所以只把这一格的上唇烧红。</summary>
    public Color hotLipColor = new Color(1f, 0.34f, 0.38f, 0.90f);
    public Color hotEdgeColor = new Color(1f, 0.70f, 0.66f, 0.80f);

    public struct Block
    {
        public float t0;      // 起始格（可以是小数：格子边界上）
        public float t1;      // 结束格
        public Color color;
        public bool enemy;
    }

    private readonly List<Block> blocks = new List<Block>();

    /// <summary>液体流动的相位（秒）。由 CombatView 每帧喂当前时间，格子里才会「淌」。</summary>
    public float flowTime;

    /// <summary>关掉就是静态液面（截图 / 验收时对比用）。</summary>
    public bool animateFlow = true;

    /// <summary>每帧喂一次时间；变了才重画顶点（流动是靠顶点重算做的，没有 shader）。</summary>
    public void SetFlowTime(float t)
    {
        if(t>=flowTime && t-flowTime<1f/61f)return;
        carry+=Mathf.Clamp(t-flowTime,0,.0667f);
        while(carry>=StepTime){red.Advance();blue.Advance();carry-=StepTime;}
        flowTime = t;
        SetVerticesDirty();
    }

    /// <summary>命中格：-1 表示没有。改了才重建顶点。</summary>
    public int hotCell = -1;

    public void SetHotCell(int cell)
    {
        if (hotCell == cell) return;
        hotCell = cell;
        SetVerticesDirty();
    }

    public void SetBlocks(List<Block> src)
    {
        bool same=src!=null && src.Count==blocks.Count;
        if(same)
        {
            for(int i=0;i<blocks.Count;i++)
            {
                var a=blocks[i];var b=src[i];
                if(a.t0==b.t0 && a.t1==b.t1 && a.color==b.color && a.enemy==b.enemy)continue;
                same=false;break;
            }
        }
        if(same)return;
        if(animateFlow && src!=null)
        {
            foreach(var next in src)
            {
                bool newAction=true;
                foreach(var old in blocks)
                    if(old.enemy==next.enemy && old.color==next.color && old.t0>=next.t0 &&
                        old.t0-next.t0<=1 && old.t1>=next.t1 && old.t1-next.t1<=1)
                    {newAction=false;break;}
                if(newAction)(next.enemy?red:blue).Drop(next.t1-.28f,225);
            }
        }
        blocks.Clear();
        if (src != null) blocks.AddRange(src);
        SetVerticesDirty();
    }

    private float H
    {
        get { return rectTransform != null && rectTransform.rect.height > 1f ? rectTransform.rect.height : 88f; }
    }

    /// <summary>v 处的宽度缩放：0 底边 → 1 顶边。</summary>
    private float ScaleAt(float v) { return Mathf.Lerp(1f, taper, v); }

    /// <summary>带子坐标 (t, v) → 本地坐标。t 的单位是「格」，0..slotCount；v 是 0..1。</summary>
    public Vector2 Pt(float t, float v)
    {
        float w = ScaleAt(v);
        return new Vector2((t - slotCount * 0.5f) * slotW * w, (v - 0.5f) * H);
    }

    /// <summary>只取 x：给带子外面的命中三角 / 标注对位用。</summary>
    public float XAt(float t, float v)
    {
        return (t - slotCount * 0.5f) * slotW * ScaleAt(v);
    }

    // 顶部刻度占 28%，敌方在中排，我方在下排，共用同一列判定。
    public static float Lane(bool enemy) => enemy ? .545f : .19f;
    public static float LaneOffset(bool enemy,float height) => (Lane(enemy)-.5f)*height;

    // Two shallow-water strips. Keep the simulation on a fixed time step
    // and sample it in slot coordinates so stretching the canvas is harmless.
    const int Samples=200;
    const float StepTime=1f/120;
    sealed class Water
    {
        readonly float[] height=new float[Samples+1],speed=new float[Samples+1];
        public void Drop(float x,float power)
        {
            int m=Mathf.Clamp(Mathf.RoundToInt(x*20),0,Samples);
            for(int i=Mathf.Max(0,m-7);i<=Mathf.Min(Samples,m+7);i++)
            {
                float q=(i-m)*.44f;
                speed[i]=Mathf.Clamp(speed[i]+power*(1-q*q)*Mathf.Exp(-q*q*.5f),-245,245);
            }
        }
        public void Advance()
        {
            for(int i=0;i<=Samples;i++)
            {
                float lap=height[i==0?1:i-1]+height[i==Samples?Samples-1:i+1]-2*height[i];
                speed[i]=(speed[i]+lap*63f)*.979f;
            }
            for(int i=0;i<=Samples;i++)
                height[i]=Mathf.Clamp(height[i]+speed[i]*StepTime,-6.8f,6.8f)*.994f;
        }
        public float At(float x)
        {
            float p=Mathf.Clamp(x*20,0,Samples);
            int i=Mathf.Min((int)p,Samples-1);
            return Mathf.Lerp(height[i],height[i+1],p-i);
        }
    }
    readonly Water red=new Water(),blue=new Water();
    float carry;
    int lastTick=-1;
    public void ReadTime(int tick)
    {
        if(lastTick==tick)return;
        if(lastTick>=0 && animateFlow)
        {
            blue.Drop(.12f,-203);
            red.Drop(.13f,-177);
        }
        lastTick=tick;
    }
    float Surface(float x,float phase,float volume)
    {
        float t=animateFlow?flowTime:0;
        float waves=animateFlow?(phase<3?red:blue).At(x):0;
        float swell=2.05f*Mathf.Sin(2.16f*x-t*2.7f+phase)+
            1.24f*Mathf.Sin(4.77f*x+t*3.86f+phase)+.58f*Mathf.Sin(10.43f*x-6.1f*t+phase);
        return (waves+swell)*volume/H;
    }

    private void Bubble(VertexHelper vh,float x,float y,float radius,Color tint,float alpha)
    {
        var p=Pt(x,y);
        int start=vh.currentVertCount;
        vh.AddVert(p,Alpha(tint,.07f*alpha),Vector2.zero);
        for(int i=0;i<10;i++)
        {
            float a=i*.628319f;
            Vector2 dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            vh.AddVert(p+dir*radius,Alpha(tint,(.42f+.28f*dir.y)*alpha),Vector2.zero);
            vh.AddTriangle(start,start+i+1,start+(i+1)%10+1);
        }
        var q=p+new Vector2(-.34f,.52f)*radius;
        var h=Vector2.right*radius*.39f;
        var v=Vector2.up*radius*.29f;
        AddQuad(vh,q-h,q-v,q+h,q+v,Alpha(Color.white,alpha*.95f));
    }

    private void Liquid(VertexHelper vh,Block b,float clock)
    {
        float px=1/H, dx=1/slotW;
        float l=b.t0+dx*3.3f,r=b.t1-dx*3.3f;
        if(l>=r)return;
        float mid=Lane(b.enemy),phase=b.enemy?1.6f:4.7f;
        float bot=mid-.162f, top=mid+.127f;
        int n=Mathf.CeilToInt((r-l)*26);
        var body=b.color;
        var bottom=Color.Lerp(body,new Color32(7,20,27,255),.52f);
        var bright=Color.Lerp(body,Color.white,.36f);
        var crest=Color.Lerp(body,Color.white,.82f);
        float x=l,y=Mathf.Min(mid+.171f,top+Surface(l,phase,1)+2*px);
        for(int k=1;k<=n;k++)
        {
            float u=(float)k/n;
            float xx=Mathf.Lerp(l,r,u);
            float yy=Mathf.Min(mid+.171f,top+Surface(xx,phase,1)+2*px*Mathf.Pow(Mathf.Abs(u*2-1),9));
            float strength=Mathf.Pow(Mathf.Max(0,Mathf.Sin(xx*4.8f+clock*2.7f+phase+Mathf.Sin(3.1f*xx-clock*1.4f))),6);
            var fill=Color.Lerp(body,bright,.24f+strength*.38f);
            AddQuadGradient(vh,Pt(x,bot),Pt(xx,bot),Pt(xx,yy),Pt(x,y),bottom,fill);
            AddQuadGradient(vh,Pt(x,bot+2*px),Pt(xx,bot+2*px),Pt(xx,yy-5*px),Pt(x,y-5*px),
                Alpha(body,.16f),Alpha(body,.52f));
            // Thin, broken reflections below the waterline and moving light on the bed.
            float y0=y-(7+3*Mathf.Sin(6*x-clock*4))*px;
            float y1=yy-(7+3*Mathf.Sin(6*xx-clock*4))*px;
            AddQuad(vh,Pt(x,y0-px),Pt(xx,y1-px),Pt(xx,y1),Pt(x,y0),Alpha(crest,.1f+strength*.42f));
            float depth=(5+strength*9)*px;
            AddQuadGradient(vh,Pt(x,bot),Pt(xx,bot),Pt(xx,bot+depth),Pt(x,bot+depth),
                Alpha(crest,.08f+strength*.48f),Alpha(crest,0));
            AddQuadGradient(vh,Pt(x,y-10*px),Pt(xx,yy-10*px),Pt(xx,yy),Pt(x,y),
                Alpha(bright,.01f),Alpha(crest,.34f));
            AddQuad(vh,Pt(x,y-1.02f*px),Pt(xx,yy-1.02f*px),Pt(xx,yy+.4f*px),Pt(x,y+.4f*px),Alpha(crest,.94f));
            if(Mathf.Sin(x*10.8f+phase-clock*4)>.15f)
                AddQuad(vh,Pt(x,y-4*px),Pt(xx,yy-4*px),Pt(xx,yy-2.8f*px),Pt(x,y-2.8f*px),Alpha(Color.white,.49f));
            x=xx;y=yy;
        }
        AddQuadGradient(vh,Pt(l,bot),Pt(r,bot),Pt(r,bot+7*px),Pt(l,bot+7*px),Alpha(bright,.51f),Alpha(body,0));
        for(int side=0;side<=1;side++)
        {
            x=side==0?l:r;
            float d=side==0?dx:-dx;
            y=Mathf.Min(mid+.171f,top+Surface(x,phase,1)+2*px);
            AddQuadGradientX(vh,Pt(x,bot),Pt(x+13*d,bot),Pt(x+13*d,y),Pt(x,y),
                Alpha(crest,.58f),Alpha(crest,0));
            AddQuad(vh,Pt(x,bot+px),Pt(x+d*2,bot+px),Pt(x+d*2,y),Pt(x,y),Alpha(crest,.72f));
        }
        int count=Mathf.RoundToInt((r-l)*1.6f);
        for(int i=0;i<count;i++)
        {
            float rise=Mathf.Repeat(i*.618f+phase+clock*(.21f+.057f*(i%3)),1);
            float bx=Mathf.Lerp(l+.05f,r-.05f,Mathf.Repeat(.654f*i+phase,.999f))+.019f*Mathf.Sin(3*clock+i);
            float by=Mathf.Lerp(bot+px*3,top+Surface(bx,phase,1)-px*4,rise);
            Bubble(vh,bx,by,1.25f+(i%3)*.65f,crest,.86f*Mathf.Sin(rise*Mathf.PI));
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float px=1/H,dx=1/slotW;
        float clock=animateFlow && LivingLayer.Enabled?flowTime:0f;
        Color teal=new Color32(61,124,122,255),ink=new Color32(5,20,26,255);
        Color glass=new Color32(167,231,219,255);
        Color brass=new Color32(212,171,103,255);
        void Rect(float x,float y,float right,float top,Color c)
        {
            AddQuad(vh,Pt(x,y),Pt(right,y),Pt(right,top),Pt(x,top),c);
        }
        AddQuadGradient(vh,Pt(0,0),Pt(slotCount,0),Pt(slotCount,1),Pt(0,1),ink,new Color32(35,67,71,255));
        // A shared glass trough, with smoke-dark hollows instead of a table grid.
        for(int i=0;i<slotCount;i++)
        {
            float l=i+dx*3,r=i+1-dx*3;
            AddQuadGradient(vh,Pt(l,.022f),Pt(r,.022f),Pt(r,.968f),Pt(l,.968f),
                new Color32(12,40,44,255),i%2==0?new Color32(31,68,71,255):new Color32(38,77,78,255));
            for(int k=0;k<2;k++)
            {
                float phase=k==0?1.6f:4.7f;
                float mid=Lane(k==0);
                float y=mid+.101f+Surface(i,phase,.7f);
                for(int s=0;s<8;s++)
                {
                    float a=Mathf.Lerp(l,r,s/8f),b=Mathf.Lerp(l,r,(s+1)/8f);
                    float yy=mid+.101f+Surface(b,phase,.7f);
                    AddQuadGradient(vh,Pt(a,mid-.158f),Pt(b,mid-.158f),Pt(b,yy),Pt(a,y),
                        Alpha(ink,.52f),Alpha(k==0?new Color32(124,85,91,255):teal,.29f));
                    AddQuad(vh,Pt(a,y-px),Pt(b,yy-px),Pt(b,yy),Pt(a,y),Alpha(glass,.13f));
                    y=yy;
                }
                for(int j=0;j<1;j++)
                {
                    float rise=Mathf.Repeat(i*.483f+j*.52f+clock*(.12f+.029f*((i+j)%3)),1);
                    float bx=i+.16f+.64f*Mathf.Repeat(i*.63f+j*.52f+k*.33f,1)+.035f*Mathf.Sin(clock*1.8f+i+j);
                    Bubble(vh,bx,mid-.126f+.20f*rise,1.4f+(i+j)%2,glass,.6f*Mathf.Sin(rise*Mathf.PI));
                }
            }
            if(i==hotCell)Rect(l,.718f,r,.974f,Alpha(hotLipColor,.36f));
        }
        foreach(var b in blocks)Liquid(vh,b,clock);
        // Diagonal bevels remain visible across spanning actions.
        for(int i=1;i<slotCount;i++)
        {
            float w=4.4f*dx, skew=3.1f*dx;
            // Fade only behind the text of even-length actions.
            bool upper=false,lower=false;
            foreach(var block in blocks)
                if(Mathf.Abs((block.t0+block.t1)*.5f-i)<.01f)
                {
                    if(block.enemy)upper=true;
                    else lower=true;
                }
            void Bevel(float lo,float hi,float depth)
            {
                float b=i+(lo*2-1)*skew,t=i+(hi*2-1)*skew;
                AddQuadGradientX(vh,Pt(b-w,lo),Pt(b,lo),Pt(t,hi),Pt(t-w,hi),Alpha(ink,.60f*depth),Alpha(glass,.43f*depth));
                AddQuadGradientX(vh,Pt(b,lo),Pt(b+w,lo),Pt(t+w,hi),Pt(t,hi),Alpha(glass,.49f*depth),Alpha(ink,.61f*depth));
            }
            if(!upper && !lower){Bevel(0,1,1);continue;}
            Bevel(0,.08f,1);
            Bevel(.08f,.30f,lower?.13f:1);
            Bevel(.30f,.435f,1);
            Bevel(.435f,.655f,upper?.13f:1);
            Bevel(.655f,1,1);
        }
        for(int i=0;i<slotCount;i++)
        {
            float x=i+.69f;
            AddQuadGradientX(vh,Pt(x,.02f),Pt(x+.082f,.02f),Pt(x+.17f,.98f),Pt(x+.088f,.98f),
                Alpha(glass,.015f),Alpha(glass,.08f));
            Rect(i+.02f,.949f,i+.98f,.974f,Alpha(glass,.22f));
            for(int k=1;k<5;k++)Rect(i+.2f*k-dx,.953f,i+.2f*k+dx,.983f,Alpha(brass,.72f));
        }
        Rect(0,0,slotCount,1.8f*px,Alpha(brass,.79f));
        Rect(0,1-2*px,slotCount,1,brass);
        Rect(0,.718f,slotCount,.724f,Alpha(glass,.30f));
        Rect(0,-.013f,2.4f*dx,1.02f,nowColor);
        Rect(slotCount-2*dx,0,slotCount,1,brass);
        if(hotCell>=0 && hotCell<slotCount)
        {
            Rect(hotCell,.95f,hotCell+1,1,hotLipColor);
            Rect(hotCell,.975f,hotCell+1,1,hotEdgeColor);
            Rect(hotCell,.0f,hotCell+1,2*px,hotLipColor);
            Rect(hotCell,0,hotCell+2*dx,1,hotEdgeColor);
            Rect(hotCell+1-2*dx,0,hotCell+1,1,hotEdgeColor);
        }
    }

    private static Color Alpha(Color c,float a) { c.a=a;return c; }

    private static void AddQuad(VertexHelper vh, Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl, Color color)
    {
        int i = vh.currentVertCount;
        vh.AddVert(bl, color, Vector2.zero);
        vh.AddVert(br, color, Vector2.zero);
        vh.AddVert(tr, color, Vector2.zero);
        vh.AddVert(tl, color, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }


    /// <summary>横向渐变（左→右）：液体里那条柔光带靠它做出软边。</summary>
    private static void AddQuadGradientX(VertexHelper vh, Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl, Color left, Color right)
    {
        int i = vh.currentVertCount;
        vh.AddVert(bl, left, Vector2.zero);
        vh.AddVert(br, right, Vector2.zero);
        vh.AddVert(tr, right, Vector2.zero);
        vh.AddVert(tl, left, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    private static void AddQuadGradient(VertexHelper vh, Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl, Color bottom, Color top)
    {
        int i = vh.currentVertCount;
        vh.AddVert(bl, bottom, Vector2.zero);
        vh.AddVert(br, bottom, Vector2.zero);
        vh.AddVert(tr, top, Vector2.zero);
        vh.AddVert(tl, top, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }
}