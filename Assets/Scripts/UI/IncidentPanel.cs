using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;

// 复盘只调用一份 CombatSim 副本，独立于 BattleSystem、奖励、档案与正式存档。
public sealed class IncidentPanel : MonoBehaviour
{
    static readonly Vector2 C=Vector2.one*.5f;
    static readonly Color Ink=new Color32(235,240,233,255), Gold=new Color32(249,202,130,255),
        Danger=new Color32(255,154,136,255), Glass=new Color32(14,32,39,250);
    CombatSim sample;
    int index;
    int end;
    Transform table;
    TextMeshProUGUI hint;
    Button[] frames;

    public static void Open(Transform canvas)
    {
        if (!IncidentLog.Available || canvas.Find("IncidentPanel")!=null) return;
        var shade=UiSkin.CreatePanel(canvas,"IncidentPanel",new Color(.01f,.025f,.04f,.93f));
        shade.raycastTarget=true;
        var panel=shade.gameObject.AddComponent<IncidentPanel>();
        panel.Build();
    }

    static TextMeshProUGUI Txt(Transform p,string id,string s,int x,int y,int w,int h,int size,Color c,
        TextAlignmentOptions align=TextAlignmentOptions.Left)
    {
        var text=UiSkin.CreateText(p,id,s,C,C,new Vector2(x,y),new Vector2(w,h),size,c,align);
        text.enableAutoSizing=true;
        text.fontSizeMax=size; text.fontSizeMin=14;
        text.overflowMode=TextOverflowModes.Ellipsis;
        return text;
    }

    static Button Btn(Transform p,string id,string s,int x,int y,int w,int h,int size,Action action)
    {
        var b=UiSkin.CreateButton(p,id,s,C,C,new Vector2(x,y),new Vector2(w,h),size);
        b.onClick.AddListener(()=>action());
        b.navigation=new Navigation{mode=Navigation.Mode.None};
        return b;
    }

    void Build()
    {
        var box=UiSkin.CreatePanel(transform,"Board",Glass);
        UiSkin.SetRect(box.gameObject,C,C,Vector2.zero,new Vector2(1580,864));
        UiSkin.Frame(box,Glass,new Color(.4f,.63f,.61f),2,18);
        var pane=box.transform;
        var rows=IncidentLog.Frames;
        end=rows[rows.Count-1].Before.Tick+1;
        Txt(pane,"Kicker","处置科     /     失联前的最后 "+rows.Count+" 格",-424,363,604,55,32,Gold);
        Txt(pane,"Guide","点选记录，回到当格出牌前。演练不会改变战绩、档案或存档。",-389,306,670,34,19,UiSkin.Mint);
        Btn(pane,"CloseReview","返回报告",663,365,170,50,21,()=>Destroy(gameObject));
        frames=new Button[rows.Count];
        for(int i=0;i<rows.Count;i++)
        {
            int k=i;
            var m=rows[k];
            string played=string.IsNullOrEmpty(m.Plays)?"等待":m.Plays;
            var button=Btn(pane,"Moment"+i,"",-407,244-63*i,680,56,18,()=>ResetTo(k));
            frames[i]=button;
            Txt(button.transform,"No",(m.Before.Tick+1).ToString("00"),-292,0,64,43,21,Gold);
            Txt(button.transform,"Play",played,-119,0,252,45,19,Ink);
            Txt(button.transform,"Effect",m.Effects??"",-1+112,0,206,45,17,UiSkin.Mint);
            Txt(button.transform,"Life",m.Before.PlayerHp+" → "+m.AfterHp,271,0,104,43,18,m.AfterHp==0?Danger:Ink,TextAlignmentOptions.Right);
        }
        var host=UiSkin.CreatePanel(pane,"Practice",Color.clear);
        UiSkin.SetRect(host.gameObject,C,C,new Vector2(353,0),new Vector2(760,850));
        table=host.transform;
        ResetTo(Math.Max(0,rows.Count-4));
    }

    void ResetTo(int k)
    {
        index=k;
        sample=IncidentLog.Frames[k].Before.PracticeCopy();
        for(int i=0;i<frames.Length;i++)
            UiSkin.Frame(frames[i].GetComponent<Image>(),i==k ? new Color(.15f,.28f,.26f) : Glass,
                i==k ? Gold : new Color(.2f,.34f,.36f),1,8);
        Render("只演练到原本失联的那一格。尝试调整出牌或等待。");
    }

    void Render(string message)
    {
        for(int i=table.childCount-1;i>=0;i--)
        {
            var child=table.GetChild(i).gameObject;
            child.SetActive(false);Destroy(child);
        }
        bool done=sample.IsOver||sample.Tick>=end;
        int now=sample.Tick;
        Txt(table,"Title","交班演练     /     "+sample.Enemy.Name,0,358,750,50,29,Ink);
        Txt(table,"Vitals","当前 "+now+" 格      生命 "+sample.PlayerHp+" / "+sample.PlayerMaxHp+
            "      灵能 "+sample.Energy+" / "+sample.EnergyCap+"      敌方生命 "+sample.EnemyHp,0,281,750,50,22,UiSkin.Mint);
        Act foe=sample.Acts.Find(a=>a.Owner==ActOwner.Enemy&&!a.Resolved&&!a.Cancelled);
        string intent=foe==null?"敌方未出招":foe.Name+"    ·    再过 "+(foe.End-now)+" 格命中    /    "+foe.Damage+" 伤害"+(foe.Armor?"    霸体":"");
        Txt(table,"Enemy",intent,0,220,750,43,22,Danger);
        for(int i=0;i<10;i++)
        {
            int tick=now+i+1;
            var move=sample.Acts.Find(a=>a.Owner==ActOwner.Player&&!a.Resolved&&a.Covers(tick));
            Color tone=foe!=null&&foe.End==tick ? Danger : tick==end ? Gold : UiSkin.Mint;
            var cell=UiSkin.CreatePanel(table,"Slot"+i,Glass);
            UiSkin.SetRect(cell.gameObject,C,C,new Vector2(-335+i*74,131),new Vector2(71,97));
            UiSkin.Frame(cell,move==null?Glass:new Color(.15f,.27f,.26f),tone,1,6);
            Txt(cell.transform,"Tick",tick.ToString(),0,29,61,24,17,tone,TextAlignmentOptions.Center);
            Txt(cell.transform,"Action",move==null?"":move.Name,0,0,67,33,16,Ink,TextAlignmentOptions.Center);
            Txt(cell.transform,"Ground",CombatSim.CellName(sample.CellAt(tick)),0,-30,65,21,15,Gold,TextAlignmentOptions.Center);
        }
        hint=Txt(table,"Notes",message,0,22,746,77,21,Gold);
        if (!done)
        {
            for(int i=0;i<sample.Hand.Count;i++)
            {
                int slot=i;
                CardDef card=sample.Hand[i];
                var button=Btn(table,"Play"+i,"",-298+148*i,-100,139,145,17,()=>Play(slot));
                bool ok=sample.CanPlay(i,out var why);
                var color=ok ? CardPalette.Of(card.Kind) : new Color(.48f,.48f,.49f);
                UiSkin.Frame(button.GetComponent<Image>(),Glass,color,1,8);
                Txt(button.transform,"Name",card.Name,0,44,130,32,21,color,TextAlignmentOptions.Center);
                string desc=card.Instant?"即时":sample.PlannedDuration(card)+" 格";
                Txt(button.transform,"Cost",sample.EffectiveCost(card)+" 灵能   "+desc,0,11,132,27,17,Ink,TextAlignmentOptions.Center);
                Txt(button.transform,"Hint",ok?card.Desc:why,0,-34,130,53,16,ok?UiSkin.Mint:Danger,TextAlignmentOptions.Center);
                var enter=button.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                var item=new UnityEngine.EventSystems.EventTrigger.Entry{eventID=UnityEngine.EventSystems.EventTriggerType.PointerEnter};
                item.callback.AddListener(_=>Describe(slot));enter.triggers.Add(item);
            }
            Btn(table,"Next","走一格",-190,-281,348,69,24,Step);
        }
        else
        {
            bool lost=sample.Outcome==CombatOutcome.Lose;
            string result=lost ? "仍然失联" : sample.Outcome==CombatOutcome.Win ? "提前清场" : "避开了原本的致命一击";
            Txt(table,"Outcome",result+"    /    生命 "+sample.PlayerHp,0,-106,748,80,30,lost?Danger:UiSkin.Mint);
        }
        Btn(table,"Reset","从选中格重来",184,-281,348,69,24,()=>ResetTo(index));
        Txt(table,"Limit","金色格号标记原失联时刻    /    第 "+end+" 格结束演练",0,-360,748,34,18,Ink);
    }

    void Describe(int i)
    {
        if (!sample.CanPlay(i,out var why)) {hint.text=why;return;}
        var card=sample.Hand[i];
        var f=sample.Preview(i);
        hint.text=card.Name+"    "+(card.Instant?"即时":"第 "+sample.NextSlot()+" 格起手")+
            (f.ThroughTick<=end && f.Outcome==CombatOutcome.Lose?"    致命来源「"+f.Cause+"」":
            f.ThroughTick<=end && f.Outcome==CombatOutcome.Win?"    预计清场":sample.LandingHint(card));
    }

    void Play(int i)
    {
        if(!sample.CanPlay(i,out var why)){hint.text=why;return;}
        string card=sample.Hand[i].Name;
        if(sample.TryPlay(i,out _)) Render("已使用「"+card+"」");
    }

    void Step()
    {
        sample.ClearEvents();
        sample.Step();
        string report="";
        foreach(var e in sample.DrainEvents())
        {
            if(e.Kind==CombatEventKind.PlayerHurt)report+=e.Label+" -"+e.Amount+"  ";
            if(e.Kind==CombatEventKind.EnemyHurt)report+="造成 "+e.Amount+"  ";
            if(e.Kind==CombatEventKind.Blocked)report+="挡下 "+e.Amount+"  ";
            if(e.Kind==CombatEventKind.Interrupted)report+=e.Amount==1?"清运截击  ":"卸力成功  ";
        }
        Render("第 "+sample.Tick+" 格    "+report);
    }
}
