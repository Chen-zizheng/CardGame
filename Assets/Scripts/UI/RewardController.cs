using static SalvageLayout;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using CardCombat;

public class RewardController : MonoBehaviour
{
    [Header("UI 引用")]
    [Tooltip("卡牌生成的父节点 (挂载了 GridLayoutGroup 或 HorizontalLayoutGroup)")]
    public Transform cardGridParent;
    [Tooltip("你的 Card 预制体")]
    public GameObject cardViewPrefab;
    [Tooltip("跳过按钮 (不选牌直接走)")]
    public Button skipButton;

    private readonly List<string> captions = new List<string>();
    // Hand-off lives for one scene change. The run has already received these amounts.
    static string payout;
    static string relic;
    public static void NoteVictory(int income,int restored,string id)
    {
        payout="补给点 +"+income+(restored>0?"    ·    生命 +"+restored:"    ·    生命未变");
        if(!string.IsNullOrEmpty(MarketSystem.BattleReport))payout+="     /     "+MarketSystem.BattleReport;
        relic=id;
    }

    RectTransform page;
    Transform canvas;
    CanvasGroup shade;
    Image curtain;
    Button deck;
    bool leaving;
    readonly List<FiledCard> choices=new List<FiledCard>();
    readonly List<RectTransform> seats=new List<RectTransform>();

    private void Start()
    {
        var gm=GameManager.Instance;
        canvas=cardGridParent.GetComponentInParent<Canvas>().transform;
        ScreenLayout.ApplyReward(canvas.GetComponent<Canvas>(),cardGridParent,skipButton);
        var bg=UiSkin.CreatePanel(canvas,"AfterBattle",new Color(.013f,.058f,.067f,.48f));
        bg.raycastTarget=true;
        shade=bg.gameObject.AddComponent<CanvasGroup>();
        page=Surface(bg.transform,"Salvage");
        var header=Box(page,"Receipt",0,389,1120,204);
        Afterglow.Behind(header,1540,409);
        Heading(header,"战后补给","B"+gm.currentStageIndex.ToString("00")+"    /    "+Facility.Zone(gm.currentStageIndex),-2);
        Label(header,"Payout",payout??"当前补给点  "+gm.currentGold,0,-64,974,44,26,Green);
        var award=string.IsNullOrEmpty(relic)?null:RelicLibrary.Get(relic);
        var observation=payout==null ? null : ObservationBook.Latest;
        if(award!=null || !string.IsNullOrEmpty(observation))
        {
            var strip=Plate(page,"Findings",0,252,890,48,new Color32(9,24,28,226));
            UiSkin.Frame(strip,Deep,Brass,1,9);
            if(award!=null)
            {
                float x=string.IsNullOrEmpty(observation)?0:-192;
                var icon=Plate(strip.transform,"NewRelic",x-145,0,42,42,Color.white);
                icon.sprite=Resources.Load<Sprite>("Art/Relics/"+relic);
                icon.preserveAspect=true;
                IconTip.Attach(icon.gameObject,award.Name,award.Desc);
                Label(strip.transform,"RelicName","获得遗物  ·  "+award.Name,x+14,0,266,38,21,Gold);
            }
            if(!string.IsNullOrEmpty(observation))
                Label(strip.transform,"Observation",observation,award==null?0:194,0,435,38,21,UiSkin.Mint);
        }
        payout=relic=null;
        deck=Key(page,"RewardDeck","查看牌库    "+gm.playerDeck.Count+" 张",-218,-446,312,65,24);
        deck.onClick.AddListener(()=>{if(!leaving)DeckLedger.Open(canvas,true);});
        var skip=Key(page,"PassReward","跳过选牌",218,-446,312,65,24);
        skip.onClick.AddListener(()=>Leave(-1,null));
        var footer=Box(page,"Footer",0,-404,984,168);
        Afterglow.Behind(footer,1250,238);
        footer.SetSiblingIndex(deck.transform.GetSiblingIndex());
        instruction=Label(footer,"Instruction","",0,21,1050,40,24,Gold);
        GenerateRewards();
        RefreshMethods();

        curtain=UiSkin.CreatePanel(canvas,"Blackout",new Color32(4,17,21,255));
        curtain.DOFade(0,LivingLayer.Enabled?.22f:.08f).SetTarget(this);
    }

    readonly List<CardDef> presented=new List<CardDef>();
    TextMeshProUGUI instruction;
    bool FirstOffer => GameManager.Instance.currentStageIndex==1 && GameManager.Instance.style==Discipline.None;

    public void RefreshMethods()
    {
        var gm=GameManager.Instance;
        var active=StyleDef.Get(gm.style);
        instruction.text=FirstOffer?"选牌同时启用流派    ·    之后可在牌库免费更换":
            active==null?"选一张加入牌组    ·    牌库可选流派":"当前流派    /    "+active.Name+
            (gm.HasRelic(active.Relic)?"    ·    "+RelicLibrary.Get(active.Relic).Name+"已联动":"    ·    可在牌库更换");
        for(int i=0;i<presented.Count;i++)
        {
            var def=presented[i];
            var note=seats[i].Find("Pairing");
            var route=note.Find("Route").GetComponent<TextMeshProUGUI>();
            var effect=note.Find("Link").GetComponent<TextMeshProUGUI>();
            var method=FirstOffer?StyleDef.All[i+(gm.IsDissector?3:0)]:active;
            bool related=method!=null && method.Matches(def);
            int copies=DeckNotes.Count(gm,c=>CardLibrary.BaseId(c.Id)==CardLibrary.BaseId(def.Id));
            route.text=(related?method.Name:captions[i])+"    /    "+(FirstOffer?"每场最多 2 次":copies==0?"尚未持有":"已有 "+copies+" 张");
            route.color=related?Green:Gold;
            effect.text=related?method.Effect(gm.HasRelic(method.Relic)):DeckNotes.Link(gm,def);
        }
    }

    void Deal(CardData card,int i,int count)
    {
        var def=DeckNotes.Resolve(card);
        float x=(i-(count-1)*.5f)*438;
        var seat=Box(page,"Offer"+i,x,-60,408,564);
        seats.Add(seat);
        var paper=Box(seat,"Pairing",0,-225,406,117);
        InstrumentFace.Add(paper,InstrumentFace.Style.Readout,CardPalette.Of(def.Kind));
        presented.Add(def);
        Label(paper,"Route","",0,27,370,37,22,Gold);
        Label(paper,"Link","",0,-20,359,54,20,UiSkin.Ink);
        var print=FiledCard.Add(seat,def,1.79f);
        choices.Add(print);
        print.name="Pick"+i;
        print.Face.anchoredPosition=Vector2.up*59;
        print.Button.onClick.AddListener(()=>Leave(i,card));
        print.focus=hot=>{
            if(leaving)return;
            print.Face.DOKill();
            float y=hot && LivingLayer.Enabled?74f:59f;
            print.Face.DOAnchorPosY(y,.12f).SetEase(Ease.OutQuad);
        };
        var group=seat.gameObject.AddComponent<CanvasGroup>();
        if(!LivingLayer.Enabled)return;
        float delay=.06f*i;
        group.alpha=0;
        seat.anchoredPosition+=Vector2.down*88;
        seat.localRotation=Quaternion.Euler(0,0,(1-i)*6);
        var seq=DOTween.Sequence().SetTarget(this).SetDelay(delay);
        seq.Append(seat.DOAnchorPosY(-60,.34f).SetEase(Ease.OutCubic));
        seq.Join(seat.DOLocalRotate(Vector3.zero,.32f).SetEase(Ease.OutCubic));
        seq.Join(group.DOFade(1,.17f));
    }

    void Leave(int index,CardData card)
    {
        if(leaving || DeckLedger.IsOpen || PauseMenu.IsOpen)return;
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
            if(card!=null)
            {
                var gm=GameManager.Instance;
                if(FirstOffer)gm.style=StyleDef.All[index+(gm.IsDissector?3:0)].Id;
                gm.AddCardToDeck(card);
            }
            SaveSystem.Save();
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

    private void GenerateRewards()
    {
        if (GameManager.Instance == null || GameManager.Instance.allAvailableCards.Count == 0)
        {
            Debug.LogError("【RewardController】GameManager为空，或者总卡池(allAvailableCards)里没有配置任何卡牌！");
            return;
        }

        // 1. 从总卡池中拷贝一份临时列表，用于随机抽取
        List<CardData> pool = new List<CardData>(GameManager.Instance.allAvailableCards);
        List<CardData> selectedCards = new List<CardData>();

        // 首战明确展示三条路线，后续保留随机选牌和跨路线组合。
        void Offer(string label, System.Predicate<CardData> matches)
        {
            if (pool.Count == 0) return;
            var options = pool.FindAll(matches);
            if (options.Count == 0) { options = pool; label = "补充"; }
            var card = options[Random.Range(0, options.Count)];
            selectedCards.Add(card);
            captions.Add(Route(card.id,label));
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
            var active=StyleDef.Get(gm.style);
            if(active!=null && active.Id!=Discipline.Chime && Random.value<.5f)
                Offer(active.Name,c=>active.Matches(DeckNotes.Resolve(c)));
            else Offer("职业", c => DeckFactory.ClassOnly(c.id, gm.IsDissector));
            Offer("时间", c => c.kind == CardKind.Time);
            Offer("补充", c => true);
        }

        // 3. 生成UI实体
        for (int i=0;i<selectedCards.Count;i++) Deal(selectedCards[i],i,selectedCards.Count);
    }
}
