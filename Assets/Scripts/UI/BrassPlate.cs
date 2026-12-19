using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

// 在原 Image 上画切角、黄铜包边和指示灯，保留原有按钮的命中区域及事件。
public class BrassPlate : BaseMeshEffect, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    protected static readonly Color Ink = new Color32(9,24,28,255);
    protected static readonly Color Gold = new Color32(244,199,124,255);
    protected static readonly Color Jade = new Color32(132,231,207,255);
    protected static readonly Color Rust = new Color32(255,139,112,255);
    protected static readonly Color Bone = new Color32(253,237,204,255);
    protected Button key;
    protected Color face = new Color32(18,44,48,255), trim = Gold;
    protected bool hot, held, focus, available;
    protected float shine;
    protected VertexHelper mesh;
    private bool primary,menu;
    private TextMeshProUGUI title;
    private Color normalText;
    private void TintDisabled(bool enabled)
    {
        if(!title)title=GetComponentInChildren<TextMeshProUGUI>();
        if(!title)return;
        if(!enabled){
            normalText=title.color;
            title.color=new Color32(139,160,156,255);
        } else if(normalText.a>0){
            title.color=normalText;
            normalText=Color.clear;
        }
    }
    private string symbol;
    private readonly Vector2[] corners=new Vector2[8];

    public static BrassPlate Fit(Button b,Color? fill=null,Color? edge=null)
    {
        if(b==null || !b.TryGetComponent<Image>(out var image)) return null;
        var plate=b.GetComponent<BrassPlate>() ?? b.gameObject.AddComponent<BrassPlate>();
        plate.Bind(b);
        plate.Palette(fill??new Color32(18,44,48,255),edge??new Color32(184,158,111,255));
        return plate;
    }

    protected void Bind(Button b)
    {
        key=b;
        var image=b.GetComponent<Image>();
        image.sprite=null;
        image.type=Image.Type.Simple;
        image.color=Color.white;
        image.raycastTarget=true;
        image.canvasRenderer.SetColor(Color.white);
        b.targetGraphic=image;
        b.transition=Selectable.Transition.None;
        available=true;
        graphic.SetVerticesDirty();
    }

    public void Palette(Color fill, Color edge)
    {
        primary=fill.grayscale>.56f && fill.a>.4f;
        face=primary?fill:Color.Lerp(new Color32(14,36,41,255),fill,fill.a*.63f);
        face.a=1;
        trim=edge.a<.32f?new Color32(106,141,139,255):edge;
        trim.a=1;
        graphic.SetVerticesDirty();
    }

    public static void Menu(Button b,bool main)
    {
        if(!b)return;
        var p=Fit(b,main ? Gold : new Color32(13,38,43,255),main ? Bone : new Color32(181,150,99,255));
        p.menu=true;
        p.symbol=b.name;
        var t=b.GetComponentInChildren<TextMeshProUGUI>();
        if(t!=null){
            t.color=main?Ink:Bone;
            t.fontSize=main?26:22;
            t.characterSpacing=5;
            t.alignment=TextAlignmentOptions.Left;
            t.rectTransform.offsetMin=new Vector2(76,0);
            t.rectTransform.offsetMax=new Vector2(-30,0);
        }
    }

    protected override void OnDisable(){base.OnDisable();hot=held=focus=false;shine=0;}
    public void OnPointerEnter(PointerEventData e){hot=true;if(available&&BattleAudio.Instance)BattleAudio.Instance.KeySound(false);}
    public void OnPointerExit(PointerEventData e){hot=held=false;}
    public void OnPointerDown(PointerEventData e){if(e.button==PointerEventData.InputButton.Left){held=true;if(available&&BattleAudio.Instance)BattleAudio.Instance.KeySound(true);graphic.SetVerticesDirty();}}
    public void OnPointerUp(PointerEventData e){held=false;graphic.SetVerticesDirty();}
    public void OnSelect(BaseEventData e){focus=!(e is PointerEventData);}
    public void OnDeselect(BaseEventData e){focus=false;}
    protected virtual void Update()
    {
        if(!key)return;
        bool active=key.IsInteractable();
        float value=Mathf.MoveTowards(shine,active&&(hot||focus)?1:0,Time.unscaledDeltaTime*8);
        if(available==active && value==shine)return;
        if(available!=active&&!(this is DoorSeal))TintDisabled(active);
        available=active;shine=value;
        graphic.SetVerticesDirty();
    }

    protected void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color low,Color high)
    {
        int n=mesh.currentVertCount;
        mesh.AddVert(a,low,Vector2.zero);mesh.AddVert(b,high,Vector2.zero);
        mesh.AddVert(c,high,Vector2.zero);mesh.AddVert(d,low,Vector2.zero);
        mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
    }
    protected void Line(float x,float y,float u,float v,float width,Color tint)
    {
        var a=new Vector2(x,y);var b=new Vector2(u,v);
        var n=new Vector2(y-v,u-x).normalized*(width*.5f);
        Quad(a-n,a+n,b+n,b-n,tint,tint);
    }
    protected void Disc(float x,float y,float radius,Color tint,int count=20,float angle=0)
    {
        int start=mesh.currentVertCount;
        var center=new Vector2(x,y);
        mesh.AddVert(center,tint,Vector2.zero);
        for(int i=0;i<count;i++){
            float r=angle-i*Mathf.PI*2/count;
            mesh.AddVert(center+radius*new Vector2(Mathf.Cos(r),Mathf.Sin(r)),tint,Vector2.zero);
        }
        for(int i=0;i<count;i++)mesh.AddTriangle(start,start+i+1,start+(i+1)%count+1);
    }
    protected void Panel(float x,float y,float w,float h,float cut,Color low,Color high)
    {
        float l=x-w,r=x+w,b=y-h,t=y+h;
        cut=Mathf.Clamp(cut,0,Mathf.Min(w,h));
        corners[0]=new Vector2(l+cut,b);corners[1]=new Vector2(l,b+cut);
        corners[2]=new Vector2(l,t-cut);corners[3]=new Vector2(l+cut,t);
        corners[4]=new Vector2(r-cut,t);corners[5]=new Vector2(r,t-cut);
        corners[6]=new Vector2(r,b+cut);corners[7]=new Vector2(r-cut,b);
        int start=mesh.currentVertCount;
        for(int i=0;i<8;i++)mesh.AddVert(corners[i],Color.Lerp(low,high,Mathf.InverseLerp(b,t,corners[i].y)),Vector2.zero);
        for(int i=1;i<7;i++)mesh.AddTriangle(start,start+i,start+i+1);
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if(!IsActive()||!key)return;
        mesh=vh;vh.Clear();
        Rect r=graphic.rectTransform.rect;
        float w=r.width*.5f,h=r.height*.5f,x=r.center.x,y=r.center.y;
        if(w<6||h<6)return;
        bool down=available&&held;
        Color rim=available?Color.Lerp(trim,Jade,shine):new Color32(73,89,87,255);
        Color baseColor=available?Color.Lerp(face,primary?Bone:new Color32(39,87,86,255),shine*.74f):new Color32(36,47,49,255);
        if(down)baseColor=Color.Lerp(baseColor,Ink,.28f);
        float cut=Mathf.Min(11,h*.38f);
        Panel(x,y-2,w+1,h+1,cut,Ink,Ink);
        if(down)y-=2;
        Panel(x,y,w,h,cut,Color.Lerp(rim,Ink,.55f),rim);
        Panel(x,y,w-1.6f,h-1.6f,cut-1,Ink,Ink);
        Panel(x,y,w-3,h-3,cut-2,Color.Lerp(baseColor,Ink,primary?.18f:.34f),Color.Lerp(baseColor,rim,primary?.32f:.10f));
        if(w>66 && h>=19 && h<57){
            var mark=primary?Ink:rim;
            float right=x+w-14;
            if(menu){
                float sx=x-w+34;
                DrawMark(sx,y,mark);
                Line(sx+28,y-12,sx+28,y+12,1,mark);
                right-=10-shine*6;
                Line(right-5,y+7,right+2,y,2,mark);
                Line(right-5,y-7,right+2,y,2,mark);
            }
            else{
                Disc(x-w+11,y,3.3f,mark,4);
                Disc(x+w-11,y,3.3f,mark,4);
            }
        }
        if(shine>0)Line(x-w+cut,y-h+1,x-w+cut+2*(w-cut)*shine,y-h+1,2.4f,primary?Bone:Jade);
    }
    private void DrawMark(float x,float y,Color c)
    {
        Color dark=primary?Gold:Ink;
        if(symbol=="CodexButton"){
            for(int i=-1;i<=1;i+=2){
                Line(x,y-10,x+12*i,y-7,2,c);Line(x,y+7,x+12*i,y+10,2,c);
                Line(x+12*i,y+10,x+12*i,y-8,2,c);
            }
            Line(x,y-10,x,y+7,2,c);
        }else if(symbol=="SettingsButton"){
            for(int i=0;i<8;i++){float a=i*.785398f;Line(x,y,x+13*Mathf.Cos(a),y+13*Mathf.Sin(a),4,c);}
            Disc(x,y,10,c);Disc(x,y,6,dark);Disc(x,y,3,c);
        }else if(symbol=="QuitButton"){
            Disc(x,y-1,11,c);Disc(x,y-1,8,dark);Line(x,y+4,x,y+13,9,dark);Line(x,y,x,y+13,3,c);
        }else if(symbol=="ContinueButton"){
            Disc(x,y,13,c);Disc(x,y,10,dark);Line(x,y,x,y+8,2,c);Line(x,y,x+6,y-3,2,c);
        }else{
            Disc(x,y,14,c,4);Disc(x,y,10,dark,4);Disc(x,y,5,c,4);
            Line(x-18,y,x-9,y,2,c);Line(x+9,y,x+18,y,2,c);
        }
    }
}
