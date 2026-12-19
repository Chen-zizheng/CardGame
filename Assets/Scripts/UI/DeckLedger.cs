using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;
using static SalvageLayout;

public sealed class DeckLedger : MonoBehaviour
{
    static DeckLedger current;
    public static bool IsOpen => current!=null;
    GameManager gm;
    RectTransform page,content,thumb;
    ScrollRect scroll;
    TextMeshProUGUI title,rules,link,meta,summary,sortText;
    readonly List<CardDef> deck=new List<CardDef>();
    readonly List<Button> tabs=new List<Button>();
    readonly List<FiledCard> cards=new List<FiledCard>();
    int filter,sort;
    static readonly CardKind[] kinds={CardKind.Attack,CardKind.Guard,CardKind.Stagger,
        CardKind.Heal,CardKind.Draw,CardKind.Time};
    static readonly string[] sorts={"原顺序","低费优先","短牌优先"};

    public static void Open(Transform canvas,bool reward)=>Open(canvas,reward?"返回选牌":"返回地图");

    public static void Open(Transform canvas,string back)
    {
        if(current || PauseMenu.IsOpen || !GameManager.Instance)return;
        var shade=UiSkin.CreatePanel(canvas,"DeckLedger",new Color(.005f,.036f,.043f,.84f));
        shade.raycastTarget=true;
        current=shade.gameObject.AddComponent<DeckLedger>();
        current.Build(back);
    }

    public static bool Dismiss()
    {
        if(!current)return false;
        if(current.workbench){current.CloseStyles();return true;}
        current.gameObject.SetActive(false);
        Destroy(current.gameObject);
        current=null;
        return true;
    }

    GameObject workbench;
    TextMeshProUGUI styleButton;
    void UpdateStyle()
    {
        var style=StyleDef.Get(gm.style);
        styleButton.text=style==null?"选择流派":"流派    /    "+style.Name+
            (gm.HasRelic(style.Relic)?"   ·   已联动":"   ·   更换");
    }

    void CloseStyles()
    {
        if(!workbench)return;
        workbench.SetActive(false);
        Destroy(workbench);
        workbench=null;
    }

    void ShowStyles()
    {
        if(workbench || PauseMenu.IsOpen)return;
        var bg=UiSkin.CreatePanel(transform,"Styles",Color.white);
        bg.raycastTarget=true;
        var cover=UiSkin.CreatePanel(bg.transform,"Cover",Color.white);
        cover.sprite=UiSkin.LoadSprite(gm.IsDissector?"Art/shift_specimens":"Art/shift_kiosk");
        cover.gameObject.AddComponent<FullBleedImage>();
        workbench=bg.gameObject;
        UiSkin.CreatePanel(bg.transform,"StyleShade",new Color(.01f,.035f,.04f,.46f));
        var p=Surface(bg.transform,"Methods");
        var top=Box(p,"Head",0,398,1150,172);
        Afterglow.Behind(top,1520,315);
        Heading(top,"作战流派",gm.ClassName+"    /    本次值班",12);
        var note=Label(top,"Policy","每场最多触发两次    ·    战斗外可免费更换    ·    不消耗遗物",0,-60,1150,56,23,Green);
        for(int i=0;i<3;i++)
        {
            var def=StyleDef.All[i+(gm.IsDissector?3:0)];
            bool on=gm.style==def.Id, linkUp=gm.HasRelic(def.Relic);
            var relic=RelicLibrary.Get(def.Relic);
            var tint=on?Gold:Green;
            var slot=Box(p,"Method"+i,(i-1)*486,-34,448,709);
            InstrumentFace.Add(slot,InstrumentFace.Style.Readout,tint);
            Label(slot,"Name",def.Name,0,290,384,70,42,tint).characterSpacing=12;
            var sample=FiledCard.Add(slot,CardLibrary.Get(def.Card),1.01f);
            sample.Face.anchoredPosition=new Vector2(0,122);
            sample.GetComponent<CanvasGroup>().blocksRaycasts=false;
            int n=deck.Count(def.Matches);
            string count=def.Id==Discipline.Hunt?"引爆 "+n+" 张    /    施加标记 "+deck.Count(DeckNotes.Mark)+" 张":
                "牌组中有 "+n+" 张适用牌";
            Label(slot,"Count",count,0,-29,400,40,20,n>0?Grey:new Color32(255,154,119,255));
            Label(slot,"Rule",def.Rule,0,-88,371,81,24,UiSkin.Ink);
            Rail(slot,0,-135,373,Brass);
            var icon=Plate(slot,"Relic",-151,-190,62,62,Color.white);
            icon.sprite=UiSkin.LoadSprite("Art/Relics/"+relic.Id);
            icon.preserveAspect=true;
            IconTip.Attach(icon.gameObject,relic.Name,relic.Desc);
            Label(slot,"RelicName",relic.Name+(linkUp?"    ·    已激活":"    ·    未持有"),42,-170,303,35,20,
                linkUp?Gold:Grey,TextAlignmentOptions.Left);
            Label(slot,"Upgrade",def.Linked,42,-212,306,55,18,linkUp?Green:Grey,TextAlignmentOptions.Left);
            var key=Key(slot,"Equip"+i,on?"当前流派":"选用"+def.Name,0,-288,333,64,23);
            if(on)UiSkin.StyleButton(key,23,Gold,Gold,Deep);
            key.onClick.AddListener(()=>{
                if(!workbench || PauseMenu.IsOpen)return;
                var old=gm.style;
                gm.style=def.Id;
                if(old!=gm.style && !SaveSystem.Save()){
                    gm.style=old;
                    note.text="存档未写入，保留原流派";
                    return;
                }
                CloseStyles();
                UpdateStyle();
                Render();
                if(BattleAudio.Instance)BattleAudio.Instance.Play("print",.62f);
                var reward=FindObjectOfType<RewardController>();
                if(reward)reward.RefreshMethods();
                NightCounter.RefreshMethod();
            });
        }
        Key(p,"BackToLedger","返回牌库",0,-451,276,66,23).onClick.AddListener(CloseStyles);
    }

    void Build(string back)
    {
        gm=GameManager.Instance;
        foreach(var card in gm.playerDeck)
        {
            var def=DeckNotes.Resolve(card);
            if(def!=null)deck.Add(def);
        }
        page=Surface(transform,"Ledger");
        var panel=Box(page,"Logbook",0,0,1610,972);
        InstrumentFace.Add(panel,InstrumentFace.Style.Readout,Green);
        Label(page,"BookTitle","随身牌库",-615,423,280,60,40,UiSkin.Ink,TextAlignmentOptions.Left).characterSpacing=6;
        Label(page,"Inventory",(gm.IsDissector?"解剖师":"清道夫")+"    /    "+deck.Count+" 张    ·    "+
            deck.Count(c=>CardLibrary.IsUpgraded(c.Id))+" 张强化",-269,420,528,45,24,Gold,TextAlignmentOptions.Left);
        var build=Key(page,"ChooseStyle","",299,421,384,57,23);
        styleButton=build.GetComponentInChildren<TextMeshProUGUI>();
        UpdateStyle();
        build.onClick.AddListener(ShowStyles);
        Key(page,"LedgerBack",back,659,421,195,57,23).onClick.AddListener(()=>Dismiss());
        Rail(page,0,369,1516,Brass);
        Rail(page,0,-319,1516,Brass);
        Plate(page,"Divider",-347,24,1,636,Brass);
        DrawCosts();
        title=Label(page,"CardName","",-554,29,364,55,34,Gold,TextAlignmentOptions.Left);
        meta=Label(page,"CardInfo","",-554,-21,364,39,20,Grey,TextAlignmentOptions.Left);
        rules=Label(page,"CardRules","",-554,-102,364,110,23,UiSkin.Ink,TextAlignmentOptions.TopLeft);
        Label(page,"MatchTitle","牌组联动",-554,-179,364,32,18,Gold,TextAlignmentOptions.Left);
        link=Label(page,"Match","",-554,-245,364,89,22,Green,TextAlignmentOptions.TopLeft);

        for(int i=0;i<8;i++)
        {
            int index=i;
            var tab=Key(page,"Filter"+i,i==0?"全部":i==7?"强化":CardPalette.Label(kinds[i-1]),
                -265+i*103,309,94,49,21);
            tab.onClick.AddListener(()=>{filter=index;Render();});
            tabs.Add(tab);
        }
        var sortKey=Key(page,"Sort","",641,309,226,49,21);
        sortText=sortKey.GetComponentInChildren<TextMeshProUGUI>();
        sortKey.onClick.AddListener(()=>{sort=(sort+1)%sorts.Length;Render();});
        summary=Label(page,"Shown","",209,-281,1040,32,18,Grey);

        var clip=Plate(page,"DeckScroll",210,5,1048,522,Color.clear);
        clip.raycastTarget=true;
        clip.gameObject.AddComponent<RectMask2D>();
        scroll=clip.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal=false;
        scroll.movementType=ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity=75;
        scroll.decelerationRate=.1f;
        scroll.viewport=clip.rectTransform;
        content=Box(clip.transform,"Contents",0,0,1048,522);
        content.anchorMin=content.anchorMax=content.pivot=new Vector2(.5f,1);
        scroll.content=content;
        var track=Plate(page,"Track",754,5,5,522,new Color32(44,68,68,255));
        thumb=Plate(track.transform,"Thumb",0,0,5,48,Gold).rectTransform;
        thumb.pivot=thumb.anchorMin=thumb.anchorMax=new Vector2(.5f,1);
        scroll.onValueChanged.AddListener(v=>PositionThumb(v.y));
        Loadout("遗物",gm.relics,true,-365);
        Loadout("本能",gm.talents,false,-426);
        Render();
    }

    void DrawCosts()
    {
        Label(page,"Distribution","灵能分布",-554,307,364,44,25,Gold,TextAlignmentOptions.Left);
        int[] counts=new int[4];
        foreach(var d in deck) counts[Mathf.Clamp(d.Cost,0,3)]++;
        int peak=Mathf.Max(1,counts.Max());
        for(int i=0;i<4;i++)
        {
            int y=256-i*45;
            Label(page,"Cost"+i,i<3?i.ToString():"3+",-718,y,42,38,21,Grey);
            Plate(page,"Scale",-553,y,251,13,new Color32(43,69,69,255));
            float w=251f*counts[i]/peak;
            if(w>0)Plate(page,"Amount"+i,-678.5f+w*.5f,y,w,13,i<2?Green:Gold);
            Label(page,"Total"+i,counts[i].ToString(),-392,y,45,34,21,UiSkin.Ink);
        }
        Rail(page,-554,78,366,Brass);
    }

    void Loadout(string label,IList<string> ids,bool relic,float y)
    {
        Label(page,"Row",label,-712,y,85,42,21,Gold,TextAlignmentOptions.Left);
        if(ids==null || ids.Count==0)
        {
            Label(page,"Empty","暂未获得",-530,y,250,42,19,Grey,TextAlignmentOptions.Left);
            return;
        }
        float step=Mathf.Min(219,1385f/ids.Count);
        for(int i=0;i<ids.Count;i++)
        {
            var id=ids[i];
            var r=relic?RelicLibrary.Get(id):null;
            var t=relic?null:TalentLibrary.Get(id);
            string caption=r?.Name??t?.Name??id;
            float x=-630+i*step;
            var cell=Plate(page,"Item_"+id,x,y,44,44,Color.white);
            cell.sprite=Resources.Load<Sprite>(relic?"Art/Relics/"+id:"Art/Talents/"+(t?.Icon??id));
            cell.preserveAspect=true;
            Label(page,"ItemName",caption,x+step/2+16,y,step-40,41,20,UiSkin.Ink,TextAlignmentOptions.Left);
            IconTip.Attach(cell.gameObject,caption,r?.Desc??t?.Desc??"");
        }
    }

    void PositionThumb(float value)
    {
        float h=scroll.viewport.rect.height;
        thumb.sizeDelta=new Vector2(5,h*h/Mathf.Max(h,content.rect.height));
        thumb.anchoredPosition=Vector2.down*(1-Mathf.Clamp01(value))*(h-thumb.sizeDelta.y);
        thumb.parent.gameObject.SetActive(content.rect.height>h);
    }

    void Render()
    {
        for(int i=0;i<tabs.Count;i++)
        {
            bool on=i==filter;
            UiSkin.StyleButton(tabs[i],21,on?Gold:Deep,Brass,on?Deep:UiSkin.Ink);
        }
        sortText.text="排序 · "+sorts[sort];
        foreach(var c in cards){ c.gameObject.SetActive(false);Destroy(c.gameObject); }
        cards.Clear();
        var subset=deck.Where(c=>filter==0 || (filter==7?CardLibrary.IsUpgraded(c.Id):c.Kind==kinds[filter-1]));
        var groups=subset.GroupBy(c=>c.Id);
        if(sort==1)groups=groups.OrderBy(g=>g.First().Cost);
        if(sort==2)groups=groups.OrderBy(g=>g.First().Duration);
        int total=0;
        foreach(var group in groups)
        {
            int i=cards.Count,amount=group.Count();
            total+=amount;
            var def=group.First();
            var card=FiledCard.Add(content,def,1f,amount);
            card.name="Entry_"+def.Id;
            card.Face.anchorMin=card.Face.anchorMax=new Vector2(.5f,1);
            card.Face.anchoredPosition=new Vector2((i%5-2)*206,-131-(i/5)*260);
            card.Button.onClick.AddListener(()=>Inspect(card,def,amount));
            card.focus=hot=>{ if(hot)Inspect(card,def,amount); };
            cards.Add(card);
            if(i==0) Inspect(card,def,amount);
        }
        int rows=(cards.Count+4)/5;
        content.sizeDelta=new Vector2(1048,Mathf.Max(522,rows*260+2));
        scroll.StopMovement();
        content.anchoredPosition=Vector2.zero;
        PositionThumb(1);
        summary.text=total+" 张    /    "+cards.Count+" 种牌面    ·    相同牌面合并显示"+
            (rows>2?"    ·    滚轮或拖动查看更多":"");
        if(total==0)
        {
            title.color=Grey;
            title.text="暂无此类牌";
            rules.text=link.text=meta.text="";
        }
    }

    void Inspect(FiledCard picked,CardDef card,int count)
    {
        foreach(var c in cards)c.Pin(c==picked);
        title.color=Color.Lerp(CardPalette.Of(card.Kind),Color.white,.33f);
        title.text=card.Name+"  ×"+count;
        meta.text=CardPalette.Label(card.Kind)+"    /    "+card.Cost+" 灵能    /    "+(card.Instant?"立即生效":card.Duration+" 格");
        rules.text=CardLibrary.Describe(card);
        link.text=DeckNotes.Link(gm,card);
    }
}
