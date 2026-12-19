using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;
using System;
using DG.Tweening;

public sealed class PumpRoom : MonoBehaviour
{
    static readonly Vector2 C=Vector2.one*.5f;
    static readonly Color Gold=new Color32(252,206,132,255), Foam=new Color32(135,244,218,255);
    static readonly Color Stone=new Color32(161,187,190,255), Deep=new Color32(9,28,33,255);
    static PumpRoom current;
    static Spillway S=>Spillway.Run;
    RectTransform page;
    Action refresh;
    bool required;
    static TextMeshProUGUI Label(Transform p,string id,string text,float x,float y,float width,float height,int size,Color color,bool left=false)
    {
        var line=UiSkin.CreateText(p,id,text,C,C,new Vector2(x,y),new Vector2(width,height),size,color,
            left?TextAlignmentOptions.Left:TextAlignmentOptions.Center);
        line.enableAutoSizing=true;
        line.fontSizeMin=size*.79f;line.fontSizeMax=size;
        return line;
    }
    static string Hint()
    {
        if(S.outcome>0)return S.outcome==1?"水道已开，送幼体去天台":"录音已接通，去值守室广播";
        int f=Spillway.Floor;
        if(f>8)return "本班泵房已关闭";
        if(f==8)return S.Door?"进入本层其他房间前可探索":"泵房缺少钥匙或物资";
        if(!S.HasKey)return f<=2?"去二层职业事件找钥匙":f<=4?"四层事件还有一把钥匙":f<=6?"六层实验室有备用钥匙":"本班错过了钥匙";
        return S.Supplied?"八层可进入零号泵房":"七层离开前，在股市交付一份";
    }
    public static void Mount(Transform canvas,Action rebuild)
    {
        if(!Spillway.FacilityMap || S==null)return;
        var old=canvas.Find("WaterLog");
        if(old){old.gameObject.SetActive(false);Destroy(old.gameObject);}
        bool open=Spillway.Floor==8 && S.Door;
        var btn=UiSkin.CreateButton(canvas,"WaterLog","",Vector2.up,Vector2.up,new Vector2(33,-238),new Vector2(346,92),20);
        BrassPlate.Fit(btn,Deep,open?Foam:Gold);
        string name=open?"进入零号泵房":Spillway.Floor==1?"交班簿    /    起始牌":"交班簿    /    水线";
        Label(btn.transform,"Branch",name,0,17,300,35,23,open?Foam:Gold,true);
        Label(btn.transform,"Next",Hint(),0,-19,302,31,18,UiSkin.Ink,true);
        btn.onClick.AddListener(()=>{if(open)Enter(canvas,rebuild);else Book(canvas,rebuild);});
    }
    public static void RefreshMap()
    {
        var map=FindObjectOfType<MapView>();
        if(!map)return;
        var canvas=map.GetComponentInParent<Canvas>()??FindObjectOfType<Canvas>();
        if(canvas)Mount(canvas.transform,map.RebuildMap);
    }
    static PumpRoom Show(Transform parent,string art,Action rebuild,bool story=false)
    {
        if(current || PauseMenu.IsOpen)return null;
        var go=new GameObject("WaterRoom",typeof(RectTransform),typeof(PumpRoom));
        go.transform.SetParent(parent,false);
        var rt=(RectTransform)go.transform;
        rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;
        StoryChoice.Scene(rt,art);
        var room=current=go.GetComponent<PumpRoom>();
        room.refresh=rebuild;
        room.required=story;
        room.page=StoryChoice.Group(rt,"Work",410,0,820,884);
        room.Fit();
        BattleAudio.Ensure().Play("door",.53f);
        return room;
    }
    void OnRectTransformDimensionsChange(){if(page)Fit();}
    void Fit()
    {
        var size=((RectTransform)transform).rect.size;
        float scale=Mathf.Min(1,size.x/1730,size.y/964);
        page.localScale=Vector3.one*scale;
        page.anchoredPosition=new Vector2(405*scale,0);
    }
    void OnDestroy(){if(current==this)current=null;}
    public static bool Dismiss()
    {
        if(!current || current.required)return false;
        current.Exit();
        return true;
    }
    void Exit()
    {
        if(current!=this)return;
        current=null;
        gameObject.SetActive(false);
        Destroy(gameObject);
        refresh?.Invoke();
    }
    void Header(string sub,string title)
    {
        Label(page,"Sub",sub,0,403,760,48,21,Gold).characterSpacing=6;
        Label(page,"Title",title,0,327,775,106,58,UiSkin.Ink).characterSpacing=8;
        StoryChoice.Rule(page,254,739);
    }
    Button Row(string id,int i,string text,string note,float top,Action click)
    {
        var b=StoryChoice.Row(page,id,text,note,i,top);
        b.onClick.AddListener(()=>{if(current==this && b.isActiveAndEnabled && b.interactable && !PauseMenu.IsOpen)click();});
        return b;
    }
    void Back()
    {
        var b=UiSkin.CreateButton(page,"LeaveWater","返回地图",C,C,new Vector2(0,-401),new Vector2(270,60),22);
        b.onClick.AddListener(Exit);
    }

    static void Book(Transform canvas,Action refresh)
    {
        var r=Show(canvas,"records",refresh);
        if(!r)return;
        r.Header("交 班 簿    /    "+GameManager.Instance.ClassName,"未署名的水线");
        var p=r.page;
        string key=S.HasKey?"已取钥匙  ·  B0"+S.keyFloor:"二、四层的职业事件或六层实验室";
        string cargo=S.Supplied?Spillway.Material(S.shipment)+"已送达  ·  "+Spillway.Support(S.shipment):"二至七层在股市交付任意一份持仓";
        Label(p,"Key","钥匙      "+key,0,207,732,46,23,S.HasKey?Foam:UiSkin.Ink,true);
        Label(p,"Cargo","物资      "+cargo,0,149,732,46,23,S.Supplied?Foam:UiSkin.Ink,true);
        Label(p,"Gate","进度      "+Hint(),0,91,732,46,23,Gold,true);
        StoryChoice.Rule(p,40,739);
        bool first=Spillway.Floor==1 && S.starter==0;
        var status=Label(p,"Replace",S.starter>0?"本班已换入「"+CardLibrary.Get(Spillway.Cards[S.starter-1]).Name+"」":
            "每种通关结局解锁一张牌。首层可替换一张普通攻击，每局一次。",0,-4,752,62,21,Stone);
        string[] locks={"任意职业正常交班","让幼体游出泵房后通关","将泵房录音接到广播后通关"};
        for(int i=0;i<3;i++)
        {
            int k=i;
            bool known=Spillway.Known(k);
            string title=known?Spillway.Titles[k]+"    /    "+CardLibrary.Get(Spillway.Cards[k]).Name:"尚未收录";
            var b=r.Row("Starter"+i,i+1,title+(known && first?"    ·    换入":""),known?Spillway.Help[i]:locks[i],481+109*i,()=>{
                if(S.Equip(k)){BattleAudio.Ensure().Play("print",.6f);r.Exit();}
                else status.text="未能更换，请确认有普通攻击且存档可写。";
            });
            b.interactable=first && known;
        }
        r.Back();
    }

    MarketPanel.Order bill;
    public static MarketPanel.Order CurrentBill()=>current?current.bill:null;

    public static void Career(Transform canvas,int floor,Action rebuild)
    {
        var gm=GameManager.Instance;
        bool doctor=gm.IsDissector;
        var r=Show(canvas,doctor?"specimens":"echoes",rebuild,true);
        if(!r)return;
        r.Header("B0"+floor+"    /    "+gm.ClassName+"专属事件",Spillway.CareerTitle);
        bool again=floor==4 && gm.eventsSeen.Exists(id=>id.StartsWith("water_2_"));
        Label(r.page,"Scene",again?"值班室把你上报的信封原样退回来了。里面多了一把铜钥匙，还有一张湿漉漉的发票。\n\n「开门的事，还是得麻烦您。」":doctor?
            "玻片上的切口在起雾。你放大了十倍，发现那是一对鳃。它把一枚铜钥匙推向镜头，钥匙上刻着「零号泵房」。":
            "雨篦子下面伸出一只手，才半个手套大。你把拖把倒过来递给它。它攀上木杆，嘴里咬着一把写有「零号泵房」的钥匙。",
            0,102,734,240,30,UiSkin.Ink,true).lineSpacing=13;
        bool paid=doctor?gm.currentGold>=15:gm.currentPlayerHp>3;
        void End(bool take)
        {
            if(take)
            {
                if(doctor?gm.currentGold<15:gm.currentPlayerHp<=3)return;
                if(doctor)gm.currentGold-=15;else gm.currentPlayerHp-=3;
                S.keyFloor=floor;
            }
            else gm.currentGold+=25;
            gm.eventsSeen.Add("water_"+floor+"_"+(doctor?"doctor":"sweeper"));
            r.Exit();
        }
        var accept=r.Row("TakeKey",1,again?(doctor?"付清发票，取走钥匙":"扳开卡住的信箱，取走钥匙"):doctor?"买一袋盐水，把它放回来":"伸手掰开生锈的雨篦子",
            (doctor?"支付 15 补给点":"失去 3 生命")+"    /    获得泵房钥匙"+(paid?"":"    ·    不足"),492,()=>End(true));
        accept.interactable=paid;
        if(doctor)
        {
            var market=UiSkin.CreateButton(r.page,"KeyMarket","股市   M",C,C,new Vector2(268,-403),new Vector2(203,55),22);
            market.onClick.AddListener(()=>MarketPanel.Open(canvas));
            var hint=accept.transform.Find("Hint").GetComponent<TextMeshProUGUI>();
            r.bill=new MarketPanel.Order{back="返回事件",name="泵房钥匙",price=15,refresh=()=>{
                if(!r)return;
                accept.interactable=gm.currentGold>=15;
                hint.text="支付 15 补给点    /    获得泵房钥匙    ·    "+(accept.interactable?"现有 "+gm.currentGold+" 点":"还差 "+(15-gm.currentGold)+" 点");
            }};
            r.bill.refresh();
        }
        r.Row("SellLead",2,again?"把钥匙卖给收废料的人":doctor?"把照片交给档案室":"把线索报给值班室","补给点 +25    /    暂不取钥匙",611,()=>End(false));
        Label(r.page,"Clue","铜牌背面刻着一行小字。\n「七层离开前，去股市给维修队送一份货。」",0,-347,735,103,23,Gold,true);
    }


    readonly ValveFace[] valves=new ValveFace[6];
    TextMeshProUGUI flow;
    GameObject motor;
    public static void Enter(Transform canvas,Action rebuild)
    {
        if(Spillway.Floor!=8 || !S.Door)return;
        var r=Show(canvas,"clockwork",rebuild);
        if(!r)return;
        r.Header("隐藏支线    /    B08","零号泵房");
        S.Prime(MapManager.Instance.mapSeed);
        r.Back();
        r.Board();
    }
    void Board()
    {
        motor=StoryChoice.Group(page,"Motor",0,0,820,884).gameObject;
        var p=motor.transform;
        Label(p,"Hint","旋转弯管，让水从左上流到右下。六节都要通水。",0,191,764,66,26,UiSkin.Ink);
        Label(p,"Fixed",Spillway.Material(S.shipment)+"已送达    /    铜色管节已校准，无需转动",0,126,756,45,21,Gold);
        Label(p,"In","进水",-306,5,109,42,23,Foam);
        Label(p,"Out","出水",306,-157,109,42,23,Foam);
        for(int i=0;i<6;i++)
        {
            int k=i;
            var rt=StoryChoice.Group(p,"Bend"+k,(k/2-1)*162,(k==0||k==3||k==4)?5:-157,162,162);
            var v=valves[k]=rt.gameObject.AddComponent<ValveFace>();
            v.fixedJoint=k==S.FixedValve;
            v.turn=S.bends[k];
            var b=rt.gameObject.AddComponent<Button>();
            b.transition=Selectable.Transition.None;
            b.targetGraphic=v;
            b.interactable=!v.fixedJoint;
            b.onClick.AddListener(()=>{
                if(current!=this || PauseMenu.IsOpen || !S.Turn(k))return;
                BattleAudio.Ensure().Play("ui_confirm",.49f);
                if(LivingLayer.Enabled)
                {
                    v.rectTransform.DOKill();
                    v.rectTransform.localRotation=Quaternion.Euler(0,0,90);
                    v.rectTransform.DOLocalRotate(Vector3.zero,.16f).SetEase(Ease.OutSine).SetLink(v.gameObject);
                }
                v.turn=S.bends[k];
                v.SetVerticesDirty();
                CheckWater();
            });
        }
        flow=Label(p,"Flow","",0,-304,748,62,25,Foam);
        CheckWater();
    }
    void CheckWater()
    {
        int n=S.Flow;
        flow.text="通水    "+n+"  /  6"+(n==6?"      ·      有人敲了两下管壁":"");
        for(int i=0;i<6;i++){
            valves[i].wet=i<n;
            valves[i].SetVerticesDirty();
        }
        if(n==6)
        {
            if(!SaveSystem.Save())flow.text="通水完成，存档未写入，选择线路时将重试";
            StartCoroutine(Listen());
        }
    }
    System.Collections.IEnumerator Listen()
    {
        BattleAudio.Ensure().Play("door",.61f);
        yield return new WaitForSeconds(.76f);
        motor.SetActive(false);
        var note=Label(page,"Answer","水位退下来，露出一排写着名字的空罐。水里还有活着的幼体。旧录音机念出它们的名字，最后一个是你的。\n\n剩下的电，只够接通一条线路。",0,85,732,285,28,UiSkin.Ink,true);
        note.lineSpacing=10;
        void Route(int id)
        {
            if(S.Resolve(id))Exit();
            else note.text="存档未写入，线路尚未切换。请重试。";
        }
        Row("Release",1,"打开通往天台的雨水管","将幼体送上去    /    通关后解锁「时间冻结」",529,()=>Route(1));
        Row("Broadcast",2,"把录音接进值守室的喇叭","公开名单    /    通关后解锁「残影」",648,()=>Route(2));
    }
}

// One mesh per joint. The port highlight follows the connected water path.
public sealed class ValveFace : MaskableGraphic
{
    public int turn;
    public bool wet,fixedJoint;
    protected override void OnPopulateMesh(VertexHelper v)
    {
        v.Clear();
        Color dark=new Color32(9,27,34,255),brass=new Color32(227,176,93,255);
        Color rim=fixedJoint?brass:new Color32(105,139,135,255);
        Color body=wet?new Color32(31,177,154,255):new Color32(41,72,76,255);
        Color light=wet?new Color32(158,255,231,255):new Color32(101,134,137,255);
        void Disc(Vector2 p,float r,Color col,int count=48)
        {
            int o=v.currentVertCount;
            v.AddVert(p,col,Vector2.zero);
            for(int j=0;j<count;j++){
                float a=j*Mathf.PI*2/count;
                v.AddVert(p+new Vector2(Mathf.Sin(a),Mathf.Cos(a))*r,col,Vector2.zero);
                v.AddTriangle(o,o+j+1,o+(j+1)%count+1);
            }
        }
        void Arm(Vector2 d,float width,Color col)
        {
            Vector2 h=new Vector2(d.y,-d.x)*width;
            int o=v.currentVertCount;
            v.AddVert(-h,col,Vector2.zero);v.AddVert(d*81-h,col,Vector2.zero);
            v.AddVert(d*81+h,col,Vector2.zero);v.AddVert(h,col,Vector2.zero);
            v.AddTriangle(o,o+1,o+2);v.AddTriangle(o,o+2,o+3);
        }
        Disc(Vector2.zero,75,rim);Disc(Vector2.zero,72,dark);
        Disc(Vector2.zero,62,rim);Disc(Vector2.zero,60,new Color32(18,43,47,255));
        for(int j=0;j<4;j++)Disc(new Vector2((j%2)*2-1,(j/2)*2-1)*47,3,rim,10);
        Vector2 a=turn==0?Vector2.up:turn==1?Vector2.right:turn==2?Vector2.down:Vector2.left;
        Vector2 b=new Vector2(a.y,-a.x);
        void Joint(float w,Color c){Arm(a,w,c);Arm(b,w,c);Disc(Vector2.zero,w,c,24);}
        Joint(26,rim);Joint(22,dark);Joint(17,body);Joint(5,light);
        Disc(Vector2.zero,11,light,20);
    }
}
