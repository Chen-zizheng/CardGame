using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;
using System.Collections.Generic;
using System.Linq;

// 设施内的房间共用同一套层号、门牌和预告。这里的 floor 从 1 开始。
public static class LongShift
{
    public static bool Active=>MapManager.Instance && MapManager.Instance.mapConfig && MapManager.Instance.mapConfig.totalLayers==26;
    public static bool Gate(int f)=>Active && (f==8 || f==17);
    public static string GateName(int f)=>f==8?"首领 · 潮汐巨钳":"首领 · 千瓣花后";
    public static string Guide(int f){
        switch(f){
            case 7:return "离开前交付物资。下一层是潮汐巨钳。";
            case 8:return "先探泵房。决堤前打完一张攻击牌。";
            case 9:return "第二章开启。休整后选敌，留意材料与牌价。";
            case 12:case 21:return "补强关键牌或调查事件。缺现款时可按 M 变现。";
            case 14:return "工作台可强化，实验室可换牌。";
            case 16:return "下一战是千瓣花后。备好长盾和能抢先收招的牌。";
            case 17:return "盛放前攻击两次，晴窗算两次。";
            case 18:return "进入第三章。检查牌库，把核心牌强化或精简。";
            case 24:return "最后一次选路。打精英拿遗物，或保留生命。";
            case 25:return "最后整备。终钟前打完两张攻击。";
            case 26:return "最后开市。进门前卖出持仓，记得敲两下。";
            default:return f<17?"攻击在晴窗结束可增伤。":"裂隙多占一格。";
        }
    }
}
public static class Facility
{
    static readonly Vector2 C = new Vector2(.5f,.5f);
    static readonly Color Amber = new Color32(255,209,144,255);
    static readonly Color Coral = new Color32(255,150,129,255);
    static readonly Color Deep = new Color(.018f,.064f,.078f,.93f);

    public static string Zone(int floor) => LongShift.Active ? Regions.Name(Regions.Index(floor)) : floor <= 3 ? "外勤接待区" :
        floor <= 6 ? "生物培育区" : floor <= 9 ? "深层隔离区" : "夜班值守室";

    public static string BattleArt()
    {
        var gm = GameManager.Instance;
        if (gm == null || Tutorial.Active) return "Art/battle_bg";
        int f = gm.currentStageIndex;
        if (LongShift.Active) return Regions.Path(f);
        if (gm.currentEnemyLevel == 3) return "Art/shift_watch";

        return f <= 3 ? "Art/shift_reception" : f <= 6 ? "Art/battle_bg" : "Art/shift_isolation";
    }

    static string Hazard(int floor) => floor <= 6 ? "开场灵能 -1" : "每 5 格抽一张牌";
    public static void ApplyHazard(int floor, CombatConfig cfg)
    {
        cfg.Elite=true;
        if (floor <= 6) cfg.StartEnergy = Mathf.Max(0, cfg.StartEnergy - 1);
        else cfg.DrawEveryTicks = 5;
    }

    public static string Caption(MapNode n)
    {
        switch (n.nodeType)
        {
            case MapNodeType.Campfire: return "夜班休息室";
            case MapNodeType.Shop: return "夜间小卖部";
            case MapNodeType.Lab: return "实验室 · 换牌";
            case MapNodeType.ClockRoom: return "时间异常室";
            case MapNodeType.Event: return n.isAccessible ? "事件 · " + EventName(n.layerIndex + 1) : "未登记事件";
            default: return "";
        }
    }

    static string EventName(int floor)
    {
        var d = EventLibrary.ForFloor(floor, new SeededRandom(floor * 7919 ^ MapManager.Instance.mapSeed),
            GameManager.Instance != null ? GameManager.Instance.eventsSeen : null);
        return d != null ? d.Kicker.Replace("事件 · ", "") : "未登记";
    }

    public static Pocket Brief(Transform canvas)
    {
        Transform old = canvas.Find("Brief");
        if (old != null) Object.Destroy(old.gameObject);
        var plate=SalvageLayout.Box(canvas,"Brief",0,0,412,72);
        plate.anchorMin=plate.anchorMax=Vector2.up;
        plate.anchoredPosition=new Vector2(228,-76);
        return new Pocket(plate,0,0,.94f);
    }

    public static void Tag(Transform t, MapNode n, string text, Color accent)
    {
        Color edge=n.isAccessible?Amber:new Color(.57f,.45f,.29f,.85f);
        var tag = UiSkin.CreatePanel(t,"Doorplate",Deep);
        tag.raycastTarget=true;
        float width=Mathf.Clamp(text.Length*18+26,94,199);
        UiSkin.SetRect(tag.gameObject,C,C,new Vector2(0,-61),new Vector2(width,32));
        UiSkin.Frame(tag,n.isAccessible?Amber:Deep,edge,1,5);
        var title=UiSkin.CreateText(tag.transform,"Name",text,C,C,Vector2.zero,new Vector2(width-10,30),18,
            n.isAccessible?Deep:n.isVisited?UiSkin.Dim:accent);
        title.enableWordWrapping=false;
        title.enableAutoSizing=true;title.fontSizeMin=14;title.fontSizeMax=18;
    }

    public static Transform Sheet(Transform canvas, string name, string art, out Transform page)
    {
        var bg = UiSkin.CreatePanel(canvas,name,Color.white);
        bg.sprite = UiSkin.LoadSprite("Art/shift_" + art);
        LivingLayer.Add(bg.transform, "shift_" + art);
        bg.raycastTarget = true;
        var panel = UiSkin.CreatePanel(bg.transform,"Sheet",Deep);
        UiSkin.SetRect(panel.gameObject,C,C,new Vector2(410,0),new Vector2(860,740));
        UiSkin.Frame(panel,Deep,new Color(.5f,.8f,.77f,.4f),2,18);
        page = panel.transform;
        return bg.transform;
    }

    static TextMeshProUGUI Write(Transform p,string text,int y,int size,Color color)
    {
        return UiSkin.CreateText(p,"Note",text,C,C,new Vector2(0,y),new Vector2(805,112),size,color);
    }

    static Button Action(Transform p,string name,string text,float x,float y,float width,UnityEngine.Events.UnityAction click)
    {
        var btn = UiSkin.CreateButton(p,name,text,C,C,new Vector2(x,y),new Vector2(width,68),22);
        btn.onClick.AddListener(click);
        return btn;
    }

    public static void Warn(Transform canvas, MapNode node, System.Action cancel, System.Action enter)
    {
        int f = node.layerIndex + 1;
        var bg = Sheet(canvas,"Airlock","isolation",out var p);
        if (LongShift.Active)
        {
            var photo=bg.GetComponent<Image>();
            photo.sprite=Regions.Hall(Regions.Index(f));
            photo.color=new Color(.58f,.58f,.62f);
        }
        var face=SalvageLayout.Surface(bg,"Containment");
        var dial=WatchFace.Add(face,new Vector2(-433,0),683);
        dial.Portrait(false,f>6);
        var creature=SalvageLayout.Plate(face,"Specimen",-433,0,622,622,Color.white);
        creature.sprite=EnemyArt.Load(node.speciesId);
        creature.preserveAspect=true;
        LivingLayer.Add(creature.transform,node.speciesId,true);
        p.SetParent(face,false);
        UiSkin.SetRect(p.gameObject,C,C,new Vector2(371,0),new Vector2(804,538));
        bool gate=LongShift.Gate(f);
        Write(p,gate?"区域首领":"精英",181,23,Amber);
        string name=gate?(f==8?"潮汐巨钳":"千瓣花后"):EnemyLibrary.NameOf(node.speciesId,node.layerIndex,2,MapManager.Instance.mapSeed);
        Write(p,name,87,49,UiSkin.Ink);
        SalvageLayout.Rail(p,0,20,460,Amber);
        string warning=gate?(f==8?"决堤前，攻击一次破甲":"攻击两次破甲，晴窗算两次"):
            f>=8 && Spillway.Run.shipment=="moth"?"每 4 格抽一张牌":Hazard(f);
        Write(p,warning,-54,28,gate?Amber:Coral);
        if(gate)ShiftIcon.Add(p,ShiftIcon.Shape.Shield,-193,-54,33,Amber);
        if(!gate)
        {
            bool hasNew=RelicDraft.Available(GameManager.Instance);
            int gold=RewardController.EliteGold+(hasNew?0:RewardController.ExtraGold);
            Write(p,"强化牌三选一   ·   "+(hasNew?"自选遗物   ·   ":"")+gold+" 补给",-104,21,Amber);
        }
        Action(p,"Back","回到岔路",-165,-176,286,()=>{ Object.Destroy(bg.gameObject); cancel(); });
        Action(p,"Enter","打开气闸",165,-176,286,()=>enter());
    }

    public static void Special(Transform canvas, MapNodeType type, System.Action done)
    {
        bool lab = type == MapNodeType.Lab;
        var bg = Sheet(canvas,"Special",lab ? "specimens" : "clockwork",out var p);
        var gm = GameManager.Instance;
        bool closed = false;
        void Leave()
        {
            if (closed) return;
            closed = true;
            Object.Destroy(bg.gameObject);
            done();
        }
        Write(p,lab ? "实验室" : "时间异常室",293,20,UiSkin.Mint);
        if (lab)
        {
            bool spare=Spillway.FacilityMap && MapManager.Instance.VisitedDepth==6 && !gm.water.HasKey;
            if(spare)gm.water.keyFloor=6;
            Write(p,spare?"借它一张牌  ·  取得备用钥匙":"借它一张牌",213,spare?34:42,UiSkin.Ink);
            int index = gm.playerDeck.FindIndex(c => c != null && c.id == CardLibrary.Basic);
            if (index < 0) index = gm.playerDeck.FindIndex(c => c != null && !CardLibrary.IsUpgraded(c.id));
            if (index < 0)
                Write(p,"所有牌都已强化。它把一袋补给塞进你手里。",55,23,Amber);
            else
            {
                Write(p,"交出一张「" + gm.playerDeck[index].cardName + "」，换取以下一张强化牌。",128,22,Amber);
                int y = 30;
                foreach (string id in new[]{CardLibrary.Quick,CardLibrary.Heavy,CardLibrary.Barrier})
                {
                    var def = CardLibrary.GetUpgraded(id);
                    string label = def.Name+"    /    "+def.Cost+" 灵能    /    "+def.Duration+" 格    /    "+
                        (def.Block > 0 ? def.Block+" 格挡" : def.Damage+" 伤害");
                    Action(p,"Swap_"+id,label,0,y,676,()=>{
                        if (closed) return;
                        gm.playerDeck[index] = DeckFactory.FromId(def.Id);
                        Leave();
                    });
                    y -= 92;
                }
            }
            Action(p,"Leave",index < 0 ? "领取 40 补给点" : "保留原牌，离开",0,-276,320,()=>{
                if (index < 0 && !closed) gm.currentGold += 40;
                Leave();
            });
            return;
        }

        // 三张牌各用一次，两个危险格恰好相邻。先排演，交卷一次，错误也能离开。
        int start = (MapManager.Instance.mapSeed & 1) == 0 ? 3 : 5;
        Write(p,"把这一秒还给它",220,40,UiSkin.Ink);
        Write(p,"依次排好三张牌。用「屏障」挡住第 " + start + "、" + (start+1) + " 格的震荡。\n校时成功可获得遗物。只能启动一次。",126,22,UiSkin.Mint);
        var slots = new TextMeshProUGUI[8];
        for (int i=0;i<8;i++)
        {
            bool danger = i == start-1 || i == start;
            slots[i] = UiSkin.CreateText(p,"Slot"+i,"",C,C,new Vector2((i-3.5f)*87,20),new Vector2(82,88),21,danger ? Coral : UiSkin.Ink);
        }
        var order = new List<int>();
        var moves = new List<Button>();
        var names = new[]{"检修","屏障","供电"};
        var lengths = new[]{4,2,2};
        int guard = -1;
        bool settled = false;
        var result = Write(p,"",-160,22,Amber);
        Button submit = null;
        var reset = Action(p,"Reset","重新排列",-239,-272,202,()=>{ order.Clear(); Refresh(); });
        submit = Action(p,"Submit","启动校时",0,-272,210,()=>{
            if (settled || order.Count != 3) return;
            settled = true;
            reset.interactable = false;
            result.text = "震荡打断了校时。它翻了个身，又睡过去了。";
            if (guard == start)
            {
                if(RelicDraft.Queue(gm))result.text="校时成功，离开后选择遗物。";
                else { gm.currentGold += 80; result.text = "没有适用遗物，获得 80 补给点。"; }
            }
            SaveSystem.Save();
            Refresh();
        });
        Action(p,"Leave","离开",239,-272,202,Leave);
        for(int i=0;i<3;i++)
        {
            int m=i;
            moves.Add(Action(p,"Move"+i,names[i]+"  /  "+lengths[i]+" 格",(i-1)*239,-81,214,()=>{
                order.Add(m);
                Refresh();
            }));
        }
        Refresh();
        void Refresh()
        {
            int n=0;
            guard=-1;
            foreach (int m in order)
            {
                if (m == 1) guard=n+1;
                for (int j=0;j<lengths[m];j++,n++) slots[n].text=(n+1)+"\n"+names[m];
            }
            for (;n<8;n++) slots[n].text=(n+1)+"\n—";
            for(int i=0;i<3;i++) moves[i].interactable=!settled && !order.Contains(i);
            submit.interactable=!settled && order.Count == 3;
        }
    }
}
