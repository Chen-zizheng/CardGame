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
        public const int SalvageCost = 6, InterceptCost = 8, OverloadAt = 12;
        public const int OverloadHeal = 5, OverloadBonus = 6, PerfectBonus = 20, CounterTicks = 4;
        public const string SalvageGuide = "格挡攒废料，6 点可铸盾。\n满 8 点精准卸力，废料 +4，有空位时找回清运。\n12 点过载，清运命中回血 5。\n卸力后 4 格内清运命中且仍过载，伤害 +20。";
        public const int ChainMarks = 2;
        public static int ChainBonus(int limit) => limit >= 4 ? 3 : 2;
        public static int ChainDamage(CardDef card,int limit,bool ready,int relics)
        {
            int damage=ready ? card.Damage+ChainBonus(limit) : card.Damage/2;
            if(RelicLibrary.Has(relics,RelicLibrary.FlagNeon))damage++;
            if(RelicLibrary.Has(relics,RelicLibrary.FlagMulti))damage+=RelicLibrary.MultiBonus;
            return damage;
        }
        public static string ChainEffect(bool linked,int limit) =>
            "耗 2 层，每段 +"+ChainBonus(limit)+"，抽 "+(linked?2:1)+" 张";
        public string CounterPair => Id==Discipline.Riposte?"格挡接攻击":
            Id==Discipline.Salvage?"过载接清运":Id==Discipline.Hammer?"快斩接重击":
            Id==Discipline.Chain?"描记接多段":Id==Discipline.Hunt?"描记接引爆":"即时接长招";

        // A print can help a combo without counting toward mastery.
        public string Sequence => Id==Discipline.Riposte?"挡住半伤 → 接攻击":
            Id==Discipline.Salvage?"废料满 6 → 飞轮早敌招 1 格":
            Id==Discipline.Hammer?"快斩 → 重击或液压重锤":
            Id==Discipline.Chain?"弱点描记 → 剥皮或连环刺":
            Id==Discipline.Hunt?"描记叠两层 → 引爆标记":"即时牌 → 两格以上攻击";
        public string Payoff => Id==Discipline.Riposte?"反击 +6 伤害":
            Id==Discipline.Salvage?"保留废料，挡 6 伤害":
            Id==Discipline.Hammer?"重击 +4 伤害":
            Id==Discipline.Chain?"每段 +2，抽 1 张":
            Id==Discipline.Hunt?"引爆后留 1 层":"下次攻击 +5 伤害";
        public string Role(CardDef c)
        {
            string key=CardLibrary.BaseId(c.Id);
            bool attack=c.Kind==CardKind.Attack;
            switch(Id)
            {
                case Discipline.Riposte:
                    return c.Block>0?"挡半伤":attack && c.Duration<=2?"反击":null;
                case Discipline.Salvage:
                    if(c.Block>0)return "蓄回收";
                    if(c.Kind==CardKind.Stagger)return "卸力";
                    return c.ConsumeGauge?"过载收招":key==CardLibrary.Sweep?"护身":Matches(c)?"回收增伤":null;
                case Discipline.Hammer:
                    return Matches(c)?"落锤":attack && c.Duration==1?"起手":key==CardLibrary.Overclock?"加速":null;
                case Discipline.Chain: return key==CardLibrary.Trace?"起手":Matches(c)?"爆发":null;
                case Discipline.Hunt: return Matches(c)?"引爆":key==CardLibrary.Trace || c.HitsPerTick>0?"叠标记":null;
                case Discipline.Chime: return c.Instant?"起手":attack && c.Duration>=2?"收招":null;
                default:return null;
            }
        }

        public bool SupportsCounter(CardDef card)
        {
            var id=CardLibrary.BaseId(card.Id);
            switch(Id)
            {
                case Discipline.Salvage: return card.GaugeGainMul>1f || card.ConsumeGauge || id==CardLibrary.Sweep;
                case Discipline.Chain:
                case Discipline.Hunt: return id==CardLibrary.Trace || Matches(card);
                case Discipline.Hammer: return id==CardLibrary.Quick || Matches(card);
                case Discipline.Chime: return card.Kind==CardKind.Attack && card.Duration>=2;
                default: return card.Kind==CardKind.Guard;
            }
        }
        public string Effect(bool linked, int limit = 0)
        {
            if (limit>=4 && (Id==Discipline.Riposte || Id==Discipline.Chime))
                return (Id==Discipline.Riposte?"挡半伤反 "+(linked?6:3):"打出即时牌")+"，下次攻击 +"+StrikePower(linked,limit);
            if (Id == Discipline.Chain) return ChainEffect(linked,limit);
            return linked ? Linked : Rule;
        }
        public int StrikePower(bool linked,int limit)
        {
            int power=Id==Discipline.Riposte ? (limit>=4?11:6) :
                Id==Discipline.Chime ? (limit>=4?9:5) : Id==Discipline.Hammer && limit>=4 ? 8 : 4;
            return power+(linked?2:0);
        }

        public bool Matches(CardDef card)
        {
            if(card==null)return false;
            switch(Id)
            {
                case Discipline.Riposte: return card.Block>0;
                case Discipline.Salvage: return card.GaugeDamagePercent>0 || card.GaugeGainMul>1f;
                case Discipline.Hammer: return card.Kind==CardKind.Attack && card.HitsPerTick==0 && card.Duration>=3;
                case Discipline.Chain: return card.HitsPerTick>0;
                case Discipline.Hunt: return CardLibrary.BaseId(card.Id)==CardLibrary.Rupture;
                case Discipline.Chime: return card.Instant;
                default: return false;
            }
        }
        // Compare with each profession's own starting deck. Upgrades count as
        // investment even when the size of the deck stays the same.
        public int Investment(System.Collections.Generic.IEnumerable<CardDef> deck)
        {
            int points = 0;
            foreach (var id in CardLibrary.StarterDeck(Doctor))
                if (Matches(CardLibrary.Get(id))) points--;
            foreach (var card in deck)
                if (Matches(card)) points += CardLibrary.IsUpgraded(card.Id) ? 2 : 1;
            return Math.Max(0,points);
        }

        public static int Limit(int points) => points >= 6 ? 5 : points >= 3 ? 4 : points >= 1 ? 3 : 2;
        public int Capacity(System.Collections.Generic.IEnumerable<CardDef> deck, bool linked=false)
            => Math.Min(linked ? 5 : 4,Limit(Investment(deck)));
        public static int ToNext(int points) => points >= 6 ? 0 : (points < 1 ? 1 : points < 3 ? 3 : 6) - points;
        public string Mastery=>Id==Discipline.Riposte?"反击回灵能，缺攻击时补牌":
            Id==Discipline.Salvage?"过载清运返 4 点":
            Id==Discipline.Hammer?"重锤触发时再加 4 伤害":
            Id==Discipline.Chain?"每段加成升至 3，可触发余韵":
            Id==Discipline.Hunt?"引爆多留 1 层标记":"残影增强，缺攻击时补牌";
        public string Plan=>Id==Discipline.Riposte?"挡住半伤，再打反击":
            Id==Discipline.Salvage?"满 8 卸力，接清运":
            Id==Discipline.Hammer?"留足三格，用重击收招":
            Id==Discipline.Chain?"描记接多段，缺标记时基础伤害减半":
            Id==Discipline.Hunt?"叠两层标记，再引爆":"先打即时牌，再接攻击";
        public static readonly StyleDef[] All={
            new StyleDef(Discipline.Riposte,"盾反",CardLibrary.Repulse,RelicLibrary.Gloves,
                "格挡至少一半伤害，下次攻击 +6","格挡至少一半伤害，下次攻击 +8"),
            new StyleDef(Discipline.Salvage,"回收",CardLibrary.Sweep,RelicLibrary.Bucket,
                "铸盾挡伤回血 5，卸力后清运爆发","铸盾挡伤回血 7，过载截击保留伤害"),
            new StyleDef(Discipline.Hammer,"重锤",CardLibrary.Ram,RelicLibrary.Stopwatch,
                "原长至少 3 格的单段攻击伤害 +4","原长至少 3 格的单段攻击伤害 +6"),
            new StyleDef(Discipline.Chain,"连刺",CardLibrary.Flay,RelicLibrary.Neon,
                ChainEffect(false,0),ChainEffect(true,0)),
            new StyleDef(Discipline.Hunt,"追猎",CardLibrary.Rupture,RelicLibrary.Mask,
                "引爆至少 2 层标记后，留下 1 层","引爆至少 2 层标记后，留下 2 层"),
            new StyleDef(Discipline.Chime,"残响",CardLibrary.Afterimage,RelicLibrary.Invoice,
                "使用即时牌后，下次攻击 +5","使用即时牌后，下次攻击 +7")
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
        public int StyleLimit {get;private set;}=2;
        public int StyleUses {get; private set;}
        public bool Primed {get; private set;}
        public StyleDef Style=>StyleDef.Get(_cfg.Style);
        public bool Linked=>Style!=null && RelicLibrary.Has(_cfg.Relics,RelicLibrary.Get(Style.Relic).Flag);
        // A developed style brings a setup card forward, then a follow-up at mastery.
        // Leave the opening hand intact and never postpone a natural guard or stagger.
        private void ArrangeStyleDraws()
        {
            if (!_cfg.LongShift || Style == null || StyleLimit < 3) return;
            int next = _drawPile.Count - 1;
            void Prioritize(Predicate<CardDef> match)
            {
                if (_hand.Exists(match)) return;
                while (next >= 0)
                {
                    CardDef top = _drawPile[next];
                    if (match(top)) { next--; return; }
                    if (top.Kind != CardKind.Guard && top.Kind != CardKind.Stagger) break;
                    next--;
                }
                if (next < 0) return;
                int found = _drawPile.FindLastIndex(next, match);
                if (found < 0) return;
                CardDef card = _drawPile[found];
                _drawPile[found] = _drawPile[next];
                _drawPile[next--] = card;
            }

            switch (_cfg.Style)
            {
                case Discipline.Hunt:
                    Prioritize(c => CardLibrary.BaseId(c.Id) == CardLibrary.Trace);
                    if (StyleLimit >= 4) Prioritize(Style.Matches);
                    break;
                case Discipline.Salvage:
                    Prioritize(c => c.GaugeGainMul > 1f);
                    if (StyleLimit >= 4) Prioritize(c => CardLibrary.BaseId(c.Id) == CardLibrary.Haul);
                    break;
                case Discipline.Chain:
                    Prioritize(Style.Matches);
                    if (StyleLimit >= 4) Prioritize(c => CardLibrary.BaseId(c.Id) == CardLibrary.Trace);
                    break;
                case Discipline.Hammer:
                    Prioritize(Style.Matches);
                    if (StyleLimit >= 4) Prioritize(c => CardLibrary.BaseId(c.Id) == CardLibrary.Overclock);
                    break;
                default:
                    Prioritize(Style.Matches);
                    if (StyleLimit >= 4) Prioritize(c => c.Kind == CardKind.Attack && c.Block == 0);
                    break;
            }
        }

        public string NextStyleStep()
        {
            if (Style == null) return _cfg.FacilityFloor == 1 ? "战后选牌，确定流派" : "战后在牌库选择流派";
            if (Salvaging) return Overloaded ? "清运过载" : Gauge<StyleDef.SalvageCost ? "格挡蓄力" : "铸盾或继续蓄力";
            if (Chaining) return ChainReady ? "多段爆发 · 耗 2 层" : "描记 +2 或多段叠标记";
            if (StyleUses >= StyleLimit) return "本战流派次数已用完";
            if (Primed) return "已就绪 · 接攻击牌";
            switch (_cfg.Style)
            {
                case Discipline.Hunt:
                    int marks = QueuedMarks();
                    return marks >= 2 ? "收招后可引爆 " + marks + " 层" :
                        marks == 1 ? "再叠一层后引爆" : "先用描记或多段叠标记";
                case Discipline.Chime:
                    if (LastAttack == 0 && _hand.Exists(c => CardLibrary.BaseId(c.Id) == CardLibrary.Afterimage))
                        return "先攻击，再用残影";
                    return "即时牌后接攻击";
                case Discipline.Hammer: return "原长三格以上单段攻击";
                default: return Style.Plan;
            }
        }

        public bool Salvaging => _cfg.Style == Discipline.Salvage;
        public bool Overloaded => Salvaging && Gauge>=StyleDef.OverloadAt;
        public int CounterLeft => Math.Max(0, salvageCounterUntil-Tick);
        private int salvageCounterUntil;
        public int ShieldPower => Equipped(RelicLibrary.FlagStock) ? 18 : 12;
        public bool CanForge => Salvaging && !IsOver && Gauge>=StyleDef.SalvageCost &&
            Incoming() is Act move && !move.Intercepted && move.ForgedBlock==0;
        // A shield belongs to the advertised enemy action, even if it is delayed.
        // Spending now changes any pending discharge. It does not count as a played card.
        public bool ForgeShield()
        {
            if(!CanForge)return false;
            Gauge-=StyleDef.SalvageCost;
            Incoming().ForgedBlock=ShieldPower;
            Push(CombatEventKind.Forged,ActOwner.Player,Tick,ShieldPower,"铸盾");
            return true;
        }

        private static bool IsHaul(CardDef d)=>CardLibrary.BaseId(d.Id)==CardLibrary.Haul;
        private Act QueuedHaul() => _acts.Find(a=>a.Owner==ActOwner.Player &&
            !a.Cancelled && !a.Resolved && a.ConsumeGauge);
        private bool RecallActive => Overloaded;
        public bool HaulNeedsSpace => RecallActive && _hand.Count>=_cfg.HandCap &&
            !_hand.Exists(IsHaul) && QueuedHaul()==null && (_drawPile.Exists(IsHaul) || _discardPile.Exists(IsHaul));
        private void RecallHaul()
        {
            if(!RecallActive || _hand.Count>=_cfg.HandCap || _hand.Exists(IsHaul) || QueuedHaul()!=null)return;
            var pile=_drawPile;
            int k=pile.FindLastIndex(IsHaul);
            if(k<0){pile=_discardPile;k=pile.FindLastIndex(IsHaul);}
            if(k<0)return;
            var next=pile[k];
            pile.RemoveAt(k);
            _hand.Add(next);
            Push(CombatEventKind.Drawn,ActOwner.Player,Tick,_hand.Count,next.Name);
        }

        public struct ShieldForecast
        {
            public int Hurt, Heal, Absorbed;
            public int? HaulDamage;
            public bool Queued, Unaffordable;
        }

        // The defensive forecast keeps the current queue. A haul still in hand
        // is a separate what-if and must not interrupt the hit being compared.
        public ShieldForecast PreviewShield(bool forge, int handIndex)
        {
            var result=new ShieldForecast();
            var copy=new CombatSim(this);
            var target=copy.Incoming();
            if(target==null || (forge && !copy.ForgeShield()))return result;
            var queued=copy.QueuedHaul();
            result.Queued=queued!=null;
            if(queued==null && handIndex>=0 && handIndex<_hand.Count && IsHaul(_hand[handIndex]))
            {
                result.Unaffordable=copy.EffectiveCost(_hand[handIndex])>copy.Energy;
                if(copy.CanPlay(handIndex,out _))
                {
                    var hit=copy.Preview(handIndex).Card;
                    if(hit!=null && hit.Resolved)result.HaulDamage=hit.TotalImpact;
                }
            }
            while(!copy.IsOver && !target.Resolved && !target.Cancelled && copy.Tick<target.End)copy.Step();
            result.Hurt=copy.IncomingLoss();
            result.Absorbed=target.ShieldAbsorbed;
            foreach(var e in copy._events)
                if(e.Kind==CombatEventKind.Healed && e.Label=="铸盾")result.Heal+=e.Amount;
            if(queued!=null)
            {
                while(!copy.IsOver && !queued.Resolved && !queued.Cancelled && copy.Tick<queued.End)copy.Step();
                if(queued.Resolved)result.HaulDamage=queued.TotalImpact;
            }
            return result;
        }

        private void Charge(int amount,bool parry=false,bool defer=false)
        {
            int before=Gauge;
            Gauge=Math.Min(GaugeMax,Gauge+amount);
            if(Gauge>before)Push(CombatEventKind.Reclaimed,ActOwner.Player,Tick,Gauge-before,"回收");
            if(!Salvaging)return;
            if(parry)salvageCounterUntil=Tick+StyleDef.CounterTicks;
            if(Overloaded && (parry || before<StyleDef.OverloadAt))
            {
                if(!defer)RecallHaul();
                Push(CombatEventKind.Charged,ActOwner.Player,Tick,Gauge,"过载");
            }
        }

        private int Discharge(Act card)
        {
            LinkSalvage(card);
            card.OverloadHit=Overloaded && card.ConsumeGauge;
            card.PerfectHit=card.OverloadHit && salvageCounterUntil>=Tick && Tick>0;
            int extra=card.Intercepted && !card.OverloadHit ? 0 : Gauge*card.GaugeDamagePercent/100;
            if(!card.ConsumeGauge)return extra;
            if(card.OverloadHit)
            {
                if(InFacility && _cfg.LongShift && PlayerHp>0 && PlayerHp<PlayerMaxHp)
                {
                    int heal=Math.Min(PlayerMaxHp-PlayerHp,StyleDef.OverloadHeal);
                    PlayerHp+=heal;
                    Push(CombatEventKind.Healed,ActOwner.Player,Tick,heal,"过载清运");
                }
                extra+=StyleDef.OverloadBonus+(card.PerfectHit?StyleDef.PerfectBonus:0);
                Push(CombatEventKind.Discharge,ActOwner.Player,Tick,Gauge,card.PerfectHit?"反击过载":"过载清运");
            }
            salvageCounterUntil=0;
            bool tank=Gauge>=StyleDef.InterceptCost && Equipped(RelicLibrary.FlagTank);
            Gauge=tank?3:0;
            if(tank)
            {
                ReturnReady=true;
                card.RelicNote="回流 +3";
                Signal(RelicLibrary.Tank,"废料 +3 · 长攻击 -1 格");
            }
            if(card.OverloadHit && StyleLimit>=4)Gauge=Math.Min(GaugeMax,Gauge+4);
            return extra;
        }

        public bool IsFiller(CardDef card) => Salvaging && CardLibrary.BaseId(card.Id) == CardLibrary.Scrap;

        // Waiting is optional. Verify the exact gap by advancing a branch, so
        // rifts, overclock, queued guards, phase changes and energy all count.
        public int WaitForWindow(int index)
        {
            if (!Salvaging || index < 0 || index >= _hand.Count) return -1;
            var move = Incoming();
            if (move == null || move.Intercepted || move.End <= Tick + 1) return -1;
            var card = _hand[index];
            string id = CardLibrary.BaseId(card.Id);
            if (id != CardLibrary.Sweep && (id != CardLibrary.Haul || !Linked)) return -1;
            var copy = new CombatSim(this);
            var target = copy.Incoming();
            int queued = copy.PlayerEnd();
            while (!copy.IsOver && !target.Resolved && !target.Intercepted && copy.Tick < target.End)
            {
                if ((copy.Tick == Tick || copy.Tick >= queued) && copy.NextSlot() + copy.PlannedDuration(card) == target.End &&
                    copy.CanPlay(index, out _))
                {
                    var p = copy.Preview(index);
                    if (p.Card != null && (p.Card.Intercepted || p.Card.SweepGuard > 0) &&
                        p.Outcome != CombatOutcome.Lose) return copy.Tick - Tick;
                }
                copy.Step();
            }
            return -1;
        }

        private void FindHaul(int tick)
        {
            if (!Salvaging || _hand.Count >= _cfg.HandCap) return;
            bool Haul(CardDef c) => CardLibrary.BaseId(c.Id) == CardLibrary.Haul;
            if (_hand.Exists(Haul)) return;
            var guard = _acts.Find(g => g.Owner == ActOwner.Player && g.Kind == CardKind.Guard &&
                g.GaugeGainMul > 1f && g.Covers(tick) && !g.FetchedHaul);
            if (guard == null) return;
            int index = _drawPile.FindLastIndex(Haul);
            if (index < 0) return;
            var card = _drawPile[index];
            _drawPile.RemoveAt(index);
            _hand.Add(card);
            guard.FetchedHaul = true;
            Push(CombatEventKind.Drawn, ActOwner.Player, tick, _hand.Count, card.Name);
        }

        // Check the actual landing, after rifts, delays and earlier armor breaks.
        // Store the result on both acts so previews never need their own rules.
        private void LinkSalvage(Act card)
        {
            if (!Salvaging || Gauge < StyleDef.SalvageCost) return;
            var move = Incoming();
            if (move == null || move.End != Tick + 1) return;
            string id = CardLibrary.BaseId(card.CardId);
            if (id == CardLibrary.Sweep)
                card.SweepGuard = move.SweepGuard = StyleDef.SalvageCost;
            if (id == CardLibrary.Haul && Linked && !move.Armor && Gauge >= StyleDef.InterceptCost)
                card.Intercepted = move.Intercepted = true;
        }

        private void Prime(Discipline id)
        {
            if(_cfg.Style!=id || StyleUses>=StyleLimit || Primed || IsOver)return;
            Primed=true;
            // 精通后仅在手中没有攻击时接一张。用现有抽牌堆，不能反复回拨来刷牌。
            if(StyleLimit<4 || (id!=Discipline.Riposte && id!=Discipline.Chime) ||
                _hand.Count>=_cfg.HandCap || _hand.Exists(c=>c.Kind==CardKind.Attack))return;
            int index=_drawPile.FindLastIndex(c=>c.Kind==CardKind.Attack);
            if(index<0)return;
            var card=_drawPile[index];
            _drawPile.RemoveAt(index);
            _hand.Add(card);
            Push(CombatEventKind.Drawn,ActOwner.Player,Tick,_hand.Count,card.Name);
        }
        private void Proc(Act act,string note)
        {
            StyleUses++;
            if(StyleLimit>=4 && _cfg.Style==Discipline.Riposte)Energy=Math.Min(EnergyCap,Energy+1);
            if(StyleLimit>=4 && StyleUses==2 && Energy<EnergyCap){
                Energy++;note+=" · 灵能 +1";
            }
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
            return Style.StrikePower(Linked,StyleLimit);
        }

        private int ResolveStyle(Act a)
        {
            if(Style==null || StyleUses>=StyleLimit)return 0;
            int damage=ExtraStrike(a);
            if(damage>0)Proc(a,"伤害 +"+damage);
            return damage;
        }

        private void MendFromShield(Act move)
        {
            if(!Salvaging || PlayerHp<=0 || PlayerHp>=PlayerMaxHp || StyleUses>=StyleLimit)return;
            int heal=Math.Min(PlayerMaxHp-PlayerHp,Linked?7:5);
            PlayerHp+=heal;
            Push(CombatEventKind.Healed,ActOwner.Player,Tick,heal,"铸盾");
            Proc(move,"生命 +"+heal);
        }

        public bool Chaining => _cfg.Style == Discipline.Chain;
        public bool ChainReady => Chaining && QueuedMarks() >= StyleDef.ChainMarks;
        public int MultiMarkGain => Equipped(RelicLibrary.FlagSpool) ? 2 : 1;

        // Only the draw spends a use. A full hand still gets the damage and counter.
        private void DrawForChain(Act a)
        {
            if(!a.ChainFinisher || StyleUses>=StyleLimit)return;
            bool mastered = StyleLimit >= 4;
            int before=_hand.Count;
            int n=Linked?2:1;
            for(int i=0;i<n;i++)DrawOne();
            if(_hand.Count==before)return;
            if(mastered && Equipped(RelicLibrary.FlagEcho))EchoReady=true;
            Proc(a,"抽牌 +"+(_hand.Count-before));
        }
    }
}
