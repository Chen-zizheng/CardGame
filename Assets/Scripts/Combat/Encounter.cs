using System;

namespace CardCombat
{
    public enum FieldCell { Plain, Drain, Dust, Infection, Rift, Clear }

    // 地形依赖绝对格号。撤销、悬停、变速和敌人换招都不会重掷地形。
    public sealed partial class CombatSim
    {
        public bool InFacility => _cfg.FacilityFloor > 0;
        public int OpeningUntil { get; private set; }
        public int Heat { get; private set; }
        public int RearHp { get; private set; }
        public int FrontHp => EnemyHp - RearHp;
        public bool Divided => InFacility && _enemy.Id == EnemyLibrary.Slime && Phase2;
        public bool ComboActive => _cfg.LongShift && InFacility && Style!=null;
        public int Combos {get;private set;}
        bool shortOpener;

        // Only a completed attack can earn a follow-up. Preview copies own their opener.
        private void FinishCombo(Act a)
        {
            if(!ComboActive || a.Kind!=CardKind.Attack || a.HitTotal<=0)return;
            bool trigger=false;
            switch(_cfg.Style)
            {
                case Discipline.Salvage: trigger=a.OverloadHit || a.SweepGuard>0 || a.Intercepted; break;
                case Discipline.Riposte: trigger=a.StyleNote!=null; break;
                case Discipline.Hammer:
                    trigger=shortOpener && Style.Matches(CardLibrary.Get(a.CardId));
                    shortOpener=a.End-a.Start-(a.Rift>0?1:0)==0;
                    break;
                case Discipline.Chain: trigger=a.ChainFinisher; break;
                case Discipline.Hunt: trigger=Marks>=2 && CardLibrary.BaseId(a.CardId)==CardLibrary.Rupture; break;
                case Discipline.Chime: trigger=a.StyleNote!=null && a.End-a.Start>(a.Rift>0?1:0); break;
            }
            if(!trigger)return;
            Combos++;
            int hit=Math.Min(Linked?12:8,EnemyHp);
            a.Reflected=hit;
            EnemyHp-=hit;
            Push(CombatEventKind.EnemyHurt,ActOwner.Player,Tick,hit,"追击");
            if(EnemyHp==0)Outcome=CombatOutcome.Win;
        }

        public int Pressure {get; private set;}
        private int _announced, _recordedDamage;
        private string _recordedName;

        private void CopyEncounter(CombatSim source)
        {
            OpeningUntil = source.OpeningUntil;
            Heat = source.Heat;
            RearHp = source.RearHp;
            _announced = source._announced;
            Pressure = source.Pressure;
            Combos=source.Combos;
            shortOpener=source.shortOpener;
            _recordedDamage = source._recordedDamage;
            _recordedName = source._recordedName;
        }

        public static string Trait(string species)
        {
            switch (species)
            {
                case "angler": return "诱灯   每逢第二招抢先一格出手";
                case "coil": return "漏电   攻击在寄生格结束，灵能 -1";
                case "tide": return "决堤   每三招蓄压一次，打完一张攻击牌破甲";
                case "pitcher": return "蔓生   感染格连成一片，用格挡或卸力避开";
                case "orchid": return "折枝   挡住一半伤害或卸力，制造破绽";
                case "bloom": return "盛放   攻击两次破甲，晴窗收招算两次";
                case "owl": return "错拍   每逢第二招抢先一格出手";
                case "knight": return "摆锤   每两次出招后露出破绽";
                case "seraph": return "终钟   半血后，终钟响起前打完两张攻击牌破甲";
                case EnemyLibrary.Slime: return "分裂   半血分成两只，先击倒前排可减缓攻势";
                case EnemyLibrary.Eel: return "寄生   攻击在寄生格结束，灵能 -1";
                case EnemyLibrary.Moth: return "鳞粉   攻击在鳞粉格结束，生命 -2";
                case EnemyLibrary.Giant: return "失衡   挡住至少一半伤害或卸力，制造破绽";
                case EnemyLibrary.Tank: return "过热   每两次出招后露出破绽，卸力也计数";
                case EnemyLibrary.Lord: return "复现   每逢偶数招模仿上次攻击，伤害 6 至 16";
                default: return "";
            }
        }

        public FieldCell CellAt(int tick)
        {
            int floor = _cfg.FacilityFloor;
            if (floor <= 0 || tick <= 0) return FieldCell.Plain;
            if (_cfg.LongShift)
            {
                int slot = tick % 10;
                if (floor <= 8)
                {
                    if (_enemy.Id == "coil" && slot == 5) return FieldCell.Drain;
                    if (floor >= 4 && (slot == 4 || slot == 8)) return FieldCell.Clear;
                    return FieldCell.Plain;
                }
                if (floor <= 17)
                {
                    if (_enemy.Id == EnemyLibrary.Moth && slot == 3) return FieldCell.Dust;
                    if (slot == 6 || (slot == 5 && _enemy.Id == "pitcher")) return FieldCell.Infection;
                    return slot == 7 || slot == 8 ? FieldCell.Clear : FieldCell.Plain;
                }
                // 在裂隙上起手的动作会延长，恰好收在下一格则可以抢晴窗。
                if (tick % 6 == 4) return FieldCell.Rift;
                return tick % 6 == 5 ? FieldCell.Clear : FieldCell.Plain;
            }
            if(floor>=10 && floor<=17)floor=5;
            if(floor>=18 && floor<=25)floor=8;
            int pos = tick % 10;
            if (_enemy.Id == EnemyLibrary.Eel && pos == 5) return FieldCell.Drain;
            if (_enemy.Id == EnemyLibrary.Moth && pos == 3) return FieldCell.Dust;
            if (floor == 4 && pos == 4) return FieldCell.Clear;
            if (floor >= 4 && floor <= 8 && pos == 8) return FieldCell.Clear;
            if (floor == 4 || floor == 5)
            {
                if (pos == 6) return FieldCell.Infection;
            }
            if ((floor == 7 || floor == 8) && pos == 4) return FieldCell.Rift;
            return FieldCell.Plain;
        }

        // 排入时决定时长，之后冻结、窃取只平移敌招，不再重算裂隙。
        private int RiftTick(int start, int length)
        {
            if (!_cfg.LongShift && _cfg.FacilityFloor != 7 && _cfg.FacilityFloor != 8 && (_cfg.FacilityFloor<18 || _cfg.FacilityFloor>25)) return 0;
            for (int i = start; i < start + length; i++)
                if (CellAt(i) == FieldCell.Rift) return i;
            return 0;
        }

        // 卸力只在选中的一格生效，裂隙不扩大判定。预览和落牌共用。
        private int CardRift(CardDef def,int start,int length)
            => def.Kind==CardKind.Stagger || length<=0 ? 0 : RiftTick(start,length);

        public int PlannedDuration(CardDef def)
        {
            int length = EffectiveDuration(def);
            return length + (CardRift(def, NextSlot(), length) != 0 ? 1 : 0);
        }

        public static string CellName(FieldCell cell)
        {
            switch (cell)
            {
                case FieldCell.Drain: return "寄生";
                case FieldCell.Dust: return "鳞粉";
                case FieldCell.Infection: return "感染";
                case FieldCell.Rift: return "裂隙";
                case FieldCell.Clear: return "晴窗";
                default: return "";
            }
        }

        public string LandingHint(CardDef card)
        {
            if (!InFacility || card.Instant) return "";
            int length = PlannedDuration(card);
            string hint = length > EffectiveDuration(card) ? "   裂隙 +1 格" : "";
            int end = NextSlot() + length - 1;
            var cell = CellAt(end);
            if (cell == FieldCell.Infection && card.Block == 0 && card.Kind != CardKind.Stagger)
                hint += "   感染 -2 生命";
            if (card.Kind != CardKind.Attack) return hint;
            if (cell == FieldCell.Drain) hint += "   寄生 -1 灵能";
            if (cell == FieldCell.Dust) hint += "   鳞粉 -2 生命";
            if (cell == FieldCell.Clear) hint += "   晴窗 +4 伤害";
            if (HasOpening(end)) hint += "   破绽 +6 伤害";
            return hint;
        }

        public bool HasOpening(int end, int beforeId = int.MaxValue)
        {
            if (end > OpeningUntil) return false;
            foreach (var a in _acts)
                if (a.Id < beforeId && a.Owner == ActOwner.Player && !a.Cancelled && !a.Resolved &&
                    a.Kind == CardKind.Attack) return false;
            return true;
        }

        private void ResolveCell(Act a)
        {
            var cell = CellAt(a.End);
            bool attack = a.Kind == CardKind.Attack;
            if (cell == FieldCell.Drain && attack && Energy > 0)
            {
                Energy--;
                Push(CombatEventKind.Field, ActOwner.Player, Tick, 1, "寄生 -1 灵能");
            }
            if ((cell == FieldCell.Dust && attack) ||
                (cell == FieldCell.Infection && a.Block == 0 && a.Kind != CardKind.Stagger))
            {
                PlayerHp = Math.Max(0, PlayerHp - 2);
                Push(CombatEventKind.PlayerHurt, ActOwner.Player, Tick, 2, CellName(cell));
                if (PlayerHp == 0) Outcome = CombatOutcome.Lose;
            }
        }

        // 多段攻击只在最后一击结算一次破绽和晴窗，计入残影与复现的总伤害。
        private int StrikeBonus(int tick)
        {
            int bonus = CellAt(tick) == FieldCell.Clear ? 4 : 0;
            if (OpeningUntil >= tick)
            {
                OpeningUntil = 0;
                bonus += 6;
            }
            return bonus;
        }

        private void OnEnemyResolved(int absorbed, Act move)
        {
            if (!InFacility) return;
            DefendThreat(move, absorbed);
            if (_enemy.Id == EnemyLibrary.Tank || _enemy.Id == "knight")
            {
                Heat++;
                if (Heat < 2) return;
                Heat = 0;
            }
            else if ((_enemy.Id != EnemyLibrary.Giant && _enemy.Id != "orchid") || (!move.Cancelled && absorbed * 2 < move.Damage)) return;
            OpeningUntil = Math.Max(OpeningUntil, Tick + 5);
            Push(CombatEventKind.Field, ActOwner.Enemy, Tick, 6, "破绽");
        }

        // Keep progress on the telegraphed action. Forecast and practice branches
        // copy the action, so rewinding an unstarted card never grants a free hit.
        public bool FinalWatch => InFacility && (_enemy.Id == EnemyLibrary.Lord || _enemy.Id == "seraph");
        public int Imprint => _recordedDamage > 0 ? Math.Min(16, Math.Max(6, _recordedDamage)) : 0;
        public string ImprintName => _recordedName;
        public const int ExtraForce = 3;
        public const int BellReduction = 8;

        private void PrepareThreat(Act act)
        {
            if (FinalWatch)
            {
                if (_enemy.Id == "seraph" && (!Phase2 || _announced % 2 != 0)) return;
                if (_enemy.Id == EnemyLibrary.Lord && _announced % 2 == 0 && Imprint > 0)
                {
                    act.Threat = Threat.Echo;
                    act.Name = "复现 · " + ImprintName;
                    act.Armor = false;
                    act.Damage = Imprint;
                }
                else if (Phase2)
                {
                    act.Threat = Threat.Bell;
                    act.Name = "终钟";
                    act.Armor = true;
                    act.Damage += ExtraForce;
                    // Guarantee time to finish two short attacks before impact.
                    act.End = Math.Max(act.End, Tick + 7);
                }
                return;
            }
            if(_cfg.ChapterGate && _announced%3==0)
            {
                act.Threat=Threat.Gate;
                act.Name=_cfg.FacilityFloor==8?"决堤":"盛放";
                act.Armor=true;
                act.End=Math.Max(act.End,Tick+(_cfg.FacilityFloor==8?5:7));
                act.Damage+=5;
                return;
            }
        }

        private void PressAttack(int id)
        {
            var move = Incoming();
            if (move == null || move.Resolved || move.Cancelled || move.End <= Tick) return;
            if(move.Threat==Threat.Gate && move.Armor)
            {
                if(move.LastPress==id)return;
                move.LastPress=id;
                int required = _cfg.FacilityFloor == 8 ? 1 : 2;
                if (_enemy.Id == "bloom" && CellAt(Tick) == FieldCell.Clear) move.Strikes = required;
                else move.Strikes++;
                if (move.Strikes < required) return;
                move.Armor=false;
                move.Damage=Math.Max(1,move.Damage-8);
                move.Name+=" · 已破";
                OpeningUntil=Math.Max(OpeningUntil,Tick+5);
                Push(CombatEventKind.Counterplay,ActOwner.Player,Tick,8,"破甲   -8");
            }
            else if (move.Threat == Threat.Bell && move.Strikes < 2)
            {
                move.LastPress = id;
                if (++move.Strikes < 2) return;
                move.Armor = false;
                move.Damage = Math.Max(1, move.Damage - BellReduction);
                move.Name = "终钟 · 已破";
                Push(CombatEventKind.Counterplay, ActOwner.Player, Tick, BellReduction, "破甲   -8");
            }
        }

        private void DefendThreat(Act move, int absorbed)
        {
            if (move.Threat == Threat.Echo && (move.Cancelled || absorbed >= move.Damage))
            {
                OpeningUntil = Math.Max(OpeningUntil, Tick + 5);
                Push(CombatEventKind.Field, ActOwner.Enemy, Tick, 6, "破绽");
                Push(CombatEventKind.Counterplay, ActOwner.Player, Tick, 6, "破绽   +6");
            }
        }

        private void AdaptMove(Act act)
        {
            if (!InFacility) return;
            _announced++;
            if (Divided)
            {
                bool pair = FrontHp > 0;
                act.Name = pair ? (_announced % 2 == 0 ? "前排弹跳" : "后排弹跳") : "独自弹跳";
                act.Start = Tick + (pair ? 5 : 9);
                act.End = act.Start;
                act.Armor = false;
                act.Damage = Math.Max(1, act.Damage * 2 / 3);
            }
            // Only new attacks scale. An already advertised hit never changes.
            Pressure=_cfg.FacilityFloor>=4?Math.Min(4,Tick/24*2):0;
            act.Damage+=Pressure;
            // Keep normal late fights dangerous through blockable hits instead of a separate timer.
            if(_cfg.LongShift && _cfg.FacilityFloor>=9 && !_cfg.ChapterGate && !FinalWatch)act.Damage+=2;
            if ((_enemy.Id == "angler" || _enemy.Id == "owl") && _announced % 2 == 0 && act.Start > Tick + 1)
            {
                act.Start--;
                act.End--;
            }
            PrepareThreat(act);
            act.Rift = RiftTick(act.Start, act.End - act.Start + 1);
            if (act.Rift > 0) act.End++;
        }
    }
}
