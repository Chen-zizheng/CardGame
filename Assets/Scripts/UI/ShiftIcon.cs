using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using static SalvageLayout;

// Vector marks share the card, timeline and inventory palette. No symbol font required.
public sealed class ShiftIcon : MaskableGraphic
{
    public enum Shape { Heart, Token, Clock, Sword, Shield, Basket, Cards, Bolt, Lock }
    public Shape kind;
    public static ShiftIcon Add(Transform parent, Shape kind,float x,float y,float size,Color tint)
    {
        var box=Box(parent,kind.ToString(),x,y,size,size);
        var mark=box.gameObject.AddComponent<ShiftIcon>();
        mark.raycastTarget=false;
        mark.Show(kind,tint);
        return mark;
    }
    public void Show(Shape shape,Color tint)
    {
        if(kind!=shape){kind=shape;SetVerticesDirty();}
        color=tint;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var box=rectTransform.rect;
        var unit=Mathf.Min(box.width,box.height)/24f;
        Color ink=new Color32(11,28,34,255);
        void Poly(Color tint,params float[] xy)
        {
            int start=mesh.currentVertCount;
            for(int i=0;i<xy.Length;i+=2)
            {
                mesh.AddVert(box.center+new Vector2(xy[i],xy[i+1])*unit,tint,Vector2.zero);
                if(i>=4)mesh.AddTriangle(start,start+i/2-1,start+i/2);
            }
        }
        void Disk(float radius,Color tint)
        {
            var xy=new float[64];
            for(int i=0;i<32;i++)
            {
                float a=i*Mathf.PI/16;
                xy[2*i]=radius*Mathf.Sin(a);
                xy[2*i+1]=radius*Mathf.Cos(a);
            }
            Poly(tint,xy);
        }
        void Line(Color tint,float a,float b,float c,float d,float width)
        {
            var v=new Vector2(b-d,c-a).normalized*(width*.5f);
            Poly(tint,a-v.x,b-v.y,a+v.x,b+v.y,c+v.x,d+v.y,c-v.x,d-v.y);
        }
        var light=Color.Lerp(color,Color.white,.58f);
        switch(kind)
        {
            case Shape.Heart:
                for(int s=-1;s<=1;s+=2)
                {
                    Poly(new Color32(116,46,32,255),0,-11,11.8f*s,1,11.8f*s,6,8*s,10,4*s,10,0,7);
                    Poly(new Color32(255,199,119,255),0,-10,11.6f*s,2,11*s,7,8*s,10,4*s,10,0,7);
                    Poly(new Color32(171,25,53,255),0,-8.7f,10.4f*s,2,10*s,6,7.6f*s,8.7f,4*s,8.7f,0,5.4f);
                    Poly(new Color32(244,64,76,255),0,-8.7f,6*s,2,0,5.4f);
                    Poly(new Color32(255,116,112,255),0,5.4f,6*s,2,10*s,6,7.6f*s,8.7f,4*s,8.7f);
                    Poly(new Color32(216,42,60,255),10.4f*s,2,6*s,2,10*s,6);
                }
                Poly(new Color32(255,151,134,255),0,-8.7f,-6,2,0,5.4f);
                Line(new Color32(255,238,211,255),-8,4,-5,7,1.8f);
                break;
            case Shape.Token:
                Disk(11.6f,new Color32(127,68,31,255));
                Disk(10.9f,new Color32(255,183,66,255));
                Disk(9.8f,new Color32(255,226,137,255));
                Disk(8.7f,new Color32(151,77,22,255));
                Disk(7.7f,new Color32(243,159,44,255));
                Poly(new Color32(255,197,72,255),-7,1,-2,7,4,6,7,3,4,-2,-4,-4);
                Poly(new Color32(147,73,28,255),0,6,5,0,0,-6,-5,0);
                Poly(new Color32(255,231,141,255),0,5,3.8f,.3f,0,-4,-3.8f,.3f);
                Poly(ink,0,3,2.4f,.3f,0,-2.5f,-2.4f,.3f);
                Line(light,-8,5,-4,9,1.7f);
                break;
            case Shape.Clock:
                Disk(11,color);Disk(8.35f,ink);
                Line(color,0,-.8f,0,6,2.4f);
                Line(color,-.6f,.5f,5,-3,2.4f);
                break;
            case Shape.Sword:
                Poly(color,-6,-2,6,10,11,11,10,6,-2,-6);
                Poly(light,-6,-2,6,10,11,11,-4,-4);
                Line(color,-9,-9,-4,-4,3);
                Line(color,-10,0,0,-10,3);
                break;
            case Shape.Shield:
                Poly(color,0,11,10,7,9,-3,6,-7,0,-11,-6,-7,-9,-3,-10,7);
                Poly(ink,0,8,7,5,6,-2,0,-8);
                break;
            case Shape.Basket:
                Poly(color,-11,2,11,2,8,-9,-8,-9);
                Line(color,-8,2,-3,10,2.5f);Line(color,8,2,3,10,2.5f);
                for(int i=-1;i<=1;i++)Line(ink,5*i,-1,4*i,-6,1.8f);
                Line(light,-11,2,11,2,2);
                break;
            case Shape.Cards:
                Poly(color,-10,6,3,10,8,-5,-5,-10);
                Poly(ink,-6,9,9,9,9,-10,-6,-10);
                Poly(color,-4,7,9,7,9,-10,-4,-10);
                Line(ink,-2,3,7,3,2);Line(ink,-2,-1,5,-1,2);
                break;
            case Shape.Bolt:
                Poly(color,3,12,-9,-2,-1,-2);Poly(color,-3,-12,9,2,0,2);
                Line(color,-3,0,3,0,3);
                break;
            case Shape.Lock:
                Poly(color,-10,2,10,2,10,-10,-10,-10);
                Line(color,-6,1,-6,7,3);Line(color,6,1,6,7,3);
                Line(color,-7,6,-3,10,3);Line(color,7,6,3,10,3);Line(color,-4,10,4,10,3);
                Line(ink,0,-1,0,-7,3);
                break;
        }
    }
}

public sealed class Pocket
{
    readonly TextMeshProUGUI hp,coins;
    readonly RectTransform meter;
    int health=-1,cash=-1,max=-1;

    public Pocket(Transform parent,float x,float y,float scale=1,bool framed=true)
    {
        var p=Box(parent,"Pocket",x,y,412,72);
        p.localScale=Vector3.one*scale;
        if(framed) InstrumentFace.Add(p,InstrumentFace.Style.Readout,Green);
        var heart=ShiftIcon.Add(p,ShiftIcon.Shape.Heart,-166,0,43,new Color32(255,131,117,255)).rectTransform;
        var token=ShiftIcon.Add(p,ShiftIcon.Shape.Token,46,0,42,Gold).rectTransform;
        var rail=Plate(p,"Meter",-72,-19,125,5,new Color32(67,50,48,255));
        meter=Plate(rail.transform,"Fill",0,0,125,5,new Color32(255,111,101,255)).rectTransform;
        meter.pivot=meter.anchorMin=meter.anchorMax=new Vector2(0,.5f);
        meter.anchoredPosition=Vector2.zero;
        if(LivingLayer.Enabled)
        {
            var pulse=DOTween.Sequence().SetLink(p.gameObject);
            pulse.Append(heart.DOScale(1.09f,.14f)).Append(heart.DOScale(1f,.17f))
                .Append(heart.DOScale(1.045f,.12f)).Append(heart.DOScale(1f,.24f)).AppendInterval(1.21f).SetLoops(-1);
            var spark=Box(token,"Glint",12,11,14,14);
            Plate(spark,"Beam",0,0,2,16,Color.white);
            Plate(spark,"Ray",0,0,12,2,Color.white);
            spark.localScale=Vector3.zero;
            var gleam=DOTween.Sequence().SetLink(p.gameObject);
            gleam.AppendInterval(2.4f).Append(spark.DOScale(1,.21f)).Append(spark.DOScale(0,.44f))
                .Join(spark.DOLocalRotate(new Vector3(0,0,90),.44f)).SetLoops(-1);
        }
        Plate(p,"Divider",6,0,1.5f,33,Brass);
        hp=Label(p,"Life","",-68,4,136,51,29,UiSkin.Ink,TextAlignmentOptions.Left);
        coins=Label(p,"Funds","",133,0,119,51,29,Gold,TextAlignmentOptions.Left);
        hp.raycastTarget=coins.raycastTarget=true;
        IconTip.Attach(hp.gameObject,"生命","当前生命 / 生命上限");
        IconTip.Attach(coins.gameObject,"补给点","用于购物、整备和交易。");
    }
    static void Delta(TextMeshProUGUI value,int change,Color tint)
    {
        if(change==0)return;
        var parent=value.rectTransform;
        var old=parent.Find("Delta");
        if(old){old.name="Spent";old.gameObject.SetActive(false);Object.Destroy(old.gameObject);}
        var tag=Label(parent,"Delta",(change>0?"+":"")+change,-10,-51,124,39,28,change>0?tint:new Color32(255,139,112,255));
        tag.raycastTarget=false;
        tag.fontStyle=FontStyles.Bold;
        tag.gameObject.AddComponent<Shadow>().effectDistance=new Vector2(1,-2);
        var seq=DOTween.Sequence().SetLink(tag.gameObject);
        if(LivingLayer.Enabled)
        {
            parent.DOKill();
            parent.localScale=Vector3.one;
            parent.DOPunchScale(Vector3.one*.13f,.34f,1).SetLink(value.gameObject);
            seq.Append(tag.rectTransform.DOAnchorPosY(-39,1.45f).SetEase(Ease.OutCubic));
        }
        else seq.AppendInterval(1.45f);
        seq.Append(tag.DOFade(0,.35f));
        seq.OnComplete(()=>{if(tag)Object.Destroy(tag.gameObject);});
    }
    public void Sync(GameManager gm,int restored=0,int earned=0)
    {
        if(!gm || !hp || (health==gm.currentPlayerHp && cash==gm.currentGold && max==gm.playerMaxHp))return;
        int dh=health<0?restored:gm.currentPlayerHp-health;
        int dc=cash<0?earned:gm.currentGold-cash;
        health=gm.currentPlayerHp;cash=gm.currentGold;max=gm.playerMaxHp;
        meter.DOKill();
        float fraction=Mathf.Clamp01((float)health/Mathf.Max(1,max));
        if(dh!=0 && LivingLayer.Enabled)
        {
            meter.localScale=new Vector3(Mathf.Clamp01((float)(health-dh)/Mathf.Max(1,max)),1,1);
            meter.DOScaleX(fraction,.38f).SetLink(meter.gameObject);
        }
        else meter.localScale=new Vector3(fraction,1,1);
        hp.text=health+" / "+max;
        hp.color=health*3<=max?new Color32(255,145,116,255):UiSkin.Ink;
        coins.text=cash.ToString();
        Delta(hp,dh,Green);
        Delta(coins,dc,Gold);
    }
}

