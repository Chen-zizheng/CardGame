using UnityEngine;
using UnityEngine.UI;

// All paths use the combat canvas coordinates. No physics RNG or unscaled timers.
public sealed class CombatMotion : MaskableGraphic
{
    public enum Cue { Flight, Rail, Cut, Hit, Guard, Parry, Mend, Ink, Assault, Coil, Slug, Fracture }
    Cue cue;
    Vector2 origin, end;
    float age, duration, weight, sign;
    bool rich;
    const float Tau = Mathf.PI * 2f;

    public static CombatMotion Draw(RectTransform parent, Cue cue, Vector2 origin,
        Vector2 end, Color color, float duration, float weight = 1f, float sign = 1f)
    {
        var go = new GameObject("Motion" + cue, typeof(RectTransform), typeof(CombatMotion));
        var m = go.GetComponent<CombatMotion>();
        m.raycastTarget = false;
        m.rectTransform.SetParent(parent, false);
        m.rectTransform.sizeDelta = parent.rect.size;
        m.cue = cue;
        m.origin = origin;
        m.end = end;
        m.color = color;
        m.duration = duration;
        m.weight = weight;
        m.sign = sign;
        m.rich = LivingLayer.Enabled;
        return m;
    }

    // Flight and the trailing ribbon share the same clock, including after a single step.
    public void Follow(Vector2 destination, float progress)
    {
        end = destination;
        age = progress * duration;
        SetVerticesDirty();
    }

    void Update()
    {
        if (cue == Cue.Flight || cue == Cue.Ink || Time.deltaTime <= 0f) return;
        age += Time.deltaTime;
        if (age >= duration) Destroy(gameObject);
        else SetVerticesDirty();
    }

    public static Vector2 FlightPoint(Vector2 start, Vector2 goal, float t)
    {
        float p = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, 1f, t));
        return Vector2.Lerp(start, goal, p) + Vector2.up * (Mathf.Sin(Mathf.PI * t) * 74f);
    }

    static Vector2 Unit(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    static Color Fade(Color c, float a) { c.a *= Mathf.Clamp01(a); return c; }

    static void Line(VertexHelper vh, Vector2 a, Vector2 b, float w0, float w1, Color c0, Color c1)
    {
        var d = b - a;
        var n = new Vector2(-d.y, d.x).normalized * .5f;
        int k = vh.currentVertCount;
        vh.AddVert(a - n*w0, c0, Vector2.zero);
        vh.AddVert(a + n*w0, c0, Vector2.zero);
        vh.AddVert(b + n*w1, c1, Vector2.zero);
        vh.AddVert(b - n*w1, c1, Vector2.zero);
        vh.AddTriangle(k,k+1,k+2);
        vh.AddTriangle(k,k+2,k+3);
    }

    static void Spark(VertexHelper vh, Vector2 p, Vector2 axis, float width, Color c)
    {
        Line(vh,p-axis,p,0,width,Fade(c,.12f),c);
        Line(vh,p,p+axis,width,0,c,Fade(c,.1f));
    }

    Vector2 Point(float t)
    {
        if (cue == Cue.Flight) return FlightPoint(origin,end,t);
        // Keep the edge curved through contact, carry the tip just past the target.
        return Vector2.LerpUnclamped(origin,end,t*1.12f)
            + Vector2.up * (sign * 78f * Mathf.Sin((t*1.12f)*Mathf.PI));
    }

    void Ribbon(VertexHelper vh, float t)
    {
        bool card = cue == Cue.Flight;
        float head = card ? t : Mathf.Min(1f, t*3.4f);
        float tail = card ? Mathf.Max(0,t-.4f) : t*t;
        float alpha = card ? Mathf.Sin(t*Mathf.PI) : 1f-t*t;
        for (int pass = rich ? 0 : 1; pass < 3; pass++)
        {
            float thickness = (pass==0 ? 48f : pass==1 ? 17f : 5f) * weight;
            Color c = Fade(pass==2 ? Color.white : color,alpha * (pass==0 ? .16f : .91f));
            var prev = Point(tail);
            float last = 0f;
            for (int i=1;i<=30;i++)
            {
                float u = i/30f;
                Vector2 next = Point(Mathf.Lerp(tail,head,u));
                float width = thickness * Mathf.Sin(u*Mathf.PI);
                Line(vh,prev,next,last,width,Fade(c,(u-.0333f)*1.5f),Fade(c,u*1.5f));
                prev = next;
                last = width;
            }
        }
    }

    string source;
    bool finisher;

    public static void Assault(RectTransform parent,string species,Vector2 start,Vector2 target,bool bell)
    {
        if(!LivingLayer.Enabled)return;
        var m=Draw(parent,Cue.Assault,start,target,Color.white,bell?.57f:.37f);
        m.source=species;
        m.finisher=bell;
    }

    // The head reaches the defender on the same frame as the shield/contact cue.
    void EnemyPath(VertexHelper vh,float t)
    {
        float head=Mathf.Clamp01(age/.092f);
        float a=1-t*t;
        var gold=new Color32(255,194,88,255);
        var mint=new Color32(97,251,197,255);
        var red=new Color32(255,95,58,255);
        var ice=new Color32(112,222,255,255);
        void Ray(Vector2 x,Vector2 y,float size,Color c,float f)
        {
            Line(vh,x,y,size*3,size*1.7f,Fade(c,.13f*f),Fade(c,.04f*f));
            Line(vh,x,y,size,.3f,Fade(c,.89f*f),Fade(Color.white,.97f*f));
        }
        Vector2 top=Vector2.up,side=Vector2.right;
        Vector2 contact=Vector2.Lerp(origin,end,head);
        switch(source)
        {
            case CardCombat.EnemyLibrary.Slime:
                for(int j=0;j<9;j++)
                {
                    float p=Mathf.Clamp01(head-j*.038f);
                    var center=Vector2.Lerp(origin,end,p)+top*(Mathf.Sin(p*Mathf.PI)*(93+j*8)
                        +Mathf.Sin(j*12.7f)*(36+t*93)-t*t*106);
                    for(int i=0;i<10;i++)
                        Line(vh,center+Unit(Tau*i/10)*10,center+Unit(Tau*(i+1)/10)*10,6,6,
                            Fade(mint,a),Fade(mint,a*.6f));
                    Spark(vh,center+top*6,side*6,5,Fade(Color.white,a));
                }
                break;
            case "coil":
            case "angler":
            case CardCombat.EnemyLibrary.Eel:
                for(int j=-1;j<=1;j++)
                {
                    var prev=origin;
                    for(int i=1;i<=29;i++)
                    {
                        float u=i/29f;
                        var p=Vector2.Lerp(origin,contact,u)+top*Mathf.Sin(u*Mathf.PI)*
                            (48*j+Mathf.Sin(i*81.3f+j+Mathf.Floor(t*10))*31);
                        Ray(prev,p,j==0?6:3,ice,a);
                        if(i%5==1)Ray(p,p+new Vector2(-49,41*Mathf.Sin(i*7)),2,ice,a);
                        prev=p;
                    }
                }
                break;
            case "pitcher":
            case "orchid":
            case "bloom":
            case CardCombat.EnemyLibrary.Moth:
                for(int j=-2;j<=2;j++)
                {
                    var tip=contact+top*j*(30+t*34)-side*t*69;
                    var dir=new Vector2(1,j*.135f);
                    var tint=j%2==0?gold:new Color32(252,164,215,255);
                    Ray(tip+dir*235,tip,8,tint,a);
                    Spark(vh,tip,dir*37,16,Fade(tint,a));
                    for(int i=0;i<7;i++)
                        Spark(vh,tip+side*(52*i+t*93)+top*Mathf.Sin(3.4f*i+j+t*8)*31,dir*11,7,Fade(tint,a*.89f));
                }
                break;
            case "tide":
            case CardCombat.EnemyLibrary.Giant:
                for(int j=0;j<13;j++)
                {
                    float u=j/12f;
                    var p=Vector2.Lerp(origin,end,u);
                    p.y=-93;
                    float h=Mathf.Clamp01((head-u+.04f)*4)*(1-t)*(72+73*Mathf.Cos(j*4.2f)*.7f+152*u*u);
                    if(h<=0)continue;
                    var v=new Vector2(-h*.28f,h);
                    Line(vh,p,p+v,66,0,Fade(new Color32(22,59,61,255),a),Fade(mint,a));
                    Ray(p-side*29,p+v,6,mint,a);
                    Ray(p+side*22,p+v,4,gold,a);
                }
                break;
            case CardCombat.EnemyLibrary.Tank:
                for(int j=-1;j<=1;j++)Ray(origin+top*j*23,contact+top*j*11,15,gold,a);
                for(int i=0;i<32;i++)
                {
                    var v=Unit(Tau*i/32);
                    Ray(contact+v*t*66,contact+v*(48+t*(79+i%4*32)),i%2==0?10:4,i%2==0?gold:red,a);
                }
                break;
            default:
                for(int j=0;j<(finisher?3:1);j++)
                {
                    float d=Tau*(.25f+j/3f);
                    var axis=Unit(d);
                    var p=end+axis*(1-head)*410;
                    Ray(p+axis*267,p-axis*153,14,finisher?red:gold,a);
                    if(finisher)
                    {
                        for(int mark=0;mark<8;mark++)
                        {
                            var v=Unit(d+Tau*mark/24f);
                            Ray(p+v*153,p+v*(mark%2==0?172:163),4,gold,a);
                        }
                    }
                    Ray(p+axis*268,p-axis*169,5,Color.white,a);
                    for(int i=0;i<36;i++)
                    {
                        float f=i/36f;
                        float ang=d+(f-.5f)*1.95f+t*.42f;
                        float radius=76+111*t;
                        Ray(p+Unit(ang)*radius,p+Unit(ang+.06f)*radius,6,gold,a);
                    }
                }
                break;
        }
    }

    // Rotating collector segments shrink on charge. At contact they burst out
    // along the direction of the shot, then fragments fall under gravity.
    void PressPath(VertexHelper vh,float t)
    {
        Color core=new Color32(255,249,203,255);
        Color teal=new Color32(93,255,225,255);
        float left=1-t;
        if(cue==Cue.Slug)
        {
            float p=Mathf.SmoothStep(0,1,Mathf.Min(1,t*1.35f));
            var head=Vector2.Lerp(origin,end,p);
            var tail=Vector2.Lerp(origin,end,Mathf.Pow(t,3));
            Line(vh,tail,head,0,85,Fade(color,0),Fade(color,.23f));
            Line(vh,tail,head,0,27,Fade(teal,.4f),color);
            Line(vh,tail,head,0,10,Fade(core,.1f),core);
            for(int i=-1;i<=1;i+=2){
                var edge=Vector2.up*i*32f;
                Line(vh,tail+edge*1.6f,head+edge*.4f,1,6,Fade(teal,0),teal);
                Spark(vh,head+edge*.42f,Vector2.right*38,12,core);
            }
            return;
        }
        bool blast=cue==Cue.Fracture;
        float radius=blast ? (40+155*(1-left*left))*weight : 51+164*left*left;
        float alpha=blast?left*left:Mathf.Sin(Mathf.PI*Mathf.Sqrt(t));
        for(int ring=0;ring<2;ring++)
        {
            float rad=radius*(ring==0?1:.76f);
            float spin=(ring==0?1:-1)*t*1.3f;
            for(int i=0;i<96;i++)
            {
                if(i%12>8)continue;
                Color ink=Fade(ring==0?color:teal,alpha);
                Vector2 a=origin+Unit(spin+i*Tau/96)*rad;
                Vector2 b=origin+Unit(spin+(i+1)*Tau/96)*rad;
                Line(vh,a,b,15,15,Fade(ink,.15f),Fade(ink,.15f));
                Line(vh,a,b,i%12==0?8:3,3,ink,ink);
                if(i%12==0)Spark(vh,a,(a-origin).normalized*15f,6,Fade(core,alpha));
            }
        }
        int count=blast?44:20;
        for(int i=0;i<count;i++)
        {
            float k=(i*17%29)/29f;
            var axis=Unit(i*2.39996f+.2f);
            Vector2 point;
            if(blast)
            {
                var velocity=(axis+Vector2.right*.35f)*(270+650*k)*weight;
                point=origin+velocity*age+Vector2.down*(490*age*age);
                axis=(velocity+Vector2.down*980*age).normalized;
            }
            else
            {
                axis=Unit(i*2.39996f+t*1.55f);
                point=origin+axis*(35+(145+90*k)*left*left);
            }
            Color spark=Fade(i%4==0?teal:i%3==0?core:color,alpha);
            Spark(vh,point,axis*(5+35*k)*left,2+6*k,spark);
        }
        if(blast)
        {
            Spark(vh,origin,Vector2.right*370*left,32*left,Fade(core,alpha));
            Spark(vh,origin,Vector2.up*175*left,15*left,Fade(core,alpha));
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        float t = Mathf.Clamp01(age / duration);
        if(cue==Cue.Coil || cue==Cue.Slug || cue==Cue.Fracture){PressPath(vh,t);return;}
        if (cue == Cue.Assault) { EnemyPath(vh,t); return; }
        if (cue == Cue.Flight || cue == Cue.Cut) { Ribbon(vh,t); return; }
        float fade = 1f-t;
        float travel = 1f-fade*fade;
        var hot = Color.Lerp(color,Color.white,.68f);
        if (cue == Cue.Ink)
        {
            // Taper both ends so the number stays readable against a pale wing or a flash.
            Color shade = new Color32(4,14,17,220);
            for (int i = -1; i<=1; i+=2)
            {
                Vector2 a = Vector2.right*(i*end.x);
                Vector2 b = a + new Vector2(i*47f,i*4f);
                Line(vh,Vector2.zero,a,end.y,end.y-6,shade,Fade(shade,.85f));
                Line(vh,a,b,end.y-6,end.y*.52f,Fade(shade,.85f),Fade(shade,0));
                var edge = Vector2.down*(end.y*.49f);
                Line(vh,edge,a+edge+Vector2.right*i*24f,2.4f,0f,color,Fade(color,0));
            }
            return;
        }
        if (cue == Cue.Rail)
        {
            for (int i=-1;i<=1;i+=2)
            {
                var a = origin + Vector2.up * (19f*i);
                var edge = a + Vector2.right * (i*end.x*travel);
                Line(vh,a,edge,1f,4f,Fade(color,.25f*fade),Fade(hot,fade));
                Spark(vh,edge,Vector2.right*36f,9f*fade,Fade(hot,fade));
                Spark(vh,edge,Vector2.up*18f,4f*fade,Fade(hot,fade));
            }
            return;
        }
        if (cue == Cue.Mend)
        {
            for (int i=0;i<7;i++)
            {
                var pos = origin + new Vector2((i-3)*34f,travel*137f-80f+Mathf.Sin(i*4f)*38f);
                var ink = Fade(i%2==0?hot:color,Mathf.Sin(t*Mathf.PI));
                Spark(vh,pos,Vector2.up*17,6,ink);
                Spark(vh,pos,Vector2.right*12,5,ink);
            }
            return;
        }

        bool shield = cue == Cue.Guard;
        bool parry = cue == Cue.Parry;
        if (shield || parry || weight>1.1f)
        {
            var radii = shield ? new Vector2(63,149) : new Vector2(1f,.77f)*(32+travel*119)*weight;
            var center = shield ? origin - Vector2.right*63f : origin;
            for (int i=0;i<56;i++)
            {
                if (!shield && (i%14)>10) continue;
                float angle = (shield ? -1.78f : travel) + i * (shield ? 3.56f : Tau)/56f;
                var a = center + Vector2.Scale(radii,Unit(angle));
                var b = center + Vector2.Scale(radii,Unit(angle+(shield ? 3.56f : Tau)/56f));
                float k = shield ? Mathf.Sin(Mathf.PI*i/56f) : 1f-i%14/14f;
                var rim = Fade(hot,k*fade);
                Line(vh,a,b,5f*fade,5f*fade,rim,rim);
                if (shield)
                {
                    var dx = Vector2.left*(8+travel*15f);
                    Line(vh,a+dx,b+dx,2,2,Fade(color,k*fade),Fade(color,k*fade));
                    Line(vh,a,b,25,25,Fade(color,k*fade*.29f),Fade(color,k*fade*.29f));
                }
            }
        }

        float core = Mathf.Clamp01(1f-t*2f);
        Spark(vh,origin,Unit(parry ? .87f : .22f)*weight*138f*core,24*core,Fade(hot,core));
        Spark(vh,origin,Unit(parry ? -.87f : 1.97f)*weight*92f*core,16*core,Fade(Color.white,core));
        int count = rich ? (int)(16*weight) : 5;
        for (int i=0;i<count;i++)
        {
            float speed = .38f + Mathf.Repeat(i*.618f,.82f);
            float angle = i*2.4f+.41f;
            Vector2 dir = Unit(angle);
            dir.x += sign * (shield ? .68f : .36f);
            Vector2 p = origin + dir * (travel*speed*weight*154f+5f);
            p.y -= 74f*t*t;
            var axis = (dir-Vector2.up*t*.57f)*speed*weight*fade*(i%3==0 ? 46 : 19);
            Spark(vh,p,axis,(i%3==0 ? 9 : 5)*fade,Fade(i%3==1?hot:color,Mathf.Min(1,fade*2)));
        }
    }
}
