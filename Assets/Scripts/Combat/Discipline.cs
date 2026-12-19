using System;

namespace CardCombat
{
    // Stable values for v2 saves. Missing field means no discipline equipped.
    public enum Discipline { None=0, Riposte=1, Salvage=2, Hammer=3, Chain=4, Hunt=5, Chime=6 }

    public sealed class StyleDef
    {
        public readonly Discipline Id;
        public readonly string Name, Card, Relic, Rule, Linked;
        public readonly bool Doctor;
        public StyleDef(Discipline id,string name,string card,string relic,string rule,string linked)
        {
            Id=id; Name=name; Card=card; Relic=relic; Rule=rule; Linked=linked;
            Doctor=(int)id>3;
        }
        public string Effect(bool linked)=>linked?Linked:Rule;
        public bool Matches(CardDef card)
        {
            if(card==null)return false;
            switch(Id)
            {
                case Discipline.Riposte: return card.Block>0;
                case Discipline.Salvage: return card.GaugeDamagePercent>0;
                case Discipline.Hammer: return card.Kind==CardKind.Attack && card.HitsPerTick==0 && card.Duration>=3;
                case Discipline.Chain: return card.HitsPerTick>0;
                case Discipline.Hunt: return CardLibrary.BaseId(card.Id)==CardLibrary.Rupture;
                case Discipline.Chime: return card.Instant;
                default: return false;
            }
        }
        public static readonly StyleDef[] All={
            new StyleDef(Discipline.Riposte,"盾反",CardLibrary.Repulse,RelicLibrary.Gloves,
                "格挡至少一半伤害，下次攻击 +4","格挡至少一半伤害，下次攻击 +6"),
            new StyleDef(Discipline.Salvage,"回收",CardLibrary.Sweep,RelicLibrary.Bucket,
                "回收值达 8 时，回收攻击回复 3 生命","回收值达 8 时，回收攻击回复 5 生命"),
            new StyleDef(Discipline.Hammer,"重锤",CardLibrary.Ram,RelicLibrary.Stopwatch,
                "原长至少 3 格的单段攻击伤害 +4","原长至少 3 格的单段攻击伤害 +6"),
            new StyleDef(Discipline.Chain,"连刺",CardLibrary.Flay,RelicLibrary.Neon,
                "多段攻击收招后抽 1 张牌","多段攻击收招后抽 2 张牌"),
            new StyleDef(Discipline.Hunt,"追猎",CardLibrary.Rupture,RelicLibrary.Mask,
                "引爆至少 2 层标记后，留下 1 层","引爆至少 2 层标记后，留下 2 层"),
            new StyleDef(Discipline.Chime,"残响",CardLibrary.Afterimage,RelicLibrary.Invoice,
                "使用即时牌后，下次攻击 +3","使用即时牌后，下次攻击 +5")
        };
        public static StyleDef Get(Discipline id)
        {
            int index=(int)id-1;
            return index>=0 && index<All.Length ? All[index] : null;
        }
        public static Discipline Validate(Discipline id,bool doctor)
            => Get(id)?.Doctor==doctor?id:Discipline.None;
    }

    public sealed partial class CombatSim
    {
        public const int StyleLimit=2;
        public int StyleUses {get; private set;}
        public bool Primed {get; private set;}
        public StyleDef Style=>StyleDef.Get(_cfg.Style);
        public bool Linked=>Style!=null && RelicLibrary.Has(_cfg.Relics,RelicLibrary.Get(Style.Relic).Flag);
        private void Prime(Discipline id)
        {
            if(_cfg.Style==id && StyleUses<StyleLimit)Primed=true;
        }
        private void Proc(Act act,string note)
        {
            StyleUses++;
            Primed=false;
            act.StyleNote=Style.Name+" "+note;
            Push(CombatEventKind.Style,ActOwner.Player,Tick,StyleUses,act.StyleNote);
        }

        // Match printed duration, not a length changed by overclock or a rift.
        private bool Eligible(Act a) => _cfg.Style==Discipline.Hammer
            ? Style.Matches(CardLibrary.Get(a.CardId)) : Primed;

        public int ExtraStrike(Act a)
        {
            if(Style==null || a.Kind!=CardKind.Attack || !Eligible(a))return 0;
            int remaining=StyleLimit-StyleUses;
            foreach(var other in _acts)
            {
                if(other.Id>=a.Id || other.Cancelled || other.Resolved || other.Owner!=ActOwner.Player ||
                    other.Kind!=CardKind.Attack || !Eligible(other))continue;
                if(Primed)return 0;
                remaining--;
            }
            if(remaining<=0)return 0;
            return (_cfg.Style==Discipline.Chime?3:4)+(Linked?2:0);
        }

        private int ResolveStyle(Act a)
        {
            if(Style==null || StyleUses>=StyleLimit)return 0;
            int damage=ExtraStrike(a);
            if(damage>0)Proc(a,"伤害 +"+damage);
            if(_cfg.Style==Discipline.Salvage && a.GaugeDamagePercent>0 && Gauge>=8 && PlayerHp<PlayerMaxHp)
            {
                int heal=Math.Min(PlayerMaxHp-PlayerHp,Linked?5:3);
                PlayerHp+=heal;
                Push(CombatEventKind.Healed,ActOwner.Player,Tick,heal,Style.Name);
                Proc(a,"生命 +"+heal);
            }
            return damage;
        }

        private void DrawForChain(Act a)
        {
            if(_cfg.Style!=Discipline.Chain || StyleUses>=StyleLimit || a.HitsPerTick<=0)return;
            int before=_hand.Count;
            int n=Linked?2:1;
            for(int i=0;i<n;i++)DrawOne();
            if(_hand.Count==before)return;
            if(TalentLibrary.Has(_cfg.Talents,TalentLibrary.FlagEcho))EchoReady=true;
            Proc(a,"抽牌 +"+(_hand.Count-before));
        }
    }
}
