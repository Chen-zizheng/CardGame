using System.Collections.Generic;
using CardCombat;

// 只保留最近十个决定点。独立副本包含手牌、队列及下一次洗牌的状态。
public static class IncidentLog
{
    public sealed class Moment
    {
        public CombatSim Before;
        public string Plays, Effects;
        public int AfterHp;
    }
    public static readonly List<Moment> Frames = new List<Moment>(10);
    public static bool Available { get; private set; }
    private static Moment pending;

    public static void Begin(CombatSim sim)
    {
        Frames.Clear();
        Available = false;
        pending = sim == null ? null : new Moment { Before=sim.PracticeCopy() };
    }

    public static void Played(string name)
    {
        if (pending == null) return;
        pending.Plays += string.IsNullOrEmpty(pending.Plays) ? name : "、"+name;
    }

    public static void Events(List<CombatEvent> events)
    {
        if (pending == null) return;
        foreach (var e in events)
        {
            string note;
            switch(e.Kind)
            {
                case CombatEventKind.PlayerHurt: note=e.Label+" -"+e.Amount; break;
                case CombatEventKind.Interrupted: note=e.Amount==1?"清运截击":"卸力成功"; break;
                case CombatEventKind.Blocked: note="格挡 "+e.Amount; break;
                case CombatEventKind.Healed: note="恢复 "+e.Amount; break;
                case CombatEventKind.EnemyHurt: note="造成 "+e.Amount; break;
                default: continue;
            }
            pending.Effects += string.IsNullOrEmpty(pending.Effects) ? note : "  ·  "+note;
        }
    }

    public static void EndStep(CombatSim sim)
    {
        if (pending == null) return;
        pending.AfterHp=sim.PlayerHp;
        if (Frames.Count==10) Frames.RemoveAt(0);
        Frames.Add(pending);
        Available=sim.Outcome==CombatOutcome.Lose;
        pending=sim.IsOver ? null : new Moment{Before=sim.PracticeCopy()};
    }
}

