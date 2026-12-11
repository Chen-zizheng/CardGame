using System.Collections.Generic;
using CardCombat;

/// <summary>
/// 序章 + 教学小关的流程状态。
///
/// 为什么是 static：选人场景里点完牌角色要先演序章，再切到战斗场景。场景一切换，
/// 挂在场景里的普通组件就全没了，只有 static 能把"现在正处在教学里、走到第几步"带过去。
///
/// 流程：主菜单 → 选人 → 序章（ProloguePanel 读 Resources/Story/prologue.txt）
///       → 教学小关（BattleScene，本文件构建的一只固定怪）→ 正式开局（MapScene）。
///
/// 教学关分两课，不混教（2026-12-11 用户反馈后重排）：
///   格挡课
///     1) 没挡 = 全吃：第一拳落在第 4 格，玩家不出牌，看得见掉 8 血；
///     2) 冻结：下一拳落在第 6 格，玩家把「格挡」盖上去（从第 5 格起占 3 格）；
///     3) 挡住 = 全免：格挡 12 对撞击 8，一点血都不掉。
///   卸力课
///     4) 冻结：下一招「撕咬 24」比盾厚得多，落在第 11 格 —— 用「卸力」取消整招；
///     5) 卸力成功：整招消失，零伤害；
///     6) 清场：两张普通攻击（9+9=18）刚好打死。
/// </summary>
public static class Tutorial
{
    /// <summary>
    /// 教学关这只怪不在 EnemyLibrary 里，单独造。
    /// Id 用 "slime" 而不是自造 id：立绘走 Resources/Art/Enemy/{Id}.png，
    /// 自造 id 取不到图 → 敌人是一个看不见的空 Image，出现"怪根本不攻击"的假象（2026-12-10 实机踩过）。
    /// </summary>
    public const string EnemyId = "slime";

    /// <summary>序章演完了没（同一次运行内只看一遍；主菜单点"开始新的一局"会清掉）。</summary>
    public static bool StorySeen;

    /// <summary>正在教学小关。BattleSystem 用它把牌库/敌人/收尾整条换掉。</summary>
    public static bool Active;

    /// <summary>这次运行里已经把教学关打通了。打通之后重开一局不再演序章、不再进教学。</summary>
    public static bool Done;

    /// <summary>教学关的步骤，见下面的常量。</summary>
    public static int Step;

    /// <summary>第 1 步：第一拳自己砸下来（玩家什么都不做），看"没挡住会掉血"。</summary>
    public const int StepWatchFirst = 0;
    /// <summary>第 2 步：时间冻结。下一拳落在第 6 格，等玩家把格挡盖上去。</summary>
    public const int StepGuardGood = 1;
    /// <summary>第 3 步：时间恢复，等第二拳落在第 6 格，看格挡是不是真的免伤。</summary>
    public const int StepWatchBlocked = 2;
    /// <summary>第 4 步：时间再次冻结。下一招「撕咬 24」落在第 11 格，用「卸力」取消。</summary>
    public const int StepStagger = 3;
    /// <summary>第 5 步：时间恢复，看卸力把整招打断（零伤害）。</summary>
    public const int StepWatchInterrupted = 4;
    /// <summary>收尾：两张普通攻击清场。</summary>
    public const int StepAttack = 5;

    /// <summary>这一步是不是要停表（等玩家出一张指定的牌）。BattleSystem.Update 用它挡时间。</summary>
    public static bool IsFrozenStep(int step)
    {
        return step == StepGuardGood || step == StepStagger;
    }

    /// <summary>
    /// 点主菜单"开始新的一局"时调用。
    /// 教学只演一次：打通过了就把序章标成看过，直接开局；没打通就再来一遍。
    /// </summary>
    public static void ResetForNewGame()
    {
        StorySeen = Done;
        Active = false;
        Step = StepWatchFirst;
    }

    /// <summary>序章播完、进教学关之前调用。</summary>
    public static void BeginBattle()
    {
        StorySeen = true;
        Active = true;
        Step = StepWatchFirst;
    }

    /// <summary>
    /// 教学关的敌人：受伤的史莱姆，18 血（正好两张普通攻击）。
    ///
    /// 命中格是倒推出来的（PlanEnemy：start = Tick + max(2, Lead)，且不早于 lastEnd + Gap + 1）：
    ///   第一拳「撞击 8」：tick 0 起手 → start = max(4, 0+3+1) = 4，落在第 4 格（不挡，演示掉 8 血）；
    ///   第二拳「撞击 8」：第一拳结束后 start = max(4+2, 4+1+1) = 6，落在第 6 格。玩家在 tick 4 冻结时
    ///     放格挡：NextSlot = max(Tick+1, PlayerEnd+1) = 5，格挡占 3 格 → 盖住 5/6/7，必中第 6 格，12 挡 8 → 全免；
    ///   第四步「撕咬 24」：第二拳结束后 start = max(6+4, 6+1+1) = 10，占 2 格 → 第 11 格命中。
    ///     玩家在 tick 9 冻结时放「卸力」：PlayerEnd = 7 → NextSlot = 10，盖住 10/11 → 整招取消；
    ///   最后一招排到第 21 格以后，两张普攻（第 13、15 格结算）先把它打死。
    /// </summary>
    public static EnemyTemplate BuildEnemy()
    {
        return new EnemyTemplate
        {
            Id = EnemyId,
            Name = "受伤的史莱姆",
            MaxHp = 18,
            // 教学关不要演"半血狂暴"：两张普通攻击打掉第一张时正好把它压到 50%，
            // 会弹出"激怒"提示，把最后一步的注意力带走。0 = 永不触发。
            Phase2AtPercent = 0,
            Moves = new List<EnemyMove>
            {
                new EnemyMove("撞击", 1, 8, 4, false, 3),
                new EnemyMove("撞击", 1, 8, 2, false, 1),
                new EnemyMove("撕咬", 2, 24, 4, false, 1),
                new EnemyMove("撞击", 1, 8, 10, false, 10)
            }
        };
    }

    /// <summary>
    /// 教学关的固定手牌：1 张格挡 + 1 张卸力 + 3 张普通攻击。
    /// 起手 5 张全在手上（BattleSystem.BuildTutorialSim 把 StartHand 设成 5），
    /// 所以两次冻结时该出的牌一定在，不会被抽牌随机性卡住。
    /// </summary>
    public static List<string> BuildDeck()
    {
        return new List<string>
        {
            CardLibrary.Guard,
            CardLibrary.Stagger,
            CardLibrary.Basic,
            CardLibrary.Basic,
            CardLibrary.Basic
        };
    }
}
