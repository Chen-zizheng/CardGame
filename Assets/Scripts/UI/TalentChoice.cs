using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;
using static SalvageLayout;

// The IDs, not the random seed or visual order, are the pending reward.
public static class RelicDraft
{
    static GameObject cabinet;
    static readonly Dictionary<string,Sprite> icons=new Dictionary<string,Sprite>();
    public static Sprite Art(string id)
    {
        if(icons.TryGetValue(id,out var cached) && cached)return cached;
        var atlas=Resources.Load<Texture2D>("Art/RelicAtlas");
        var def=RelicLibrary.Get(id);
        if(!atlas || def==null)return null;
        int n=System.Array.IndexOf(RelicLibrary.All,def);
        float w=atlas.width/6f, h=atlas.height/4f;
        var rect=new Rect(n%6*w+1,(3-n/6)*h+1,w-2,h-2);
        return icons[id]=Sprite.Create(atlas,rect,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
    }

    public static bool Available(GameManager gm)=>RelicLibrary.All.Any(r=>!gm.HasRelic(r.Id) && Fits(gm,r));
    static bool Matches(RelicDef r,CardDef card)
    {
        if(card==null)return false;
        string id=CardLibrary.BaseId(card.Id);
        switch(r.Tag)
        {
            case "引爆":return id==CardLibrary.Rupture;
            case "残影":return id==CardLibrary.Afterimage;
            case "清运":return id==CardLibrary.Haul;
            case "回收":return card.GaugeDamagePercent>0;
            case "格挡":return card.Kind==CardKind.Guard;
            case "卸力":return card.Kind==CardKind.Stagger;
            case "抽牌":return card.Draw>0;
            case "长攻击":return DeckNotes.LongAttack(card) && (r.Id!=RelicLibrary.Anvil || card.Duration>=3);
            case "多段":return card.HitsPerTick>0;
            case "短牌":return card.Duration==1 && (r.Id!=RelicLibrary.Light || card.Kind==CardKind.Attack);
            case "灵能":return card.Cost>0;
            default:return true;
        }
    }
    public static bool Fits(GameManager gm,RelicDef r)
    {
        if(gm.IsDissector && r.Route=="回收")return false;
        if(r.Id==RelicLibrary.Scavenge && !gm.playerDeck.Exists(c=>DeckNotes.Resolve(c)?.GaugeDamagePercent>0))return false;
        if(r.Id==RelicLibrary.Bucket && !gm.IsDissector)return true;
        return gm.playerDeck.Exists(c=>Matches(r,DeckNotes.Resolve(c)));
    }
    public static bool Queue(GameManager gm)
    {
        if(gm.relicOffers.Count!=0)return false;
        var style=StyleDef.Get(gm.style);
        var pool=RelicLibrary.All.Where(r=>!gm.HasRelic(r.Id) && Fits(gm,r)).ToList();
        var rng=new SeededRandom((MapManager.Instance?MapManager.Instance.mapSeed:1) ^
            (Spillway.Floor*997+gm.relics.Count*109));
        void Pick(System.Predicate<RelicDef> rule)
        {
            var list=pool.FindAll(rule);
            if(list.Count==0)return;
            var def=list[rng.Next(list.Count)];
            gm.relicOffers.Add(def.Id);
            pool.Remove(def);
        }
        // 首战给出一件与刚选的牌相配的遗物。
        bool boss=gm.currentEnemyLevel==3;
        if(boss && style!=null)
        {
            // 已精通的玩家进入钟楼前至少有一次选择核心遗物的机会。
            if(gm.currentStageIndex==17 && style.Investment(gm.playerDeck.ConvertAll(DeckNotes.Resolve))>=3)
                Pick(r=>r.Id==style.Relic);
            if(gm.relicOffers.Count==0)Pick(r=>r.Route==style.Name);
        }
        else if(gm.currentStageIndex==1 && style!=null)
        {
            Pick(r=>r.Route==style.Name && r.Id!=style.Relic);
            if(gm.relicOffers.Count==0)Pick(r=>r.Id==style.Relic);
        }
        else Pick(r=>r.Route!="通用");
        if(gm.relicOffers.Count<2)Pick(r=>r.Route=="通用" || r.Route=="快攻");
        Pick(r=>r.Route!="通用" && !gm.relicOffers.Any(id=>RelicLibrary.Get(id).Route==r.Route));
        while(gm.relicOffers.Count<3 && pool.Count>0)Pick(r=>true);
        for(int i=gm.relicOffers.Count-1;i>0;i--)
        {
            int j=rng.Next(i+1);
            string swap=gm.relicOffers[j];
            gm.relicOffers[j]=gm.relicOffers[i];
            gm.relicOffers[i]=swap;
        }
        return gm.relicOffers.Count!=0;
    }

    static RectTransform Page(Transform canvas,string name,out GameObject cover)
    {
        var shade=UiSkin.CreatePanel(canvas,name,new Color32(4,17,22,233));
        shade.raycastTarget=true;
        cover=shade.gameObject;
        var backdrop=UiSkin.CreatePanel(shade.transform,"Backdrop",new Color32(175,183,187,154));
        backdrop.sprite=UiSkin.LoadSprite("Art/shift_kiosk");
        backdrop.gameObject.AddComponent<FullBleedImage>();
        UiSkin.CreatePanel(shade.transform,"Shade",new Color32(0,13,16,136));
        return Surface(shade.transform,"Relics");
    }
    public static void Mount(Transform canvas)
    {
        var gm=GameManager.Instance;
        if(!canvas || !gm)return;
        if(!canvas.Find("OpenRelics"))
        {
            var key=UiSkin.CreateButton(canvas,"OpenRelics","遗物匣",Vector2.one,Vector2.one,
                new Vector2(-46,-110),new Vector2(158,52),22);
            BrassPlate.Fit(key,new Color32(26,52,54,255),Gold);
            key.onClick.AddListener(()=>Cabinet(canvas));
        }
        if(gm.relicOffers.Count==0 || canvas.Find("RelicChoice"))return;
        var p=Page(canvas,"RelicChoice",out var cover);
        Heading(p,"选择遗物","",357);
        var msg=Label(p,"Status","",0,-332,1000,45,24,Gold);
        bool busy=false;
        void Commit(string id)
        {
            if(busy || PauseMenu.IsOpen || DeckLedger.IsOpen || MarketPanel.IsOpen || cabinet || !cover)return;
            if(id!=null && (!gm.relicOffers.Contains(id) || !gm.AddRelic(id)))return;
            busy=true;
            var pending=gm.relicOffers;
            gm.relicOffers=new List<string>();
            if(id==null)gm.currentGold+=RewardController.ExtraGold;
            if(!SaveSystem.Save())
            {
                if(id==null)gm.currentGold-=RewardController.ExtraGold;
                else gm.relics.Remove(id);
                gm.relicOffers=pending;
                busy=false;
                msg.text="存档未写入，请重新选择";
                return;
            }
            cover.SetActive(false);
            Object.Destroy(cover);
            BattleAudio.Ensure().Play("print",.67f);
        }
        for(int i=0;i<gm.relicOffers.Count;i++)
        {
            string id=gm.relicOffers[i];
            var r=RelicLibrary.Get(id);
            float x=(i-(gm.relicOffers.Count-1)*.5f)*472;
            var b=Key(p,"Take_"+id,"",x,-12,424,486,22);
            Color accent=Green;
            BrassPlate.Fit(b,new Color32(9,32,36,249),accent);
            var t=b.transform;
            var icon=Plate(t,"Art",0,107,184,184,Color.white);
            icon.sprite=Art(id);
            icon.raycastTarget=false;
            Label(t,"Name",r.Name,0,-30,378,62,39,UiSkin.Ink);
            Rail(t,0,-78,287,Brass);
            CardTerms.Set(Label(t,"Effect","",0,-146,355,112,25,UiSkin.Ink),r.Desc);
            b.onClick.AddListener(()=>Commit(id));
        }
        Key(p,"CheckDeck","查看牌库",-192,-412,300,65,24).onClick.AddListener(()=>DeckLedger.Open(canvas,"返回遗物"));
        Key(p,"PassRelic","放弃   +"+RewardController.ExtraGold+" 补给",192,-412,300,65,24).onClick.AddListener(()=>Commit(null));
    }

    public static bool CloseCase()
    {
        if(!cabinet)return false;
        cabinet.SetActive(false);Object.Destroy(cabinet);cabinet=null;
        return true;
    }
    public static void Cabinet(Transform canvas)
    {
        if(cabinet || PauseMenu.IsOpen)return;
        var gm=GameManager.Instance;
        var p=Page(canvas,"RelicCabinet",out cabinet);
        Heading(p,"遗物匣","本局持有   "+gm.relics.Count,393);
        string selected=null;
        var detail=Box(p,"Readout",420,5,658,625);
        InstrumentFace.Add(detail,InstrumentFace.Style.Readout,Gold);
        var art=Plate(detail,"Focus",0,147,198,198,Color.white);
        var name=Label(detail,"Title","",0,-6,580,60,39,Gold);
        var effect=Label(detail,"Effect","",0,-104,536,116,26,UiSkin.Ink);
        var keys=new List<Button>();
        void Focus(string id)
        {
            if(selected==id)return;
            selected=id;
            var r=RelicLibrary.Get(id);
            art.sprite=Art(id);
            name.text=r.Name;
            CardTerms.Set(effect,r.Desc);
            foreach(var key in keys)key.transform.localScale=Vector3.one*(key.name=="Inspect_"+id?1.06f:1f);
        }
        if(gm.relics.Count==0)
        {
            detail.gameObject.SetActive(false);
            Label(p,"Empty","首战后可挑选第一件遗物",0,0,760,70,30,UiSkin.Ink);
        }
        for(int i=0;i<gm.relics.Count;i++)
        {
            string id=gm.relics[i];
            var b=Key(p,"Inspect_"+id,"",-696+136*(i%6),229-149*(i/6),126,137,19);
            keys.Add(b);
            BrassPlate.Fit(b,new Color32(9,32,36,250),Green);
            var icon=Plate(b.transform,"Art",0,17,79,79,Color.white);
            icon.sprite=Art(id);
            Label(b.transform,"Name",RelicLibrary.Get(id).Name,0,-40,119,36,18,UiSkin.Ink);
            b.onClick.AddListener(()=>Focus(id));
            var events=b.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var enter=new UnityEngine.EventSystems.EventTrigger.Entry{eventID=UnityEngine.EventSystems.EventTriggerType.PointerEnter};
            enter.callback.AddListener(_=>Focus(id));
            events.triggers.Add(enter);
        }
        if(keys.Count>0)Focus(gm.relics[0]);
        Key(p,"CloseCase","返回",0,-410,292,66,23).onClick.AddListener(()=>CloseCase());
    }
}
