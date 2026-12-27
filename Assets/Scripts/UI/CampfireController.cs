using CardCombat;
using DG.Tweening;
using static SalvageLayout;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public class CampfireController : MonoBehaviour
{
    // 休息回复的最大生命比例。
    // 曾经提到 0.4 想把通关率抬上去，量下来才发现它偏心：清道夫 48.5%→54.5%，解剖师 40.0%→41.0%，
    // 两个职业的差距反而从 8.5 个点拉大到 13.5 个点（能扛住的人最吃治疗）。
    // 所以退回 0.3，把差距交给解剖师自己的被动去补（见 BattleSystem.DissectorHealPerCard）。
    private const float RestHealPercent = 0.3f;

    [Header("基础 UI 引用")]
    public TextMeshProUGUI statusText;
    public Button restButton;
    public Button removeCardButton;
    public Button leaveButton;

    [Header("删牌面板 UI 引用")]
    public GameObject removeCardPanel;      // 整个删牌黑底面板
    public Transform cardGridParent;        // 挂载了Grid Layout的节点
    public GameObject cardViewPrefab;       // 卡牌预制体
    public Button cancelRemoveButton;       // 取消删牌的按钮

    static int Overtime=>80+MarketSystem.Offset("ore");
    int actions;
    bool leaving;
    GameManager gm;
    Transform canvas;
    RectTransform page,art;
    Button sofa,bench,bin,leave;
    Pocket wallet;
    TextMeshProUGUI notice;
    readonly List<TextMeshProUGUI> prices=new List<TextMeshProUGUI>();
    static CampfireController current;
    GameObject modal;
    readonly List<System.Action> align=new List<System.Action>();
    int Price => actions==0?0:Overtime;
    int Heal => Mathf.Clamp(gm.playerMaxHp-gm.currentPlayerHp,0,Mathf.RoundToInt(gm.playerMaxHp*RestHealPercent));
    bool Ready => !leaving && !PauseMenu.IsOpen && !DeckLedger.IsOpen && modal==null;
    string Cost => actions==0?"免费":Overtime+" 补给点";

    void Start()
    {
        current=this;
        gm=GameManager.Instance;
        canvas=statusText.canvas.transform;
        art=canvas.Find("SceneBackdrop") as RectTransform;
        foreach(var old in new Component[]{statusText,restButton,removeCardButton,leaveButton})
            if(old)old.gameObject.SetActive(false);
        if(removeCardPanel)removeCardPanel.SetActive(false);
        page=Surface(canvas,"Lounge");
        wallet=new Pocket(page,-588,428);
        int floor=MapManager.Instance?MapManager.Instance.VisitedDepth:3;
        var title=Box(page,"Log",0,427,352,67);
        InstrumentFace.Add(title,InstrumentFace.Style.Readout,Green);
        Label(title,"Heading","夜班休息室",0,0,314,52,27,Gold);
        Key(page,"RoomDeck","随身牌库",698,427,205,59,23).onClick.AddListener(()=>{
            if(Ready)DeckLedger.Open(canvas,"返回休息室");
        });

        Key(page,"RoomMarket","股市   M",481,427,193,59,23).onClick.AddListener(()=>{
            if(Ready)MarketPanel.Open(canvas);
        });
        sofa=Mark("Sofa","沙发",.174f,.337f,0,125,295,58,()=>ConfirmRest());
        bench=Mark("Bench","工作台  ·  强化",.833f,.438f,-34,107,277,59,()=>Choose(true));
        bin=Mark("Bin","回收箱  ·  移除",.758f,.237f,14,-85,277,58,()=>Choose(false));
        Mark("Radio","收音机",.404f,.488f,-22,103,159,51,()=>Read(false));
        Mark("Records","查阅档案",.851f,.697f,-174,29,181,51,()=>Read(true));
        leave=Key(page,"LeaveRoom","离开休息室",661,-445,278,65,24);
        leave.onClick.AddListener(()=>{
            if(!Ready)return;
            leaving=true;
            if(LongShift.Active && floor==3)MapView.GuardUpgrade=true;
            SceneManager.LoadScene("MapScene");
        });
        var msg=Box(page,"LogLine",-90,-435,1010,91);
        Afterglow.Behind(msg,1377,202);
        notice=Label(msg,"Notice","",0,0,1044,74,24,UiSkin.Ink);
        foreach (var key in new[]{sofa,bench,bin})
        {
            var tag=Box(key.transform,"Fee",0,-49,106,38);
            InstrumentFace.Add(tag,InstrumentFace.Style.Readout,Gold);
            ShiftIcon.Add(tag,ShiftIcon.Shape.Token,-23,0,24,Gold);
            var cost=Label(tag,"Amount","",16,0,46,33,21,Gold);
            cost.raycastTarget=true;
            IconTip.Attach(cost.gameObject,"第二次整备","费用随矿价调整。");
            prices.Add(cost);
        }
        Refresh("");
    }

    // Follow the original painting's cover crop when the window changes aspect ratio.
    void LateUpdate()
    {
        foreach(var place in align)place();
    }

    Button Mark(string name,string label,float u,float v,int dx,int dy,int width,int height,System.Action action)
    {
        var line=Plate(page,"Leader",0,0,1,1,Gold).rectTransform;
        var dot=Plate(page,name+"Pin",0,0,27,27,Gold);
        UiSkin.Circle(dot,Gold);
        UiSkin.Circle(Plate(dot.transform,"Rim",0,0,22,22,Deep),Deep);
        UiSkin.Circle(Plate(dot.transform,"Pin",0,0,10,10,Gold),Gold);
        var light=Plate(dot.transform,"Lamp",0,0,117,117,new Color(1,.79f,.39f,.66f));
        light.sprite=CardMotes.SoftSprite();
        if(LivingLayer.Enabled)light.DOFade(.22f,1.42f).SetLoops(-1,LoopType.Yoyo).SetLink(gameObject);
        var hit=Plate(page,name+"Object",0,0,width*.79f,108,Color.clear);
        hit.raycastTarget=true;
        var button=Key(page,name,label,0,0,width,height,22);
        button.onClick.AddListener(()=>{if(Ready)action();});
        var obj=hit.gameObject.AddComponent<Button>();
        obj.transition=Selectable.Transition.None;
        obj.navigation=new Navigation{mode=Navigation.Mode.None};
        obj.onClick.AddListener(()=>{if(button.IsInteractable() && Ready)action();});
        var rect=(RectTransform)button.transform;
        align.Add(()=>{
            var view=art?art.rect.size:new Vector2(1920,1080);
            Vector2 point=Vector2.Scale(view,new Vector2(u-.5f,v-.5f));
            if(art)point=page.InverseTransformPoint(art.TransformPoint(point));
            point.x=Mathf.Clamp(point.x,-790,790);
            point.y=Mathf.Clamp(point.y,-331,326);
            dot.rectTransform.anchoredPosition=hit.rectTransform.anchoredPosition=point;
            var at=new Vector2(Mathf.Clamp(point.x+dx,-803+width*.5f,803-width*.5f),Mathf.Clamp(point.y+dy,-339,334));
            rect.anchoredPosition=at;
            var delta=at-point;
            line.anchoredPosition=(point+at)*.5f;
            line.sizeDelta=new Vector2(delta.magnitude,2);
            line.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
        });
        return button;
    }

    System.Action syncRest;
    public static MarketPanel.Order CurrentBill()
    {
        var room=current;
        if(!room || room.leaving || room.wallet==null)return null;
        return new MarketPanel.Order{
            back="返回休息室",name="追加整备",price=room.actions==1?Overtime:0,
            refresh=()=>{
                if(!room)return;
                room.Refresh("");
                if(!room.modal)return;
                room.syncRest?.Invoke();
                room.modal.GetComponent<UpgradePanel>()?.SyncFunds();
            }
        };
    }
    void Refresh(string line)
    {
        wallet.Sync(gm);
        foreach (var tag in prices)
        {
            tag.transform.parent.gameObject.SetActive(actions==1);
            tag.text=Price.ToString();
            tag.color=gm.currentGold>=Price ? Gold : new Color32(255,132,108,255);
        }
        bool usable=actions<2 && gm.currentGold>=Price;
        sofa.interactable=usable && Heal>0;
        sofa.GetComponentInChildren<TextMeshProUGUI>().text=Heal==0?"生命已满":"休息    +"+Heal;
        bench.interactable=usable && gm.playerDeck.Exists(c=>c!=null && !CardLibrary.IsUpgraded(DeckNotes.Resolve(c)?.Id));
        bin.interactable=usable && gm.playerDeck.Count>1;
        if(actions>0) UiSkin.StyleButton(leave,24,Gold,Gold,Deep);
        notice.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(line));
        notice.text=line;
    }

    public static bool Dismiss()
    {
        if(!current || !current.modal)return false;
        current.modal.SetActive(false);
        Destroy(current.modal);
        current.modal=null;
        current.syncRest=null;
        return true;
    }

    void ConfirmRest()
    {
        if(!sofa.IsInteractable())return;
        var bg=UiSkin.CreatePanel(canvas,"Rest",new Color(.01f,.025f,.03f,.52f));
        bg.raycastTarget=true;
        modal=bg.gameObject;
        var p=Box(Surface(bg.transform,"Preview"),"Sleep",250,0,778,410);
        InstrumentFace.Add(p,InstrumentFace.Style.Readout,Green);
        Label(p,"Hint","沙发    /    "+Cost,0,132,682,42,24,Gold);
        Label(p,"PreviewHp","生命  "+gm.currentPlayerHp+"  →  "+(gm.currentPlayerHp+Heal),0,49,663,75,47,UiSkin.Ink);
        var left=Label(p,"Remaining","",0,-26,684,44,23,Green);
        Key(p,"CancelRest","再看看",-169,-124,263,63,23).onClick.AddListener(()=>Dismiss());
        var confirm=Key(p,"AcceptRest","休息一会",169,-124,263,63,23);
        UiSkin.StyleButton(confirm,23,Gold,Gold,Deep);
        int visit=actions;
        syncRest=()=>{
            int balance=gm.currentGold-Price;
            left.text=balance<0?"补给点不足":Price>0?"余 "+balance+" 补给点":"";
            confirm.interactable=balance>=0;
        };
        syncRest();
        confirm.onClick.AddListener(()=>Commit(visit,bg.gameObject,-1,null,false));
    }

    void Choose(bool enhance)
    {
        if(!(enhance?bench:bin).IsInteractable())return;
        int visit=actions;
        modal=UpgradePanel.Open(canvas,enhance,Price,(window,index,card)=>Commit(visit,window,index,card,enhance));
    }

    void Commit(int visit,GameObject window,int index,CardData original,bool enhance)
    {
        if(!window || window!=modal || leaving || visit!=actions || actions>=2 || gm.currentGold<Price || PauseMenu.IsOpen)return;
        int hp=gm.currentPlayerHp;
        string result;
        if(index<0)
        {
            if(Heal<=0)return;
            result="";
            gm.currentPlayerHp+=Heal;
        }
        else
        {
            if(index>=gm.playerDeck.Count || gm.playerDeck[index]!=original)return;
            var def=DeckNotes.Resolve(original);
            if(def==null)return;
            if(enhance)
            {
                if(CardLibrary.IsUpgraded(def.Id))return;
                var next=DeckFactory.FromId(CardLibrary.UpgradeOf(def.Id));
                if(next==null)return;
                gm.playerDeck[index]=next;
                result="强化完成    ·    "+next.cardName;
            }
            else
            {
                if(gm.playerDeck.Count<=1)return;
                gm.playerDeck.RemoveAt(index);
                result="已移除「"+def.Name+"」";
            }
        }
        int spent=Price;
        gm.currentGold-=spent;
        Dismiss();
        if(!SaveSystem.Save())
        {
            gm.currentPlayerHp=hp;
            gm.currentGold+=spent;
            if(index>=0)
            {
                if(enhance)gm.playerDeck[index]=original;
                else gm.playerDeck.Insert(index,original);
            }
            Refresh("存档未写入，已取消整备");
            return;
        }
        actions++;
        Refresh(result);
        if(BattleAudio.Instance)BattleAudio.Instance.Play(index<0?"card_heal":"print",.73f);
        if(art && LivingLayer.Enabled)
        {
            art.DOKill();
            art.localScale=Vector3.one;
            art.DOScale(1.035f,.46f).SetLoops(2,LoopType.Yoyo).SetEase(Ease.InOutSine).SetLink(gameObject);
        }
    }

    void Read(bool archive)
    {
        int floor=MapManager.Instance?MapManager.Instance.VisitedDepth:3;
        var c=Vector2.one*.5f;
        var shade=UiSkin.CreatePanel(canvas,"Log",new Color(.01f,.035f,.04f,.46f));
        shade.raycastTarget=true;
        modal=shade.gameObject;
        var page=Box(Surface(shade.transform,"Reading"),"Paper",archive?-245:300,0,882,624);
        InstrumentFace.Add(page,InstrumentFace.Style.Readout,Gold);
        Rail(page,0,139,698,Brass);
        if(BattleAudio.Instance)BattleAudio.Instance.Play(archive?"print":"dial_Copy",.45f);
        string voice = floor <= 3 ? "「请把雨伞留在前台。它们听见伞尖滴水，\n就以为今晚能出去了。」" :
            floor <= 6 ? "「六层收到。今天孵出来的那批，\n还没教过，就都会说‘下班’。」" :
            "「门没锁。敲两下吧。\n不然它们以为，又是我一个人回来。」";
        if(floor==9 && Spillway.Run!=null)
        {
            if(Spillway.Run.outcome==1)voice="「九层收到。那群小家伙游得真快。\n你先上去，我在这里帮它们扶着闸门。」";
            if(Spillway.Run.outcome==2)voice="「听见了。别掐掉录音，\n我们等这次点名，已经等了好几年。」";
        }
        if(floor>9)voice=floor>=25?"「我听见电梯了。别忘了，进门先敲两下。」":"「收到。我们在下一段走廊等你。」";
        if(floor>=9 && !string.IsNullOrEmpty(MarketSystem.Letter))voice+="\n\n"+MarketSystem.Letter;
        string intel = floor <= 3 ? "五层收容室缺氧，开场少 1 点灵能。\n从四层战斗通道可前往夜间小卖部。\n蛾粉跌价时，店里的牌也会便宜。" :
            floor <= 6 ? "七层的旧钟只能启动一次。\n校时之前，先排好八格的动作。\n八层收容室低温，每 5 格才抽一张牌。" :
            "末站没有打卡机。\n值守员的交班记录，每一页都写着同一句。\n「带它们去天台。十分钟就好。」";
        if (MapManager.Instance != null && !MapManager.Instance.GetNodesByLayer(6).Exists(n=>n.nodeType==MapNodeType.ClockRoom))
            intel = "这份记录早于设施改造。沿原有路线行动。\n精英收容室的异常情况可在进门前确认。";
        UiSkin.CreateText(page,"Title",archive ? "值班档案" : "夜班广播",c,c,new Vector2(0,200),new Vector2(710,70),42,UiSkin.Ink);
        var body=UiSkin.CreateText(page,"Body",archive ? intel : voice,c,c,Vector2.zero,new Vector2(756,274),25,UiSkin.Mint);
        body.enableAutoSizing=true;body.fontSizeMin=19;body.fontSizeMax=25;body.lineSpacing=10;
        UiSkin.CreateButton(page,"Close","放回去",c,c,new Vector2(0,-222),new Vector2(288,68),23).onClick.AddListener(()=>Dismiss());
    }
}
