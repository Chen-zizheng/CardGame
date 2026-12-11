using System;
using System.Collections.Generic;
using UnityEngine;
using CardCombat;

/// <summary>市场里的一条行情（一个标的）。</summary>
[Serializable]
public class MarketAsset
{
    public string id;            // "glue" / "ore" / "moth"，也是存档里的键
    public string name;          // 胶市 / 矿脉 / 蛾粉（面板上显示的名字）
    public string speciesId;     // 对应怪种：slime / giant / moth
    public int price;            // 当前价
    public int layerStartPrice;  // 本层开市价：砸盘是从这个价按比例往下算的，所以"每层最多 -40%"是可数的
    public int kills;            // 本层已经杀了多少只对应怪
    public int units;            // 持仓手数，负数 = 做空
}

/// <summary>一层开市时贴的公告：写清楚下一层会怎么走。</summary>
[Serializable]
public class MarketAnnounce
{
    public string assetId;   // 空 = 这层没消息
    public int deltaPct;     // 下一层开市时叠加的百分比（-25 = 跌 25%）
    public string text;      // 面板上原样显示的一句话
}

/// <summary>存档用的一整块市场快照。</summary>
[Serializable]
public class MarketSave
{
    public int layer;        // 已经开市到第几层（0 = 还没开）
    public int seed;         // 地图种子：公告按它摇，读档不会换一条公告
    public List<MarketAsset> assets = new List<MarketAsset>();
    public MarketAnnounce announce = new MarketAnnounce();
}

/// <summary>
/// 市场系统 v0.1（只有数据层，界面是 MarketPanel 那个原型面板）。
///
/// 规则就四句（详见 Docs\市场系统设计-v0.1.md）：
///   1. 三个标的各有价格，你打什么怪，什么就跌价。
///   2. 每过一层结算一次：先按公告走一波，再吃 5% 的需求，然后空头强制平仓。
///   3. 随时可以买、可以卖，也可以卖空（上限 3 手，每层开市必须买回）。
///   4. 盈亏进同一个补给点钱包（GameManager.currentGold），不另开第二套货币。
///
/// 设计红线：价格必须能被玩家算出来。所有价格变动只有三个来源
/// （击杀 -8%/只、每层需求 +5%、公告），没有随机涨跌。
/// </summary>
public static class MarketSystem
{
    // ---------------- 规则常量 ----------------

    // 一层只打一场，所以"每杀一只 -8%、单层最多 -40%"那个数永远吃不到：
    // 一张图一层只有一个节点，一次只有一场战斗。改成 -20%/只、最多算 3 只（-60%），
    // 这样砸盘看得见，需求 +5% 也拉不回来，"打什么怪"才有分量。
    public const int KillDropPct = 20;    // 每杀一只对应怪：跌 20%
    public const int KillCap = 3;         // 单层最多算 3 只 → 跌 60%
    public const int DemandPct = 5;       // 每层需求：涨 5%
    public const int MaxLongUnits = 6;    // 最多持多 6 手
    public const int MaxShortUnits = 3;   // 最多卖空 3 手（v0.1 没有杠杆，先卡死额度）

    // ---------------- 运行时状态 ----------------

    private static MarketSave state = new MarketSave();
    private static bool ready;

    public static bool Ready { get { return ready; } }
    public static int Layer { get { return state != null ? state.layer : 0; } }
    public static List<MarketAsset> Assets { get { return state != null ? state.assets : null; } }
    public static MarketAnnounce Announce { get { return state != null ? state.announce : null; } }

    // ---------------- 开局 / 读档 ----------------

    /// <summary>开一局新的：三个标的回到基准价。必须在 MapManager 生成完地图之后调，种子从地图来。</summary>
    public static void ResetForNewRun(int mapSeed)
    {
        state = new MarketSave();
        state.seed = mapSeed;
        state.layer = 0;
        state.announce = new MarketAnnounce();
        state.assets = new List<MarketAsset>
        {
            NewAsset("glue", "胶市", "slime", 80),
            NewAsset("ore",  "矿脉", "giant", 120),
            NewAsset("moth", "蛾粉", "moth",  100),
        };
        ready = true;
        Debug.Log("[市场] 新开一局，基准价 胶市 80 / 矿脉 120 / 蛾粉 100（种子 " + mapSeed + "）");
    }

    private static MarketAsset NewAsset(string id, string name, string speciesId, int price)
    {
        MarketAsset a = new MarketAsset();
        a.id = id;
        a.name = name;
        a.speciesId = speciesId;
        a.price = price;
        a.layerStartPrice = price;
        a.kills = 0;
        a.units = 0;
        return a;
    }

    /// <summary>存档用：深拷贝一份当前状态。GameManager 和存档都只碰这个结构。</summary>
    public static MarketSave Export()
    {
        MarketSave copy = new MarketSave();
        copy.layer = state.layer;
        copy.seed = state.seed;
        copy.announce = new MarketAnnounce();
        if (state.announce != null)
        {
            copy.announce.assetId = state.announce.assetId;
            copy.announce.deltaPct = state.announce.deltaPct;
            copy.announce.text = state.announce.text;
        }
        if (state.assets != null)
        {
            for (int i = 0; i < state.assets.Count; i++)
            {
                MarketAsset a = state.assets[i];
                MarketAsset c = new MarketAsset();
                c.id = a.id; c.name = a.name; c.speciesId = a.speciesId;
                c.price = a.price; c.layerStartPrice = a.layerStartPrice;
                c.kills = a.kills; c.units = a.units;
                copy.assets.Add(c);
            }
        }
        return copy;
    }

    /// <summary>读档用：把存档里的市场灌回来。结构不对就当没存过，等 MapView 开市时补。</summary>
    public static bool Import(MarketSave saved)
    {
        if (saved == null || saved.assets == null || saved.assets.Count != 3)
        {
            ready = false;
            return false;
        }
        state = saved;
        if (state.announce == null) state.announce = new MarketAnnounce();
        ready = true;
        return true;
    }

    // ---------------- 每层开市 ----------------

    /// <summary>
    /// 开市到第 layerIndex 层（从 1 开始）。幂等：同一层反复调只结算一次。
    /// 中间跳过几层（读老档、直接跳层）会逐层补结算，价格才对得上。
    /// </summary>
    public static void EnterLayer(int layerIndex)
    {
        if (!ready) return;
        if (layerIndex < 1) layerIndex = 1;
        if (layerIndex <= state.layer) return;

        while (state.layer < layerIndex)
        {
            if (state.layer > 0) AdvanceOneLayer();
            state.layer++;
            state.announce = RollAnnounce(state.layer + 1);
        }
        Debug.Log("[市场] " + Describe());
    }

    /// <summary>结算一层：公告 → 需求 +5% → 空头强制平仓 → 记录本层开市价。</summary>
    private static void AdvanceOneLayer()
    {
        GameManager gm = GameManager.Instance;
        for (int i = 0; i < state.assets.Count; i++)
        {
            MarketAsset a = state.assets[i];

            int p = a.price;
            if (state.announce != null && state.announce.assetId == a.id && state.announce.deltaPct != 0)
                p = Mathf.RoundToInt(p * (1f + state.announce.deltaPct / 100f));
            p = Mathf.RoundToInt(p * (1f + DemandPct / 100f));
            a.price = Mathf.Max(1, p);

            // 空头到期：借来的货必须在开市时按新价买回。钱不够就是爆仓，钱包归零。
            if (a.units < 0 && gm != null)
            {
                int debt = -a.units * a.price;
                if (gm.currentGold >= debt)
                {
                    gm.currentGold -= debt;
                }
                else
                {
                    Debug.LogWarning("[市场] " + a.name + " 空头爆仓：要还 " + debt + "，只有 " + gm.currentGold);
                    gm.currentGold = 0;
                }
                a.units = 0;
            }

            a.layerStartPrice = a.price;
            a.kills = 0;
        }
    }

    // ---------------- 击杀砸盘 ----------------

    /// <summary>打赢一场：这一格站的是谁，谁就跌。speciesId 来自 MapNode.speciesId。</summary>
    public static void OnBattleWon(string speciesId)
    {
        if (!ready || string.IsNullOrEmpty(speciesId)) return;
        MarketAsset a = FindBySpecies(speciesId);
        if (a == null) return;

        a.kills++;
        int k = Mathf.Min(a.kills, KillCap);
        a.price = Mathf.Max(1, Mathf.RoundToInt(a.layerStartPrice * (1f - KillDropPct * k / 100f)));
        Debug.Log("[市场] 击杀 " + speciesId + " → " + a.name + " 跌到 " + a.price
                  + "（本层第 " + a.kills + " 只，封顶算 " + KillCap + " 只）");
    }

    // ---------------- 交易 ----------------

    public static MarketAsset Find(string id)
    {
        if (!ready || state.assets == null) return null;
        for (int i = 0; i < state.assets.Count; i++)
            if (state.assets[i].id == id) return state.assets[i];
        return null;
    }

    private static MarketAsset FindBySpecies(string speciesId)
    {
        if (state.assets == null) return null;
        for (int i = 0; i < state.assets.Count; i++)
            if (state.assets[i].speciesId == speciesId) return state.assets[i];
        return null;
    }

    public static int UnitsOf(string id)
    {
        MarketAsset a = Find(id);
        return a != null ? a.units : 0;
    }

    /// <summary>买入手。钱不够 / 超过持仓上限就买不了。</summary>
    public static bool TryBuy(string id, int units)
    {
        if (!ready || units <= 0) return false;
        MarketAsset a = Find(id);
        GameManager gm = GameManager.Instance;
        if (a == null || gm == null) return false;
        if (a.units + units > MaxLongUnits) return false;

        int cost = a.price * units;
        if (gm.currentGold < cost) return false;

        gm.currentGold -= cost;
        a.units += units;
        Debug.Log("[市场] 买入 " + a.name + " " + units + " 手 × " + a.price + " = -" + cost + "，持仓 " + a.units);
        return true;
    }

    /// <summary>卖出手。卖超过持仓就是做空 —— v0.1 允许，但上限 3 手，且每层开市强制买回。</summary>
    public static bool TrySell(string id, int units)
    {
        if (!ready || units <= 0) return false;
        MarketAsset a = Find(id);
        GameManager gm = GameManager.Instance;
        if (a == null || gm == null) return false;
        if (a.units - units < -MaxShortUnits) return false;

        int income = a.price * units;
        gm.currentGold += income;
        a.units -= units;
        Debug.Log("[市场] 卖出 " + a.name + " " + units + " 手 × " + a.price + " = +" + income + "，持仓 " + a.units);
        return true;
    }

    /// <summary>把某个标的的持仓全部平掉（多头卖掉 / 空头买回）。买回钱不够就平不掉。</summary>
    public static bool TryClose(string id)
    {
        MarketAsset a = Find(id);
        if (a == null || a.units == 0) return false;

        if (a.units > 0) return TrySell(id, a.units);

        int cost = -a.units * a.price;
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.currentGold < cost) return false;
        gm.currentGold -= cost;
        Debug.Log("[市场] 平空 " + a.name + " " + (-a.units) + " 手 × " + a.price + " = -" + cost);
        a.units = 0;
        return true;
    }

    // ---------------- 数值查询 ----------------

    /// <summary>持仓按当前价值多少钱（空头是负数）。</summary>
    public static int PositionValue()
    {
        int v = 0;
        if (state.assets == null) return 0;
        for (int i = 0; i < state.assets.Count; i++)
            v += state.assets[i].units * state.assets[i].price;
        return v;
    }

    /// <summary>净资产 = 现金 + 持仓市值。这就是"你这局现在值多少"。</summary>
    public static int TotalEquity()
    {
        GameManager gm = GameManager.Instance;
        int cash = gm != null ? gm.currentGold : 0;
        return cash + PositionValue();
    }

    /// <summary>一行字（日志/调试面板用）。</summary>
    public static string Describe()
    {
        if (!ready || state.assets == null) return "[市场] 未开局";
        string s = "[市场] 第 " + state.layer + " 层 ";
        for (int i = 0; i < state.assets.Count; i++)
        {
            MarketAsset a = state.assets[i];
            s += a.name + " " + a.price + (a.units != 0 ? ("（" + (a.units > 0 ? "+" : "") + a.units + "手）") : "") + " ";
        }
        s += "| 净资产 " + TotalEquity();
        return s;
    }

    // ---------------- 公告 ----------------

    private sealed class MarketEvent
    {
        public string assetId;
        public int pct;
        public string text;
    }

    // 公告是"嘴上的消息"，效果下一层就兑现 —— 玩家能提前算，不能赌。
    private static readonly MarketEvent[] Events =
    {
        new MarketEvent { assetId = "glue", pct = -25, text = "公会要清剿胶市囤货 → 下一层胶市 -25%" },
        new MarketEvent { assetId = "glue", pct =  25, text = "医馆一批胶料报废，回头抢货 → 下一层胶市 +25%" },
        new MarketEvent { assetId = "ore",  pct = -30, text = "北区矿脉塌方，供应中断 → 下一层矿脉 -30%" },
        new MarketEvent { assetId = "ore",  pct =  30, text = "培育所要加建三层培养槽 → 下一层矿脉 +30%" },
        new MarketEvent { assetId = "moth", pct = -20, text = "蛾粉出口解禁，走私货涌进来 → 下一层蛾粉 -20%" },
        new MarketEvent { assetId = "moth", pct =  30, text = "蛾粉被外面的人抢购一空 → 下一层蛾粉 +30%" },
    };

    /// <summary>按「地图种子 + 层号」摇一条公告。同一张图同一层永远是同一条，读档不会换。</summary>
    private static MarketAnnounce RollAnnounce(int layer)
    {
        MarketAnnounce a = new MarketAnnounce();
        SeededRandom r = new SeededRandom(unchecked(state.seed * 73856093 + layer * 19349663));
        if (r.Next(100) < 40) return a;   // 40% 的层没消息，行情平淡

        MarketEvent e = Events[r.Next(Events.Length)];
        a.assetId = e.assetId;
        a.deltaPct = e.pct;
        a.text = e.text;
        return a;
    }
}
