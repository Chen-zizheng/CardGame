using UnityEngine;
using UnityEngine.UI;
using CardCombat;

// 环境与生物特效共用网格。画面坐标取自设施的 16:9 原画与生物方图。
// 每层只创建一个 Graphic，更新时写入顶点，不额外生成粒子对象或修改随机数序列。
public sealed class LivingLayer : MaskableGraphic
{
    public static bool Enabled { get; private set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init() { Enabled = PlayerPrefs.GetInt("Shift.Animation",1)!=0; }
    public static void Toggle()
    {
        Enabled = !Enabled;
        PlayerPrefs.SetInt("Shift.Animation",Enabled ? 1 : 0);
    }
    bool hidden;
    string key;
    float t, sx, sy, next, drift, burst, frost;
    bool animal, vulnerable, charged;
    VertexHelper mesh;
    static readonly Color Amber = new Color(1f,.72f,.28f);
    static readonly Color Mint = new Color(.46f,1f,.85f);
    static readonly Color Ice = new Color(.59f,.88f,1f);
    static readonly Color Pearl = new Color(.97f,1f,.91f);
    static readonly Color Red = new Color(1f,.27f,.16f);

    public static LivingLayer Add(Transform parent, string art, bool creature = false)
    {
        if (parent == null || string.IsNullOrEmpty(art)) return null;
        var old = parent.Find("Atmosphere");
        if (old != null) return old.GetComponent<LivingLayer>();
        var go = new GameObject("Atmosphere",typeof(RectTransform),typeof(CanvasRenderer),typeof(LivingLayer));
        var layer = go.GetComponent<LivingLayer>();
        layer.key = art.Replace("Art/","");
        layer.animal = creature;
        layer.raycastTarget = false;
        layer.drift = Mathf.Repeat(parent.GetInstanceID() * .0137f, 3f);
        var rt = layer.rectTransform;
        rt.SetParent(parent,false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return layer;
    }

    public void Read(CombatSim sim)
    {
        if (sim == null) return;
        vulnerable = sim.OpeningUntil > sim.Tick;
        charged = sim.Heat > 0;
    }

    public void Pulse(bool frozen)
    {
        if (frozen) frost = Time.time + 1.15f;
        else burst = Time.time + .62f;
        SetVerticesDirty();
    }

    void Update()
    {
        if (hidden == Enabled)
        {
            hidden = !Enabled;
            SetVerticesDirty();
        }
        if (hidden || Time.timeScale <= .001f || Time.time < next) return;
        next = Time.time + (animal ? .032f : .042f);
        SetVerticesDirty();
    }

    static float Sin(float v) => Mathf.Sin(v);
    static float Cycle(float v) => Mathf.Repeat(v,1);
    static float Seed(int i) => Cycle(i * .618034f + .137f);
    static Color Fade(Color c,float a) { c.a = Mathf.Clamp01(a); return c; }

    int V(float x,float y, Color c)
    {
        int n = mesh.currentVertCount;
        mesh.AddVert(new Vector3((x - (animal ? 204 : 288))*sx,((animal ? 204 : 162)-y)*sy),c,Vector2.zero);
        return n;
    }

    void Line(float x,float y,float a,float b,float w,Color col,float alpha)
    {
        float dx = a-x, dy = b-y;
        float half = w*.5f / Mathf.Max(.001f,Mathf.Sqrt(dx*dx+dy*dy));
        float u = dy*half,v = -dx*half;
        Color c = Fade(col,alpha);
        int k = V(x-u,y-v,c); V(x+u,y+v,c); V(a+u,b+v,c); V(a-u,b-v,c);
        mesh.AddTriangle(k,k+1,k+2); mesh.AddTriangle(k,k+2,k+3);
    }

    void Oval(float x,float y,float w,float h,Color c,float alpha,bool soft=true)
    {
        if (alpha < .008f) return;
        Color core = Fade(c,alpha), edge = Fade(c,soft ? 0 : alpha);
        int k = V(x,y,core);
        for (int j=0;j<12;j++)
        {
            float a = j*Mathf.PI/6;
            V(x+w*Mathf.Cos(a),y+h*Sin(a),edge);
        }
        for (int j=0;j<12;j++) mesh.AddTriangle(k,k+1+j,k+1+(j+1)%12);
    }

    void Arc(float x,float y,float rx,float ry,float a,float span,float weight,Color c,float alpha,int steps=12)
    {
        float u = x+rx*Mathf.Cos(a),v = y+ry*Sin(a);
        for(int i=1;i<=steps;i++)
        {
            float b = a+span*i/steps;
            float xx=x+rx*Mathf.Cos(b),yy=y+ry*Sin(b);
            Line(u,v,xx,yy,weight,c,alpha);
            u=xx;v=yy;
        }
    }

    void Lamp(float x,float y,float size,Color c,float strength)
    {
        Oval(x,y,size,size,c,.32f*strength);
        Oval(x,y,size*.38f,size*.38f,c,.64f*strength);
        Oval(x,y,size*.12f,size*.14f,Pearl,.9f*strength);
    }

    void Bubbles(float x,float bottom,float width,float height,int count,Color c)
    {
        for(int i=1;i<=count;i++)
        {
            float s=Seed(i), p=Cycle(Seed(i*7)+t*(.105f+s*.16f));
            float xx=x+width*(Seed(i*3)-.5f)+Sin(p*8+i*12)*width*.054f;
            float y=bottom-p*height, a=Sin(p*Mathf.PI);
            float r=(.022f+.034f*s)*Mathf.Min(width,100)*(1+.3f*p);
            Oval(xx,y,r*1.35f,r*1.35f,c,a*.42f);
            Arc(xx,y,r,r,-2.95f,1.98f,.7f,c,.76f*a,6);
            Arc(xx,y,r,r,.41f,1.6f,.46f,c,.53f*a,5);
            Oval(xx-r*.42f,y-r*.56f,r*.32f,r*.3f,Pearl,a*.84f,false);
        }
    }

    void Steam(float x,float y,float height,float width,Color tint,float alpha)
    {
        for(int j=0;j<14;j++)
        {
            float p=Cycle(j/14f+t*.42f);
            float xx=x+width*(Sin(p*8-t*2)*.32f+p*Sin(t+p*4)*.68f);
            float r=width*(.23f+p*.76f);
            Oval(xx,y-p*height,r,r*1.45f,tint,Sin(p*Mathf.PI)*alpha*(1-p*.6f));
        }
    }

    void Clock(float x,float y,float radius,float rate)
    {
        float a=t*rate-Mathf.PI/2f;
        Line(x-Mathf.Cos(a)*radius*.18f,y-Sin(a)*radius*.18f,x+Mathf.Cos(a)*radius,y+Sin(a)*radius,
            radius*.022f+.22f,Amber,.89f);
        Lamp(x,y,radius*.15f,Amber,.88f);
        Arc(x,y,radius*.95f,radius*.95f,a-.55f,.52f,.75f,Amber,.68f);
    }

    void Room()
    {
        float light=.82f+.15f*Sin(t*2.6f)+.05f*Sin(t*13);
        switch(key)
        {
            case "night_contact":
                // 画面坐标沿用 576×324，方幅图的水纹按纵向比例补偿。
                Oval(264,196,23,14,Amber,.23f*light);
                Oval(264,196,7,5,Pearl,.33f*light);
                Bubbles(299,118,28,92,9,Mint);
                Bubbles(452,187,27,128,12,Mint);
                for(int i=0;i<7;i++)
                {
                    float p=Cycle(i*.38f+t*.68f);
                    float x=128+Seed(i*3)*381, y=270+Seed(i+8)*45;
                    Arc(x,y,24*p,1.45f*p,0,6.28f,.42f,Ice,Sin(p*Mathf.PI)*.42f,20);
                }
                break;
            case "shaft_west":
                Bubbles(185,133,45,24,7,Mint);
                Oval(359,87,37,12,Amber,.22f*light);
                Oval(177,190,39,14,Ice,.14f*(1+Sin(t*1.6f)));
                for(int i=0;i<4;i++)
                {
                    float p=Cycle(i*.25f+t*.77f);
                    Arc(71,272,46*p,1.8f*p,0,6.28f,.34f,Ice,(1-p)*.67f,24);
                }
                break;
            case "shaft_east":
                Oval(321,97,46,15,Amber,.21f*light);
                Oval(508,57,38,12,Amber,.25f*light);
                Oval(388,185,48,20,Amber,.13f*(1+Sin(t*1.13f)));
                for(int i=0;i<10;i++)
                {
                    float p=Cycle(Seed(i)+t*.075f);
                    Oval(220+Seed(i+2)*286+6*Sin(i+t),130-p*34,1.6f,.63f,Pearl,.65f*Sin(p*Mathf.PI));
                }
                break;
            case "shift_reception":
                Lamp(119,37,44,Amber,light); Lamp(64,112,17,Amber,light);
                Clock(83,68,10,.10472f);
                for(int i=0;i<20;i++)
                {
                    float p=Cycle(Seed(i)+t*(.28f+.24f*Seed(i+8)));
                    float x=201+Seed(i*3)*222, y=145+Seed(i*9)*44;
                    Arc(x,y,7*p,1.6f*p,0,6.28f,.42f,Ice,(1-p)*.6f);
                }
                break;
            case "RegionHalls/0":
                for(int i=0;i<24;i++)
                {
                    float p=Cycle(Seed(i)+t*(.33f+.24f*Seed(i+8)));
                    Arc(80+Seed(i*3)*416,207+Seed(7*i)*46,11*p,2*p,0,6.28f,.6f,Ice,(1-p)*.71f);
                }
                break;
            case "RegionHalls/1":
                for(int i=0;i<36;i++)
                {
                    float p=Cycle(Seed(i)+t*(.056f+.058f*Seed(i+4)));
                    Lamp(30+Seed(i*7)*516+11*Sin(i+2*p),247-205*p,3+Seed(i)*3,
                        i%3==0 ? Pearl : Amber,.83f*Sin(Mathf.PI*p));
                }
                break;
            case "RegionHalls/2":
                for(int i=0;i<31;i++)
                    Lamp(87+Seed(i*9)*398,12+Seed(i*37)*151,2.4f,.5f<Seed(i)?Ice:Pearl,
                        .68f*Mathf.Pow(.5f+.5f*Sin(t*2+i*11),3));
                break;
            case "battle_bg":
                Bubbles(288,181,125,124,27,Mint);
                Bubbles(113,169,16,34,8,Mint);
                Bubbles(462,169,16,34,8,Mint);
                for(int i=0;i<5;i++)
                {
                    float x=249+i*19+Sin(t*.7f+i)*3;
                    for(int j=0;j<8;j++)
                        Oval(x+(j-2)*(i-2)*1.6f,55+j*16,6+j*2,24,Mint,.052f*(1+.6f*Sin(t+i)));
                }
                break;
            case "shift_isolation":
                for(int i=0;i<16;i++)
                    Oval(576*Cycle(i*.189f+t*.028f),175+9*Sin(i*6.7f+t),62,10,Ice,.087f);
                float warning=.19f+.79f*Mathf.Pow(.5f+.5f*Sin(3*t),3);
                Lamp(69,50,24,Red,warning);Lamp(515,66,23,Red,warning);Lamp(331,113,13,Red,warning);
                break;
            case "shift_watch":
                Clock(294,51,39,-.14f);
                Steam(311,152,23,4,Pearl,.13f);
                Lamp(282,130,19,Amber,light);
                break;
            case "shift_kiosk":
                Lamp(120,72,37,Amber,light);
                Bubbles(302,202,18,23,5,Ice);
                for(int eye=0;eye<2;eye++)
                {
                    float blink=Mathf.Clamp01(1-38*Mathf.Abs(Cycle(t*.27f)-.5f));
                    float x=132+eye*32,y=149-eye*7;
                    Lamp(x,y,14,Amber,(1-blink)*light);
                    Oval(x,y,8,blink*10,new Color(.12f,.1f,.16f),blink,false);
                }
                break;
            case "shift_screening":
                // 窗边放映会。四只小蛾围着灯丝飞，翅膀掠过灯芯才留下投影。
                for(int i=0;i<4;i++){
                    float a=1.86f*i+t*(1.12f+.17f*i);
                    float x=230+(13+7*i)*Mathf.Cos(a), y=68+12*Sin(a*1.9f)+5*Sin(t*3+i);
                    float wing=1.25f+3.4f*Mathf.Abs(Sin(t*(15+i)+i));
                    for(int k=-1;k<=1;k+=2){
                        Oval(x+k*wing*.65f,y-1.6f,wing*.7f,2.4f,Amber,.96f,false);
                        Oval(x+k*wing*.6f,y-1.9f,wing*.6f,1.8f,Pearl,.96f,false);
                        Oval(x+k*wing*.54f,y+1.35f,wing*.54f,1.56f,Amber,.87f,false);
                    }
                    Line(x,y-1.6f,x+.4f,y+2.6f,1.15f,new Color(.19f,.09f,.04f),.94f);
                    Oval(x,y,10,8,Amber,.23f);
                }
                goto case "shift_lounge";
            case "shift_records":
                Lamp(87,124,23,Amber,light);
                for(int i=0;i<9;i++){
                    float p=Cycle(Seed(i)+t*.068f);
                    Oval(42+i*13+3*Sin(i+t),153-p*86,1.4f,1.4f,Pearl,.65f*Sin(p*Mathf.PI));
                }
                break;
            case "shift_echoes":
                for(int i=0;i<3;i++){
                    float p=Cycle(t*.38f+i*.3333f);
                    Arc(150,221,6+p*53,2+p*12,0,6.28f,1.25f,Amber,(1-p)*.70f,44);
                }
                break;
            case "shift_lounge":
                Lamp(230,59,46,Amber,light); Lamp(236,161,9,Amber,.9f);
                Steam(265,213,38,7,Pearl,.17f);
                Steam(231,225,24,5,Pearl,.13f);
                Clock(417,34,8,.105f);
                break;
            case "shift_clockwork":
                Clock(139,115,71,.52f);
                Lamp(223,206,18,Amber,light);
                break;
            case "shift_specimens":
                Bubbles(124,228,135,175,25,Ice);
                Lamp(71,49,31,Amber,light);
                break;
        }
    }

    void Sparks(float x,float y,float sign)
    {
        for(int i=1;i<=8;i++)
        {
            float p=Cycle(i*.173f+t*.96f);
            float xx=x+sign*(18+66*Seed(i))*p;
            float yy=y-(36+79*Seed(i*7))*p+85*p*p;
            Lamp(xx,yy,7,Amber,(1-p)*.82f);
        }
    }

    void Creature()
    {
        float pulse=.55f+.4f*Sin(t*2.7f);

        switch(key)
        {
            case "angler":
            case "coil":
                Bubbles(131,207,69,123,12,Ice);
                break;
            case "tide":
                Steam(265,74,67,13,Pearl,.18f);
                Bubbles(103,316,61,88,9,Mint);
                break;
            case "pitcher":
            case "orchid":
            case "bloom":
                for(int i=0;i<23;i++)
                {
                    float p=Cycle(Seed(i)+t*.19f);
                    Lamp(198+Sin(i*6.9f+t*.9f)*164,335-282*p,6,
                        new Color(1,.51f,.72f),.8f*Sin(Mathf.PI*p));
                }
                break;
            case "owl":
            case "knight":
            case "seraph":
                for(int i=0;i<6;i++)Arc(204,200,183,183,t*.23f+i*1.047f,.37f,1.3f,Amber,.53f);
                if(key=="seraph") Lamp(172,227,35,Amber,pulse);
                break;
            case EnemyLibrary.Slime:
                Bubbles(209,270,81,98,11,Mint);
                Bubbles(243,193,35,52,5,Pearl);
                Lamp(298,204,26,Amber,pulse);
                Lamp(97,246,36,Amber,.48f+.32f*pulse);
                break;
            case EnemyLibrary.Eel:
                // 沿身体的导电纹流动，放电时分叉向外。
                float x=173,y=120;
                for(int i=1;i<=36;i++)
                {
                    float p=i/36f;
                    float xx=219+110*Sin(p*7.2f-.42f), yy=127+p*215-33*Sin(p*8.4f);
                    float strength=Mathf.Pow(1-Cycle(t*.63f-p),4);
                    float jitter=Sin(i*82+t*45)*3.1f*strength;
                    Line(x,y,xx+jitter,yy-jitter,1.8f,Pearl,strength*.98f);
                    Oval(xx,yy,21,19,Amber,.53f*strength);
                    x=xx+jitter;y=yy-jitter;
                }
                Lamp(98,132,22,Amber,.75f+pulse*.44f);
                break;
            case EnemyLibrary.Giant:
                Lamp(97,135,18,Amber,.7f+pulse*.47f);
                Lamp(301,86,33,Mint,pulse*.8f);
                Lamp(352,143,25,Mint,pulse*.63f);
                Lamp(76,274,19,Mint,pulse*.55f);
                Clock(227,224,17,.52f);
                if (vulnerable) { Sparks(213,215,-1); Sparks(218,215,1); }
                break;
            case EnemyLibrary.Moth:
                Bubbles(167,329,46,57,9,Mint);
                Lamp(166,309,41,Mint,.46f+pulse*.41f);
                Lamp(271,122,31,Amber,pulse*.62f);
                Lamp(86,129,20,Amber,pulse*.55f);
                for(int i=1;i<=28;i++)
                {
                    float p=Cycle(Seed(i*6)+t*(.26f+.17f*Seed(i)));
                    float xx=(i%2==0?280+Seed(i)*107:20+Seed(i)*56)+Sin(t*2+i+p*4)*13;
                    float yy=116+Seed(i*3)*102+p*180;
                    Lamp(xx,yy,5+Seed(i)*6,i%3==0?Amber:Pearl,Sin(p*Mathf.PI)*.89f);
                }
                break;
            case EnemyLibrary.Tank:
                float temp=vulnerable ? 1 : charged ? .69f : .18f;
                Lamp(166,53,28+14*temp,vulnerable ? Red : Amber,pulse*.32f+temp);
                float needle=3.63f+2.55f*temp+.08f*Sin(t*4);
                Line(262,169,262+16*Mathf.Cos(needle),169+16*Sin(needle),1.9f,Red,.94f);
                Oval(262,169,2,2,Amber,1,false);
                Steam(229,78,66,21,Pearl,.064f+temp*.18f);
                if(vulnerable) { Steam(319,157,127,33,Ice,.22f); Sparks(301,163,1); }
                float blink=Mathf.Clamp01(1-26*Mathf.Abs(Cycle(t*.29f)-.5f));
                if (blink>0)
                {
                    var cream=new Color(.94f,.84f,.67f);
                    Oval(112,181,5,7*blink,cream,blink,false);
                    Oval(86,180,3,6*blink,cream,blink,false);
                }
                break;
            case EnemyLibrary.Lord:
                Lamp(145,119,42,Red,.39f+.55f*pulse);
                Lamp(195,207,55,Amber,.48f+.42f*pulse);
                for(int i=0;i<5;i++)
                {
                    float p=Cycle(t*.19f+Seed(i));
                    Arc(145,119,53+p*75,48+p*60,t*.63f+i*1.25f,.76f,.9f,Amber,.58f*Sin(p*Mathf.PI));
                }
                for(int i=0;i<16;i++)
                    Lamp(198+Sin(t+i*4.6f)*(25+Seed(i)*76),226+141*Cycle(Seed(i)+t*.14f),8,Amber,.84f*Sin(Mathf.PI*Cycle(Seed(i)+t*.14f)));
                break;
        }
        if(vulnerable)
        {
            for(int j=0;j<4;j++)Arc(204,200,163,163,t*.63f+j*1.571f,.46f,3.8f,Mint,.87f);
            Lamp(200,200,170,Mint,pulse*.26f);
        }
        if(burst>Time.time)
        {
            float p=1-(burst-Time.time)/.62f;
            for(int j=0;j<6;j++)
                Arc(204,200,158+p*50,157+p*50,j*1.047f+.3f*p,.72f,2.1f,Red,.88f*(1-p));
        }
        if(frost>Time.time)
        {
            for(int i=0;i<24;i++)
            {
                float a=i*Mathf.PI/12f;
                float px=204+156*Sin(a),py=200+156*Mathf.Cos(a);
                float len=i%2==0 ? 24:10;
                Line(px,py,px+len*Sin(a),py+len*Mathf.Cos(a),2.6f,Ice,(frost-Time.time));
                Lamp(px,py,16,Ice,.88f*(frost-Time.time));
            }
            Oval(204,200,198,195,Ice,(frost-Time.time)*.46f);
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r=rectTransform.rect;
        if (!Enabled || r.width<=0 || r.height<=0 || key==null) return;
        mesh=vh;
        sx=r.width/(animal?408:576);
        sy=r.height/(animal?408:324);
        t=Time.time+drift;
        if (animal) Creature(); else Room();
        mesh=null;
    }
}
