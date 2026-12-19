using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;
using System.Collections.Generic;
using System.Linq;

// 设施内的房间共用同一套层号、门牌和预告。这里的 floor 从 1 开始。
public static class Facility
{
    static readonly Vector2 C = new Vector2(.5f,.5f);
    static readonly Color Amber = new Color32(255,209,144,255);
    static readonly Color Coral = new Color32(255,150,129,255);
    static readonly Color Deep = new Color(.018f,.064f,.078f,.93f);

    public static string Zone(int floor) => floor <= 3 ? "外勤接待区" :
        floor <= 6 ? "生物培育区" : floor <= 9 ? "深层隔离区" : "夜班值守室";

    public static string BattleArt()
    {
        var gm = GameManager.Instance;
        if (gm == null || Tutorial.Active) return "Art/battle_bg";
        int f = gm.currentStageIndex;
        if (gm.currentEnemyLevel == 3) return "Art/shift_watch";
        return f <= 3 ? "Art/shift_reception" : f <= 6 ? "Art/battle_bg" : "Art/shift_isolation";
    }

    public static string BattleLabel(GameManager gm)
    {
        var f = gm.currentStageIndex;
        string label=gm.currentEnemyLevel==2?Hazard(f):Zone(f);
        if(f>=8 && gm.water.Supplied)
        {
            if(gm.currentEnemyLevel==2 && gm.water.shipment=="moth")label="低温";
            label+="    /    "+Spillway.Material(gm.water.shipment)+" · "+Spillway.Support(gm.water.shipment);
        }
        return "B"+f.ToString("00")+"   "+label;
    }

    static string Hazard(int floor) => floor <= 6 ? "缺氧  ·  初始灵能少 1 点" : "低温  ·  每 5 格抽牌";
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

    public static TextMeshProUGUI Brief(Transform canvas)
    {
        Transform old = canvas.Find("Brief");
        if (old != null) Object.Destroy(old.gameObject);
        int f = Mathf.Clamp(MapManager.Instance.VisitedDepth+1, 1, 10);
        var plate=UiSkin.CreatePanel(canvas,"Brief",new Color(.024f,.052f,.05f,.89f));
        UiSkin.SetRect(plate.gameObject,Vector2.up,Vector2.up,new Vector2(33,-40),new Vector2(346,186));
        UiSkin.Frame(plate,new Color(.024f,.052f,.05f,.9f),new Color(.72f,.55f,.29f,.92f),2,8);
        string[] guide = {
            "先熟悉时间轴，再决定走哪条通道。",
            "清场可领牌，也可以去听一段故事。",
            "首次整备免费，追加费用跟随矿价。",
            "感染格收招扣血，晴窗攻击更强。\n战斗通道可通往五层小卖部。",
            "精英战前可查看异常。\n去小卖部前，记得留好补给点。",
            "去实验室换牌，或到休息室整备。\n本层起，补给机每层限购一件。",
            "裂隙让双方动作多占一格。\n校准旧钟也能获得遗物。",
            "收容室内温度骤降，抽牌变慢。",
            "对方每隔一招，复现你的上次攻击。\n收音机里有人在等你。",
            "敲两下。等它们敲回来。\n进门前可平仓，使用最后一次补给机。"
        };
        bool facility = MapManager.Instance.GetNodesByLayer(6).Exists(n=>n.nodeType==MapNodeType.ClockRoom);
        UiSkin.CreateText(plate.transform,"Zone","B"+f.ToString("00")+"    /    "+Zone(f),C,C,new Vector2(0,54),new Vector2(315,44),25,Amber,TextAlignmentOptions.Left);
        UiSkin.CreateText(plate.transform,"Guide",facility ? guide[f-1] : "旧班次记录，沿原有通道继续向下。",C,C,new Vector2(0,-46),new Vector2(315,74),17,UiSkin.Ink,TextAlignmentOptions.Left);
        var resources=UiSkin.CreateText(plate.transform,"Resources","",C,C,new Vector2(0,9),new Vector2(315,39),21,UiSkin.Mint,TextAlignmentOptions.Left);
        resources.enableWordWrapping=false;
        resources.enableAutoSizing=true;
        resources.fontSizeMin=14;
        resources.fontSizeMax=21;
        return resources;
    }

    public static void DrawFloors(Transform t, float top, float spacing, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var row = MapManager.Instance.GetNodesByLayer(i);
            bool active = row.Any(n => n.isAccessible);
            Color tint = i < 3 ? UiSkin.Mint : i < 6 ? new Color(.54f,.8f,1f) : i < 9 ? Coral : Amber;
            float y = top - spacing * i;
            // 各层挂在同一根井道刻度上，保留原画里的房间和灯光。
            float x=-326;
            var rail=UiSkin.CreatePanel(t,"Riser",new Color(.72f,.52f,.29f,.68f));
            UiSkin.SetRect(rail.gameObject,C,C,new Vector2(x,y),new Vector2(2,spacing+1));
            var dial=UiSkin.CreatePanel(t,"Stop",Deep);
            UiSkin.SetRect(dial.gameObject,C,C,new Vector2(x,y),new Vector2(61,34));
            UiSkin.Frame(dial,active?Amber:Deep,active?Amber:new Color(.65f,.53f,.31f),1,6);
            UiSkin.CreateText(dial.transform,"Depth","B"+(i+1).ToString("00"),C,C,Vector2.zero,new Vector2(60,31),18,active?Deep:tint);

        }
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
        var face=SalvageLayout.Surface(bg,"Containment");
        var dial=WatchFace.Add(face,new Vector2(-433,0),683);
        dial.Portrait(false,f>6);
        var creature=SalvageLayout.Plate(face,"Specimen",-433,0,622,622,Color.white);
        creature.sprite=EnemyArt.Load(node.speciesId);
        creature.preserveAspect=true;
        LivingLayer.Add(creature.transform,node.speciesId,true);
        p.SetParent(face,false);
        UiSkin.SetRect(p.gameObject,C,C,new Vector2(371,0),new Vector2(859,776));
        Write(p,"B" + f.ToString("00") + "     /     异常收容室",298,22,Coral);
        Write(p,EnemyLibrary.NameOf(node.speciesId,node.layerIndex,2,MapManager.Instance.mapSeed),211,44,UiSkin.Ink);
        Write(p,CombatSim.Trait(node.speciesId),143,22,Amber);
        Write(p,f==8 && Spillway.Run.shipment=="moth"?"低温  ·  蛾粉生效，每 4 格抽牌":Hazard(f),68,26,Coral);
        Write(p,f <= 6 ? "感染格收招扣 2 生命，带盾或卸力可免。晴窗攻击 +4。" :
            "排入裂隙多占 1 格，敌我都生效。晴窗攻击 +4。",-61,21,UiSkin.Ink);
        Write(p,f<=6?"偶数招伤害 +1。格挡一半或卸力，恢复 1 灵能。":
            "偶数招伤害 +3。命中前打完一张攻击牌，消除加伤并抽一张。",9,23,Amber);
        Write(p,"清场可得一件未收集的遗物（如有）。打开气闸后，另一条通道封闭。",-151,20,UiSkin.Mint);
        Action(p,"Back","回到岔路",-165,-245,286,()=>{ Object.Destroy(bg.gameObject); cancel(); });
        Action(p,"Enter","打开气闸",165,-245,286,()=>enter());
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
        Write(p,lab ? "生物培育区    /    实验室" : "深层隔离区    /    时间异常室",293,20,UiSkin.Mint);
        if (lab)
        {
            bool spare=Spillway.FacilityMap && !gm.water.HasKey;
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
                var id = RelicLibrary.RollNew(gm.relics,new SeededRandom(MapManager.Instance.mapSeed ^ 3917));
                if (!string.IsNullOrEmpty(id) && gm.AddRelic(id)) result.text = "钟摆动了。获得「"+RelicLibrary.Get(id).Name+"」。";
                else { gm.currentGold += 80; result.text = "遗物已集齐。获得 80 补给点。"; }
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


