using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;

public partial class CombatView
{
    private readonly Image[] fieldTags = new Image[SlotCount];
    private readonly TextMeshProUGUI[] fieldNames = new TextMeshProUGUI[SlotCount];
    private Image rulePanel, firstBody, secondBody;
    private TextMeshProUGUI traitLine, regionLine;
    private int fieldTick = -1;
    private CombatSim fieldBattle;
    private LivingLayer creature;
    private LivingLayer rear;
    public void CueCreature(bool freeze)
    {
        if (creature != null) creature.Pulse(freeze);
        if (rear != null && rear != creature) rear.Pulse(freeze);
    }
    private static readonly Color FieldGold = new Color32(255,215,146,255);
    private static readonly Color FieldInk = new Color32(9,24,29,245);

    private WatchFace watch;
    private TextMeshProUGUI signal, response;
    private CanvasGroup reaction;
    private float until;
    private string species;
    private bool phaseSeen;

    void SyncThreat(CombatSim sim,Act move)
    {
        if(watch==null)
        {
            watch=WatchFace.Add(root,new Vector2(ActorEnemyX,ActorEnemyY+10),534);
            watch.transform.SetSiblingIndex(enemyActor.transform.GetSiblingIndex());
            if(sim.Config.Elite || sim.FinalWatch)
            {
                rulePanel.rectTransform.anchoredPosition=new Vector2(0,380);
                rulePanel.rectTransform.sizeDelta=new Vector2(568,109);
                traitLine.rectTransform.anchoredPosition=new Vector2(0,31);
                regionLine.rectTransform.anchoredPosition=Vector2.zero;
            }
            signal=MakeText("CounterRule",rulePanel.transform,"",20,FieldGold,TextAlignmentOptions.Center,
                new Vector2(0,-31),new Vector2(547,31));
            signal.enableAutoSizing=true;
            signal.fontSizeMin=16;
            signal.fontSizeMax=20;
            signal.enableWordWrapping=false;
            var p=SalvageLayout.Box(root,"WatchMessage",0,205,381,112);
            reaction=p.gameObject.AddComponent<CanvasGroup>();
            reaction.blocksRaycasts=false;
            Afterglow.Behind(p,585,192);
            response=MakeText("Call",p,"",30,FieldGold,TextAlignmentOptions.Center,Vector2.zero,new Vector2(377,112));
            response.enableWordWrapping=false;
            response.enableAutoSizing=true;
            response.fontSizeMin=19;
            response.fontSizeMax=30;
            reaction.alpha=0;
        }
        rulePanel.gameObject.SetActive(!sim.IsOver);
        species=sim.Enemy.Id;
        watch.gameObject.SetActive(!sim.Divided && !sim.IsOver);
        if(watch.isActiveAndEnabled)watch.Read(sim,move);
        signal.gameObject.SetActive(!sim.IsOver && (sim.FinalWatch || sim.Config.Elite));
        if(sim.IsOver){reaction.alpha=0;return;}
        if(!sim.Phase2)phaseSeen=false;
        if(!phaseSeen && sim.Phase2)
        {
            phaseSeen=true;
            if(sim.FinalWatch)
            {
                BattleAudio.Instance?.Signal(WatchCue.Toll,.85f);
                Announce("第二班  ·  终钟\n"+(Spillway.Run?.outcome==1?"「别让雨停。」":Spillway.Run?.outcome==2?"「这一次，念名字。」":"「该你来值夜了。」"),new Color32(255,195,112,255),2.1f);
            }
            else if(sim.Divided)Announce("分裂  ·  前后排",Mint,1.3f);
            else Announce("狂暴  ·  后续招式加速",FieldGold,1.25f);
        }
        reaction.alpha=Mathf.Clamp01((until-Time.time)*4f);
        if(move==null)return;
        if(sim.FinalWatch)
        {
            string imprint=sim.Imprint==0?"等待第一张攻击牌":sim.ImprintName+"   /   "+sim.Imprint+" 伤害";
            bool echo=move.Threat==Threat.Echo;
            traitLine.text=echo?move.Name+"    ·    "+move.Damage+" 伤害":
                (sim.Phase2?"第二班":"第一班")+"    /    记录    "+imprint;
            regionLine.text=echo?"完全格挡或卸力，制造 5 格破绽":
                "每逢偶数招，复现最近打完的攻击牌";
            signal.text=sim.Phase2?"终钟蓄力时可用两张攻击牌破钟":"值守员生命降至 60% 时，敌招推迟 2 格";
            signal.color=FieldGold;
            if(move.Threat==Threat.Bell)
            {
                bool broken=move.Strikes==2;
                traitLine.text=broken?"终钟已破    /    伤害 -8    ·    解除霸体":
                    "终钟    /    霸体    ·    已完成攻击 "+move.Strikes+" / 2";
                regionLine.text=broken?"现在可用卸力打断，也可以格挡":
                    "命中前打完两张攻击牌，伤害 -8 并解除霸体";
                signal.text="记录    /    "+imprint;
                traitLine.color=broken?Mint:new Color32(255,178,109,255);
            }
            else if(echo)
            {
                signal.text="当前记录    /    "+imprint;
            }
            if(sim.OpeningUntil>sim.Tick)
            {
                signal.text="破绽   /   "+(sim.OpeningUntil-sim.Tick)+" 格内收招，首次攻击 +6";
                signal.color=Mint;
            }
        }
        else if(sim.Config.Elite)
        {
            bool air=sim.Config.FacilityFloor<=6;
            signal.color=air?FieldGold:new Color32(164,232,255,255);
            if(move.Threat==Threat.Air)
            {
                regionLine.text="换气    /    格挡至少 "+((move.Damage+1)/2)+" 点"+(move.Armor?"":" 或卸力")+"，恢复 1 灵能";
                signal.text="缺氧    ·    本招伤害已加 1";
            }
            else if(move.Threat==Threat.Frost)
            {
                bool broken=move.Strikes>0;
                regionLine.text=broken?"解冻成功    /    额外伤害已移除":"抢在命中前打完一张攻击牌，消除加伤并抽一张";
                signal.text=broken?"冰封已破":"冰封    ·    本招伤害已加 3";
                if(broken)signal.color=Mint;
            }
            else signal.text=air?"下招缺氧    /    挡住一半或卸力可换气":"下招冰封    /    先打完一张攻击牌可解冻";
        }
    }

    void Announce(string text,Color color,float seconds)
    {
        if(!response)return;
        until=Time.time+seconds;
        response.text=text;
        response.color=color;
        reaction.alpha=1;
    }

    private void BuildEncounter()
    {
        var c = new Vector2(.5f,.5f);
        rulePanel = UiSkin.CreatePanel(root, "Encounter", FieldInk);
        UiSkin.SetRect(rulePanel.gameObject, c, c, new Vector2(0,396), new Vector2(568,76));
        UiSkin.Frame(rulePanel, FieldInk, new Color(.75f,.63f,.41f,.84f), 1, 10);
        traitLine = MakeText("Trait",rulePanel.transform,"",21,FieldGold,TextAlignmentOptions.Center,
            new Vector2(0,15),new Vector2(550,31));
        regionLine = MakeText("Field",rulePanel.transform,"",18,Mint,TextAlignmentOptions.Center,
            new Vector2(0,-16),new Vector2(550,30));
        foreach (var line in new[]{traitLine,regionLine})
        {
            line.enableWordWrapping = false;
            line.enableAutoSizing = true;
            line.fontSizeMin = 15;
            line.fontSizeMax = line == traitLine ? 21 : 18;
        }
        for (int i = 0; i < SlotCount; i++)
        {
            Image tag = UiSkin.CreatePanel(band,"Cell"+i,FieldInk);
            UiSkin.SetRect(tag.gameObject,c,c,new Vector2(bandMesh.XAt(i+.5f,.84f)+15,SlotH*.34f),new Vector2(90,22));
            fieldTags[i] = tag;
            fieldNames[i] = MakeText("Effect",tag.transform,"",17,FieldInk,TextAlignmentOptions.Center,
                Vector2.zero,new Vector2(86,23));
        }
    }

    private static Color TagTint(FieldCell cell)
    {
        switch (cell)
        {
            case FieldCell.Drain: return new Color32(255,203,111,255);
            case FieldCell.Dust: return new Color32(247,173,237,255);
            case FieldCell.Infection: return new Color32(255,142,107,255);
            case FieldCell.Rift: return new Color32(159,205,255,255);
            default: return new Color32(131,248,200,255);
        }
    }

    private void SyncEncounter(CombatSim sim, Act incoming)
    {
        if (sim == null || !sim.InFacility) return;
        if (rulePanel == null) BuildEncounter();
        if (creature == null) creature = LivingLayer.Add(enemyActor.transform,sim.Enemy.Id,true);
        if (fieldBattle != sim || fieldTick != sim.Tick)
        {
            fieldBattle = sim;
            fieldTick = sim.Tick;
            for (int i = 0; i < SlotCount; i++)
            {
                FieldCell cell = sim.CellAt(sim.Tick + i + 1);
                var tag = fieldTags[i];
                tag.gameObject.SetActive(cell != FieldCell.Plain);
                if (cell == FieldCell.Plain) continue;
                tag.color = TagTint(cell);
                fieldNames[i].text = CombatSim.CellName(cell) +
                    (cell == FieldCell.Clear ? " +4" : cell == FieldCell.Rift ? " +1" : cell == FieldCell.Drain ? " -1" : " -2");
            }
        }
        int f = sim.Config.FacilityFloor;
        string rule = CombatSim.Trait(sim.Enemy.Id);
        string zone = f == 4 || f == 5 ? "感染格收招扣 2 生命，带盾或卸力可免   /   晴窗攻击 +4" :
            f == 7 || f == 8 ? "排入裂隙多占 1 格，敌我都生效   /   晴窗攻击 +4" :
            "第 1 格是下一刻   /   用格挡盖住命中格";
        if (sim.Enemy.Id == EnemyLibrary.Tank) rule += "   " + sim.Heat + "/2";
        if (sim.Enemy.Id == EnemyLibrary.Lord)
            zone = incoming != null ? "值守记录    /    " + incoming.Name + "    ·    " + incoming.Damage + " 伤害" : "交班";
        if (sim.Divided)
        {
            if (firstBody == null)
            {
                enemyActor.gameObject.SetActive(false);
                firstBody = BuildActor("SlimeFront",enemySprite,242,31,286,null);
                secondBody = BuildActor("SlimeRear",enemySprite,505,62,348,null);
                firstBody.transform.SetSiblingIndex(enemyActor.transform.GetSiblingIndex()+1);
                secondBody.transform.SetSiblingIndex(enemyActor.transform.GetSiblingIndex()+1);
                creature = LivingLayer.Add(firstBody.transform,sim.Enemy.Id,true);
                rear = LivingLayer.Add(secondBody.transform,sim.Enemy.Id,true);
                secondBody.color = new Color(.80f,.94f,1f);
            }
            firstBody.gameObject.SetActive(sim.FrontHp > 0);
            enemyActor = sim.FrontHp > 0 ? firstBody : secondBody;
            rule = sim.FrontHp > 0 ? "分裂   /   前排 " + sim.FrontHp + " 生命    ·    后排 " + sim.RearHp + " 生命" :
                "前排已退场   /   后排 " + sim.RearHp + " 生命";
            zone = sim.FrontHp > 0 ? "优先攻击前排，剩余伤害转给后排" : "只剩一只，弹跳间隔延长";
        }
        creature.Read(sim);
        if (rear != null) rear.Read(sim);
        bool opening = sim.OpeningUntil > sim.Tick;
        traitLine.color = opening ? new Color32(141,250,195,255) : FieldGold;
        traitLine.text = opening ? "破绽    /    " + (sim.OpeningUntil - sim.Tick) + " 格内完成的下一次攻击 +6 伤害" : rule;
        regionLine.text = zone;
        SyncThreat(sim,incoming);
    }
}
