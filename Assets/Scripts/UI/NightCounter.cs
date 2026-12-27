using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using DG.Tweening;
using static SalvageLayout;
using Item=CounterStock.Item;

public sealed class NightCounter : MonoBehaviour
{
    static NightCounter active;
    static readonly Color Ink=new Color32(9,24,27,255);
    static readonly Color Rust=new Color32(255,156,129,255);
    static readonly Color Glass=new Color32(7,22,25,228);
    readonly Dictionary<Item,Button> tickets=new Dictionary<Item,Button>();
    readonly Dictionary<Item,FiledCard> faces=new Dictionary<Item,FiledCard>();
    RectTransform page;
    Transform canvas;
    GameManager gm;
    CounterStock stock;
    Item chosen;
    readonly List<Button> swapKeys=new List<Button>();
    void RefreshSwaps()
    {
        if(!stock.vending || !LongShift.Active)return;
        if(chosen!=null && chosen.Exchange)
        {
            chosen=null;
            heading.text="本层限选一件";
            detail.text="";
            due.text="可用补给点  "+gm.currentGold;
        }
        foreach(var old in swapKeys){old.gameObject.SetActive(false);Destroy(old.gameObject);}
        swapKeys.Clear();
        stock.ListSwaps();
        for(int i=0;i<stock.swaps.Count;i++)
        {
            var it=stock.swaps[i];
            var key=Key(page,"Swap_"+it.asset,"",(i-(stock.swaps.Count-1)*.5f)*366,323,342,58,21);
            key.onClick.AddListener(()=>Select(it));
            swapKeys.Add(key);
        }
    }
    Pocket balance;
    TextMeshProUGUI heading,detail,due;
    Button buy;
    bool leaving;

    public static void Mount(Transform canvas)
    {
        var old=canvas.Find("OpenSupply");
        if(!CounterStock.Available){if(old)old.gameObject.SetActive(false);return;}
        if(!old)
        {
            var key=UiSkin.CreateButton(canvas,"OpenSupply","补给机",Vector2.one,Vector2.one,
                new Vector2(-394,-44),new Vector2(158,52),22);
            BrassPlate.Fit(key,new Color32(24,60,59,255),Gold);
            key.onClick.AddListener(()=>{
                if(!CounterStock.Available || active || PauseMenu.IsOpen || DeckLedger.IsOpen || canvas.Find("RelicChoice"))return;
                Show(canvas,null);
            });
        }
        RefreshKey(canvas);
    }

    static void RefreshKey(Transform canvas)
    {
        var t=canvas.Find("OpenSupply");
        if(!t)return;
        t.gameObject.SetActive(true);
        var b=t.GetComponent<Button>();
        bool used=GameManager.Instance.supplyFloor>=CounterStock.Floor;
        b.GetComponentInChildren<TextMeshProUGUI>().text=used?"已取货":"补给机";
        b.interactable=!used;
    }

    public static bool Dismiss()
    {
        if(!active || !active.stock.vending)return false;
        active.Close();
        return true;
    }

    public static void Show(Transform parent,ShopController room)
    {
        var bg=UiSkin.CreatePanel(parent,"NightCounter",new Color(.01f,.04f,.05f,.16f));
        bg.raycastTarget=true;
        if(!room)
        {
            var backdrop=UiSkin.CreatePanel(bg.transform,"Lift",Color.white);
            backdrop.sprite=LongShift.Active ? Regions.Hall(Regions.Current) : UiSkin.LoadSprite("Art/shift_shaft");
            backdrop.gameObject.AddComponent<FullBleedImage>();
            UiSkin.CreatePanel(bg.transform,"Shade",new Color(.01f,.04f,.05f,.38f));
        }
        active=bg.gameObject.AddComponent<NightCounter>();
        active.Build(parent,room);
    }

    void Build(Transform parent,ShopController room)
    {
        canvas=parent;
        gm=GameManager.Instance;
        stock=new CounterStock(gm,room);
        page=Surface(transform,"Counter");
        bool machine=stock.vending;
        if(machine) Machine(); else Shop();
        var market=Key(page,"CounterMarket","股市   M",machine?0:-207,machine?-414:415,machine?265:167,62,23);
        BrassPlate.Fit(market,new Color32(17,63,61,255),Gold);
        market.onClick.AddListener(()=>{if(!leaving && !PauseMenu.IsOpen)MarketPanel.Open(canvas);});
        var button=Key(page,"CounterDeck","查看牌库",machine?-435:110,-414,222,62,23);
        button.onClick.AddListener(()=>DeckLedger.Open(canvas,machine?"返回补给机":"返回商店"));
        Key(page,"CounterBack",machine?"返回地图":"离开商店",machine?435:667,-414,220,62,23)
            .onClick.AddListener(Close);
        Refresh();
        if(LivingLayer.Enabled)
        {
            var g=page.gameObject.AddComponent<CanvasGroup>();
            g.alpha=0;
            g.DOFade(1,.21f).SetLink(gameObject);
        }
    }

    void Close()
    {
        if(leaving || DeckLedger.IsOpen || PauseMenu.IsOpen)return;
        leaving=true;
        if(!stock.vending){SceneManager.LoadScene("MapScene");return;}
        RefreshKey(canvas);
        gameObject.SetActive(false);
        active=null;
        Destroy(gameObject);
    }

    void Balance(float x,float y)
    {
        var p=Box(page,"Purse",x,y,541,89);
        InstrumentFace.Add(p,InstrumentFace.Style.Readout,Green);
        balance=new Pocket(p,0,0,1.15f,false);
    }

    void Shop()
    {
        Balance(-573,415);
        var shelf=Box(page,"Display",353,0,922,957);
        Afterglow.Behind(shelf,1510,1660);
        Label(shelf,"ShopName","夜间小卖部",0,415,654,74,50,UiSkin.Ink).characterSpacing=10;
        Rail(shelf,-335,412,158,Brass);
        Rail(shelf,335,412,158,Brass);
        Label(shelf,"Quote",Quote(),0,343,880,46,23,Gold);
        for(int i=0;i<3;i++)
        {
            float x=(i-1)*300;
            var spot=Box(shelf,"Light"+i,x,285,240,40);
            Plate(spot,"Lamp",0,7,167,5,Brass);
            Plate(spot,"Tube",0,3,121,4,Gold);
            var glow=Plate(spot,"Beam",0,-60,310,210,new Color(1,.78f,.42f,.29f));
            glow.sprite=CardMotes.SoftSprite();
        }
        int card=0,relic=0;
        foreach(Item it in stock.items)
        {
            if(it.card!=null)
            {
                float x=(card-1)*300;
                Card(shelf,it,x,101,1.36f,card);
                Ticket(shelf,it,"Price"+card,x,-104,232,55);
                card++;
            }
            else if(it.relic!=null)
            {
                float x=(stock.items.FindAll(v=>v.relic!=null).Count==1)?0:(relic==0?-224:224);
                var b=Ticket(shelf,it,"Relic"+relic,x,-243,429,137);
                var icon=Plate(b.transform,"Icon",-154,0,83,83,Color.white);
                icon.sprite=RelicDraft.Art(it.relic.Id);
                icon.preserveAspect=true;
                Label(b.transform,"RelicName",it.Name,37,29,260,43,26,UiSkin.Ink);
                var tag=b.GetComponentInChildren<TextMeshProUGUI>();
                UiSkin.SetRect(tag.gameObject,Vector2.one*.5f,Vector2.one*.5f,new Vector2(37,-25),new Vector2(261,41));
                relic++;
            }
            else Ticket(shelf,it,"Drink",32,-414,293,62);
        }
        if(relic==0)Label(shelf,"NoRelics","暂无适用遗物",0,-245,680,68,24,Green);
        Beam(shelf,-55,920);
        Beam(shelf,-335,920);
        Receipt(-505,-303,598,320);
    }

    void Beam(Transform parent,float y,float width)
    {
        Plate(parent,"Ledge",0,y,width,18,new Color32(59,38,25,255));
        Plate(parent,"Lip",0,y+7,width,4,Gold);
        Plate(parent,"Edge",0,y-7,width,2,Brass);
        for(int s=-1;s<=1;s+=2)
        {
            var p=Plate(parent,"Stud",s*(width/2-14),y,7,7,Gold);
            UiSkin.Circle(p,Gold);
        }
    }

    void Machine()
    {
        var housing=Box(page,"Dispenser",0,0,1218,978);
        InstrumentFace.Add(housing,InstrumentFace.Style.Readout,Gold);
        Label(page,"Machine","夜班补给机",-289,419,517,60,37,Gold,TextAlignmentOptions.Left);
        Balance(283,415);
        if(LongShift.Active)RefreshSwaps();
        else Label(page,"Policy","本层限选一件    ·    "+Quote(),0,322,1098,48,23,Green);
        Beam(page,280,1120);
        int i=0;
        foreach(Item it in stock.items)
        {
            float x=(i-(stock.items.Count-1)*.5f)*366;
            var box=Plate(page,"Bay"+i,x,63,337,383,Glass);
            UiSkin.Frame(box,new Color32(11,36,39,255),Brass,2,15);
            box.raycastTarget=true;
            var key=box.gameObject.AddComponent<Button>();
            key.transition=Selectable.Transition.None;
            key.navigation=new Navigation{mode=Navigation.Mode.None};
            key.onClick.AddListener(()=>Select(it));
            var glow=Plate(box.transform,"Lit",0,32,356,366,new Color(.26f,.84f,.76f,.27f));
            glow.sprite=CardMotes.SoftSprite();
            Plate(box.transform,"Tube",0,174,181,4,Green);
            if(it.card!=null)Card(page,it,x,95,1.08f,i);
            else
            {
                var obj=Plate(box.transform,"Item",0,74,160,152,Color.white);
                if(it.relic!=null)
                {
                    obj.sprite=RelicDraft.Art(it.relic.Id);
                    obj.preserveAspect=true;
                }
                else
                {
                    obj.color=Color.clear;
                    Cup(obj.transform);
                }
                Label(box.transform,"Name",it.heal>0?"热饮   ·   生命 +"+it.heal:it.Name,0,-62,316,52,26,UiSkin.Ink);
            }
            Ticket(page,it,"BayPrice"+i,x,-71,273,63);
            i++;
        }
        Beam(page,-149,1120);
        Receipt(0,-267,1110,184);
        for(int j=-8;j<=8;j++)if(Mathf.Abs(j)>=6)Plate(page,"Vent",j*28,-416,10,40,Brass).transform.localRotation=Quaternion.Euler(0,0,-22);
    }

    static void Cup(Transform p)
    {
        var handle=Plate(p,"Handle",49,-14,62,62,Gold);
        UiSkin.Circle(handle,Gold);
        UiSkin.Circle(Plate(p,"Hole",49,-14,46,46,Ink),Ink);
        UiSkin.Frame(Plate(p,"Mug",-11,-14,113,88,Gold),new Color32(238,207,148,255),Brass,3,13);
        Plate(p,"Stripe",-11,-11,110,24,new Color32(140,67,44,255));
        Plate(p,"Rim",-11,26,119,9,UiSkin.Ink);
        for(int i=-1;i<=1;i++)
        {
            var steam=Plate(p,"Steam",i*23-10,52,5,25,Green);
            steam.transform.localRotation=Quaternion.Euler(0,0,-18);
            if(LivingLayer.Enabled)steam.DOFade(.14f,.72f+i*.12f).SetLoops(-1,LoopType.Yoyo).SetLink(p.gameObject);
        }
    }

    string Quote()=> "蛾粉 · 卡牌 "+MarketSystem.Signed(stock.delta)+"    /    矿脉 · 遗物 "+
        MarketSystem.Signed(MarketSystem.Offset("ore"))+"    /    胶市 · 热饮 "+MarketSystem.Signed(MarketSystem.Offset("glue"));

    void Card(Transform p,Item it,float x,float y,float scale,int index)
    {
        var c=FiledCard.Add(p,DeckNotes.Resolve(it.card),scale);
        if(it.card!=null && DeckNotes.Resolve(it.card).HitsPerTick>0)
            c.PreviewReward(DeckNotes.Resolve(it.card),gm.style==Discipline.Chain);
        c.name="Stock"+index;
        c.Face.anchoredPosition=new Vector2(x,y);
        c.Button.onClick.AddListener(()=>Select(it));
        c.focus=hot=>{
            if(!LivingLayer.Enabled || it.sold)return;
            c.Face.DOKill();
            c.Face.DOAnchorPosY(hot?y+8:y,.12f).SetLink(c.gameObject);
        };
        faces[it]=c;
    }

    Button Ticket(Transform p,Item it,string name,float x,float y,float w,float h)
    {
        var b=Key(p,name,"",x,y,w,h,22);
        b.onClick.AddListener(()=>Select(it));
        tickets[it]=b;
        return b;
    }

    void Receipt(float x,float y,float w,float h)
    {
        var plate=Box(page,"Register",x,y,w,h);
        InstrumentFace.Add(plate,InstrumentFace.Style.Readout,Gold);
        if(stock.vending)
        {
            heading=Label(plate,"ItemTitle","",-194,46,653,46,27,Gold,TextAlignmentOptions.Left);
            detail=Label(plate,"Effect","",-194,-22,653,84,21,UiSkin.Ink,TextAlignmentOptions.Left);
            due=Label(plate,"After","",335,45,366,40,21,Green);
            buy=Key(plate,"Buy","",335,-29,333,65,23);
        }
        else
        {
            heading=Label(plate,"ItemTitle","",0,108,541,51,29,Gold);
            detail=Label(plate,"Effect","",0,31,535,92,22,UiSkin.Ink);
            due=Label(plate,"After","",0,-39,541,40,21,Green);
            buy=Key(plate,"Buy","",0,-100,390,63,24);
        }
        UiSkin.StyleButton(buy,23,Gold,Gold,Ink);
        buy.onClick.AddListener(Buy);
        heading.text=stock.vending?"本层限选一件":"「还没到打烊的时候。」";
        detail.text=stock.vending?LongShift.Active?"上排用一份持仓兑换，下排用补给点购买。":"点选货格查看效果。":"看中什么点一下，我把价钱算给你。\n遗物也可以先看，再决定要不要带走。";
        due.text="可用补给点  "+gm.currentGold;
    }

    public static void RefreshMethod()
    {
        if(!active)return;
        active.RefreshSwaps();
        foreach(var pair in active.faces)
        {
            var def=DeckNotes.Resolve(pair.Key.card);
            if(def.HitsPerTick>0)pair.Value.PreviewReward(def,active.gm.style==Discipline.Chain);
        }
        if(active.chosen!=null)active.Select(active.chosen,true);
        else active.Refresh();
    }

    public static MarketPanel.Order CurrentBill()
    {
        if(!active || active.leaving)return null;
        var owner=active;
        var it=owner.chosen;
        return new MarketPanel.Order
        {
            back=owner.stock.vending?"返回补给机":"返回商店",
            name=it!=null && it.Exchange?null:it?.Name,
            price=it?.price??0,
            refresh=()=>{
                if(!owner)return;
                if(owner.chosen!=null)owner.Select(owner.chosen,true);
                else{owner.due.text="可用补给点  "+owner.gm.currentGold;owner.Refresh();}
            }
        };
    }
    bool RaiseCash=>chosen!=null && !chosen.Exchange && !stock.Closed && !chosen.sold &&
        (chosen.heal<=0 || stock.Recovery(chosen)>0) && gm.currentGold<chosen.price && MarketPanel.LiquidCash>0;

    void Select(Item item,bool refresh=false)
    {
        if(stock.Closed || leaving || !refresh && (DeckLedger.IsOpen || PauseMenu.IsOpen) || item.sold)return;
        chosen=item;
        heading.text=item.Exchange?MarketSystem.Find(item.asset).name+" ×1    →    "+(item.heal>0?"加量热饮":item.Name):item.Name;
        if(item.card!=null)
        {
            var def=DeckNotes.Resolve(item.card);
            CardTerms.Set(detail,DeckNotes.Describe(gm,def,true));
        }
        else if(item.relic!=null)
        {
            CardTerms.Set(detail,item.relic.Desc);
        }
        else detail.text="回复 "+stock.Recovery(item)+" 点生命  ·  "+gm.currentPlayerHp+" → "+(gm.currentPlayerHp+stock.Recovery(item))+
            (stock.vending?"\n取走热饮后，本层其余货格将关闭。":"\n每次到访限购一杯");
        string issue=stock.Problem(item);
        due.color=issue==null?Green:Rust;
        due.text=issue??("支付 "+item.price+" 点    ·    余 "+(gm.currentGold-item.price)+" 点");
        if(item.Exchange && issue==null)due.text="消耗 1 份，现价 "+MarketSystem.Find(item.asset).price+" 点";
        Refresh();
    }

    void Refresh()
    {
        balance?.Sync(gm);
        foreach(var pair in tickets)
        {
            var it=pair.Key;
            bool available=stock.Problem(it)==null;
            bool taken=it.sold || stock.Closed;
            var b=pair.Value;
            b.interactable=!taken;
            b.GetComponent<BrassPlate>().Palette(chosen==it?new Color32(29,78,78,255):Ink,chosen==it?Green:Brass);
            var label=b.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            label.text=it.sold?"已售出":stock.Closed?"已关闭":
                it.heal>0 && !stock.vending?"热饮 +"+it.heal+"  ·  "+it.price+" 点":it.price+" 补给点";
            label.color=taken?Grey:available?Gold:Rust;
            if(faces.TryGetValue(it,out var c))
            {
                c.Button.interactable=!taken;
                c.Pin(it==chosen);
                c.GetComponent<CanvasGroup>().alpha=taken?.34f:1;
            }
        }
        for(int i=0;i<swapKeys.Count;i++)
        {
            var it=stock.swaps[i];
            var a=MarketSystem.Find(it.asset);
            bool owned=it.relic!=null && gm.HasRelic(it.relic.Id);
            var button=swapKeys[i];
            button.interactable=!stock.Closed && !owned;
            var text=button.GetComponentInChildren<TextMeshProUGUI>();
            text.text=a.name+"  →  "+(it.heal>0?"生命 +32":it.Name)+(owned?"  已有":"");
            text.color=chosen==it?Gold:a.units>0?Green:Grey;
        }
        bool raise=RaiseCash;
        buy.interactable=raise || chosen!=null && stock.Problem(chosen)==null;
        if(raise)due.text="还差 "+(chosen.price-gm.currentGold)+" 点    ·    持仓可卖 "+MarketPanel.LiquidCash+" 点";
        if(chosen!=null && chosen.Exchange && !stock.Closed)
        {
            bool missing=MarketSystem.UnitsOf(chosen.asset)<1 &&
                (chosen.heal==0 || stock.Recovery(chosen)>0) && MarketSystem.Layer<MarketSystem.LastFloor;
            buy.interactable=missing || stock.Problem(chosen)==null;
            buy.GetComponentInChildren<TextMeshProUGUI>().text=missing?"前往股市":"确认兑换";
            return;
        }
        buy.GetComponentInChildren<TextMeshProUGUI>().text=stock.Closed?"本层已取货":
            chosen==null?"请先选商品":raise?"去股市变现":"确认购买    "+chosen.price+" 点";
    }

    void Buy()
    {
        if(chosen==null || leaving || DeckLedger.IsOpen || PauseMenu.IsOpen)return;
        if(RaiseCash || chosen.Exchange && MarketSystem.UnitsOf(chosen.asset)<1)
        {
            MarketPanel.Open(canvas,chosen.asset);
            return;
        }
        var item=chosen;
        chosen=null;
        bool ok=stock.Buy(item,out string message);
        heading.text=ok?"交易完成":"未购买";
        detail.text=message;
        due.color=Green;
        due.text="剩余补给点  "+gm.currentGold;
        Refresh();
        if(ok && BattleAudio.Instance)BattleAudio.Instance.Play(item.heal>0?"card_heal":"print",.78f);
        if(ok && LivingLayer.Enabled)
        {
            var rt=heading.rectTransform;
            rt.DOKill();
            rt.localScale=Vector3.one*.86f;
            rt.DOScale(1,.25f).SetEase(Ease.OutBack).SetLink(gameObject);
        }
    }
}
