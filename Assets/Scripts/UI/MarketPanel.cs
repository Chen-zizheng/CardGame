using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using CardCombat;

// 地图只露出入口。行情、下单与存档都由同一份市场状态驱动。
public sealed class MarketPanel : MonoBehaviour
{
    static readonly Vector2 C=Vector2.one*.5f;
    static readonly Color Ink=new Color32(9,24,28,255), Deep=new Color32(12,33,38,255);
    static readonly Color Gold=new Color32(245,200,130,255), White=new Color32(246,242,221,255);
    static readonly Color Quiet=new Color32(158,191,187,255), Line=new Color32(54,85,85,255);
    static readonly Color Down=new Color32(97,224,184,255);
    static MarketPanel current;
    int index;
    bool more;
    int purchasesPage = -1;
    static string Points(double value) => (System.Math.Abs(value)<.005 ? 0 : value).ToString("0.##");
    static string Gain(double value) => (value>=.005 ? "+" : "") + Points(value);
    static int recent;
    Transform frame, page;
    TextMeshProUGUI status;
    string receipt="";
    MarketAsset Selected => MarketSystem.Assets[index];



    public static void Create(Transform canvas)
    {
        if(canvas.Find("OpenMarket"))return;
        var b=UiSkin.CreateButton(canvas,"OpenMarket","    股市",Vector2.one,Vector2.one,
            new Vector2(-220,-44),new Vector2(158,52),23);
        BrassPlate.Fit(b,new Color32(24,60,59,255),Gold);
        Segment(b.transform,-54,-6,-45,4,Gold,3);
        Segment(b.transform,-45,4,-35,-2,Gold,3);
        Segment(b.transform,-35,-2,-23,10,Gold,3);
        b.onClick.AddListener(()=>Open(canvas));
    }
    public sealed class Order
    {
        public string back, name;
        public int price;
        public System.Action refresh;
    }
    Order order;
    float previousScale;
    bool stopped;
    public static bool IsOpen=>current;
    public static int LiquidCash
    {
        get
        {
            int value=0;
            if(MarketSystem.Ready)foreach(var a in MarketSystem.Assets)if(a.units>0)value+=a.units*a.price;
            return value;
        }
    }
    public static bool Available
    {
        get
        {
            if(!MarketSystem.Ready || MarketSystem.Layer<1 || !GameManager.Instance || !MapManager.Instance)return false;
            switch(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)
            {
                case "MapScene":case "ShopScene":case "CampfireScene":case "RewardScene":return true;
                case "BattleScene":return BattleSystem.Instance && BattleSystem.Instance.CanTrade;
                default:return false;
            }
        }
    }
    public static void Toggle()
    {
        if(Dismiss() || !Available)return;
        Canvas root=null;
        foreach(var c in FindObjectsOfType<Canvas>())
            if(c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay && (!root || c.sortingOrder>root.sortingOrder))root=c;
        if(root)Open(root.transform);
    }
    public static void Open(Transform canvas,string asset=null)
    {
        if(!canvas || current || !Available)return;
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        var bill=NightCounter.CurrentBill()??CampfireController.CurrentBill()??PumpRoom.CurrentBill();
        if(bill==null && scene!="MapScene")
            bill=new Order{back=scene=="BattleScene"?"返回战斗":"返回选牌"};
        var bg=UiSkin.CreatePanel(canvas,"Exchange",Color.white);
        bg.raycastTarget=true;
        bg.sprite=UiSkin.LoadSprite("Art/shift_kiosk");
        LivingLayer.Add(bg.transform,"shift_kiosk");
        ShaftShade.Add(bg.transform,false,true);
        BattleAudio.Ensure().Play("ui_confirm",.65f);
        current=bg.gameObject.AddComponent<MarketPanel>();
        current.order=bill;
        var terminal=Box(bg.transform,"Terminal",0,0,922,890,Deep);
        UiSkin.Frame(terminal,new Color32(7,23,29,245),new Color32(169,142,99,235),2,18);
        current.frame=terminal.transform;
        current.index=Mathf.Clamp(recent,0,MarketSystem.Assets.Count-1);
        if(bill!=null)
        {
            int gap=bill.price-GameManager.Instance.currentGold;
            int best=-1,excess=int.MaxValue,most=0;
            for(int i=0;i<MarketSystem.Assets.Count;i++)
            {
                var a=MarketSystem.Assets[i];
                if(a.units<=0)continue;
                int total=a.price*a.units;
                if(gap>0 && total>=gap)
                {
                    int spare=(gap+a.price-1)/a.price*a.price-gap;
                    if(spare<excess){best=i;excess=spare;}
                }
                else if(excess==int.MaxValue && total>most){best=i;most=total;}
            }
            if(best>=0)current.index=best;
        }
        if(asset!=null)
        {
            int tab=MarketSystem.Assets.FindIndex(a=>a.id==asset);
            if(tab>=0)current.index=tab;
        }
        if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
        current.previousScale=Time.timeScale;
        current.stopped=Time.timeScale>0;
        if(current.stopped)Time.timeScale=0;
        current.Draw();
    }
    void Resume()
    {
        if(stopped)Time.timeScale=previousScale;
        stopped=false;
    }
    public static bool Dismiss()
    {
        if(!current)return false;
        var market=current;
        current=null;
        market.Resume();
        market.gameObject.SetActive(false);
        Destroy(market.gameObject);
        market.order?.refresh?.Invoke();
        return true;
    }
    void OnDestroy(){if(current==this){Resume();current=null;}}

    // Retain the original shop and selection. A sale never buys the item.
    void Payment(MarketAsset a,int cash)
    {
        if(order.price<=0)return;
        int gap=order.price-cash;
        var card=Box(page,"Payment",-976,-188,605,393,new Color(.018f,.072f,.079f,.95f));
        UiSkin.Frame(card,new Color(.018f,.072f,.079f,.94f),new Color(.83f,.65f,.4f,.78f),2,11);
        Transform p=card.transform;
        Label(p,"待支付    /    "+order.name,0,139,521,26,Gold);
        Label(p,gap>0?"还差 "+gap+" 点":"购买后余 "+(-gap)+" 点",0,12,521,31,gap>0?Gold:Down);
        int selling=gap>0 && a.units>0 ? Mathf.Min(a.units,(gap+a.price-1)/a.price) : 0;
        if(gap<=0)
        {
            var back=Key("ReturnToPay",order.back,-976,-306,509,65,23,()=>Dismiss());
            BrassPlate.Fit(back,new Color32(23,88,73,255),Down);
        }
        else
        {
            var sell=Key("SellForBill",selling==0?"当前没有可卖持仓":"卖出 "+a.name+" "+selling+" 份    +"+selling*a.price+" 点",
                -976,-306,509,65,23,()=>Trade(false,false,selling));
            sell.interactable=selling>0;
        }
    }
    void FitScreen()
    {
        var size=((RectTransform)transform).rect.size;
        bool payment=order!=null && order.price>0;
        float s=Mathf.Min(1,size.x/(payment?1850f:980f),size.y/978f);
        frame.localScale=Vector3.one*s;
        ((RectTransform)frame).anchoredPosition=new Vector2(payment?400*s:0,0);
    }
    void OnRectTransformDimensionsChange(){if(frame)FitScreen();}
    static Image Box(Transform root,string id,float x,float y,float w,float h,Color c)
    {
        var img=UiSkin.CreatePanel(root,id,c);
        UiSkin.SetRect(img.gameObject,C,C,new Vector2(x,y),new Vector2(w,h));
        return img;
    }
    static TextMeshProUGUI Label(Transform root,string s,float x,float y,float w,int size,Color c,
        TextAlignmentOptions align=TextAlignmentOptions.Left)
    {
        var t=UiSkin.CreateText(root,"Text",s,C,C,new Vector2(x,y),new Vector2(w,size*1.65f),size,c,align);
        t.enableWordWrapping=false;
        t.enableAutoSizing=true;t.fontSizeMin=Mathf.Min(size,16);t.fontSizeMax=size;
        return t;
    }
    Button Key(string id,string label,int x,int y,int w,int h,int size,UnityEngine.Events.UnityAction click)
    {
        var b=UiSkin.CreateButton(page,id,label,C,C,new Vector2(x,y),new Vector2(w,h),size);
        b.navigation=new Navigation{mode=Navigation.Mode.None};
        b.onClick.AddListener(()=>{if(b.isActiveAndEnabled&&b.interactable)click();});
        return b;
    }
    static void Segment(Transform parent,float x1,float y1,float x2,float y2,Color color,float width)
    {
        float dx=x2-x1,dy=y2-y1;
        var line=Box(parent,"Line",(x1+x2)*.5f,(y1+y2)*.5f,Mathf.Sqrt(dx*dx+dy*dy)+1,width,color);
        line.rectTransform.localEulerAngles=Vector3.forward*Mathf.Atan2(dy,dx)*Mathf.Rad2Deg;
    }
    bool Final=>MapManager.Instance&&MapManager.Instance.mapConfig!=null&&MarketSystem.Layer>=MapManager.Instance.mapConfig.totalLayers;
    void Draw()
    {
        FitScreen();
        if(page){page.gameObject.SetActive(false);Destroy(page.gameObject);}
        page=UiSkin.CreatePanel(frame,"Quotes",Color.clear).transform;
        var a=Selected;
        int cash=GameManager.Instance.currentGold;
        var map=order==null && !PauseMenu.MenuVisible && PumpRoom.HasDesk ? FindObjectOfType<MapView>() : null;
        Label(page,"夜班股市",map?-333:-255,392,map?192:340,46,White);
        if(map)Key("ServiceDesk",Spillway.Floor==8?"来信":"交货",-115,392,148,54,22,()=>{
            var canvas=transform.parent;
            Dismiss();
            PumpRoom.OpenDesk(canvas,map.RebuildMap);
        });
        ShiftIcon.Add(page,ShiftIcon.Shape.Token,46,391,36,Gold);
        Label(page,cash.ToString(),140,391,121,26,Gold);
        Key("MarketBack",PauseMenu.MenuVisible?"返回菜单":order?.back??"返回地图",337,392,172,54,22,()=>Dismiss());
        for(int i=0;i<MarketSystem.Assets.Count;i++){
            int choice=i;
            var row=MarketSystem.Assets[i];
            var b=Key("Quote_"+row.id,row.name+"  "+row.price+(row.units==0?"":row.units>0?"  ·  持 "+row.units:"  ·  空 "+(-row.units)),-286+286*i,289,268,69,row.units==0?25:21,()=>{
                index=recent=choice;more=false;purchasesPage=-1;receipt="";Draw();
            });
            if(i==index){
                BrassPlate.Fit(b,Gold,White);
                b.GetComponentInChildren<TextMeshProUGUI>().color=Ink;
            }
        }
        if (purchasesPage < 0) DrawLineChart(a); else DrawPurchases(a);
        if(order!=null)Payment(a,cash);
        bool shorted=a.units<0;
        DrawPosition(a);
        Key("More",more?"收起":"更多操作",338,-104,164,50,20,()=>{more=!more;Draw();});
        if(!more){
            bool canBuy=cash>=a.price;
            var buy=Key("Buy_"+a.id,shorted?"买回一份":"买一份   -"+a.price,-216,-198,404,76,26,()=>Trade(true,false));
            buy.interactable=shorted ? cash+a.frozen/(-a.units)>=a.price : !Final&&canBuy&&a.units<MarketSystem.MaxLongUnits;
            BrassPlate.Fit(buy,new Color32(23,88,73,255),Down);
            var sell=Key("Sell_"+a.id,"卖一份   +"+a.price,216,-198,404,76,26,()=>Trade(false,false));
            sell.interactable=a.units>0;
            BrassPlate.Fit(sell,new Color32(90,57,29,255),Gold);
            if(Final || shorted)
                Label(page,Final?"仅可卖出或买回":"下层自动买回，涨价会亏损",0,-271,834,21,White,TextAlignmentOptions.Center);
            else if(LongShift.Active)
                Label(page,"第 6 层起，补给机可用一份"+a.name+"换"+(a.id=="glue"?"32 生命":a.id=="ore"?"流派遗物":"流派强化牌"),0,-271,834,21,Down,TextAlignmentOptions.Center);
        }else{
            var sell=Key("Short_"+a.id,"卖空一份",-215,-198,404,76,25,()=>Trade(false,false));
            sell.interactable=MarketSystem.CanOpenShort&&a.units<=0&&a.units>-MarketSystem.ShortLimit && cash>=MarketSystem.Margin(a);
            var close=Key("Close_"+a.id,shorted?"全部买回":"全部卖出",215,-198,404,76,25,()=>Trade(false,true));
            close.interactable=a.units!=0&&(!shorted||cash+a.frozen>=-a.units*a.price);
            Label(page,!MarketSystem.CanOpenShort?"仅进房前可新增空单。持仓可随时卖出或买回。":"每份押 "+MarketSystem.Margin(a)+" 点，本层上限 "+MarketSystem.ShortLimit+" 份。下层自动买回，跌赚涨亏。",0,-271,834,21,White,TextAlignmentOptions.Center);
            Label(page,"冻结 "+MarketSystem.Frozen()+" 点     /     净资产 "+MarketSystem.TotalEquity()+" 点",
                0,-317,834,21,Quiet,TextAlignmentOptions.Center);
        }
        string message=receipt;
        if(message==""&&!string.IsNullOrEmpty(MarketSystem.Settlement))message=MarketSystem.Settlement.Replace("手","份");
        status=Label(page,message,0,more?-392:-337,860,21,Gold,TextAlignmentOptions.Center);
    }
    void DrawPosition(MarketAsset a)
    {
        var strip = Box(page,"Position",-90,-104,664,78,new Color32(9,30,34,237));
        UiSkin.Frame(strip,Deep,Line,1,9);
        if (a.units == 0)
        {
            Label(strip.transform,"暂无持仓",0,0,600,23,Quiet,TextAlignmentOptions.Center);
            return;
        }
        void Figure(string name, string title, string value, float x, Color tint)
        {
            Label(strip.transform,title,x,18,200,17,Quiet,TextAlignmentOptions.Center);
            var amount = Label(strip.transform,value,x,-13,200,27,tint,TextAlignmentOptions.Center);
            amount.name=name;
        }
        foreach (int x in new[]{-110,110}) Box(strip.transform,"Divider",x,0,1,44,Line);
        bool shorted=a.units<0;
        Figure("Held",shorted?"卖空":"持有",Mathf.Abs(a.units)+" 份",-221,White);
        Figure("MyCost",shorted?"卖空均价":"买入均价",a.KnownCost?Points(a.EntryPrice):"未知",0,Gold);
        Figure("OpenProfit","持仓盈亏",a.KnownCost?Gain(a.OpenProfit):"—",221,
            !a.KnownCost || System.Math.Abs(a.OpenProfit)<.005 ? White :
            a.OpenProfit>0 ? Down : new Color32(255,154,119,255));
    }

    void DrawPurchases(MarketAsset a)
    {
        var buys = a.bars.FindAll(b => b.bought > 0);
        const int perPage = 8;
        int pages = Mathf.Max(1,(buys.Count+perPage-1)/perPage);
        purchasesPage = Mathf.Clamp(purchasesPage,0,pages-1);
        var bg = Box(page,"Purchases",0,95,844,255,new Color32(8,27,31,245));
        Label(bg.transform,a.name+"  /  买入记录",-219,88,350,24,Gold);
        Key("PriceHistory","返回走势",323,183,161,49,21,()=>{purchasesPage=-1;Draw();});
        if (pages>1)
        {
            Key("Newer","较新",-28,183,102,46,19,()=>{purchasesPage--;Draw();}).interactable=purchasesPage>0;
            Label(bg.transform,(purchasesPage+1)+" / "+pages,77,88,85,19,White,TextAlignmentOptions.Center);
            Key("Older","较早",178,183,100,46,19,()=>{purchasesPage++;Draw();}).interactable=purchasesPage+1<pages;
        }
        if (buys.Count==0)
            Label(bg.transform,a.units>0?"旧存档未记录买入楼层":"暂无买入记录",0,-13,680,23,Quiet,TextAlignmentOptions.Center);
        for (int i=0;i<perPage;i++)
        {
            int index=buys.Count-1-purchasesPage*perPage-i;
            if (index<0) break;
            var b=buys[index];
            int x=i%2==0?-205:205, y=32-42*(i/2);
            Box(bg.transform,"Row",x,y,389,39,new Color(1,1,1,.045f));
            Label(bg.transform,"第 "+b.floor+" 层",x-118,y,100,20,Quiet);
            var record=Label(bg.transform,b.close+" 点  ×  "+b.bought+" 份",x+44,y,236,22,White,TextAlignmentOptions.Right);
            record.name="BoughtAt"+b.floor;
        }
    }

    void DrawLineChart(MarketAsset a)
    {
        var bars=a.bars.Count<=10?a.bars:a.bars.GetRange(a.bars.Count-10,10);
        int n=bars.Count;
        var bg=Box(page,"History",0,95,844,255,new Color(.016f,.059f,.064f,.72f));
        Label(bg.transform,"现价 "+a.price+" 点",-280,88,231,28,Gold);
        Key("PurchaseHistory","买入记录",323,183,161,49,21,()=>{purchasesPage=0;Draw();});
        int hi=a.price,lo=a.price;
        foreach(var b in bars){hi=Mathf.Max(hi,b.close);lo=Mathf.Min(lo,b.close);}
        float basis = (float)a.EntryPrice;
        float min=a.KnownCost?Mathf.Min(lo,basis):lo, max=a.KnownCost?Mathf.Max(hi,basis):hi;
        float X(int i)=>n==1?0:Mathf.Lerp(-362,362,i/(float)(n-1));
        float Y(float price)=>max==min?-12:Mathf.Lerp(-55,26,(price-min)/(max-min));
        for(int j=0;j<3;j++)Box(bg.transform,"Guide",0,-60+j*46,755,1,Line);
        if (a.KnownCost)
        {
            var rule=Box(bg.transform,"EntryLine",0,Y(basis),754,1,Color.clear);
            for (int x=-368;x<=368;x+=23) Box(rule.transform,"Dash",x,0,12,2,new Color(1f,.77f,.41f,.68f));
            IconTip.Attach(rule.gameObject,a.units>0?"买入均价":"卖空均价",Points(a.EntryPrice)+" 点");
            rule.rectTransform.sizeDelta=new Vector2(754,12);
        }
        for(int i=0;i<n;i++){
            float x=X(i),y=Y(bars[i].close);
            if(i>0)Segment(bg.transform,X(i-1),Y(bars[i-1].close),x,y,UiSkin.Mint,4);
            var dot=Box(bg.transform,"Price"+i,x,y,i==n-1?16:11,i==n-1?16:11,White);
            UiSkin.Circle(dot,i==n-1?Gold:UiSkin.Mint);
            bool bought=bars[i].bought>0;
            if (bought)
            {
                var ring=Box(bg.transform,"BuyMark"+bars[i].floor,x,y,21,21,Gold);
                UiSkin.Circle(ring,Gold);
                var core=Box(ring.transform,"Core",0,0,11,11,Ink);
                UiSkin.Circle(core,Ink);
            }
            if (n>1 || bought)
            {
                var quote=Box(bg.transform,"Quote",x,y+22,75,23,new Color32(8,28,32,220));
                Label(quote.transform,(bought?"买 ":"")+bars[i].close,0,0,73,18,
                    bought||i==n-1?Gold:White,TextAlignmentOptions.Center);
                if (n>1)Label(bg.transform,bars[i].floor+"层",x,-96,80,18,Quiet,TextAlignmentOptions.Center);
            }
        }
    }
    void Trade(bool buy,bool close,int lots=1)
    {
        var a=Selected;
        int before=a.units;
        double entry=a.EntryPrice, average=a.longAverage;
        int barIndex=a.bars.Count-1;
        MarketBar previousBar=barIndex<0?default:a.bars[barIndex];
        int cash=GameManager.Instance.currentGold,frozen=a.frozen,cost=a.longCost,margin=a.margin;
        bool ok=close?MarketSystem.TryClose(a.id):buy?MarketSystem.TryBuy(a.id,lots):MarketSystem.TrySell(a.id,lots);
        if(!ok){status.text="成交失败，请核对手数和余额";return;}
        if(!SaveSystem.SaveTrade(cash))
        {
            a.frozen=frozen;a.margin=margin;
            a.units=before;
            a.longCost=cost;
            a.longAverage=average;
            if (barIndex>=0) a.bars[barIndex]=previousBar;
            GameManager.Instance.currentGold=cash;
            status.text="存档未写入，已撤销本次交易";
            return;
        }
        BattleAudio.Ensure().Play("print",.84f);
        string action=close?"平仓":buy?(before<0?"买回":"买入"):(before>0?"卖出":"卖空");
        int traded=Mathf.Abs(a.units-before);
        string slip=a.name+"已"+action+"  "+traded+" 份 × "+a.price;
        if(entry>0&&Mathf.Abs(before)>Mathf.Abs(a.units)){
            double profit=traded*(a.price-entry)*(before<0?-1:1);
            slip+="    本次盈亏 "+Gain(profit);
        }
        receipt=slip;

        Draw();
    }
}
