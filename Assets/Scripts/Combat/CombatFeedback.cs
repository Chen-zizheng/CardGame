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

    int chainIndex;

    // Fold one simulation tick into a single readable contact per side.
    // Public events and resource accounting stay synchronous in BattleSystem.
    public void PresentTick(List<CombatEvent> events)
    {
        int damage = 0, lost = 0, absorbed = 0, healed = 0;
        string incoming = null, field = null, cause = null;
        bool parry = false, guard = false, armor = false;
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
                case CombatEventKind.EnemyHurt: damage += e.Amount; break;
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
                case CombatEventKind.Interrupted: parry = true; break;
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
        if (strike)
        {
            PlayPlayerVariant("attack",hold);
            DOVirtual.DelayedCall(delay*.45f,() => {
                if (playerActor == null || enemyActor == null) return;
                bool knife = playerActor.GetComponent<ActorAnimator>()?.VariantKey == "jiepou";
                var start = knife ? new Vector2(ActorPlayerX+194,ActorPlayerY-46)
                    : new Vector2(ActorPlayerX+320,ActorPlayerY-214);
                var finish = Center(enemyActor) + new Vector2(incoming!=null ? -145 : -60,5);
                CombatMotion.Draw(root,Cue.Cut,start,finish,blade,delay*2.35f,weight,knife ? side : -side);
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
            float stop = !LivingLayer.Enabled ? 0 : heavy ? .058f : multi ? .018f : .032f;
            if (strike) me?.HoldPose(stop);
            if (damage > 0)
            {
                foe?.Contact(25f*weight,stop,heavy);
                CombatMotion.Draw(root,Cue.Hit,enemy+new Vector2(-60,5),Vector2.zero,
                    strike ? blade : metal,.31f,weight);
                audio?.Play(damage>=10 ? "hit_heavy" : "hit");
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
                audio?.Play("enemy_defend",.61f);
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
                audio?.Play("hit_player");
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

            if (parry) ShowFloat(EnemyWorld,"卸力成功",metal,42,damage>0 ? "-"+damage : null,Color.white,true);
            else if (damage>0) ShowFloat(EnemyWorld,"-"+damage,heavy ? new Color32(255,221,146,255)
                : new Color32(255,233,214,255),heavy ? 58 : multi ? 39 : 46,null,Color.white,true,multi);
        }
        if (delay>0f) DOVirtual.DelayedCall(delay,Contact,false).SetTarget(this);
        else Contact();
    }
}
