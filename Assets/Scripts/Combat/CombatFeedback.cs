using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using CardCombat;
using Cue = CombatMotion.Cue;

public partial class CombatView
{
    static Vector2 DialPosition(CardDef card)
    {
        string id = CardLibrary.BaseId(card.Id);
        bool foe = id == CardLibrary.Freeze || id == CardLibrary.Steal || id == CardLibrary.Afterimage;
        return new Vector2(foe ? 325 : -335,145);
    }

    // Only the accepted card leaves the hand. It retains its illustration, cost and title
    // until landing, then returns to the inactive end of the card pool.
    public void Launch(int index, CardDef def, CombatSim sim)
    {
        if (index < 0 || index >= cards.Count || root == null) return;
        CardSlot card = cards[index];
        RectTransform rt = card.rt;
        Vector2 start = root.InverseTransformPoint(rt.position);
        float scale = rt.localScale.x * handRow.localScale.x;
        Color tint = card.kindTag.color;
        if (hovered == index) hovered = -1;
        else if (hovered > index) hovered--;
        cards.RemoveAt(index);
        handSignature = null;
        card.capture(-1);
        card.terms.OnPointerExit(null);
        card.group.blocksRaycasts = false;
        card.button.interactable = false;
        rt.GetComponent<CombatCardHover>().enabled = false;
        rt.DOKill();
        rt.name = "PlayedCard";

        Act act = def.Instant ? null : sim.RewindTarget();
        bool clock = act == null;
        bool rich = LivingLayer.Enabled;
        float duration = rich ? (clock ? .28f : .235f) : .15f;
        var ribbon = rich ? CombatMotion.Draw(root,Cue.Flight,start,start,tint,duration) : null;
        rt.SetParent(root,false);
        rt.anchoredPosition = start;
        rt.localScale = Vector3.one * scale;
        Vector2 target = DialPosition(def);
        float halfWidth = 0f;
        DOVirtual.Float(0f,1f,duration,t => {
            // The belt may have advanced since the click, or a rewind may have cancelled it.
            if (!clock)
            {
                float first = Mathf.Max(0,act.Start-sim.Tick-1);
                float last = Mathf.Min(SlotCount,act.End-sim.Tick);
                float lane = BandMesh.Lane(false);
                halfWidth = act.Cancelled || last<=first ? 0f :
                    (bandMesh.XAt(last,lane)-bandMesh.XAt(first,lane))*.5f;
                target = new Vector2(bandMesh.XAt((first+last)*.5f,lane),BandY+BandMesh.LaneOffset(false,SlotH));
            }
            float shrink = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.16f,1f,t));
            float arc = Mathf.Sin(Mathf.PI*t);
            rt.anchoredPosition = rich ? CombatMotion.FlightPoint(start,target,t) : Vector2.Lerp(start,target,t);
            rt.localScale = Vector3.one * scale * (1f - .92f*shrink + (rich ? .095f*arc : 0f));
            rt.localRotation = Quaternion.Euler(0,0,rich ? Mathf.Clamp((start.x-target.x)*.02f,-13,13)*arc : 0);
            card.group.alpha = Mathf.Clamp01((1-t)*4f);
            if (ribbon != null) ribbon.Follow(target,t);
        }).SetEase(Ease.Linear).SetTarget(this).OnComplete(() => {
            if (ribbon != null) Destroy(ribbon.gameObject);
            if (halfWidth > 0)
                CombatMotion.Draw(root,Cue.Rail,target,new Vector2(halfWidth,0),tint,.24f);
            rt.gameObject.SetActive(false);
            rt.SetParent(handRow,false);
            rt.name = "Card";
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;
            card.group.blocksRaycasts = true;
            rt.GetComponent<CombatCardHover>().enabled = true;
            cards.Add(card);
        });
    }

    UnityEngine.UI.Image focusBack,focusLine;
    TMPro.TextMeshProUGUI focusName;

    string focusCue,shieldTip;
    bool perfectCue;

    // Reuse the same forecast as the hand. A queued haul gets the charge first.
    int BestHaul(CombatSim sim)
    {
        int best=-1,score=-1;
        for(int i=0;i<sim.Hand.Count;i++)
        {
            if(!sim.Hand[i].ConsumeGauge)continue;
            if(best<0 || sim.EffectiveCost(sim.Hand[i])<sim.EffectiveCost(sim.Hand[best]) && score<0)best=i;
            if(!sim.CanPlay(i,out _))continue;
            var hit=ReadCard(sim,i).Card;
            if(hit==null || !hit.Resolved || hit.TotalImpact<=score)continue;
            score=hit.TotalImpact;
            best=i;
        }
        return best;
    }

    string FocusCue(CombatSim sim)
    {
        perfectCue=false;
        var queued=projected?.Acts.Find(a=>a.Owner==ActOwner.Player && a.ConsumeGauge);
        if(queued!=null)
        {
            perfectCue=queued.PerfectHit;
            return !queued.Resolved?"清运已排队":(perfectCue?"反击":"清运")+"已排队 · "+queued.TotalImpact+" 伤害";
        }
        int i=BestHaul(sim);
        if(i<0)return sim.HaulNeedsSpace?"手牌已满 · 腾位找清运":"过载 · 清运不在手中";
        if(!sim.CanPlay(i,out _))return sim.EffectiveCost(sim.Hand[i])>sim.Energy?
            "清运 · 缺 "+(sim.EffectiveCost(sim.Hand[i])-sim.Energy)+" 灵能":"清运 · 时间轴已满";
        var hit=ReadCard(sim,i).Card;
        if(hit==null || !hit.Resolved)return "清运来不及命中";
        perfectCue=hit.PerfectHit;
        if(!perfectCue && sim.CounterLeft>0 && hit.End>sim.Tick+sim.CounterLeft)
            return "反击晚 "+(hit.End-sim.Tick-sim.CounterLeft)+" 格 · "+hit.TotalImpact+" 伤害";
        return (i<5?"按 "+(i+1):"点击清运")+(perfectCue?" 反击":hit.OverloadHit?" 过载":" 清运")+" · "+hit.TotalImpact+" 伤害";
    }

    public string ShieldTip(CombatSim sim)
    {
        ReadQueue(sim);
        if(shieldTip!=null)return shieldTip;
        int left=sim.StyleLimit-sim.StyleUses;
        string rules="消耗 6 废料，下一招最多抵挡 "+sim.ShieldPower+"，不产废料。\n"+
            (left>0?"实际挡伤后最多回复 "+(sim.Linked?7:5)+" 生命，本战还可回复 "+left+" 次。":"本战回血次数已用完，仍可挡伤。");
        if(!sim.CanForge)return shieldTip=rules;
        int i=BestHaul(sim);
        var before=sim.PreviewShield(false,i);
        var after=sim.PreviewShield(true,i);
        string compare="本招受伤  "+before.Hurt+" → "+after.Hurt+"     铸盾回血  +"+after.Heal;
        if(after.Absorbed==0)compare+="\n按当前队列，铸盾挡不到伤害。";
        if(before.HaulDamage.HasValue)
        {
            string value=after.HaulDamage.HasValue?after.HaulDamage.Value.ToString():
                after.Unaffordable?"灵能不足":"未命中";
            compare+="\n"+(before.Queued?"已排清运":"若现在打清运")+"伤害  "+before.HaulDamage+" → "+value;
        }
        return shieldTip=compare+"\n"+rules;
    }

    public void FocusMeter(float fraction,CombatSim sim)
    {
        if(fraction<=0){
            if(focusBack && focusBack.gameObject.activeSelf)focusBack.gameObject.SetActive(false);
            return;
        }
        var c=new Vector2(.5f,.5f);
        if(!focusBack)
        {
            focusBack=UiSkin.CreatePanel(root,"SlowFocus",new Color32(8,27,32,237));
            UiSkin.SetRect(focusBack.gameObject,c,c,new Vector2(0,112),new Vector2(284,63));
            UiSkin.Frame(focusBack,new Color32(8,27,32,237),LinkGold,1,11);
            focusBack.gameObject.AddComponent<CanvasGroup>().blocksRaycasts=false;
            focusName=MakeText("FocusName",focusBack.transform,"",25,LinkGold,TMPro.TextAlignmentOptions.Center,
                new Vector2(0,5),new Vector2(268,38));
            focusLine=UiSkin.CreatePanel(focusBack.transform,"FocusTime",LinkGold);
            focusName.enableWordWrapping=false;
            focusName.enableAutoSizing=true;
            focusName.fontSizeMin=18;
            focusName.fontSizeMax=25;
            UiSkin.SetRect(focusLine.gameObject,c,c,new Vector2(0,-18),new Vector2(244,4));
        }
        if(!focusBack.gameObject.activeSelf)focusBack.gameObject.SetActive(true);
        ReadQueue(sim);
        if(focusCue==null)focusCue=FocusCue(sim);
        focusName.text=focusCue;
        focusName.color=focusLine.color=perfectCue?LinkGold:Mint;
        focusLine.rectTransform.sizeDelta=new Vector2(244*fraction,4);
    }

    void OverloadImpact(Vector2 point,bool perfect)
    {
        BattleAudio.Instance?.Signal(WatchCue.Press,perfect?1f:.79f);
        if(!LivingLayer.Enabled)return;
        CombatMotion.Draw(root,Cue.Fracture,point,Vector2.zero,perfect?new Color32(255,132,52,255):LinkGold,
            .66f,perfect?1.18f:.9f);
    }

    int chainIndex;

    // Fold one simulation tick into a single readable contact per side.
    // Public events and resource accounting stay synchronous in BattleSystem.
    public void PresentTick(List<CombatEvent> events)
    {
        int damage = 0, lost = 0, absorbed = 0, healed = 0, reflected=0;
        string incoming = null, field = null, cause = null;
        bool blast=false,perfect=false,charged=false,forged=false;
        bool intercepted = false, parry = false, guard = false, armor = false;
        CardDef attack = null;
        foreach (var e in events)
        {
            switch (e.Kind)
            {
                case CombatEventKind.Resolved when e.Owner == ActOwner.Player:
                    CardKind kind = (CardKind)e.Amount;
                    if (kind == CardKind.Attack) attack = CardLibrary.Get(e.Label);
                    if (kind == CardKind.Guard || kind == CardKind.Stagger) guard = true;
                    if (kind == CardKind.Draw) ShowDrawPulse();
                    break;
                case CombatEventKind.Discharge: blast=true; perfect=e.Label=="反击过载"; break;
                case CombatEventKind.Charged: charged=true; break;
                case CombatEventKind.Forged: forged=true; break;
                case CombatEventKind.EnemyHurt:
                    damage += e.Amount;
                    if(e.Label=="追击")reflected=e.Amount;
                    break;
                case CombatEventKind.PlayerHurt:
                    lost += e.Amount;
                    if (e.Owner == ActOwner.Enemy && e.Amount > 0) incoming = e.Label;
                    else cause = e.Label;
                    break;
                case CombatEventKind.Blocked:
                    absorbed += e.Amount;
                    if (e.Label != "防毒面具") incoming = e.Label;
                    break;
                case CombatEventKind.Counterplay:
                    Announce(e.Label,Mint,1.52f);
                    BattleAudio.Instance?.Signal(WatchCue.Surge,.56f);
                    break;
                case CombatEventKind.Healed: healed += e.Amount; break;
                case CombatEventKind.Interrupted: parry = true; intercepted = e.Amount == 1; break;
                case CombatEventKind.Armored: armor = true; break;
                case CombatEventKind.Field when e.Owner == ActOwner.Player: field = e.Label; break;
            }
        }
        bool strike = attack != null && damage > 0;
        bool multi = strike && attack.HitsPerTick > 0;
        bool heavy = !multi && damage >= 15;
        float hold = multi ? .245f : heavy ? .39f : .32f;
        float delay = strike ? hold*.34f : incoming != null || parry ? .092f : 0f;
        float weight = multi ? .78f : heavy ? 1.35f : 1f;
        if (!multi) chainIndex = 0;
        float side = multi && (++chainIndex%2==0) ? -1 : 1;
        Color blade = heavy ? new Color32(255,176,77,255) : new Color32(98,255,225,255);
        Color wound = new Color32(255,104,75,255);
        Color metal = new Color32(255,201,87,255);
        Color shield = new Color32(89,224,241,255);
        Vector2 Center(Image img) => root.InverseTransformPoint(img.transform.position);
        if(charged && !blast)
        {
            BattleAudio.Instance?.Signal(WatchCue.Ratchet,.86f);
            if(LivingLayer.Enabled)CombatMotion.Draw(root,Cue.Coil,Center(playerActor)+new Vector2(56,-28),Vector2.zero,metal,.68f);
        }
        if(forged)
        {
            BattleAudio.Instance?.Signal(WatchCue.Cast,.84f);
            if(LivingLayer.Enabled)CombatMotion.Draw(root,Cue.Guard,Center(playerActor)+Vector2.right*136,Vector2.zero,shield,.48f,1.35f);
        }
        if (strike)
        {
            if(blast && LivingLayer.Enabled)
            {
                delay=.235f;
                hold=.56f;
                CombatMotion.Draw(root,Cue.Slug,Center(playerActor)+new Vector2(99,-75),Center(enemyActor),metal,delay*1.35f);
            }
            PlayPlayerVariant("attack",hold);
            DOVirtual.DelayedCall(delay*.45f,() => {
                if (playerActor == null || enemyActor == null) return;
                bool knife = playerActor.GetComponent<ActorAnimator>()?.VariantKey == "jiepou";
                var start = knife ? new Vector2(ActorPlayerX+194,ActorPlayerY-46)
                    : new Vector2(ActorPlayerX+320,ActorPlayerY-214);
                var finish = Center(enemyActor) + new Vector2(incoming!=null ? -145 : -60,5);
                if(!blast)CombatMotion.Draw(root,Cue.Cut,start,finish,blade,delay*2.35f,weight,knife ? side : -side);
            },false).SetTarget(this);
        }
        else if (guard || parry) PlayPlayerVariant("guard",.40f);
        if (incoming != null)
        {
            PlayEnemyAttack(incoming);
            if(!string.IsNullOrEmpty(species))
            {
                var actor=incoming=="后排弹跳" && secondBody!=null?secondBody:enemyActor;
                CombatMotion.Assault(root,species,Center(actor)+new Vector2(-81,18),
                    Center(playerActor)+new Vector2(94,-13),incoming=="终钟");
            }
        }

        if (damage+lost+absorbed+healed == 0 && !parry && !armor && field == null) return;
        void Contact()
        {
            if (playerActor == null || enemyActor == null) return;
            Vector2 player = Center(playerActor), enemy = Center(enemyActor);
            var me = playerActor.GetComponent<ActorAnimator>();
            var foe = enemyActor.GetComponent<ActorAnimator>();
            var audio = BattleAudio.Instance;
            float stop = !LivingLayer.Enabled ? 0 : blast ? .105f : heavy ? .058f : multi ? .018f : .032f;
            if (strike) me?.HoldPose(stop);
            if (damage > 0)
            {
                if(blast)OverloadImpact(enemy,perfect);
                else if(reflected>0 && LivingLayer.Enabled)
                    CombatMotion.Draw(root,Cue.Fracture,enemy,Vector2.zero,LinkGold,.42f,.66f);
                foe?.Contact(blast && LivingLayer.Enabled?(perfect?56:43):25f*weight,stop,heavy);
                CombatMotion.Draw(root,Cue.Hit,enemy+new Vector2(-60,5),Vector2.zero,
                    strike ? blade : metal,.31f,weight);
                audio?.Strike(attack,damage,reflected>0,blast);
            }
            if (parry)
            {
                foe?.Contact(36f,.044f,false);
                CombatMotion.Draw(root,Cue.Parry,enemy+Vector2.left*104,Vector2.zero,metal,.38f,1.25f);
                audio?.Signal(WatchCue.Parry,.75f);
            }
            if (absorbed > 0)
            {
                CombatMotion.Draw(root,Cue.Guard,player+Vector2.right*136,Vector2.zero,shield,.34f);
                audio?.Shield(lost==0);
            }
            if (lost > 0)
            {
                if (incoming != null)
                {
                    me?.Contact(lost>=15 ? -32 : -18,.033f,lost>=15);
                    CombatMotion.Draw(root,Cue.Hit,player+Vector2.right*52,Vector2.zero,wound,.32f,
                        lost>=15 ? 1.22f : .92f,-1);
                }
                else me?.FlashOnly(.28f,.14f);
                audio?.Hurt(lost,incoming==null);
            }
            if (healed > 0)
            {
                CombatMotion.Draw(root,Cue.Mend,player,Vector2.zero,new Color32(107,255,175,255),.54f);
                audio?.Play("card_heal");
            }

            string extra = absorbed>0 ? "挡下 "+absorbed : armor ? "霸体 · 未打断" : null;
            if (healed > 0 && (lost>0 || absorbed>0 || field!=null))
                extra = (extra==null ? "" : extra+"  ")+"回复 +"+healed;
            if (lost>0)
                ShowFloat(PlayerWorld,(incoming==null && cause!=null ? cause+" " : "")+"-"+lost,
                    new Color32(255,139,112,255),lost>=15 ? 51 : 43,extra,shield,true);
            else if (absorbed>0)
                ShowFloat(PlayerWorld,"格挡 "+absorbed,shield,35,healed>0 ? "回复 +"+healed : null,Color.white,false);
            else if (field!=null) ShowFloat(PlayerWorld,field,metal,30,extra,shield,false);
            else if (healed>0) ShowFloat(PlayerWorld,"+"+healed,new Color32(158,255,191,255),37,null,Color.white,false);

            if(blast || reflected>0)ShowFloat(EnemyWorld,"-"+damage,new Color32(255,224,142,255),perfect?86:72,
                (perfect?"过载反击":blast?"过载清运":"")+(reflected>0?" 追击 +"+reflected:""),perfect?new Color32(255,148,72,255):metal,true);
            else if (parry) ShowFloat(EnemyWorld,intercepted?"截击":"卸力成功",metal,42,damage>0 ? "-"+damage : null,Color.white,true);
            else if (damage>0) ShowFloat(EnemyWorld,"-"+damage,heavy ? new Color32(255,221,146,255)
                : new Color32(255,233,214,255),heavy ? 58 : multi ? 39 : 46,null,Color.white,true,multi);
        }
        if (delay>0f) DOVirtual.DelayedCall(delay,Contact,false).SetTarget(this);
        else Contact();
    }
}
