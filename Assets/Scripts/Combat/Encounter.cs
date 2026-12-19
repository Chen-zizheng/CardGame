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
        private int _announced, _recordedDamage;
        private string _recordedName;

        private void CopyEncounter(CombatSim source)
        {
            OpeningUntil = source.OpeningUntil;
            Heat = source.Heat;
            RearHp = source.RearHp;
            _announced = source._announced;
            _recordedDamage = source._recordedDamage;
            _recordedName = source._recordedName;
        }

        public static string Trait(string species)
        {
            switch (species)
            {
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
            if (_cfg.FacilityFloor != 7 && _cfg.FacilityFloor != 8) return 0;
            for (int i = start; i < start + length; i++)
                if (CellAt(i) == FieldCell.Rift) return i;
            return 0;
        }

        public int PlannedDuration(CardDef def)
        {
            int length = EffectiveDuration(def);
            return length + (length > 0 && RiftTick(NextSlot(), length) != 0 ? 1 : 0);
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
            if (_enemy.Id == EnemyLibrary.Tank)
            {
                Heat++;
                if (Heat < 2) return;
                Heat = 0;
            }
            else if (_enemy.Id != EnemyLibrary.Giant || (!move.Cancelled && absorbed * 2 < move.Damage)) return;
            OpeningUntil = Tick + 5;
            Push(CombatEventKind.Field, ActOwner.Enemy, Tick, 6, "破绽");
        }

        // Keep progress on the telegraphed action. Forecast and practice branches
        // copy the action, so rewinding an unstarted card never grants a free hit.
        public bool FinalWatch => InFacility && _enemy.Id == EnemyLibrary.Lord;
        public int Imprint => _recordedDamage > 0 ? Math.Min(16, Math.Max(6, _recordedDamage)) : 0;
        public string ImprintName => _recordedName;
        public const int AirBonus = 1;
        public const int ExtraForce = 3;
        public const int BellReduction = 8;

        private void PrepareThreat(Act act)
        {
            if (FinalWatch)
            {
                if (_announced % 2 == 0 && Imprint > 0)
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
            if (!_cfg.Elite || _announced % 2 != 0) return;
            act.Threat = _cfg.FacilityFloor <= 6 ? Threat.Air : Threat.Frost;
            act.Damage += act.Threat == Threat.Air ? AirBonus : ExtraForce;
        }

        private void PressAttack(int id)
        {
            var move = Incoming();
            if (move == null || move.Resolved || move.Cancelled || move.End <= Tick) return;
            if (move.Threat == Threat.Bell && move.Strikes < 2)
            {
                move.LastPress = id;
                if (++move.Strikes < 2) return;
                move.Armor = false;
                move.Damage = Math.Max(1, move.Damage - BellReduction);
                move.Name = "终钟 · 已破";
                Push(CombatEventKind.Counterplay, ActOwner.Player, Tick, BellReduction, "钟芯击碎    伤害 -8");
            }
            else if (move.Threat == Threat.Frost && move.Strikes == 0)
            {
                move.LastPress = id;
                move.Strikes = 1;
                move.Damage -= ExtraForce;
                int before = _hand.Count;
                DrawOne();
                Push(CombatEventKind.Counterplay, ActOwner.Player, Tick, ExtraForce,
                    _hand.Count > before ? "解冻  ·  伤害 -3\n抽牌 +1" : "解冻    伤害 -3");
            }
        }

        private void DefendThreat(Act move, int absorbed)
        {
            if (move.Threat == Threat.Air && (move.Cancelled || absorbed * 2 >= move.Damage))
            {
                int gain = Energy < EnergyCap ? 1 : 0;
                Energy += gain;
                Push(CombatEventKind.Counterplay, ActOwner.Player, Tick, gain,
                    gain > 0 ? "换气    灵能 +1" : "换气    灵能已满");
            }
            if (move.Threat == Threat.Echo && (move.Cancelled || absorbed >= move.Damage))
            {
                OpeningUntil = Tick + 5;
                Push(CombatEventKind.Field, ActOwner.Enemy, Tick, 6, "破绽");
                Push(CombatEventKind.Counterplay, ActOwner.Player, Tick, 6, "复现被截断    露出破绽");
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
            PrepareThreat(act);
            act.Rift = RiftTick(act.Start, act.End - act.Start + 1);
            if (act.Rift > 0) act.End++;
        }
    }
}
