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
    static int recent;
    Transform frame, page;
    TextMeshProUGUI status;
    string receipt="";
    MarketAsset Selected => MarketSystem.Assets[index];
    static string Signed(int value)=>value>0?"+"+value:value.ToString();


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
    public static void Open(Transform canvas)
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
        current.frame=Box(bg.transform,"Terminal",380,0,922,890,Color.clear).transform;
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
        if(market.order==null && market.delivered)
        {
            PumpRoom.RefreshMap();
            MountNews(market.transform.parent);
        }
        return true;
    }
    bool delivered;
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
        Label(p,"需要 "+order.price+" 点       手头 "+cash+" 点",0,76,521,24,White);
        Label(p,gap>0?"还差 "+gap+" 点":"已够支付，购买后余 "+(-gap)+" 点",0,11,521,31,gap>0?Gold:Down);
        int selling=gap>0 && a.units>0 ? Mathf.Min(a.units,(gap+a.price-1)/a.price) : 0;
        string hint=gap<=0?"返回后再确认支付":selling>0?"仅卖出所选品种的持仓":"切换到有持仓的品种再卖出";
        if(gap>LiquidCash)hint="全部持仓可卖 "+LiquidCash+" 点，仍差 "+(gap-LiquidCash)+" 点";
        Label(p,hint,0,-49,521,20,Quiet);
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
        float s=Mathf.Min(1,size.x/1810f,size.y/978f);
        frame.localScale=Vector3.one*s;
        ((RectTransform)frame).anchoredPosition=new Vector2(380*s,0);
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
        Label(page,"夜班股市",-255,392,340,46,White);
        Label(page,"补给点   "+cash,78,391,254,26,Gold,TextAlignmentOptions.Right);
        Key("MarketBack",PauseMenu.MenuVisible?"返回菜单":order?.back??"返回地图",337,392,172,54,22,()=>Dismiss());
        for(int i=0;i<MarketSystem.Assets.Count;i++){
            int choice=i;
            var row=MarketSystem.Assets[i];
            var b=Key("Quote_"+row.id,row.name+"   "+row.price+(row.units==0?"":row.units>0?"  ·  持 "+row.units:"  ·  空 "+(-row.units)),-286+286*i,289,268,69,row.units==0?25:22,()=>{
                index=recent=choice;more=false;receipt="";Draw();
            });
            if(i==index){
                BrassPlate.Fit(b,Gold,White);
                b.GetComponentInChildren<TextMeshProUGUI>().color=Ink;
            }
        }
        DrawLineChart(a);
        bool desk=order==null && !PauseMenu.MenuVisible && !DeckLedger.IsOpen &&
            !transform.parent.Find("TalentChoice") && !transform.parent.Find("WaterRoom");
        Orders(a,desk);
        if(order!=null)Payment(a,cash);
        else if(desk)Dispatch(a);
        bool shorted=a.units<0;
        string holding=shorted?"卖空 "+(-a.units)+" 份":"持有 "+a.units+" 份";
        if(shorted)holding+="     /     下层自动买回";
        if(a.units>0&&a.Basis>0)holding+="     /     "+(a.Floating==0?"与买入价持平":a.Floating>0?"赚 "+a.Floating+" 点":"亏 "+(-a.Floating)+" 点");
        Label(page,holding,-88,-104,666,24,White);
        Key("More",more?"收起":"更多操作",338,-104,164,50,20,()=>{more=!more;Draw();});
        if(!more){
            bool canBuy=cash>=a.price;
            var buy=Key("Buy_"+a.id,shorted?"买回一份":"买一份   -"+a.price,-216,-198,404,76,26,()=>Trade(true,false));
            buy.interactable=shorted ? cash+a.frozen/(-a.units)>=a.price : !Final&&canBuy&&a.units<MarketSystem.MaxLongUnits;
            BrassPlate.Fit(buy,new Color32(23,88,73,255),Down);
            var sell=Key("Sell_"+a.id,"卖一份   +"+a.price,216,-198,404,76,26,()=>Trade(false,false));
            sell.interactable=a.units>0;
            BrassPlate.Fit(sell,new Color32(90,57,29,255),Gold);
            string guide=Final?"已到末层，可以卖出持仓。":
                shorted?"下层自动买回，涨价会亏损。":
                a.units>=MarketSystem.MaxLongUnits?"已经持有 6 份，可以等涨价后再卖。":
                !canBuy?"补给点不足，每份需要 "+a.price+" 点。":
                MarketSystem.Source(a.id)+"    /    先卸力或挡满 8 增产，单次伤害满 16 减产";
            Label(page,guide,0,-273,834,21,White,TextAlignmentOptions.Center);
            Label(page,MarketSystem.Outlook(a),0,-320,834,22,UiSkin.Mint,TextAlignmentOptions.Center);
            if(a.bars.Count>1)
            {
                var bar=a.bars[a.bars.Count-1];
                Label(page,"本层 "+MarketSystem.Signed(bar.close-bar.open)+" 点    /    "+(a.last??"历史行情"),0,-364,834,19,Quiet,TextAlignmentOptions.Center);
            }
        }else{
            var sell=Key("Short_"+a.id,"卖空一份",-215,-198,404,76,25,()=>Trade(false,false));
            sell.interactable=!Final&&a.units<=0&&a.units>-MarketSystem.MaxShortUnits && cash>=MarketSystem.Margin(a);
            var close=Key("Close_"+a.id,shorted?"全部买回":"全部卖出",215,-198,404,76,25,()=>Trade(false,true));
            close.interactable=a.units!=0&&(!shorted||cash+a.frozen>=-a.units*a.price);
            Label(page,"每份另押 "+MarketSystem.Margin(a)+" 点，最多 3 份。下层买回退押金，跌赚涨亏。",0,-271,834,21,White,TextAlignmentOptions.Center);
            Label(page,"冻结 "+MarketSystem.Frozen()+" 点     /     净资产 "+MarketSystem.TotalEquity()+" 点"+
                (a.Basis>0&&a.units!=0?"     /     均价 "+(a.Basis/(float)Mathf.Abs(a.units)).ToString("0.##"):""),
                0,-317,834,21,Quiet,TextAlignmentOptions.Center);
            Label(page,Final?"最后一层只能卖出或买回":MarketSystem.Outlook(a),0,-358,834,20,Gold,TextAlignmentOptions.Center);
        }
        string message=receipt;
        if(message==""&&!string.IsNullOrEmpty(MarketSystem.Settlement))message=MarketSystem.Settlement.Replace("手","份");
        status=Label(page,message,0,-410,860,21,Gold,TextAlignmentOptions.Center);
    }
    public static void MountNews(Transform canvas)
    {
        if(!canvas || !MarketSystem.Ready || !Spillway.FacilityMap)return;
        var old=canvas.Find("ClinicWire");
        if(old){old.name="ExpiredNews";old.gameObject.SetActive(false);Destroy(old.gameObject);}
        int f=MarketSystem.Layer;
        bool letter=f>=8 && !string.IsNullOrEmpty(MarketSystem.Letter);
        bool due=f>=6 && f<=7 && MarketSystem.Clinic!=2;
        bool open=f>=2 && f<=5 && MarketSystem.Clinic==0;
        bool signed=f>=2 && f<=5 && MarketSystem.Clinic==1;
        string title=open?"医务室预购    /    五层截止":signed?"已签单    /    六至七层交胶":letter?"医务室来信":due?"医务室收胶    /    七层截止":f==10?"最后一次开市":"夜班行情    /    M";
        string text=letter?MarketSystem.Letter:due?"交 1 份胶，领取 "+MarketSystem.Bid+" 点":
            f==10?"进门前可卖出持仓":MarketSystem.Bulletin(1);
        var key=UiSkin.CreateButton(canvas,"ClinicWire","",Vector2.up,Vector2.up,
            new Vector2(33,-345),new Vector2(346,letter?142:97),20);
        BrassPlate.Fit(key,Deep,due?Gold:Quiet);
        Label(key.transform,title,0,letter?42:19,304,21,due?Gold:Down);
        var note=Label(key.transform,text,0,letter?-15:-19,304,18,White);
        note.enableWordWrapping=true;
        note.rectTransform.sizeDelta=new Vector2(304,letter?81:38);
        key.onClick.AddListener(()=>{
            if(!Available || PauseMenu.IsOpen)return;
            if(due || open || signed)recent=MarketSystem.Assets.FindIndex(a=>a.id=="glue");
            Open(canvas);
        });
    }

    void Orders(MarketAsset a,bool desk)
    {
        int f=MarketSystem.Layer;
        var gm=GameManager.Instance;
        bool final=f>=10;
        int phase=MarketSystem.Clinic;
        bool contract=desk && Spillway.Window && phase!=2;
        bool offer=contract && f<=5 && phase==0;
        bool due=contract && f>=6;
        int cost=MarketSystem.SigningCost, bid=MarketSystem.ContractPrice;
        int units=MarketSystem.UnitsOf("glue");
        var p=Box(page,"Wire",-976,233,599,354,Deep);
        UiSkin.Frame(p,new Color(.016f,.065f,.075f,.92f),new Color(.44f,.72f,.66f,.78f),2,11);
        Transform panel=p.transform;
        Label(panel,"值班快讯    /    B"+f.ToString("00"),0,132,524,22,Gold);
        Label(panel,final?"末班车已进站":MarketSystem.Bulletin(1),0,76,524,28,White);
        Label(panel,MarketSystem.Intel(a,gm.IsDissector),0,26,524,21,Down);
        Segment(panel,-260,-12,260,-12,Line,2);
        if(offer || due)
        {
            Label(panel,offer?"六至七层交 1 份胶    ·    未签约只收 "+MarketSystem.EmergencyPrice+" 点":
                (phase==1?"医务室合约":"医务室急救")+"    ·    持胶 "+Mathf.Max(0,units)+" 份，七层截止",0,-50,524,21,White);
            var button=Key("ClinicDeal",offer?"签单费 "+cost+" 点    /    锁价 "+bid+" 点":
                units<=0?"先买一份胶    /    收购 "+MarketSystem.Bid+" 点":"交一份胶给医务室    +"+MarketSystem.Bid+" 点",
                -976,117,522,62,22,()=>{
                    if(!MarketSystem.ClinicTrade()){status.text="未签收，请检查持仓和存档";return;}
                    delivered=true;
                    receipt=offer?"合约已存档    /    六至七层交付一份胶":"医务室已签收    /    八层送药，缺钥匙时补发";
                    BattleAudio.Ensure().Play("print",.67f);
                    Draw();
                });
            button.interactable=offer?gm.currentGold>=cost:units>0;
            IconTip.Attach(button.gameObject,"医务室的育儿箱",(offer?"签单费不退。":"")+"完成交付，八层回复 6 生命，缺钥匙时补发。泵房另需一份物资。");
        }
        else
        {
            string hint=phase==2 && f>=8?"医务室已回信    /    物资送达":phase==2?"医务室已签收    /    八层送药，缺钥匙时补发":
                contract?"医务室已签约    /    六至七层交 1 份胶，领 "+bid+" 点":
                f>=8 && phase>=3?"医务室未收到胶    /    九层可收听回信":MarketSystem.Source(a.id)+"    /    战斗决定回收量";
            Label(panel,hint,0,-59,524,21,Gold);
            Label(panel,a.id=="glue"?"四至七层囤胶 2 份达两层，可能导致缺货":
                a.id=="ore"?"矿价影响遗物和追加整备":"蛾粉影响商店和补给机的卡牌价格",0,-117,524,20,Quiet);
        }
    }
    void Dispatch(MarketAsset a)
    {
        var run=Spillway.Run;
        if(!Spillway.FacilityMap || run==null || (!Spillway.Window && !run.Supplied))return;
        bool sent=run.Supplied;
        string asset=sent?run.shipment:a.id;
        var card=Box(page,"Maintenance",-976,-198,599,354,new Color(.018f,.072f,.079f,.93f));
        UiSkin.Frame(card,new Color(.018f,.072f,.079f,.92f),new Color(.83f,.65f,.4f,.78f),2,11);
        Transform p=card.transform;
        Label(p,sent?"已发货    /    零号泵房":"维修队征集    /    七层截止",0,121,523,25,Gold);
        Label(p,Spillway.Material(asset)+"    ·    "+Spillway.Use(asset),0,59,523,31,White);
        Label(p,"八层起每场战斗，"+Spillway.Support(asset),0,4,523,22,UiSkin.Mint);
        if(sent)
        {
            Label(p,run.HasKey?"带上钥匙，八层进入隐藏泵房。":"进入泵房还需钥匙，留意交班簿。",0,-64,523,23,White);
            Label(p,"本班交付完成    /    不再扣货",0,-122,523,20,Quiet);
            return;
        }
        Label(p,"每局限交一次，推动下层需求，不保证涨价",0,-45,523,20,Quiet);
        var button=Key("Dispatch",a.units>0?"交付一份"+Spillway.Material(a.id)+"    /    不可撤回":"买入一份后可交付",-976,-308,525,67,23,()=>{
            if(!run.Deliver(a)){status.text="未发货，请检查持仓与存档";return;}
            delivered=true;
            receipt=a.name+"  -1 份    /    维修队已签收";
            BattleAudio.Ensure().Play("print",.73f);
            Draw();
        });
        button.interactable=a.units>0;
    }
    void DrawLineChart(MarketAsset a)
    {
        var bars=a.bars;
        int n=bars.Count;
        var bg=Box(page,"History",0,95,844,255,new Color(.016f,.059f,.064f,.72f));
        string reference=a.Basis>0 && a.units!=0 ? "持仓均价 "+(a.Basis/(float)Mathf.Abs(a.units)).ToString("0.#"):
            "基准价 "+MarketSystem.Standard(a.id);
        Label(bg.transform,reference+"    /    "+MarketSystem.PriceTag(a),-123,88,544,21,Quiet);
        Label(bg.transform,"现价 "+a.price+" 点",272,88,246,26,Gold,TextAlignmentOptions.Right);
        int hi=a.price,lo=a.price;
        foreach(var b in bars){hi=Mathf.Max(hi,b.close);lo=Mathf.Min(lo,b.close);}
        float X(int i)=>n==1?0:Mathf.Lerp(-367,367,i/(float)(n-1));
        float Y(int price)=>hi==lo?-12:Mathf.Lerp(-57,29,(price-lo)/(float)(hi-lo));
        for(int j=0;j<3;j++)Box(bg.transform,"Guide",0,-60+j*46,755,1,Line);
        for(int i=0;i<n;i++){
            float x=X(i),y=Y(bars[i].close);
            if(i>0)Segment(bg.transform,X(i-1),Y(bars[i-1].close),x,y,UiSkin.Mint,4);
            var dot=Box(bg.transform,"Price"+i,x,y,i==n-1?16:11,i==n-1?16:11,White);
            UiSkin.Circle(dot,i==n-1?Gold:UiSkin.Mint);
            if(n>1){
                Label(bg.transform,""+bars[i].close,x,y+21,76,18,i==n-1?Gold:White,TextAlignmentOptions.Center);
                Label(bg.transform,bars[i].floor+"层",x,-96,80,18,Quiet,TextAlignmentOptions.Center);
            }
        }
        if(n==1)Label(bg.transform,"到下一层后，就能看到价格变化。",0,-93,746,20,Quiet,TextAlignmentOptions.Center);
    }
    void Trade(bool buy,bool close,int lots=1)
    {
        var a=Selected;
        int before=a.units;
        int basis=a.Basis;
        int cash=GameManager.Instance.currentGold,frozen=a.frozen,cost=a.longCost,margin=a.margin;
        bool ok=close?MarketSystem.TryClose(a.id):buy?MarketSystem.TryBuy(a.id,lots):MarketSystem.TrySell(a.id,lots);
        if(!ok){status.text="成交失败，请核对手数和余额";return;}
        if(!SaveSystem.SaveTrade(cash))
        {
            a.frozen=frozen;a.margin=margin;
            a.units=before;
            a.longCost=cost;
            GameManager.Instance.currentGold=cash;
            status.text="存档未写入，已撤销本次交易";
            return;
        }
        BattleAudio.Ensure().Play("print",.84f);
        string action=close?"平仓":buy?(before<0?"买回":"买入"):(before>0?"卖出":"卖空");
        int traded=Mathf.Abs(a.units-before);
        string slip=a.name+"已"+action+"  "+traded+" 份 × "+a.price;
        if(basis>0&&Mathf.Abs(before)>Mathf.Abs(a.units)){
            int profit=(traded*a.price-(basis-a.Basis))*(before<0?-1:1);
            slip+="    盈亏 "+Signed(profit);
        }
        receipt=slip;

        Draw();
    }
}
