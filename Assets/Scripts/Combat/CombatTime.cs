using System;

namespace CardCombat
{
    // 即时牌不占时间轴，也不触发依赖动作长度的职业被动。
    public sealed partial class CombatSim
    {
        public int OverclockLeft { get; private set; }
        public int RecoveryLock { get; private set; }
        public int Marks { get; private set; }
        public int LastAttack { get; private set; }
        private int _queuedCards;

        private void CopyTime(CombatSim source)
        {
            ReturnReady = source.ReturnReady;
            OverclockLeft = source.OverclockLeft;
            RecoveryLock = source.RecoveryLock;
            Marks = source.Marks;
            LastAttack = source.LastAttack;
            _queuedCards = source._queuedCards;
        }

        public Act RewindTarget()
        {
            var last=_acts.FindLast(a => a.Owner == ActOwner.Player && !a.Cancelled && !a.Resolved && a.Start > Tick);
            return last!=null && !last.Emergency ? last:null;
        }

        private Act Incoming()
        {
            return _acts.Find(a => a.Owner == ActOwner.Enemy && !a.Resolved && !a.Cancelled);
        }

        private bool UseBoost(CardDef d)
        {
            return !IsFiller(d) && OverclockLeft > 0 && d.Kind == CardKind.Attack && d.HitsPerTick == 0 &&
                d.Duration - (UseStopwatch(d) ? 1 : 0) > 1;
        }

        private string TimeRestriction(CardDef d)
        {
            string id = CardLibrary.BaseId(d.Id);
            switch (id)
            {
                case CardLibrary.Steal:
                case CardLibrary.Freeze:
                    var enemy = Incoming();
                    if (enemy == null) return "还没有敌方预告";
                    if (enemy.Intercepted) return "已截击";
                    if (enemy.Delayed) return "这一招已被延迟";
                    if (id == CardLibrary.Steal && enemy.Start <= Tick) return "敌人已起手，需在起手前窃取";
                    break;
                case CardLibrary.Rewind:
                    if (RewindTarget() == null) return "没有尚未起手的动作";
                    break;
                case CardLibrary.Afterimage:
                    if (LastAttack == 0) return "先结算一张攻击牌";
                    break;
                case CardLibrary.Overclock:
                    if (OverclockLeft != 0) return "超频仍有剩余次数";
                    break;
                case CardLibrary.Advance:
                    if (RecoveryLock > 0) return "预支尚未结束";
                    if (Energy >= EnergyCap) return "灵能已满";
                    break;
            }
            return null;
        }

        public int RepeatDamage(CardDef d)
        {
            return Math.Max(1, LastAttack * ((CardLibrary.IsUpgraded(d.Id) ? 75 : 50)+(_cfg.Style==Discipline.Chime && StyleLimit>=4?25:0)) / 100)+(BellReady()?5:0);
        }

        private void PlayTime(CardDef d)
        {
            string id = CardLibrary.BaseId(d.Id);
            bool plus = CardLibrary.IsUpgraded(d.Id);
            if(id!=CardLibrary.Freeze)_discardPile.Add(d);
            switch (id)
            {
                case CardLibrary.Steal:
                case CardLibrary.Freeze:
                    var enemy = Incoming();
                    int delay = id == CardLibrary.Steal ? 2 : 4;
                    enemy.Delayed = true;
                    // 已经起手的招式只冻结剩余部分，不重放已走过的格。
                    enemy.Start = Math.Max(enemy.Start, Tick + 1) + delay;
                    enemy.End += delay;
                    _lastEnemyEnd += delay;
                    if(id==CardLibrary.Freeze)
                    {
                        int count=_hand.Count;
                        DrawOne();
                        _discardPile.Add(d);
                        if(_hand.Count>count && Equipped(RelicLibrary.FlagEcho))EchoReady=true;
                    }
                    break;
                case CardLibrary.Rewind:
                    Act last = RewindTarget();
                    last.Cancelled = true;
                    _queuedCards--;
                    _hand.Add(CardLibrary.Get(last.CardId));
                    Energy = Math.Min(EnergyCap, Energy + last.Refund + (plus ? 1 : 0));
                    if (last.UsedRead) _readUsed = false;
                    if (last.UsedReturn) ReturnReady = true;
                    if (last.UsedWatch) _stopwatchUsed = false;
                    if (last.UsedBoost) OverclockLeft = Math.Min(3, OverclockLeft + 1);
                    break;
                case CardLibrary.Advance:
                    Energy = Math.Min(EnergyCap, Energy + 2);
                    RecoveryLock = plus ? 2 : 4;
                    break;
                case CardLibrary.Overclock:
                    OverclockLeft = 3;
                    break;
                case CardLibrary.Afterimage:
                    int damage = RepeatDamage(d);
                    if(BellReady())Signal(RelicLibrary.Bell,"伤害 +5");
                    LastAttack = 0;
                    InspectHit(damage);
                    EnemyHp = Math.Max(0, EnemyHp - damage);
                    Push(CombatEventKind.EnemyHurt, ActOwner.Player, Tick, damage, d.Name);
                    if (EnemyHp == 0) Outcome = CombatOutcome.Win;
                    else CheckPhase(Tick);
                    break;
            }
        }

        // 在动作起手时才进入弃牌堆，保证等待回拨的牌不会被洗回手中。
        private void StartActions()
        {
            if (_queuedCards == 0) return;
            foreach (var a in _acts)
            {
                if (a.Owner != ActOwner.Player || a.Cancelled || a.Emergency || a.Start != Tick) continue;
                if (a.Kind == CardKind.Guard || a.Kind == CardKind.Stagger)
                    Push(CombatEventKind.Resolved, ActOwner.Player, Tick, (int)a.Kind, a.CardId);
                _discardPile.Add(CardLibrary.Get(a.CardId));
                _queuedCards--;
            }
        }

        private int MarksAfter(Act a, int marks,ref int used)
        {
            switch (CardLibrary.BaseId(a.CardId))
            {
                case CardLibrary.Trace: return Math.Min(4, marks + 2);
                case CardLibrary.Combo:
                case CardLibrary.Flay:
                    // The finisher replaces the normal mark. Spool still adds its own.
                    return a.ChainFinisher ? marks - StyleDef.ChainMarks + MultiMarkGain - 1
                        : Math.Min(4, marks + MultiMarkGain);
                case CardLibrary.Rupture:
                    if(_cfg.Style!=Discipline.Hunt || marks<2 || used>=StyleLimit)return 0;
                    used++;
                    return (Linked?2:1)+(StyleLimit>=4?1:0);
                default: return marks;
            }
        }

        public int QueuedMarks(int beforeId = int.MaxValue)
        {
            int marks = Marks, used=StyleUses;
            foreach (var a in _acts)
                if (a.Owner == ActOwner.Player && a.Id < beforeId && !a.Cancelled && !a.Resolved)
                    marks = MarksAfter(a, marks,ref used);
            return marks;
        }

        private void FinishStrike(Act a)
        {
            if (a.Kind != CardKind.Attack) return;
            LastAttack = a.HitTotal;
            int used=StyleUses;
            if(Marks>=3 && CardLibrary.BaseId(a.CardId)==CardLibrary.Rupture && Equipped(RelicLibrary.FlagLens))
                RelicDraw(RelicLibrary.Lens);
            if(a.HitsPerTick>0 && (a.ChainFinisher || Marks<3) && Equipped(RelicLibrary.FlagSpool))
                Signal(RelicLibrary.Spool,"标记 +1");
            Marks=MarksAfter(a,Marks,ref used);
            if(used>StyleUses)Proc(a,"保留 "+Marks+" 层标记");
        }
    }
}
