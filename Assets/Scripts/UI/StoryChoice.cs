using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;
using DG.Tweening;

// 本能像悬挂在钟房的怀表，事件选项直接排在场景暗部。
public sealed class StoryChoice : BrassPlate
{
    static readonly Vector2 C=Vector2.one*.5f;
    static readonly Color Parchment=new Color32(252,239,210,255);
    bool instinct;
    RectTransform symbol;
    TextMeshProUGUI caption;
    public static void Scene(RectTransform root,string art,bool moths=false)
    {
        var scene=root.gameObject.AddComponent<Image>();
        scene.sprite=UiSkin.LoadSprite("Art/shift_"+art);
        scene.raycastTarget=true;
        LivingLayer.Add(root,moths?"shift_screening":"shift_"+art);
        ShaftShade.Add(root,false,art=="lounge");
        if(LivingLayer.Enabled){
            var group=root.gameObject.AddComponent<CanvasGroup>();
            group.alpha=0;
            group.DOFade(1,.28f).SetLink(root.gameObject);
        }
    }
    public static RectTransform Group(Transform parent,string name,float x,float y,float w,float h)
    {
        var go=new GameObject(name,typeof(RectTransform));
        go.transform.SetParent(parent,false);
        UiSkin.SetRect(go,C,C,new Vector2(x,y),new Vector2(w,h));
        return go.GetComponent<RectTransform>();
    }
    public static void Rule(Transform p,float y,float width)
    {
        var bar=UiSkin.CreatePanel(p,"Brass",new Color(.82f,.62f,.35f,.63f));
        UiSkin.SetRect(bar.gameObject,C,C,new Vector2(0,y),new Vector2(width,1.8f));
        for(int i=-1;i<=1;i+=2){
            var pin=UiSkin.CreatePanel(p,"Pin",Gold);
            UiSkin.SetRect(pin.gameObject,C,C,new Vector2(i*width*.5f,y),Vector2.one*8);
            pin.transform.localEulerAngles=Vector3.forward*45;
        }
    }
    static StoryChoice Make(Transform parent,string name,float x,float y,float w,float h,bool dial)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Image),typeof(Button),typeof(StoryChoice));
        go.transform.SetParent(parent,false);
        UiSkin.SetRect(go,C,C,new Vector2(x,y),new Vector2(w,h));
        var s=go.GetComponent<StoryChoice>();
        s.instinct=dial;
        s.Bind(go.GetComponent<Button>());
        return s;
    }
    static TextMeshProUGUI Text(Transform p,string id,string text,float x,float y,float w,float h,int size,Color c,bool centered=false)
    {
        var t=UiSkin.CreateText(p,id,text,C,C,new Vector2(x,y),new Vector2(w,h),size,c,
            centered?TextAlignmentOptions.Center:TextAlignmentOptions.Left);
        t.enableAutoSizing=true;t.fontSizeMax=size;t.fontSizeMin=size-4;
        return t;
    }
    public static Button Watch(Transform parent,TalentDef def,float x)
    {
        var s=Make(parent,"Talent_"+def.Id,x,0,368,480,true);
        s.trim=x<=0?Gold:Jade;
        var icon=UiSkin.CreatePanel(s.transform,"Icon",Color.white);
        icon.sprite=UiSkin.LoadSprite("Art/Talents/"+def.Icon);
        icon.preserveAspect=true;
        UiSkin.SetRect(icon.gameObject,C,C,new Vector2(0,82),Vector2.one*135);
        s.symbol=icon.rectTransform;
        s.caption=Text(s.transform,"Name",def.Name,0,-68,345,60,37,Parchment,true);
        Text(s.transform,"Desc",def.Desc,0,-143,329,88,23,UiSkin.Ink,true).lineSpacing=9;
        Text(s.transform,"Accept","选择「"+def.Name+"」",0,-215,304,42,19,s.trim,true);
        return s.key;
    }
    public static Button Row(RectTransform parent,string name,string label,string hint,int number,float top)
    {
        var s=Make(parent,name,0,0,756,106,false);
        var rt=(RectTransform)s.transform;
        rt.anchorMin=rt.anchorMax=new Vector2(.5f,1);
        rt.anchoredPosition=new Vector2(0,-top-53);
        Text(rt,"No",number.ToString("00"),-333,0,66,50,21,Gold,true);
        s.caption=Text(rt,"Main",label,23,17,593,39,26,Parchment);
        Text(rt,"Hint",hint,23,-19,593,35,20,UiSkin.Mint);
        return s.key;
    }

    protected override void Update()
    {
        float old=shine;
        base.Update();
        if(old==shine)return;
        if(caption)caption.color=Color.Lerp(Parchment,Gold,shine);
        if(symbol)symbol.localScale=Vector3.one*(1+shine*.1f);
    }
    public override void ModifyMesh(VertexHelper vh)
    {
        if(!IsActive()||!key)return;
        mesh=vh;vh.Clear();
        float k=held?.32f:shine;
        if(!instinct){
            var line=Color.Lerp(new Color(.83f,.65f,.38f,.46f),Bone,k);
            // 选项两端渐隐，只在悬停时点亮边缘。
            for(int i=-1;i<=1;i+=2){
                var mid=new Color(.18f,.31f,.29f,.22f+k*.47f);
                Quad(new Vector2(0,-50),new Vector2(378*i,-50),new Vector2(378*i,50),new Vector2(0,50),mid,Color.clear);
            }
            Line(-371,52,371,52,1.5f,line);
            Disc(-333,0,29,line,4);
            Disc(-333,0,26,Ink,4);
            float x=337+9*k;
            Line(x-8,-9,x+2,0,2.4f,Gold);Line(x-8,9,x+2,0,2.4f,Gold);
            return;
        }
        var edge=Color.Lerp(trim,Bone,k);
        float y=82,r=99+k*5;
        for(int i=1;i<=8;i++)Disc(0,y,r+8*i,new Color(trim.r,trim.g,trim.b,(.019f+k*.023f)*(9-i)/7),64);
        for(int i=-1;i<=1;i+=2){
            Line(i*11,249,i*11,201,2,edge);
            for(int j=0;j<4;j++)Disc(i*11,244-j*12,3,edge,4);
        }
        Disc(0,192,17,Gold);Disc(0,192,13,Ink);
        Disc(0,y,r+9,Ink,72);
        Disc(0,y,r+7,Gold,72);
        Disc(0,y,r+4,new Color32(72,52,32,255),72);
        Disc(0,y,r,edge,72);
        Disc(0,y,r-2,Ink,72);
        for(int i=0;i<60;i++){
            float a=i*Mathf.PI/30;
            float dx=Mathf.Sin(a),dy=Mathf.Cos(a),tick=i%5==0?13:7;
            Line(dx*(r-tick),y+dy*(r-tick),dx*(r-3),y+dy*(r-3),i%5==0?2.7f:1.35f,edge);
        }
        Disc(0,y,r-17,edge,64);
        Disc(0,y,r-19,Ink,64);
        for(int i=0;i<8;i++)Disc(0,y,r-20-i*8,new Color(trim.r,trim.g,trim.b,.043f+k*.017f),64);
        for(int i=-1;i<=1;i+=2){
            Line(i*88,-215,i*138,-215,1.6f,edge);
            Disc(i*145,-215,5,edge,4);
        }
    }
}
