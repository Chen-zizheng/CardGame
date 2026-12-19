using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using CardCombat;
using static SalvageLayout;

// A non-combat copy of a hand card. Same cost medallion, illustration crop and rules text.
public sealed class FiledCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    CombatView.CardSlot slot;
    Color tint;
    bool pinned,over;
    public Action<bool> focus;
    public Button Button => slot.button;
    public RectTransform Face => slot.rt;
    public static FiledCard Add(Transform parent,CardDef card,float size,int copies=1)
    {
        var slot=CombatView.PrintCard(parent,card);
        var item=slot.rt.gameObject.AddComponent<FiledCard>();
        item.slot=slot;
        item.tint=CardPalette.Of(card.Kind);
        slot.rt.localScale=Vector3.one*size;
        if(copies>1)
        {
            var badge=Plate(slot.rt,"Copies",-55,-8,44,23,Deep);
            UiSkin.Frame(badge,Deep,Gold,1,6);
            Label(badge.transform,"Count","×"+copies,0,0,42,22,17,Gold);
        }
        item.Refresh();
        return item;
    }

    public void Pin(bool value) { pinned=value; Refresh(); }
    void Refresh()
    {
        slot.trim.Card(tint,over||pinned,true);
        slot.stock.Card(tint,over||pinned,true);
    }
    public void OnPointerEnter(PointerEventData e)
    {
        if(PauseMenu.IsOpen || !Button.IsInteractable())return;
        over=true;
        Refresh();
        focus?.Invoke(true);
        if(BattleAudio.Instance) BattleAudio.Instance.KeySound(false);
    }
    public void OnPointerExit(PointerEventData e)
    {
        over=false;
        Refresh();
        focus?.Invoke(false);
    }
}

internal static class DeckNotes
{
    public static CardDef Resolve(CardData card)
    {
        if(card==null)return null;
        return CardLibrary.Get(string.IsNullOrEmpty(card.id)?CardLibrary.MapChinese(card.cardName):card.id);
    }

    public static int Count(GameManager gm,Predicate<CardDef> match)
    {
        int n=0;
        foreach(var c in gm.playerDeck)
        {
            var d=Resolve(c);
            if(d!=null && match(d))n++;
        }
        return n;
    }

    public static bool LongAttack(CardDef d) => d.Kind==CardKind.Attack && d.Duration>1 && d.HitsPerTick==0;
    public static bool Mark(CardDef d) => CardLibrary.BaseId(d.Id)==CardLibrary.Trace || d.HitsPerTick>0;

    // Counts describe the deck before taking a reward. Temporary combat buffs are excluded.
    public static string Link(GameManager gm,CardDef d)
    {
        var method=StyleDef.Get(gm.style);
        if(method!=null && method.Matches(d))
            return method.Name+" · "+method.Effect(gm.HasRelic(method.Relic));
        bool Talent(string id) => gm.talents!=null && gm.talents.Contains(id);
        bool Own(string id) => Count(gm,c=>CardLibrary.BaseId(c.Id)==id)>0;
        string key=CardLibrary.BaseId(d.Id);
        if(key==CardLibrary.Rupture)
        {
            int n=Count(gm,Mark);
            return n>0 ? "牌组中有 "+n+" 张牌能施加标记" : "还缺少能施加标记的牌";
        }
        if(Mark(d) && Own(CardLibrary.Rupture))
            return "搭配「引爆标记」，每层多 5 伤害";
        if(d.GaugeDamagePercent>0)
            return "有 "+Count(gm,c=>c.Block>0)+" 张牌能靠格挡积攒回收值";
        if(d.Kind==CardKind.Guard)
        {
            if(Talent(TalentLibrary.Brace))
                return "「铁壁」延长 1 格，实际覆盖 "+(d.Duration+1)+" 格";
            if(gm.HasRelic(RelicLibrary.Gloves))return "「橡胶手套」让每格格挡提高到 "+(d.Block+2);
            if(Own(CardLibrary.Haul))return "挡下的伤害可为「清运」积攒回收值";
            return "覆盖命中格就能挡伤，霸体也有效";
        }
        if(d.HitsPerTick>0 && Talent(TalentLibrary.Multi))
            return "「连击」使每段多造成 "+TalentLibrary.MultiBonus+" 点伤害";
        if(d.HitsPerTick>0 && gm.HasRelic(RelicLibrary.Neon))
            return "「霓虹灯牌」使每段多造成 1 点伤害";
        if(key==CardLibrary.Overclock) return "有 "+Count(gm,LongAttack)+" 张单段长攻击可缩短";
        if(key==CardLibrary.Afterimage) return "可复制多段攻击的总伤害";
        if(key==CardLibrary.Rewind) return "可撤回时间轴上最后一张未起手的牌";
        if(key==CardLibrary.Advance) return "有 "+Count(gm,c=>c.Cost>=2)+" 张牌需要至少 2 灵能";
        if(key==CardLibrary.Freeze || key==CardLibrary.Steal)
            return "可为 "+Count(gm,c=>c.Duration>=3)+" 张长牌争取出手时间";
        if(d.Kind==CardKind.Stagger)
            return Talent(TalentLibrary.Interrupt) ? "「精准卸力」让打断额外造成伤害" : "敌方霸体招式需要靠格挡应对";
        if(d.Kind==CardKind.Attack && d.Duration==1 && Talent(TalentLibrary.Light))
            return "「轻装」提供 "+TalentLibrary.LightBonus+" 点额外伤害";
        if(LongAttack(d) && Own(CardLibrary.Overclock))return "「超频」生效时缩短 1 格";
        if(LongAttack(d) && gm.HasRelic(RelicLibrary.Stopwatch))return "「秒表」可缩短首张单段长攻击";
        if(d.Heal>0 || d.SelfDamage>0)
            return "牌组中有 "+Count(gm,c=>c.Heal>0)+" 张回复牌，"+Count(gm,c=>c.SelfDamage>0)+" 张自伤牌";
        if(d.Kind==CardKind.Draw)return "牌组中有 "+Count(gm,c=>c.Draw>0)+" 张牌能补充手牌";
        return "牌组中有 "+Count(gm,c=>c.Kind==d.Kind && c.Cost==d.Cost)+" 张同费用"+CardPalette.Label(d.Kind)+"牌";
    }
}
