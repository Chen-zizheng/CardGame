using System;
using System.Collections.Generic;

namespace CardCombat
{
    /// <summary>
    /// 实时时间轴战斗的纯逻辑核心。零 UnityEngine 依赖，可以在命令行里跑十万局。
    /// 时间单位是"格"（tick），谁在什么真实时间推进格子由外层决定，这里完全不知道。
    /// </summary>
    public sealed partial class CombatSim
    {
        private readonly CombatConfig _cfg;
        private readonly EnemyTemplate _enemy;
        private readonly IRandom _rng;
        private readonly List<CardDef> _hand = new List<CardDef>();
        private readonly List<CardDef> _drawPile = new List<CardDef>();
        private readonly List<CardDef> _discardPile = new List<CardDef>();
        private readonly List<Act> _acts = new List<Act>();
        private readonly List<CombatEvent> _events = new List<CombatEvent>();

        private int _seq;
        private int _moveIndex = -1;
        private int _lastEnemyEnd;
        // 首领换招时欠玩家的那几格空档（那一刻手上没排招时先记着，下一招补上）。
        private int _pendingBreathe;
        private bool _stopwatchUsed;
        private bool _readUsed;
        private bool _maskUsed;
        public bool EchoReady { get; private set; }
        public bool SprintReady { get; private set; }

        public CombatSim(CombatConfig cfg, IList<string> deckIds, EnemyTemplate enemy, IRandom rng)
        {
            _cfg = cfg != null ? cfg.Clone() : new CombatConfig();
            _enemy = enemy ?? EnemyLibrary.Get(EnemyLibrary.Slime);
            _rng = rng ?? new SeededRandom(1);

            PlayerMaxHp = _cfg.PlayerMaxHp;
            PlayerHp = _cfg.PlayerMaxHp;
            EnemyMaxHp = _enemy.MaxHp;
            EnemyHp = _enemy.MaxHp;
            Energy = _cfg.StartEnergy;
            Tick = 0;

            if (deckIds != null)
            {
                for (int i = 0; i < deckIds.Count; i++)
                {
                    CardDef def = CardLibrary.Get(deckIds[i]);
                    if (def != null) _drawPile.Add(def);
                }
            }

            if(Style!=null)StyleLimit=Style.Capacity(_drawPile,Linked);
            Shuffle(_drawPile);
            for (int i = 0; i < _cfg.StartHand; i++) DrawOne();
            ArrangeStyleDraws();

            PlanEnemy();
        }

        // 只预测已宣告的下一击。在副本里结算已排的牌、被动和首领换招，
        // 不消耗本局的抽牌随机数。预测期间不会打出新抽到的牌。
        private CombatSim(CombatSim source)
        {
            _cfg = source._cfg;
            _enemy = source._enemy;
            _rng = source._rng is SeededRandom seeded ? seeded.Copy() : new SeededRandom(1);
            Tick = source.Tick;
            PlayerHp = source.PlayerHp;
            PlayerMaxHp = source.PlayerMaxHp;
            EnemyHp = source.EnemyHp;
            EnemyMaxHp = source.EnemyMaxHp;
            Energy = source.Energy;
            Gauge = source.Gauge;
            salvageCounterUntil=source.salvageCounterUntil;
            Phase2 = source.Phase2;
            StatCardsPlayed = source.StatCardsPlayed;
            StatPassiveHeal = source.StatPassiveHeal;
            TempoHeal = source.TempoHeal;
            _seq = source._seq;
            _moveIndex = source._moveIndex;
            _lastEnemyEnd = source._lastEnemyEnd;
            _pendingBreathe = source._pendingBreathe;
            _stopwatchUsed = source._stopwatchUsed;
            _maskUsed = source._maskUsed;
            counterUntil=source.counterUntil;
            _readUsed = source._readUsed;
            EchoReady = source.EchoReady;
            SprintReady = source.SprintReady;
            StyleUses=source.StyleUses;StyleLimit=source.StyleLimit;GuardReady=source.GuardReady;
            RecoveryGrade=source.RecoveryGrade;recoveryBlocked=source.recoveryBlocked;
            Primed=source.Primed;
            CopyTime(source);
            CopyEncounter(source);
            _hand.AddRange(source._hand);
            _drawPile.AddRange(source._drawPile);
            _discardPile.AddRange(source._discardPile);
            foreach (Act act in source._acts)
                if (!act.Resolved && !act.Cancelled) _acts.Add(act.Copy());
        }

        // 仅用于失联演练，不向主战局写回任何状态。
        public CombatSim PracticeCopy()
        {
            var copy = new CombatSim(this);
            copy.Outcome = Outcome;
            copy.StatDamageBlocked = StatDamageBlocked;
            copy.StatDamageDealt = StatDamageDealt;
            copy.StatInterrupts = StatInterrupts;
            return copy;
        }

        public struct Forecast
        {
            public int Hit, Blocked, Hurt, Heal, Strikes, Gauge;
            public Act Card;
            public bool Interrupted, NoHit;
            public CombatOutcome Outcome;
            public int RemainingHp, ThroughTick, FieldLoss, SelfLoss;
            public string Cause, StyleNote;
        }

        public Forecast Preview(int handIndex)
        {
            var copy = new CombatSim(this);
            var result = new Forecast { NoHit = true };
            Act incoming = copy._acts.Find(a => a.Owner == ActOwner.Enemy);
            if (incoming == null || !copy.TryPlay(handIndex, out _)) return result;
            int playedId = copy._seq > _seq ? copy._seq : -1;
            var played=playedId<0?null:copy._acts[copy._acts.Count-1];
            while (!copy.IsOver && !incoming.Resolved && copy.Tick < incoming.End) copy.Step();
            result.Hit = incoming.End;
            result.Strikes = incoming.LastPress == playedId ? incoming.Strikes : 0;
            result.NoHit = !incoming.Resolved;
            result.Interrupted = incoming.Cancelled;
            result.Blocked = copy.StatDamageBlocked;
            foreach (var e in copy._events)
            {
                if (e.Kind == CombatEventKind.PlayerHurt && e.Owner == ActOwner.Enemy) result.Hurt += e.Amount;
                if (e.Kind == CombatEventKind.Healed && e.Tick == incoming.End &&
                    e.Label == "被动·格挡回血") result.Heal += e.Amount;
            }
            // 先保留原本「下一次敌招」的预测，再推到已排队的动作结束。
            // 多段、地形、自伤、同格先后顺序都交给真实结算处理。
            int end = copy.PlayerEnd();
            while (!copy.IsOver && copy.Tick < end) copy.Step();
            result.StyleNote=played?.StyleNote;
            result.Card = played;
            result.Gauge = copy.Gauge;
            result.ThroughTick = copy.Tick;
            result.Outcome = copy.Outcome;
            result.RemainingHp = copy.PlayerHp;
            foreach (var e in copy._events)
            {
                if (e.Kind != CombatEventKind.PlayerHurt) continue;
                result.Cause = e.Label;
                if (e.Owner != ActOwner.Player) continue;
                if (e.Label == "感染" || e.Label == "鳞粉") result.FieldLoss += e.Amount;
                else result.SelfLoss += e.Amount;
            }
            return result;
        }

        // 警戒只检查紧接着的一格。显式单步和解除停表后不重复拦截同一格。
        public bool LethalNextTick() => ShouldStopNextTick(false, out _);

        // Only offer the extra stop if the queued actions still leave a hit
        // and a legal defensive move can change it. Never consume live RNG.
        public bool ShouldStopNextTick(bool defend, out bool lethal)
        {
            lethal = false;
            if (IsOver) return false;
            var copy = new CombatSim(this);
            copy.Step();
            lethal = copy.Outcome == CombatOutcome.Lose;
            if (lethal || !defend) return lethal;
            var attack = Incoming();
            if (attack == null || attack.End != Tick + 1 ||
                !copy._events.Exists(e => e.Kind == CombatEventKind.PlayerHurt &&
                    e.Owner == ActOwner.Enemy && e.Amount > 0)) return false;
            int loss = copy.IncomingLoss();
            if(CanForge)
            {
                var shielded=new CombatSim(this);
                shielded.ForgeShield();
                shielded.Step();
                if(shielded.IncomingLoss()<loss && shielded.Outcome!=CombatOutcome.Lose)return true;
            }
            for (int i = -1; i < _hand.Count; i++)
            {
                if (i < 0)
                {
                    if (!CanBrace || NextSlot() > attack.End) continue;
                }
                else
                {
                    var d = _hand[i];
                    if (d.Kind != CardKind.Guard && d.Kind != CardKind.Stagger &&
                        CardLibrary.BaseId(d.Id) != CardLibrary.Freeze) continue;
                    if (!CanPlay(i, out _)) continue;
                }
                var defended = new CombatSim(this);
                if (i < 0) defended.Brace(); else defended.TryPlay(i, out _);
                defended.Step();
                if (defended.IncomingLoss() < loss && defended.Outcome != CombatOutcome.Lose) return true;
            }
            return false;
        }

        private int IncomingLoss()
        {
            int damage = 0;
            foreach (var e in _events)
                if (e.Kind == CombatEventKind.PlayerHurt && e.Owner == ActOwner.Enemy)
                    damage += e.Amount;
            return damage;
        }

        public CombatConfig Config { get { return _cfg; } }
        public EnemyTemplate Enemy { get { return _enemy; } }
        public int Tick { get; private set; }
        public int PlayerHp { get; private set; }
        public int PlayerMaxHp { get; private set; }
        public int EnemyHp { get; private set; }
        public int EnemyMaxHp { get; private set; }
        public int Energy { get; private set; }
        public int EnergyCap { get { return _cfg.EnergyCap; } }

        /// <summary>回收值：格挡真的吃下伤害才涨，是清道夫"以挡养打"的弹药。</summary>
        public int Gauge { get; private set; }
        public int GaugeMax
        {
            get
            {
                if (_cfg.Passive == PassiveId.DissectorTempo) return 0;
                int max = _cfg.GaugeMax;
                if (RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagStock)) max += RelicLibrary.StockBonus;
                return max;
            }
        }

        public bool Phase2 { get; private set; }
        public CombatOutcome Outcome { get; private set; }
        public string LastBlockReason { get; private set; }

        public List<CardDef> Hand { get { return _hand; } }
        public List<Act> Acts { get { return _acts; } }
        public int DrawPileCount { get { return _drawPile.Count; } }
        public int DiscardPileCount { get { return _discardPile.Count; } }
        public int TotalCards { get { return _drawPile.Count + _hand.Count + _discardPile.Count + _queuedCards; } }

        // 本场累计（结算屏要的"这一局你干了什么"）。只加不减，随战斗结束被 GameManager 取走。
        public int StatCardsPlayed { get; private set; }

        /// <summary>被动回血累计（体检台用，不影响战斗）。</summary>
        public int StatPassiveHeal { get; private set; }
        public int StatDamageDealt { get; private set; }
        public int StatDamageBlocked { get; private set; }
        public int StatInterrupts { get; private set; }
        // Lock at the first qualifying resolution, including a lethal hit.
        public int RecoveryGrade {get;private set;}
        public int RecoveryBlocked=>recoveryBlocked;
        int recoveryBlocked;
        void InspectHit(int amount)
        {
            if(RecoveryGrade==0 && amount>=16)RecoveryGrade=-1;
        }
        public bool IsOver { get { return Outcome != CombatOutcome.None; } }

        /// <summary>
        /// 把上一场剩下的伤带到这一场（宿主用它继承存档血量）。
        /// 传进来的是「已经掉了多少血」，不是当前血量。
        /// </summary>
        public void ApplyCarryOverDamage(int amount)
        {
            if (amount <= 0) return;
            PlayerHp = Math.Max(1, PlayerHp - amount);
            if (PlayerHp <= 0) Outcome = CombatOutcome.Lose;
        }

        /// <summary>下一张牌会落在哪一格。</summary>
        public int NextSlot()
        {
            return Math.Max(Tick + 1, PlayerEnd() + 1);
        }

        /// <summary>玩家已排动作里最晚的结束格。</summary>
        public int PlayerEnd()
        {
            int end = 0;
            for (int i = 0; i < _acts.Count; i++)
            {
                Act a = _acts[i];
                if (a.Owner == ActOwner.Player && !a.Cancelled && a.End > end) end = a.End;
            }
            return end;
        }

        /// <summary>这一张牌实际要花多少灵能（本场第一张 + 预判 = 0）。</summary>
        public int EffectiveCost(CardDef def)
        {
            if (!_readUsed && def.Cost > 0 && RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagRead)) return 0;
            if (Overloaded && CounterLeft>0 && IsHaul(def)) return Math.Min(def.Cost,1);
            return def.Cost;
        }
        // 与出牌共享同一套占格修正。悬停预览绝不消耗秒表。
        private bool UseStopwatch(CardDef def)
        {
            return !IsFiller(def) && !_stopwatchUsed && def.Duration > 1 && def.Kind == CardKind.Attack && def.HitsPerTick == 0 && RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagStopwatch);
        }

        public bool ReturnReady { get; private set; }
        private bool UseReturn(CardDef d) => ReturnReady && d.Kind==CardKind.Attack &&
            d.HitsPerTick==0 && !IsFiller(d) && d.Duration-(UseBoost(d)?1:0)-(UseStopwatch(d)?1:0)>1;

        public int EffectiveDuration(CardDef def)
        {
            if (def.Instant) return 0;
            if (IsFiller(def)) return 1;
            int length = Math.Max(1, def.Duration);
            if (UseBoost(def)) length--;
            if (UseStopwatch(def)) length--;
            if (UseReturn(def)) length--;
            if (def.Kind == CardKind.Guard && RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagBrace)) length++;
            return length;
        }

        public int EffectiveBlock(CardDef def)
        {
            return def.Block + (def.Kind==CardKind.Guard && _cfg.Passive==PassiveId.SweeperGuardHeal && _cfg.FacilityFloor>=4? 2:0) + (def.Kind == CardKind.Guard &&
                RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagGloves) ? 2 : 0);
        }

        public int EffectiveDamage(CardDef def)
        {
            if (def.Kind != CardKind.Attack) return def.Damage;
            int extra = EffectiveDuration(def) == 1 && RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagLight)
                ? RelicLibrary.LightBonus : 0;
            if (def.HitsPerTick > 0)
            {
                if (Chaining) return StyleDef.ChainDamage(def,StyleLimit,ChainReady,_cfg.Relics);
                if (RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagNeon)) extra++;
                if (RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagMulti)) extra += RelicLibrary.MultiBonus;
            }
            return def.Damage + extra;
        }

        // 疾走靴独立结算，不消耗出牌治疗额度。
        public int TempoHeal { get; private set; }
        public int RecoveryCeiling => _cfg.FacilityFloor < 9 ? 99 :
            !_cfg.LongShift ? 6 + StyleUses * 3 : 3 + (StyleLimit >= 3 ? StyleUses * 3 : 0);
        // A reserve action is not a card: no discard, rewind or on-play healing.
        public static int GuardAt(int floor) => floor>=18 ? 10 : floor>=4 ? 8 : 6;
        public int BracePower => _cfg.LongShift ? GuardAt(_cfg.FacilityFloor) : 6;
        public int GuardReady {get;private set;}
        public int GuardWait=>Math.Max(0,GuardReady-Tick);
        public int GuardEnd=>NextSlot()+1+(RiftTick(NextSlot(),2)>0?1:0);
        public bool CanBrace=>!IsOver && Energy>=1 && NextSlot()<=Tick+7 && GuardWait==0;
        public bool Brace()
        {
            if(!CanBrace)return false;
            int start=NextSlot();
            var act=new Act{Id=++_seq,Owner=ActOwner.Player,CardId=CardLibrary.Guard,
                Name="应急防御",Kind=CardKind.Guard,Emergency=true,Cost=1,Block=BracePower,
                Start=start,End=GuardEnd,Rift=RiftTick(start,2)};
            Energy--;
            GuardReady=start+5;
            _acts.Add(act);
            return true;
        }

        public bool CanPlay(int handIndex, out string reason)
        {
            reason = null;
            if (IsOver) { reason = "战斗已结束"; return false; }
            if (handIndex < 0 || handIndex >= _hand.Count) { reason = "没有这张牌"; return false; }
            CardDef def = _hand[handIndex];
            int need = EffectiveCost(def);
            if (need > Energy) { reason = "灵能不足（需要 " + need + "，现有 " + Energy + "）"; return false; }
            if (def.Instant)
            {
                reason = TimeRestriction(def);
                return reason == null;
            }
            if (NextSlot() > Tick + 7) { reason = "时间轴排满了"; return false; }
            return true;
        }

        public bool TryPlay(int handIndex, out string reason)
        {
            if (!CanPlay(handIndex, out reason)) return false;
            CardDef def = _hand[handIndex];
            _hand.RemoveAt(handIndex);
            int cost = EffectiveCost(def);
            Energy -= cost;
            bool usedRead = cost == 0 && def.Cost > 0;
            if (usedRead) _readUsed = true;

            int start = def.Instant ? Tick : NextSlot();
            Act act = def.Instant ? null : QueueAction(def, start, cost);
            if (act != null) act.UsedRead = usedRead;
            bool shortCard = act != null && act.End - act.Start == (act.Rift > 0 ? 1 : 0);
            StatCardsPlayed++;
            if (def.Instant){PlayTime(def);Prime(Discipline.Chime);}

            // 遗物·节拍：出牌就攒一点回收值，清道夫的弹药从"挡得住"变成"动得多"。
            if (RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagTempo) && GaugeMax > 0 && Gauge < GaugeMax)
            {
                if(Salvaging)Charge(1,false,true);
                else
                {
                    Gauge++;
                    Push(CombatEventKind.Reclaimed, ActOwner.Player, start, 1, "遗物·节拍");
                }
            }

            if (RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagSprint))
            {
                bool proc = shortCard && SprintReady;
                SprintReady = shortCard && !SprintReady;
                if (proc && PlayerHp < PlayerMaxHp)
                {
                    int heal = Math.Min(RelicLibrary.SprintHeal, PlayerMaxHp - PlayerHp);
                    PlayerHp += heal;
                    StatPassiveHeal += heal;
                    Push(CombatEventKind.Healed, ActOwner.Player, start, heal, "遗物·疾走");
                }
            }

            // 解剖师被动：靠"小动作"换节奏。只占 1 格、且真的花了灵能的牌，落地当下就回 1 点。
            if (_cfg.Passive == PassiveId.DissectorTempo && shortCard && cost >= 1 && Energy < EnergyCap)
            {
                Energy++;
                act.Refund--;
                Push(CombatEventKind.Drawn, ActOwner.Player, start, Energy, "被动·回灵能");
            }

            // 解剖师的续航：打出任何一张牌都回一点生命。触发条件故意比回灵能松 ——
            // 回灵能那句是"碎牌换节奏"，回血这句是"她靠不停地动活着"，
            // 不是格挡换血（那是清道夫的），所以挂在出牌上而不是挡伤上。
            if (_cfg.Passive == PassiveId.DissectorTempo && _cfg.DissectorHealPerCard > 0 && TempoHeal < RecoveryCeiling
                && PlayerHp > 0 && PlayerHp < PlayerMaxHp
                && (_cfg.DissectorHealEveryN <= 1 || StatCardsPlayed % _cfg.DissectorHealEveryN == 0))
            {
                int heal = Math.Min(RecoveryCeiling - TempoHeal,Math.Min(_cfg.DissectorHealPerCard, PlayerMaxHp - PlayerHp));
                PlayerHp += heal;
                StatPassiveHeal += heal;
                TempoHeal += heal;
                Push(CombatEventKind.Healed, ActOwner.Player, start, heal, "被动·回收");
            }
            if(Overloaded)RecallHaul();
            Push(CombatEventKind.Played, ActOwner.Player, act == null ? Tick : act.End, cost, def.Name);
            return true;
        }

        private Act QueueAction(CardDef def, int start, int cost)
        {
            Act act = new Act
            {
                Id = ++_seq,
                Owner = ActOwner.Player,
                CardId = def.Id,
                Name = def.Name,
                Start = start,
                End = start + EffectiveDuration(def) - 1,
                Damage = EffectiveDamage(def),
                // Rewind removes only the last unstarted action. Earlier marks are fixed.
                ChainFinisher = def.HitsPerTick > 0 && ChainReady,
                Block = EffectiveBlock(def),
                Heal = def.Heal,
                Draw = def.Draw,
                SelfDamage = def.SelfDamage,
                Kind = def.Kind,
                HitsPerTick = def.HitsPerTick,
                EnergyGain = def.EnergyGain,
                Cost = cost, Refund = cost,
                UsedReturn = UseReturn(def), UsedWatch = UseStopwatch(def), UsedBoost = UseBoost(def),
                GaugeDamagePercent = def.GaugeDamagePercent,
                ConsumeGauge = def.ConsumeGauge,
                GaugeGainMul = def.GaugeGainMul
            };
            act.Rift = CardRift(def, start, act.End - start + 1);
            if (act.Rift > 0) act.End++;
            if (act.UsedReturn) ReturnReady = false;
            if (act.UsedWatch) _stopwatchUsed = true;
            if (act.UsedBoost) OverclockLeft--;
            _acts.Add(act);
            _queuedCards++;
            return act;
        }

        /// <summary>推进一格。这是整个游戏唯一的时间入口。</summary>
        public void Step()
        {
            if (IsOver) return;
            Tick++;

            StartActions();
            if (RecoveryLock > 0) RecoveryLock--;
            else if (_cfg.EnergyEveryTicks > 0 && Tick % _cfg.EnergyEveryTicks == 0 && Energy < EnergyCap)
                Energy++;

            if (_cfg.DrawEveryTicks > 0 && Tick % _cfg.DrawEveryTicks == 0 && _hand.Count < _cfg.HandCap)
                DrawOne();

            ResolveAt(Tick);

            if (!IsOver) PlanEnemy();

            if (!IsOver && Tick >= _cfg.MaxTicks)
            {
                Outcome = CombatOutcome.Lose;
                Push(CombatEventKind.PlayerHurt, ActOwner.Enemy, Tick, 0, "超时");
            }
        }

        public List<CombatEvent> DrainEvents()
        {
            if (_events.Count == 0) return _events;
            List<CombatEvent> copy = new List<CombatEvent>(_events);
            _events.Clear();
            return copy;
        }

        public void ClearEvents()
        {
            _events.Clear();
        }

        // ---------------- 内部 ----------------

        private void ResolveAt(int tick)
        {
            // 敌人先结算：慢牌有风险
            for (int i = 0; i < _acts.Count; i++)
            {
                Act a = _acts[i];
                if (a.Owner != ActOwner.Enemy || a.Resolved || a.Cancelled || a.End != tick) continue;

                bool staggered = false;
                for (int j = 0; j < _acts.Count; j++)
                {
                    Act s = _acts[j];
                    if (s.Owner == ActOwner.Player && s.Kind == CardKind.Stagger && s.Covers(tick)) staggered = true;
                }

                a.Resolved = true;

                if (staggered || a.Intercepted)
                {
                    if (a.Armor && !a.Intercepted)
                    {
                        Push(CombatEventKind.Armored, ActOwner.Enemy, tick, 0, a.Name);
                    }
                    else
                    {
                        a.Cancelled = true;
                        StatInterrupts++;
                        if(!a.Intercepted && Salvaging && Gauge>=StyleDef.InterceptCost)Charge(4,true);
                        if(!a.Intercepted && Equipped(RelicLibrary.FlagGlass))RelicDraw(RelicLibrary.Glass);
                        if(RecoveryGrade==0)RecoveryGrade=1;
                        OnEnemyResolved(0, a);
                        Push(CombatEventKind.Interrupted, ActOwner.Enemy, tick, a.Intercepted ? 1 : 0, a.Name);

                        // 卸力刃：打断本身就是伤害来源，把"纯防守"变成换血手段。
                        if (!a.Intercepted && RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagInterrupt))
                        {
                            EnemyHp = Math.Max(0, EnemyHp - RelicLibrary.InterruptDamage);
                            Push(CombatEventKind.EnemyHurt, ActOwner.Player, tick,
                                RelicLibrary.InterruptDamage, "卸力刃");
                            if (EnemyHp <= 0)
                            {
                                Outcome = CombatOutcome.Win;
                                return;
                            }
                        }
                        continue;
                    }
                }

                int block = a.SweepGuard;
                bool repulse = false;
                for (int j = 0; j < _acts.Count; j++)
                {
                    Act g = _acts[j];
                    if (g.Owner == ActOwner.Player && g.Block > 0 && g.Covers(tick))
                    {
                        block += g.Block;
                        repulse |= CardLibrary.BaseId(g.CardId) == CardLibrary.Repulse;
                    }
                }

                // Only real guard cards and the flywheel feed recovery. Forged armor absorbs the rest.
                int forged=Math.Min(a.ForgedBlock,Math.Max(0,a.Damage-block));
                a.ShieldAbsorbed=forged;
                int damage = Math.Max(0, a.Damage - block - forged);
                if (block+forged>0) Push(CombatEventKind.Blocked, ActOwner.Player, tick, Math.Min(block+forged,a.Damage), a.Name);
                StatDamageBlocked+=forged;
                if (!_maskUsed && damage > 0 && RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagMask))
                {
                    _maskUsed = true;
                    int saved = Math.Min(5, damage);
                    damage -= saved;
                    StatDamageBlocked += saved;
                    Push(CombatEventKind.Blocked, ActOwner.Player, tick, saved, "防毒面具");
                }

                // 只花超额库存，不算作格挡牌，避免循环产出回收。
                if (damage > 0 && Equipped(RelicLibrary.FlagStock) && Gauge > _cfg.GaugeMax)
                {
                    int saved = Math.Min(damage,Gauge-_cfg.GaugeMax);
                    Gauge-=saved;
                    damage-=saved;
                    StatDamageBlocked+=saved;
                    Push(CombatEventKind.Blocked,ActOwner.Player,tick,saved,"储料箱");
                    Signal(RelicLibrary.Stock,"抵伤 "+saved);
                }

                // 拖把桶：格挡有富余（盾比这一招还厚），富余那一格换 1 点灵能。
                if (RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagBucket) && block > a.Damage && Energy < EnergyCap)
                {
                    Energy++;
                    Push(CombatEventKind.Drawn, ActOwner.Player, tick, Energy, "拖把桶·余量转灵能");
                }

                // 回收：挡下来的那一部分（不是举起来的盾）才存得进弹药库。
                int absorbed = Math.Min(block, a.Damage);
                if(absorbed>0 && absorbed==a.Damage && Equipped(RelicLibrary.FlagPiston))
                {
                    counterUntil=tick+3;
                    Signal(RelicLibrary.Piston,"反击就绪");
                }
                StatDamageBlocked += absorbed;
                recoveryBlocked+=absorbed;
                if(RecoveryGrade==0 && recoveryBlocked>=8)RecoveryGrade=1;
                OnEnemyResolved(absorbed, a);
                bool riposteReady=Primed;
                if(absorbed>0 && absorbed*2>=a.Damage)Prime(Discipline.Riposte);
                bool returnHit=!riposteReady && Primed && StyleLimit>=4;
                if (absorbed > 0 && GaugeMax > 0)
                {
                    FindHaul(tick);
                    float mul = 1f;
                    for (int j = 0; j < _acts.Count; j++)
                    {
                        Act g = _acts[j];
                        if (g.Owner == ActOwner.Player && g.Kind == CardKind.Guard && g.Covers(tick) && g.GaugeGainMul > mul)
                            mul = g.GaugeGainMul;
                    }
                    int gain = (int)Math.Round(absorbed * mul * _cfg.GaugeAbsorbPercent / 100.0);
                    if (gain > 0 && RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagScavenge))
                        gain += RelicLibrary.ScavengeBonus;
                    if (gain > 0)
                    {
                        Charge(gain);
                    }
                }

                // 清道夫被动：格挡真的挡下了东西才回血，空举盾不算。
                if (_cfg.Passive == PassiveId.SweeperGuardHeal && block > 0 && damage < a.Damage
                    && PlayerHp > 0 && PlayerHp < PlayerMaxHp && _cfg.PassiveHealAmount > 0)
                {
                    int before = PlayerHp;
                    PlayerHp = Math.Min(PlayerMaxHp, PlayerHp + _cfg.PassiveHealAmount);
                    if (PlayerHp > before) Push(CombatEventKind.Healed, ActOwner.Player, tick, PlayerHp - before, "被动·格挡回血");
                }
                if (damage > 0)
                {
                    PlayerHp = Math.Max(0, PlayerHp - damage);
                    Push(CombatEventKind.PlayerHurt, ActOwner.Enemy, tick, damage, a.Name);

                }

                if(forged>0)MendFromShield(a);
                // 只在首次蓄好反击时反伤。必须打出攻击才能再次蓄力。
                if(returnHit && PlayerHp>0)
                {
                    int reflected=Math.Min(EnemyHp,Linked?6:3);
                    EnemyHp-=reflected;
                    Push(CombatEventKind.EnemyHurt,ActOwner.Player,tick,reflected,"盾反");
                    if(EnemyHp==0){Outcome=CombatOutcome.Win;return;}
                }
                if (repulse && absorbed >= 2 && PlayerHp > 0)
                {
                    EnemyHp = Math.Max(0, EnemyHp - absorbed / 2);
                    Push(CombatEventKind.EnemyHurt, ActOwner.Player, tick, absorbed / 2, "反冲盾");
                    if (EnemyHp == 0) { Outcome = CombatOutcome.Win; return; }
                }

                // 刺盾：这一招被完整挡住（盾比它厚），就反手打一下。
                if (RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagCounter) && PlayerHp > 0
                    && a.Damage > 0 && block >= a.Damage)
                {
                    EnemyHp = Math.Max(0, EnemyHp - RelicLibrary.CounterDamage);
                    Push(CombatEventKind.EnemyHurt, ActOwner.Player, tick,
                        RelicLibrary.CounterDamage, "刺盾");
                    if (EnemyHp <= 0)
                    {
                        Outcome = CombatOutcome.Win;
                        return;
                    }
                }
                if (PlayerHp <= 0)
                {
                    Outcome = CombatOutcome.Lose;
                    return;
                }
            }

            for (int i = 0; i < _acts.Count; i++)
            {
                Act a = _acts[i];
                if (a.Owner != ActOwner.Player || a.Resolved || a.Cancelled) continue;

                bool multi = a.HitsPerTick > 0;
                bool hitNow = multi && a.Covers(tick) && tick != a.Rift;
                bool atEnd = a.End == tick;
                if (!hitNow && !atEnd) continue;

                // 真正命中时才让视图出手，排队、回拨、裂隙跳过的格子不挥空。
                if (a.Kind == CardKind.Attack || atEnd && (a.Kind == CardKind.Heal || a.Kind == CardKind.Draw))
                    Push(CombatEventKind.Resolved, ActOwner.Player, tick, (int)a.Kind, a.CardId);

                // 多段牌：每覆盖一格就打一次，最后一格再补治疗/抽牌/自伤/回灵能。
                int hitDamage = a.Damage;
                if(a.Kind==CardKind.Attack && a.Damage>0 && (multi?hitNow:atEnd))
                    hitDamage+=AttackRelics(a,multi);
                if (atEnd && a.Kind == CardKind.Attack)
                    hitDamage += StrikeBonus(tick) + ResolveStyle(a);
                // 抽牌可能在攻击排队后结算。只在攻击首段实际命中时消耗。
                if (EchoReady && a.Kind == CardKind.Attack && a.Damage > 0 && (!multi || tick == a.Start + (a.Rift == a.Start ? 1 : 0)))
                {
                    hitDamage += RelicLibrary.EchoBonus;
                    EchoReady = false;
                }

                if (multi && hitNow && a.Damage > 0)
                {
                    InspectHit(hitDamage);
                    a.HitTotal += hitDamage;
                    EnemyHp = Math.Max(0, EnemyHp - hitDamage);
                    Push(CombatEventKind.EnemyHurt, ActOwner.Player, tick, hitDamage, a.Name);
                    if (EnemyHp <= 0)
                    {
                        a.Resolved = true;
                        Outcome = CombatOutcome.Win;
                        return;
                    }
                }

                if (!atEnd) continue;
                a.Resolved = true;

                if (!multi)
                {
                    // 回收流派：伤害 = 牌面 + 回收值换算，清运清空弹药、废料铲保留。
                    int dmg = hitDamage;
                    if (CardLibrary.BaseId(a.CardId) == CardLibrary.Rupture)
                        dmg += Marks * 5;
                    if (a.GaugeDamagePercent > 0 && Gauge > 0) dmg+=Discharge(a);
                    InspectHit(dmg);
                    a.HitTotal = dmg;
                    if (dmg > 0)
                    {
                        EnemyHp = Math.Max(0, EnemyHp - dmg);
                        Push(CombatEventKind.EnemyHurt, ActOwner.Player, tick, dmg, a.Name);
                        if (EnemyHp <= 0)
                        {
                            Outcome = CombatOutcome.Win;
                            return;
                        }
                    }
                }

                FinishCombo(a);
                if(IsOver)return;
                FinishStrike(a);
                DrawForChain(a);
                if (InFacility)
                {
                    if (a.Kind == CardKind.Attack && a.HitTotal > 0)
                    {
                        PressAttack(a.Id);
                        _recordedName = a.Name;
                        _recordedDamage = a.HitTotal;
                    }
                    ResolveCell(a);
                    if (IsOver) return;
                }
                if (a.EnergyGain > 0)
                {
                    int before = Energy;
                    Energy = Math.Min(EnergyCap, Energy + a.EnergyGain);
                    if (Energy > before) Push(CombatEventKind.Drawn, ActOwner.Player, tick, Energy, a.Name + "·回灵能");
                }

                if (a.Heal > 0)
                {
                    int before = PlayerHp;
                    PlayerHp = Math.Min(PlayerMaxHp, PlayerHp + a.Heal);
                    Push(CombatEventKind.Healed, ActOwner.Player, tick, PlayerHp - before, a.Name);
                }

                if (a.Draw > 0)
                {
                    int before = _hand.Count;
                    for (int k = 0; k < a.Draw && _hand.Count < _cfg.HandCap; k++) DrawOne();
                    if (_hand.Count > before && RelicLibrary.Has(_cfg.Relics, RelicLibrary.FlagEcho))
                        EchoReady = true;
                }

                if (a.SelfDamage > 0)
                {
                    PlayerHp = Math.Max(0, PlayerHp - a.SelfDamage);
                    Push(CombatEventKind.PlayerHurt, ActOwner.Player, tick, a.SelfDamage, a.Name + "·自伤");
                    if (PlayerHp <= 0)
                    {
                        Outcome = CombatOutcome.Lose;
                        return;
                    }
                }
            }

            CheckPhase(tick);
        }

        private void CheckPhase(int tick)
        {
            if (!Phase2 && EnemyHp <= EnemyMaxHp * _enemy.Phase2AtPercent / 100)
            {
                Phase2 = true;
                if (Divided) RearHp = EnemyHp / 2;
                int breathe = _enemy.Phase2Breathe;
                bool pushed = false;
                if (breathe > 0)
                {
                    // 手上已经排好的那一招往后推，等于当场多出两格空档；
                    // 如果那一刻它刚好没排招，就把这两格记下来，留给下一招。
                    for (int i = 0; i < _acts.Count; i++)
                    {
                        Act ea = _acts[i];
                        if (ea.Owner != ActOwner.Enemy || ea.Resolved || ea.Cancelled) continue;
                        ea.Start += breathe;
                        ea.End += breathe;
                        pushed = true;
                    }
                    if (pushed) _lastEnemyEnd += breathe;
                    else _pendingBreathe = breathe;
                }
                Push(CombatEventKind.Enraged, ActOwner.Enemy, tick, _enemy.Phase2BonusDamage, _enemy.Name);
                if (breathe > 0) Push(CombatEventKind.Breathe, ActOwner.Enemy, tick + breathe, breathe, _enemy.Name);
            }
        }

        private void PlanEnemy()
        {
            for (int i = 0; i < _acts.Count; i++)
            {
                Act a = _acts[i];
                if (a.Owner == ActOwner.Enemy && !a.Resolved && !a.Cancelled) return;
            }

            if (_enemy.Moves.Count == 0) return;

            _moveIndex = (_moveIndex + 1) % _enemy.Moves.Count;
            EnemyMove move = _enemy.Moves[_moveIndex];

            int lead = move.Lead - (Phase2 ? _enemy.Phase2LeadReduction : 0);
            int start = Tick + Math.Max(2, lead) + _pendingBreathe;
            _pendingBreathe = 0;
            int earliest = _lastEnemyEnd + move.Gap + 1;
            if (start < earliest) start = earliest;
            var planned = new Act
            {
                Id = ++_seq,
                Owner = ActOwner.Enemy,
                CardId = _enemy.Id + "_" + move.Name,
                Name = move.Name,
                Start = start,
                End = start + Math.Max(1, move.Duration) - 1,
                Damage = move.Damage + (Phase2 ? _enemy.Phase2BonusDamage : 0),
                Kind = CardKind.Attack,
                Armor = move.Armor
            };
            AdaptMove(planned);
            _acts.Add(planned);
            _lastEnemyEnd = planned.End;
            Push(CombatEventKind.Announced, ActOwner.Enemy, planned.Start, planned.Damage, planned.Name);
        }

        private void DrawOne()
        {
            if (_hand.Count >= _cfg.HandCap) return;
            if (_drawPile.Count == 0)
            {
                if (_discardPile.Count == 0) return;
                _drawPile.AddRange(_discardPile);
                _discardPile.Clear();
                Shuffle(_drawPile);
            }
            if (_drawPile.Count == 0) return;
            CardDef def = _drawPile[_drawPile.Count - 1];
            _drawPile.RemoveAt(_drawPile.Count - 1);
            _hand.Add(def);
            Push(CombatEventKind.Drawn, ActOwner.Player, Tick, _hand.Count, def.Name);
        }

        private void Shuffle(List<CardDef> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                CardDef tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }

        private void Push(CombatEventKind kind, ActOwner owner, int tick, int amount, string label)
        {
            // 伤害统计只从这一处累加：所有来源（牌、回收换算、精准卸力、回击）都走同一个出口，
            // 散在各处加会漏掉后来新加的效果。
            if (kind == CombatEventKind.EnemyHurt && owner == ActOwner.Player && amount > 0)
            {
                StatDamageDealt += amount;
                if (RearHp > EnemyHp) RearHp = EnemyHp;
            }

            _events.Add(new CombatEvent
            {
                Kind = kind, Owner = owner, Tick = tick, Amount = amount, Label = label
            });
        }
    }
}
