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

    public void PreviewReward(CardDef card,bool chain)
    {
        CombatView.PrintFiledStats(slot,card,chain,true);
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

    public static string StyleEffect(GameManager gm, StyleDef method, bool linked)
    {
        int limit = method.Capacity(gm.playerDeck.ConvertAll(Resolve),linked);
        return method.Effect(linked, limit);
    }

    public static int Slots(GameManager gm,CardDef card) =>
        gm && gm.style==Discipline.Salvage && CardLibrary.BaseId(card.Id)==CardLibrary.Scrap ? 1:card.Duration;

    public static string Describe(GameManager gm,CardDef card,bool acquiring=false)
    {
        if(card.HitsPerTick>0 && gm.style==Discipline.Chain)
        {
            var deck=gm.playerDeck.ConvertAll(Resolve);
            if(acquiring)deck.Add(card);
            int limit=StyleDef.Get(gm.style).Capacity(deck);
            int relics=RelicLibrary.MaskOf(gm.relics);
            int low=StyleDef.ChainDamage(card,limit,false,relics);
            int high=StyleDef.ChainDamage(card,limit,true,relics);
            return low+"×"+card.Duration+" 伤害，耗 2 层标记可打 "+high+"×"+card.Duration+"。";
        }
        string rules=CardLibrary.Describe(card);
        if(card.HitsPerTick>0 && gm.HasRelic(RelicLibrary.Spool))
            rules=rules.Replace("末段标记 +1","末段标记 +2");
        if(Slots(gm,card)==card.Duration)return rules;
        return rules.Replace("占 "+card.Duration+" 格。","占 1 格。");
    }

    public static bool LongAttack(CardDef d) => d.Kind==CardKind.Attack && d.Duration>1 && d.HitsPerTick==0;
    public static bool Mark(CardDef d) => CardLibrary.BaseId(d.Id)==CardLibrary.Trace || d.HitsPerTick>0;

    // Counts describe the deck before taking a reward. Temporary combat buffs are excluded.
    public static string Link(GameManager gm,CardDef d)
    {
        var method=StyleDef.Get(gm.style);
        string id=CardLibrary.BaseId(d.Id);
        string role=method?.Role(d);
        if(role!=null)
        {
            string plan=method.Sequence;
            if(gm.style==Discipline.Salvage && (d.ConsumeGauge || d.Kind==CardKind.Stagger))
                plan="攒 8 废料 → 卸力 → 4 格内清运";
            if(gm.style==Discipline.Salvage && id==CardLibrary.Scrap)plan="废料铲只占 1 格，保留废料";
            if(gm.style==Discipline.Hammer && id==CardLibrary.Overclock)plan="快斩接重击，触发追击";
            if(gm.style==Discipline.Hammer && method.Matches(d))plan="一格攻击 → 原长至少三格的单击";
            if(gm.style==Discipline.Hunt && d.HitsPerTick>0)plan="叠到两层 → 引爆标记";
            if(gm.style==Discipline.Chime && id==CardLibrary.Afterimage)plan="攻击 → 残影 → 两格以上攻击";
            if(gm.style==Discipline.Riposte && d.Kind==CardKind.Attack && d.Block>0)plan="蓄力挡半伤，落锤反击";
            return method.Name+" · "+role+(method.Matches(d)?" · 可提升流派":"")+"\n"+plan;
        }
        if(id==CardLibrary.Rupture && gm.HasRelic(RelicLibrary.Lens))return "猎镜 · 引爆 3 层抽 1 张";
        if(id==CardLibrary.Haul && gm.HasRelic(RelicLibrary.Tank))return "回流罐 · 消耗至少 8 点，返 3 点并加速下次长攻击";
        if(id==CardLibrary.Afterimage && gm.HasRelic(RelicLibrary.Bell))return "回声铃 · 敌招前 2 格内伤害 +5";
        if(d.HitsPerTick>0 && gm.HasRelic(RelicLibrary.Spool))return "缝合线 · 多叠 1 层标记";
        if(d.Kind==CardKind.Guard && gm.HasRelic(RelicLibrary.Piston))return "反冲活塞 · 全挡后 3 格内反击 +4";
        if(d.Kind==CardKind.Stagger && gm.HasRelic(RelicLibrary.Glass))return "逆流沙漏 · 打断抽 1 张";
        if(LongAttack(d) && d.Duration>=3 && gm.HasRelic(RelicLibrary.Anvil))return "落锤 · 原本至少 3 格的单段攻击伤害 +5";
        if (gm.style == Discipline.Salvage)
        {
            if (d.GaugeGainMul > 1f) return "挡中找清运";
            if (CardLibrary.BaseId(d.Id)==CardLibrary.Scrap) return "回收流只占 1 格";
            if (CardLibrary.BaseId(d.Id)==CardLibrary.Sweep) return "满 6 提前一格，护 6";
            if (d.ConsumeGauge) return "攒 8 点卸力，接清运";
        }
        if(method!=null && method.Matches(d))
            return method.Name+" · "+StyleEffect(gm,method,gm.HasRelic(method.Relic));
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
            return "有 "+Count(gm,c=>c.Block>0)+" 张牌能靠格挡积攒废料";
        if(d.Kind==CardKind.Guard)
        {
            if(gm.HasRelic(RelicLibrary.Brace))
                return "「延展盾」延长 1 格，实际覆盖 "+(d.Duration+1)+" 格";
            if(gm.HasRelic(RelicLibrary.Gloves))return "「橡胶手套」让每格格挡提高到 "+(d.Block+2);
            if(Own(CardLibrary.Haul))return "挡下的伤害可为「清运」积攒废料";
            return "覆盖命中格就能挡伤，霸体也有效";
        }
        if(d.HitsPerTick>0 && gm.HasRelic(RelicLibrary.Multi))
            return "「三棱针」使每段多造成 "+RelicLibrary.MultiBonus+" 点伤害";
        if(d.HitsPerTick>0 && gm.HasRelic(RelicLibrary.Neon))
            return "「霓虹灯牌」使每段多造成 1 点伤害";
        if(key==CardLibrary.Overclock) return "有 "+Count(gm,LongAttack)+" 张单段长攻击可缩短";
        if(key==CardLibrary.Afterimage) return "可复制多段攻击的总伤害";
        if(key==CardLibrary.Rewind) return "可撤回时间轴上最后一张未起手的牌";
        if(key==CardLibrary.Advance) return "有 "+Count(gm,c=>c.Cost>=2)+" 张牌需要至少 2 灵能";
        if(key==CardLibrary.Freeze || key==CardLibrary.Steal)
            return "可为 "+Count(gm,c=>c.Duration>=3)+" 张长牌争取出手时间";
        if(d.Kind==CardKind.Stagger)
            return gm.HasRelic(RelicLibrary.Interrupt) ? "「卸力刃」让打断额外造成伤害" : "敌方霸体招式需要靠格挡应对";
        if(d.Kind==CardKind.Attack && d.Duration==1 && gm.HasRelic(RelicLibrary.Light))
            return "「轻羽」提供 "+RelicLibrary.LightBonus+" 点额外伤害";
        if(LongAttack(d) && Own(CardLibrary.Overclock))return "「超频」生效时缩短 1 格";
        if(LongAttack(d) && gm.HasRelic(RelicLibrary.Stopwatch))return "「秒表」可缩短首张单段长攻击";
        if(d.Heal>0 || d.SelfDamage>0)
            return "牌组中有 "+Count(gm,c=>c.Heal>0)+" 张回复牌，"+Count(gm,c=>c.SelfDamage>0)+" 张自伤牌";
        if(d.Kind==CardKind.Draw)return "牌组中有 "+Count(gm,c=>c.Draw>0)+" 张牌能补充手牌";
        return "牌组中有 "+Count(gm,c=>c.Kind==d.Kind && c.Cost==d.Cost)+" 张同费用"+CardPalette.Label(d.Kind)+"牌";
    }
}
