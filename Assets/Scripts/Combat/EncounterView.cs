using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CardCombat;

public partial class CombatView
{
    private readonly Image[] fieldTags = new Image[SlotCount];
    private readonly TextMeshProUGUI[] fieldNames = new TextMeshProUGUI[SlotCount];
    private Image rulePanel, firstBody, secondBody;
    private TextMeshProUGUI traitLine;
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
    private TextMeshProUGUI response;
    private ShiftIcon armorMark;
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
        species=sim.Enemy.Id;
        watch.gameObject.SetActive(!sim.Divided && !sim.IsOver);
        if(watch.isActiveAndEnabled)watch.Read(sim,move);
        rulePanel.gameObject.SetActive(false);
        if(sim.IsOver){reaction.alpha=0;return;}
        if(!sim.Phase2)phaseSeen=false;
        if(!phaseSeen && sim.Phase2)
        {
            phaseSeen=true;
            if(sim.FinalWatch)
            {
                BattleAudio.Instance?.Signal(WatchCue.Toll,.85f);
                Announce("终钟\n"+(Spillway.Run?.outcome==1?"「别让雨停。」":Spillway.Run?.outcome==2?"「这一次，念名字。」":"「该你来值夜了。」"),new Color32(255,195,112,255),2.1f);
            }
            else if(sim.Divided)Announce("分裂  ·  前后排",Mint,1.3f);
            else Announce("狂暴  ·  后续招式加速",FieldGold,1.25f);
        }
        reaction.alpha=Mathf.Clamp01((until-Time.time)*4f);
        if(move==null)return;
        bool armor=move.Armor;
        bool special=move.Threat==Threat.Bell || move.Threat==Threat.Gate;
        string cue=null;
        if(armor)
        {
            int need=move.Threat==Threat.Gate && sim.Config.FacilityFloor==8 ? 1:2;
            cue=move.Threat==Threat.Gate && sim.Enemy.Id=="bloom" && move.Strikes==0
                ? "霸体    攻击两次，晴窗算两次" : special ? "霸体    再打完 "+(need-move.Strikes)+" 张攻击牌破甲" : "霸体    可格挡，无法打断";
        }
        else if(sim.OpeningUntil>sim.Tick)cue="破绽    下次攻击 +6";
        else if(move.Threat==Threat.Echo)cue="复现    "+sim.ImprintName;
        else if(special)cue="已破甲    可打断";
        else if(sim.Divided && sim.FrontHp>0)cue="前排 "+sim.FrontHp+"     后排 "+sim.RearHp;
        if(cue==null)return;
        rulePanel.gameObject.SetActive(true);
        armorMark.gameObject.SetActive(armor);
        traitLine.text=cue;
        traitLine.color=armor?FieldGold:Mint;
        traitLine.rectTransform.anchoredPosition=new Vector2(armor?16:0,0);
        string info=armor?(special?"提前收招破甲，伤害减 8。破甲后可打断。":"格挡盖住命中格，卸力和截击无效。"):
            move.Threat==Threat.Echo?"完全格挡或打断，可制造破绽。":CombatSim.Trait(sim.Enemy.Id);
        IconTip.Attach(rulePanel.gameObject,move.Name,info);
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
        UiSkin.SetRect(rulePanel.gameObject, c, c, new Vector2(0,396), new Vector2(426,58));
        UiSkin.Frame(rulePanel, FieldInk, new Color(.75f,.63f,.41f,.84f), 1, 10);
        traitLine = MakeText("Trait",rulePanel.transform,"",21,FieldGold,TextAlignmentOptions.Center,
            Vector2.zero,new Vector2(364,40));
        armorMark=ShiftIcon.Add(rulePanel.transform,ShiftIcon.Shape.Lock,-174,0,31,FieldGold);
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
        }
        creature.Read(sim);
        if (rear != null) rear.Read(sim);
        SyncThreat(sim,incoming);
    }
}
