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
    public static void Starter(Transform canvas,Action rebuild)
    {
        if(!Spillway.FacilityMap || S==null)return;
        int floor=Spillway.Floor;
        bool start=floor==1 && S.starter==0 && (Spillway.Known(0)||Spillway.Known(1)||Spillway.Known(2));
        var old=canvas.Find("StarterBook");
        if(old){old.gameObject.SetActive(start);return;}
        if(!start)return;
        var key=UiSkin.CreateButton(canvas,"StarterBook","换牌",Vector2.one,Vector2.one,
            new Vector2(-220,-110),new Vector2(158,52),22);
        BrassPlate.Fit(key,Deep,Gold);
        key.onClick.AddListener(()=>Book(canvas,rebuild));
    }

    public static bool HasDesk => !current && Spillway.FacilityMap && (Spillway.Window ||
        Spillway.Floor==8 && !string.IsNullOrEmpty(MarketSystem.Letter));
    public static void OpenDesk(Transform canvas,Action rebuild)
    {
        if(!HasDesk)return;
        var r=Show(canvas,"records",rebuild);
        if(!r)return;
        if(Spillway.Floor==8)
        {
            r.Header("侧 廊","医务室来信");
            Label(r.page,"Letter",MarketSystem.Letter,0,50,680,200,30,UiSkin.Ink,true);
            r.Back();
        }
        else r.Desk(0);
    }

    void Desk(int tab)
    {
        for(int i=page.childCount-1;i>=0;i--)
        {
            var old=page.GetChild(i).gameObject;
            old.SetActive(false);Destroy(old);
        }
        var gm=GameManager.Instance;
        int floor=Spillway.Floor,phase=MarketSystem.Clinic;
        int glue=Mathf.Max(0,MarketSystem.UnitsOf("glue"));
        bill=new MarketPanel.Order{back="返回侧廊",refresh=()=>{if(current==this)Desk(tab);}};
        Header("第 "+floor+" 层",tab==0?"灯下的侧廊":tab==1?"医务室":"维修队");
        var status=Label(page,"Notice","",0,-310,724,58,22,Gold);
        void Done(bool ok)
        {
            if(!ok){status.text="未能完成，物资和补给已退回";return;}
            BattleAudio.Ensure().Play("print",.71f);
            Desk(tab);
        }
        if(tab==0)
        {
            Row("Clinic",1,"医务室",phase==2?"已收到密封胶":floor>=6?"收购密封胶   +"+MarketSystem.Bid+" 补给":
                phase==1?"已预约，第 6 或 7 层交货":"护士需要一份密封胶",310,()=>Desk(1));
            Row("Workshop",2,"维修队",S.Supplied?"已送达"+Spillway.Material(S.shipment):"送一份材料，换取战斗支援",470,()=>Desk(2));
            Back();
            return;
        }
        if(tab==1)
        {
            if(phase==2)Label(page,"Accepted","护士收下了密封胶。",0,38,690,83,31,Foam);
            else if(floor>=6)
            {
                Label(page,"Due","第 7 层截止     持有密封胶 "+glue+" 份",0,108,700,58,25,Gold);
                Row("ClinicDeal",1,"交出 1 份密封胶","获得 "+MarketSystem.Bid+" 补给",410,()=>Done(MarketSystem.ClinicTrade())).interactable=glue>0;
            }
            else
            {
                Label(page,"Due","第 6 或 7 层交 1 份密封胶",0,140,708,58,29,UiSkin.Ink);
                if(phase==1)Label(page,"Booked","预约成功，交货可得 "+MarketSystem.ContractPrice+" 补给",0,23,701,71,26,Foam);
                else
                {
                    Row("ClinicDeal",1,"付 "+MarketSystem.SigningCost+" 补给预约","交货得 "+MarketSystem.ContractPrice+" 补给，预约费不退",395,
                        ()=>Done(MarketSystem.ClinicTrade())).interactable=gm.currentGold>=MarketSystem.SigningCost;
                    Label(page,"WalkIn","不预约也能交货，得 "+MarketSystem.EmergencyPrice+" 补给",0,-139,731,62,23,Stone);
                }
            }
        }
        else if(!S.Supplied)
        {
            Label(page,"Choose","第 7 层截止，选一项从第 8 层起生效",0,177,738,56,24,Gold);
            int i=0;
            foreach(string id in new[]{"glue","ore","moth"})
            {
                var a=MarketSystem.Find(id);
                int units=Mathf.Max(0,a.units);
                Row("Send_"+id,i+1,"交出 1 份"+Spillway.Material(id)+"     持有 "+units,Spillway.Support(id),320+127*i,
                    ()=>Done(S.Deliver(a))).interactable=units>0;
                i++;
            }
        }
        else
        {
            Label(page,"Received",Spillway.Material(S.shipment)+"已送达",0,96,674,64,32,Foam);
            Label(page,"Support","第 8 层起，"+Spillway.Support(S.shipment),0,3,736,55,26,Gold);
        }
        var back=UiSkin.CreateButton(page,"BackToHall","返回侧廊",C,C,new Vector2(-175,-397),new Vector2(274,63),23);
        back.onClick.AddListener(()=>Desk(0));
        var market=UiSkin.CreateButton(page,"SideMarket","股市    "+gm.currentGold+" 补给",C,C,new Vector2(175,-397),new Vector2(274,63),22);
        market.onClick.AddListener(()=>MarketPanel.Open(transform.parent));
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
        r.Header("出发前","起始牌");
        var status=Label(r.page,"Replace","用一张牌替换普通攻击，每局一次",0,177,752,62,23,Stone);
        int row=0;
        for(int i=0;i<3;i++)
        {
            int k=i;
            if(!Spillway.Known(k))continue;
            r.Row("Starter"+i,row+1,"换入"+CardLibrary.Get(Spillway.Cards[k]).Name,Spillway.Help[i],320+126*row++,()=>{
                if(S.Equip(k)){BattleAudio.Ensure().Play("print",.6f);r.Exit();}
                else status.text="未能更换，请确认有普通攻击且存档可写。";
            });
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
        r.Header(gm.ClassName+"专属事件",Spillway.CareerTitle);
        Label(r.page,"Scene",doctor?
            "玻片上的切口在起雾。你放大了十倍，发现那是一对鳃。它在玻璃上写了个歪歪扭扭的零。":
            "雨篦子下面伸出一只手，才半个手套大。你把拖把倒过来递给它。它攀上木杆，把一枚旧螺帽塞进你掌心。",
            0,102,734,240,30,UiSkin.Ink,true).lineSpacing=13;
        void End(bool help)
        {
            if(help)
            {
                gm.playerMaxHp+=12;
                gm.currentPlayerHp+=12;
            }
            else gm.currentGold+=40;
            gm.eventsSeen.Add("water_"+floor+"_"+(doctor?"doctor":"sweeper"));
            r.Exit();
        }
        r.Row("Rescue",1,doctor?"把它送回水槽":"掀起雨篦子，拉它上来","生命与上限 +12",492,()=>End(true));
        r.Row("SellLead",2,doctor?"把照片交给档案室":"把线索报给值班室","补给点 +40",611,()=>End(false));
    }

    readonly ValveFace[] valves=new ValveFace[6];
    TextMeshProUGUI flow;
    GameObject motor;
    public static void Enter(Transform canvas,Action rebuild)
    {
        if(Spillway.Floor!=8 || !S.Door)return;
        var r=Show(canvas,"clockwork",rebuild);
        if(!r)return;
        r.Header("侧 门","零号泵房");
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
