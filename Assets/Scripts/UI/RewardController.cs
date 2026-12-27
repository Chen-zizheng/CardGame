using static SalvageLayout;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using CardCombat;

[System.Serializable]
public class RewardTicket
{
    public bool active,chooseRelic;
    public List<string> cards=new List<string>();
    public List<string> labels=new List<string>();
    public string payout,relic,styleReport; // Old save fields
    public int earned,restored;
}
public class RewardController : MonoBehaviour
{
    [Header("UI 引用")]
    [Tooltip("卡牌生成的父节点 (挂载了 GridLayoutGroup 或 HorizontalLayoutGroup)")]
    public Transform cardGridParent;
    [Tooltip("你的 Card 预制体")]
    public GameObject cardViewPrefab;
    [Tooltip("跳过按钮 (不选牌直接走)")]
    public Button skipButton;

    // Amounts have already been applied. A resumed reward only displays the balance.
    public const int EliteGold=40, ExtraGold=25;
    static RewardTicket fresh;
    Pocket pocket;
    void LateUpdate()
    {
        if(leaving || MarketPanel.IsOpen)return;
        pocket?.Sync(GameManager.Instance);
        if(pass && LongShift.Gate(GameManager.Instance.currentStageIndex))
        {
            var a=GateShare(GameManager.Instance);
            if(a!=shownShare)ShowPass(a);
        }
    }
    public static void NoteVictory(int income,int restored,string id,CombatSim battle=null,bool offer=false)
    {
        fresh=GameManager.Instance.ticket=Roll(null,id);
        fresh.chooseRelic=offer;
        fresh.earned=income;
        fresh.restored=restored;
    }

    RectTransform page;
    Transform canvas;
    CanvasGroup shade;
    Image curtain;
    Button deck,pass;
    MarketAsset shownShare;
    void ShowPass(MarketAsset a)
    {
        shownShare=a;
        pass.GetComponentInChildren<TextMeshProUGUI>().text=a==null?"跳过选牌":"放弃选牌换 "+a.name+" ×1";
    }
    bool leaving;
    readonly List<FiledCard> choices=new List<FiledCard>();
    readonly List<RectTransform> seats=new List<RectTransform>();

    private void Start()
    {
        var gm=GameManager.Instance;
        var ticket=gm.ticket;
        if(ticket?.active!=true)ticket=gm.ticket=Roll(null,null);
        var relic=ticket.relic;
        canvas=cardGridParent.GetComponentInParent<Canvas>().transform;
        ScreenLayout.ApplyReward(canvas.GetComponent<Canvas>(),cardGridParent,skipButton);
        var bg=UiSkin.CreatePanel(canvas,"AfterBattle",new Color(.013f,.058f,.067f,.48f));
        bg.raycastTarget=true;
        shade=bg.gameObject.AddComponent<CanvasGroup>();
        page=Surface(bg.transform,"Salvage");
        pocket=new Pocket(page,-588,428);
        bool show=ReferenceEquals(ticket,fresh);
        pocket.Sync(gm,show?ticket.restored:0,show?ticket.earned:0);
        fresh=null;
        var header=Box(page,"Receipt",0,342,1120,150);
        Afterglow.Behind(header,1400,320);
        bool upgraded=ticket.cards.Count>0 && ticket.cards.TrueForAll(CardLibrary.IsUpgraded);
        string title=LongShift.Gate(gm.currentStageIndex)?"首领奖励":"精英奖励";
        Heading(header,upgraded?title:"选择卡牌","",-6);
        var award=string.IsNullOrEmpty(relic)?null:RelicLibrary.Get(relic);
        if(!ticket.chooseRelic && award!=null)
        {
            var p=Box(page,"Findings",621,428,340,74);
            InstrumentFace.Add(p,InstrumentFace.Style.Readout,Gold);
            var icon=Plate(p,"NewRelic",-101,0,53,53,Color.white);
            icon.sprite=RelicDraft.Art(relic);
            icon.preserveAspect=true;
            IconTip.Attach(icon.gameObject,award.Name,award.Desc);
            Label(p,"RelicName",award.Name,34,0,184,47,26,Gold);
        }
        deck=Key(page,"RewardDeck","查看牌库    "+gm.playerDeck.Count+" 张",-218,-446,312,65,24);
        deck.onClick.AddListener(()=>{if(!leaving)DeckLedger.Open(canvas,true);});
        var share=GateShare(gm);
        pass=Key(page,"PassReward","",218,-446,326,65,24);
        ShowPass(share);
        pass.onClick.AddListener(()=>Leave(-1,null));
        var footer=Box(page,"Footer",0,-404,984,168);
        Afterglow.Behind(footer,1250,238);
        footer.SetSiblingIndex(deck.transform.GetSiblingIndex());
        for(int i=0;i<ticket.cards.Count;i++){
            Deal(DeckFactory.FromId(ticket.cards[i]),i,ticket.cards.Count);
        }
        RefreshMethods();

        curtain=UiSkin.CreatePanel(canvas,"Blackout",new Color32(4,17,21,255));
        curtain.DOFade(0,LivingLayer.Enabled?.22f:.08f).SetTarget(this);
    }

    readonly List<CardDef> presented=new List<CardDef>();
    bool FirstOffer => GameManager.Instance.currentStageIndex==1 && GameManager.Instance.style==Discipline.None;

    public void RefreshMethods()
    {
        var gm=GameManager.Instance;
        for(int i=0;i<presented.Count;i++)
        {
            var card=presented[i];
            if(card.HitsPerTick>0)
                choices[i].PreviewReward(card,FirstOffer ? CardLibrary.BaseId(card.Id)==CardLibrary.Flay : gm.style==Discipline.Chain);
        }
    }

    void Deal(CardData card,int i,int count)
    {
        var def=DeckNotes.Resolve(card);
        float x=(i-(count-1)*.5f)*438;
        var seat=Box(page,"Offer"+i,x,-27,408,564);
        seats.Add(seat);
        presented.Add(def);
        var print=FiledCard.Add(seat,def,1.94f);
        choices.Add(print);
        print.name="Pick"+i;
        print.Face.anchoredPosition=Vector2.zero;
        print.Button.onClick.AddListener(()=>Leave(i,card));
        var group=seat.gameObject.AddComponent<CanvasGroup>();
        if(!LivingLayer.Enabled)return;
        float delay=.06f*i;
        group.alpha=0;
        seat.anchoredPosition+=Vector2.down*88;
        seat.localRotation=Quaternion.Euler(0,0,(1-i)*6);
        var seq=DOTween.Sequence().SetTarget(this).SetDelay(delay);
        seq.Append(seat.DOAnchorPosY(-27,.34f).SetEase(Ease.OutCubic));
        seq.Join(seat.DOLocalRotate(Vector3.zero,.32f).SetEase(Ease.OutCubic));
        seq.Join(group.DOFade(1,.17f));
    }

    static MarketAsset GateShare(GameManager gm)
    {
        if(!LongShift.Gate(gm.currentStageIndex))return null;
        var a=MarketSystem.ForEnemy(gm.currentStageIndex==8?"tide":"bloom");
        return a!=null && a.units>=0 && a.units<MarketSystem.MaxLongUnits?a:null;
    }

    void Leave(int index,CardData card)
    {
        if(leaving || DeckLedger.IsOpen || PauseMenu.IsOpen || MarketPanel.IsOpen)return;
        var share=card==null?GateShare(GameManager.Instance):null;
        leaving=true;
        shade.interactable=false;
        DOTween.Kill(this);
        curtain.color=new Color(.016f,.067f,.082f,0f);
        var seq=DOTween.Sequence().SetTarget(this);
        for(int i=0;i<seats.Count;i++)
        {
            var seat=seats[i];
            var layer=seat.GetComponent<CanvasGroup>();
            choices[i].Face.DOKill();
            if(i==index)
            {
                var face=choices[i].Face;
                face.SetParent(page,true);
                face.SetAsLastSibling();
                choices[i].Pin(true);
                if(BattleAudio.Instance) BattleAudio.Instance.Play("card_draw");
                if(LivingLayer.Enabled)
                {
                    seq.Insert(0,face.DOAnchorPosY(face.anchoredPosition.y+30,.09f));
                    seq.Insert(.09f,face.DOAnchorPos(((RectTransform)deck.transform).anchoredPosition,.27f).SetEase(Ease.InCubic));
                    seq.Insert(.065f,face.DOScale(.14f,.295f).SetEase(Ease.InQuad));
                    seq.Insert(.29f,face.GetComponent<CanvasGroup>().DOFade(0,.08f));
                }
                else seq.Insert(0,face.GetComponent<CanvasGroup>().DOFade(0,.14f));
            }
            seq.Insert(0,layer.DOFade(0,.16f));
        }
        seq.Append(curtain.DOFade(1,.135f));
        seq.OnComplete(()=>{
            var gm=GameManager.Instance;
            var previous=gm.ticket;
            int basis=share?.longCost??0;
            double average=share?.longAverage??0;
            if(share!=null)share.Grant();
            var oldStyle=gm.style;
            if(card!=null)
            {
                if(FirstOffer)
                {
                    gm.style=StyleDef.All.FirstOrDefault(s=>s.Doctor==gm.IsDissector && s.Card==CardLibrary.BaseId(card.id))?.Id??gm.style;
                }
                gm.AddCardToDeck(card);
            }
            bool offered=previous.chooseRelic && RelicDraft.Queue(gm);
            gm.ticket=null;
            if(!SaveSystem.Save()){
                if(share!=null){share.units--;share.longCost=basis;share.longAverage=average;}
                gm.ticket=previous;
                gm.style=oldStyle;
                if(offered)gm.relicOffers.Clear();
                if(card!=null)gm.playerDeck.RemoveAt(gm.playerDeck.Count-1);
                Debug.LogWarning("未能保存选牌，保留原奖励");
                SceneManager.LoadScene("RewardScene");
                return;
            }
            MapView.ArrivingFromReward=true;
            SceneManager.LoadScene("MapScene");
        });
    }

    void OnDestroy()
    {
        DOTween.Kill(this);
        foreach(var c in choices)if(c)c.Face.DOKill();
    }

    private static string Route(string id, string fallback)
    {
        switch (id)
        {
            case CardLibrary.Brace: case CardLibrary.Bulwark: case CardLibrary.Repulse: return "铁壁";
            case CardLibrary.Compact: case CardLibrary.Haul: case CardLibrary.Scrap:
            case CardLibrary.Sweep: case CardLibrary.Dredge: return "废料";
            case CardLibrary.Ram: case CardLibrary.Heavy: case CardLibrary.Burning: return "重击";
            case CardLibrary.Trace: case CardLibrary.Rupture: return "标记";
            case CardLibrary.Combo: case CardLibrary.Flay: case CardLibrary.Needle: return "连击";
            default: return CardLibrary.Get(id)?.Instant == true ? "时间" : fallback;
        }
    }

    static bool FastRiposte(CardDef card) => card.Kind==CardKind.Attack &&
        card.Duration<=2 && card.GaugeDamagePercent==0;

    static RewardTicket Roll(string report,string drop)
    {
        if (GameManager.Instance == null || GameManager.Instance.allAvailableCards.Count == 0)
        {
            Debug.LogError("【RewardController】GameManager为空，或者总卡池(allAvailableCards)里没有配置任何卡牌！");
            throw new System.InvalidOperationException("缺少奖励池");
        }
        var result=new RewardTicket{active=true,payout=report,relic=drop};
        // 1. 从总卡池中拷贝一份临时列表，用于随机抽取
        List<CardData> pool = new List<CardData>(GameManager.Instance.allAvailableCards);
        List<CardData> selectedCards = new List<CardData>();

        // 首张奖励牌自动激活对应能力。
        void Offer(string label, System.Predicate<CardData> matches)
        {
            if (pool.Count == 0) return;
            var options = pool.FindAll(matches);
            if (options.Count == 0) { options = pool; label = "补充"; }
            var card = options[Random.Range(0, options.Count)];
            selectedCards.Add(card);
            result.labels.Add(Route(card.id,label));
            pool.Remove(card);
        }
        var gm = GameManager.Instance;
        if (gm.currentStageIndex == 1)
        {
            if (gm.IsDissector)
            {
                Offer("连击", c => c.id == CardLibrary.Flay);
                Offer("标记", c => c.id == CardLibrary.Rupture);
                Offer("时间", c => c.id == CardLibrary.Afterimage);
            }
            else
            {
                Offer("铁壁", c => c.id == CardLibrary.Repulse);
                Offer("废料", c => c.id == CardLibrary.Sweep);
                Offer("重击", c => c.id == CardLibrary.Ram);
            }
        }
        else
        {
            // 精英的一个席位补连招需要的牌，保留时间牌和自由位。
            var active=StyleDef.Get(gm.style);
            bool guide=active!=null && (gm.currentStageIndex==2 || gm.currentEnemyLevel==3);
            bool support=active!=null && (guide || gm.currentEnemyLevel==2);
            // Balance the pair in the deck, counting upgraded cards as one copy.
            if(support && active.Id==Discipline.Chain &&
                gm.playerDeck.Count(c=>active.Matches(DeckNotes.Resolve(c))) >=
                2*gm.playerDeck.Count(c=>CardLibrary.BaseId(c.id)==CardLibrary.Trace))
                Offer("描记",c=>c.id==CardLibrary.Trace);
            else if(support && active.Id==Discipline.Riposte &&
                3*gm.playerDeck.Count(c=>c.kind==CardKind.Guard)>=gm.playerDeck.Count)
                Offer("反击",c=>FastRiposte(DeckNotes.Resolve(c)));
            else if(support && active.Id==Discipline.Chime)
                Offer("残响",c=>DeckNotes.Resolve(c).Instant);
            else if(support && active.Id==Discipline.Hunt &&
                gm.playerDeck.Count(c=>CardLibrary.BaseId(c.id)==CardLibrary.Trace)<=
                gm.playerDeck.Count(c=>CardLibrary.BaseId(c.id)==CardLibrary.Rupture))
                Offer("描记",c=>c.id==CardLibrary.Trace);
            else if(active!=null && gm.currentEnemyLevel==2)
                Offer(active.Name,c=>active.SupportsCounter(DeckNotes.Resolve(c)));
            else if(guide && active.Id==Discipline.Salvage && gm.currentStageIndex==2)
                Offer("回收",c=>DeckNotes.Resolve(c).GaugeGainMul>1f);
            else if(guide && active.Id!=Discipline.Chime)
                Offer(active.Name,c=>active.Matches(DeckNotes.Resolve(c)));
            else Offer("职业", c => DeckFactory.ClassOnly(c.id, gm.IsDissector));
            if(support && active.Id==Discipline.Chime)
                Offer("收招",c=>c.kind==CardKind.Attack && DeckNotes.Resolve(c).Duration>=2);
            else Offer("时间", c => c.kind == CardKind.Time);
            Offer("补充", c => true);
        }

        // 3. 生成UI实体
        foreach(var card in selectedCards)result.cards.Add(gm.currentEnemyLevel>=2?CardLibrary.UpgradeOf(card.id):card.id);
        return result;
    }
}
