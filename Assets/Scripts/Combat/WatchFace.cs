using CardCombat;
using UnityEngine;
using UnityEngine.UI;

// One dial behind the enemy. Its hand follows simulation ticks, never frame time.
public sealed class WatchFace : MaskableGraphic
{
    const float Tau = Mathf.PI * 2;
    static readonly Color Brass = new Color32(255,195,103,255);
    static readonly Color Fire = new Color32(255,91,55,255);
    static readonly Color Ice = new Color32(134,219,255,255);
    static readonly Color Mint = new Color32(119,255,202,255);
    static readonly Color Ink = new Color32(7,18,23,255);
    bool lord, elite, cold, second, opening, broken;
    int left = 10, hits;
    Threat threat;
    float next;
    VertexHelper mesh;
    public static WatchFace Add(Transform parent, Vector2 center, float size)
    {
        var go = new GameObject("WatchFace", typeof(RectTransform),typeof(WatchFace));
        var face = go.GetComponent<WatchFace>();
        face.raycastTarget = false;
        face.rectTransform.SetParent(parent,false);
        face.rectTransform.anchoredPosition = center;
        face.rectTransform.sizeDelta = new Vector2(size,size);
        return face;
    }

    public void Portrait(bool boss,bool ice)
    {
        lord=boss;
        elite=!boss;
        cold=ice;
        SetVerticesDirty();
    }

    public void Read(CombatSim sim, Act move)
    {
        int ticks=move==null ? 0 : Mathf.Max(0,move.End-sim.Tick);
        int n=move?.Strikes??0;
        var kind=move?.Threat??Threat.None;
        bool open=sim.OpeningUntil>sim.Tick;
        if(left==ticks && threat==kind && second==sim.Phase2 && opening==open &&
           lord==sim.FinalWatch && elite==sim.Config.Elite && hits==n && cold==(sim.Config.FacilityFloor>6))return;
        lord=sim.FinalWatch;
        elite=sim.Config.Elite;
        cold=sim.Config.FacilityFloor>6;
        opening=open;
        second=sim.Phase2;
        left=ticks;
        hits=n;
        threat=kind;
        broken=(kind==Threat.Bell || kind==Threat.Gate) && move!=null && !move.Armor;
        SetVerticesDirty();
    }

    void Update()
    {
        if(Time.time<next || Time.timeScale==0 || !LivingLayer.Enabled)return;
        next=Time.time+.034f;
        SetVerticesDirty();
    }

    static Vector2 U(float angle)=>new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
    void Stroke(Vector2 a,Vector2 b,float w,float end,Color c,float alpha)
    {
        int k=mesh.currentVertCount;
        var normal=new Vector2(a.y-b.y,b.x-a.x).normalized*.5f;
        c.a*=Mathf.Clamp01(alpha);
        mesh.AddVert(a-normal*w,c,Vector2.zero);
        mesh.AddVert(a+normal*w,c,Vector2.zero);
        mesh.AddVert(b+normal*end,c,Vector2.zero);
        mesh.AddVert(b-normal*end,c,Vector2.zero);
        mesh.AddTriangle(k,k+1,k+2); mesh.AddTriangle(k,k+2,k+3);
    }
    void Arc(float radius,float begin,float span,float weight,Color c,float alpha)
    {
        int count=Mathf.Max(2,Mathf.CeilToInt(Mathf.Abs(span)*15));
        Vector2 a=U(begin)*radius;
        for(int i=1;i<=count;i++)
        {
            var b=U(begin+span*i/count)*radius;
            Stroke(a,b,weight,weight,c,alpha);
            a=b;
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        mesh=vh;
        float r=rectTransform.rect.width*.47f;
        bool urgent=left>0 && left<=3;
        float t=LivingLayer.Enabled?Time.time:0;
        float pulse=LivingLayer.Enabled?.66f+.33f*Mathf.Sin(t*(urgent?8:3)):1;
        Color key=opening || broken ? Mint : urgent ? Fire : elite && cold ? Ice : second ? Fire : Brass;
        if(lord || elite)
        {
            Arc(r*.89f,0,Tau,r*.25f,Ink,.72f);
            Arc(r*.91f,0,Tau,24,key,.09f+.07f*pulse);
            Arc(r*.826f,0,Tau,2,key,.55f);
            Arc(r*.984f,0,Tau,2.4f,Brass,.86f);
            Arc(r,0,Tau,1.3f,key,.7f);
            for(int i=0;i<60;i++)
            {
                var d=U(Tau*i/60);
                bool longTick=i%5==0;
                Stroke(d*r*.97f,d*r*(longTick?.85f:.935f),longTick?6:1.9f,longTick?2:1.5f,
                    longTick?key:Brass,longTick?.95f:.73f);
                if(!longTick)continue;
                if(lord)
                {
                    Stroke(d*r,d*r*1.03f,0,9,key,.95f);
                    Stroke(d*r*1.03f,d*r*1.067f,9,0,key,.95f);
                }
            }
            if(elite)
            {
                for(int i=0;i<8;i++)
                {
                    float a=Tau*i/8;
                    var d=U(a);
                    if(cold)
                    {
                        Stroke(d*r*.93f,d*r*1.11f,14,0,key,.94f);
                        for(int j=-1;j<=1;j+=2)Stroke(d*r,d*r+U(a+j*.8f)*22,4,0,key,.93f);
                    }
                    else
                    {
                        Arc(r,a-.15f,.30f,12,Ink,1);
                        Arc(r,a-.13f,.26f,5,key,.89f);
                    }
                }
            }
            if(lord)
            {
                for(int i=0;i<3;i++)
                {
                    float a=Tau*i/3+t*(second?-.24f:.09f);
                    Arc(r*.78f,a,1.48f,3,key,.7f);
                    Arc(r*.76f,a+.21f,.67f,1.5f,Brass,.8f);
                    for(int j=0;j<12;j++)
                    {
                        float angle=a+.082f*j;
                        Stroke(U(angle)*r*.788f,U(angle)*r*.812f,3,3,Brass,.59f);
                    }
                }
                float hand=Tau*(.25f+left/12f);
                Stroke(Vector2.zero,U(hand)*r,23,1,key,.95f);
                Stroke(Vector2.zero,U(hand)*r,6,1,Color.white,.93f);
            }
        }
        // Three segments extinguish in sequence as the impact approaches.
        if(urgent || opening || broken)
        {
            for(int i=0;i<3;i++)
            {
                float a=Tau*.25f+(i-1)*.33f;
                bool lit=opening || broken || i<left;
                Arc(r*.90f,a-.145f,.29f,13,Ink,.97f);
                if(!lit)continue;
                Arc(r*.90f,a-.13f,.26f,29,key,.15f*pulse);
                Arc(r*.90f,a-.13f,.26f,7,key,.96f);
            }
            for(int i=-1;i<=1;i+=2)
            {
                float a=Tau*.25f+i*.65f;
                Arc(r,a-.116f,.232f,4,key,.94f);
                Stroke(U(a)*r*1.085f,U(a)*r*.95f,14,0,key,pulse);
            }
        }
        mesh=null;
    }
}
