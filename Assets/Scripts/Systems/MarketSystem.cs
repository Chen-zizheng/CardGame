using System;
using System.Collections.Generic;
using UnityEngine;
using CardCombat;

/// <summary>市场里的一条行情（一个标的）。</summary>
[Serializable]
public struct MarketBar
{
    public int floor, open, high, low, close;
    // The quote is fixed for the floor. Buys at that quote share one marker.
    public int bought;
    public MarketBar(int f,int p){floor=f;open=high=low=close=p;bought=0;}
    public void Tick(int value){close=value; high=Mathf.Max(high,value); low=Mathf.Min(low,value);}
}

[Serializable]
public class MarketAsset
{
    public List<MarketBar> bars = new List<MarketBar>();
    public string id;            // "glue" / "ore" / "moth"，也是存档里的键
    public string name;          // 胶市 / 矿脉 / 蛾粉（面板上显示的名字）
    public string speciesId;     // 对应怪种：slime / giant / moth
    public int price;            // 当前价
    public int layerStartPrice;  // 旧存档的柱状数据恢复基准
    public int pending, margin;
    public string last;
    public int kills;            // 兼容旧版存档
    // 旧存档的卖空所得已经记入钱包，缺省冻结额为 0，不重复计入。
    // 0 表示旧档成本未知，完整平仓后从下一笔重新计。
    public int longCost;
    public int Basis => units<0 ? frozen-margin : longCost;
    // Keep a fractional unit cost for display and subsequent purchases.
    // The legacy integer total remains readable by earlier saves.
    public double longAverage;
    public bool KnownCost => units != 0 && Basis > 0;
    public double EntryPrice => !KnownCost ? 0 :
        units > 0 && longAverage > 0 ? longAverage : (double)Basis / Math.Abs(units);
    public double OpenProfit => KnownCost ? (price - EntryPrice) * units : 0;
    public void AddPurchase(int count)
    {
        if (count <= 0) return;
        int held = Math.Max(0, units);
        if (held == 0 || KnownCost)
        {
            longAverage = (held * EntryPrice + price * count) / (held + count);
            longCost = (int)Math.Round(longAverage * (held + count));
        }
        if (bars == null || bars.Count == 0) return;
        int last = bars.Count - 1;
        var bar = bars[last];
        bar.bought += count;
        bars[last] = bar;
    }
    // A grant has zero purchase cost and no trade marker. Use the same
    // opening valuation as the sale alternative for subsequent P/L.
    public void Grant()
    {
        if(units<0 || units>=MarketSystem.MaxLongUnits)throw new InvalidOperationException();
        if(units==0 || KnownCost)
        {
            longAverage=(EntryPrice*units+price)/(units+1);
            longCost=(int)Math.Round(longAverage*(units+1));
        }
        units++;
    }
    public void ReduceLong(int sold)
    {
        if (sold > 0 && units > 0) longCost = (int)Math.Round(EntryPrice * Math.Max(0, units - sold));
    }
    public int frozen;
    public int units;            // 持仓手数，负数 = 做空
}

/// <summary>一层开市时贴的公告：写清楚下一层会怎么走。</summary>
[Serializable]
public class MarketAnnounce
{
    public string assetId;   // 空 = 这层没消息
    public int deltaPct;     // 下一层开市时的订单影响
    public string text;      // 面板上原样显示的一句话
}

/// <summary>存档用的一整块市场快照。</summary>
[Serializable]
public class MarketSave
{
    public int layer;        // 已经开市到第几层（0 = 还没开）
    public string settlement;
    public int clinic, deliveredAt, heldDays;
    public int seed;         // 地图种子：公告按它摇，读档不会换一条公告
    public List<MarketAsset> assets = new List<MarketAsset>();
    public MarketAnnounce announce = new MarketAnnounce();
}

/// <summary>
/// 本层战斗影响下一层的供给。持仓与空单按同一次开市价结算。
/// </summary>
public static class MarketSystem
{
    public const int MaxLongUnits = 6;    // 最多持多 6 手
    public const int MaxShortUnits = 3;   // 最多卖空 3 手（v0.1 没有杠杆，先卡死额度）

    // ---------------- 运行时状态 ----------------

    private static MarketSave state = new MarketSave();
    private static bool ready;

    public static string Settlement => state.settlement;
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
        copy.settlement=state.settlement;
        copy.clinic=state.clinic;
        copy.deliveredAt=state.deliveredAt;
        copy.heldDays=state.heldDays;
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
                c.kills = a.kills; c.units = a.units; c.frozen = a.frozen;
                c.longCost=a.longCost;
                c.longAverage=a.units>0 ? a.EntryPrice : 0;
                c.pending=a.pending;c.last=a.last;c.margin=a.margin;
                c.bars = a.bars == null ? new List<MarketBar>() : new List<MarketBar>(a.bars);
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
        var ids = new HashSet<string>();
        foreach (var a in saved.assets)
        {
            if (a == null || !ids.Add(a.id) || string.IsNullOrEmpty(a.speciesId) || a.price < 1 || a.frozen < 0 ||
                (a.id != "glue" && a.id != "ore" && a.id != "moth") ||
                a.units < -MaxShortUnits || a.units > MaxLongUnits ||
                (a.units >= 0 && a.frozen != 0)) return false;
        }
        foreach(var a in saved.assets)
        {
            // 旧存档只知道本层开市价和当前价，不补造之前的行情。
            if(a.margin<0 || a.margin>a.frozen)return false;
            if(a.pending!=-10 && a.pending!=8 && a.pending!=-2)a.pending=0;
            if (a.units <= 0 || a.longCost <= 0) { a.longAverage = 0; a.longCost = 0; }
            else if (!(a.longAverage > 0) || Math.Abs(a.longAverage*a.units - a.longCost) > .501)
                a.longAverage = (double)a.longCost / a.units;
            if(a.bars==null)a.bars=new List<MarketBar>();
            int previous=0;
            bool valid=a.bars.Count>0;
            foreach(var bar in a.bars)
            {
                if(bar.floor<=previous || bar.floor>saved.layer || bar.low<1 ||
                   bar.low>Mathf.Min(bar.open,bar.close) || bar.high<Mathf.Max(bar.open,bar.close))valid=false;
                previous=bar.floor;
            }
            if(!valid || previous!=saved.layer || a.bars[a.bars.Count-1].close!=a.price)
            {
                a.bars.Clear();
                if(saved.layer>0){
                    var bar=new MarketBar(saved.layer,a.layerStartPrice>0?a.layerStartPrice:a.price);
                    bar.Tick(a.price);
                    a.bars.Add(bar);
                }
            }
        }
        if(saved.clinic<0 || saved.clinic>4)saved.clinic=0;
        saved.heldDays=Math.Max(0,Math.Min(4,saved.heldDays));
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
            else foreach(var asset in state.assets) asset.bars.Add(new MarketBar(1,asset.price));
            state.layer++;
            state.announce = RollAnnounce(state.layer + 1);
        }
        Debug.Log("[市场] " + Describe());
    }

    /// <summary>结算一层：公告 → 需求 +5% → 空头强制平仓 → 记录本层开市价。</summary>
    // Until the lift moves, inventory changes are pending. The quote in a
    // battle, on the reward screen and at the counter is the same quote.
    public static int Standard(string id)=>id=="ore"?120:id=="glue"?80:100;
    public static int Offset(string id)
    {
        var a=Find(id);
        if(a==null)return 0;
        int divisor=id=="ore"?4:id=="moth"?3:2;
        return Math.Max(-15,Math.Min(15,(a.price-Standard(id))/divisor));
    }
    public static string Signed(int value)=>value>0?"+"+value:value.ToString();
    public static MarketAsset ForEnemy(string id)
    {
        switch(id)
        {
            case "angler":case "coil":case "pitcher":case "slime":case "eel":return Find("glue");
            case "tide":case "knight":case "giant":case "tank":return Find("ore");
            case "orchid":case "bloom":case "owl":case "moth":return Find("moth");
            default:return null;
        }
    }
    public static string Source(string id)=>id=="glue"?"史莱姆、鱼鳗、捕灯笼":id=="ore"?"甲壳、巨人、骑士":"鳞蛾、螳螂、花后、巡夜枭";
    public static int LastFloor=>GameManager.Instance!=null?GameManager.Instance.totalStageCount:10;
    public static int ShortLimit=>Layer<=3?1:Layer<=8?2:MaxShortUnits;
    public static bool CanOpenShort=>Layer<LastFloor && MapManager.Instance!=null &&
        MapManager.Instance.VisitedDepth<Layer;
    public static int Margin(MarketAsset a)=>(a.price+3)/4;

    public static void OnBattleWon(string speciesId,int grade)
    {
        var a=ForEnemy(speciesId);
        if(a==null || a.pending!=0)return;
        a.pending=grade>0?-10:grade<0?8:-2;
    }

    // One deterministic arrival per item per opening. Preview code never
    // samples the full amount. Reopening menus or loading a save cannot reroll.
    static int Arrival(string id,int layer)
    {
        int salt=id=="glue"?73039:id=="ore"?50207:16901;
        var rng=new SeededRandom(unchecked(state.seed*904861 ^ layer*15485863 ^ salt));
        rng.Next(100);
        return rng.Next(31)-15;
    }
    static int News(MarketAsset a)
    {
        if(state.announce==null || state.announce.assetId!=a.id)return 0;
        return Math.Max(-7,Math.Min(7,state.announce.deltaPct));
    }
    static int Pull(MarketAsset a)=>Math.Max(-6,Math.Min(6,(Standard(a.id)-a.price)/4));
    static int Pump(MarketAsset a)=>Spillway.Run?.DemandDue(a.id,state.layer)==true?10:0;
    static int ClinicPressure(MarketAsset a)=>a.id!="glue"?0:
        state.clinic==2 && state.deliveredAt==Layer?-6:
        Layer>=4 && Layer<=7 && a.units>=2 && state.clinic!=2?5:0;
    static int Bias(MarketAsset a)=>Math.Max(-11,Math.Min(11,
        News(a)+Pull(a)+Pump(a)+ClinicPressure(a)+a.pending));
    static string Factor(MarketAsset a)
    {
        var parts=new List<string>();
        if(a.pending!=0)parts.Add(a.pending>0?"破损减产":a.pending==-10?"回收增产":"常规到货");
        if(Pump(a)!=0)parts.Add("泵房采购");
        if(ClinicPressure(a)!=0)parts.Add(ClinicPressure(a)<0?"医务室收货":"囤胶缺货");
        if(News(a)!=0)parts.Add(News(a)>0?"急购":"到货");
        if(parts.Count==0 && Math.Abs(Pull(a))>=3)parts.Add(Pull(a)>0?"低价补库":"高价减购");
        return parts.Count==0?"库存平稳":string.Join("、",parts);
    }
    public static string Outlook(MarketAsset a)
    {
        if(Layer>=LastFloor)return "进入最终战后不再开市";
        int b=Bias(a);
        return Factor(a)+"    ·    "+(b<=-3?"偏跌":b>=3?"偏涨":"方向未明")+"，到货量未定";
    }
    public static string Intel(MarketAsset a,bool doctor)
    {
        string prefix=doctor?"解剖记录":"清运记录";
        if(Layer>=LastFloor)return "本班最后一次开市";
        bool known=doctor?a.id!="ore":a.id=="ore";
        if(!known)return prefix+"    /    暂无该品种的入库记录";
        int n=Arrival(a.id,Layer+1);
        return prefix+"    /    "+(n<-6?"运抵的货比往常多":n>6?"运抵的货比往常少":"到货量接近平日");
    }
    // 0 unsigned, 1 fixed price, 2 delivered, 3 missed, 4 withheld.
    public static int Clinic=>state.clinic;
    public const int SigningCost=8, ContractPrice=92, EmergencyPrice=55;
    public static int Bid=>state.clinic==1?ContractPrice:EmergencyPrice;
    public static string PriceTag(MarketAsset a)
    {
        string product=a.id=="glue"?"热饮":a.id=="moth"?"卡牌":"遗物和第二次整备";
        int shift=Offset(a.id);
        return product+(shift==0?"原价":shift>0?"贵 "+shift+" 点":"便宜 "+(-shift)+" 点");
    }
    public static string Letter=>state.clinic==2?"医务室把裂开的育儿箱封好了。那只小手，终于能松开夹子了。":
        state.clinic==4?"胶料压在仓里。护士拆下自己的雨靴，补上了最后一只育儿箱。":
        state.clinic==3?"约好的胶没到。医务室熄了半排灯，把幼体挪到还完好的箱子里。":"";
    public static string Postscript=>state.clinic==2?"医务室来信    /    今晚，十二只幼体都活下来了。":
        state.clinic==3?"医务室来信    /    空下来的那排育儿箱，一直没再亮。":
        state.clinic==4?"医务室来信    /    仓单上写着有货，病房里却只剩下雨靴。":"";

    public static bool ClinicTrade()
    {
        var gm=GameManager.Instance;
        var glue=Find("glue");
        if(!ready || gm==null || glue==null || !Spillway.Window)return false;
        int old=state.clinic, cash=gm.currentGold, basis=glue.longCost, units=glue.units;
        if(old==0 && Layer>=2 && Layer<=5 && cash>=SigningCost)
        {
            gm.currentGold-=SigningCost;
            state.clinic=1;
        }
        else if((old==0 || old==1) && (Layer==6 || Layer==7) && units>0)
        {
            gm.currentGold+=Bid;
            glue.ReduceLong(1);glue.units--;
            state.clinic=2;state.deliveredAt=Layer;
        }
        else return false;
        if(SaveSystem.SaveTrade(cash))return true;
        state.clinic=old;state.deliveredAt=0;
        gm.currentGold=cash;glue.units=units;glue.longCost=basis;
        return false;
    }

    private static void AdvanceOneLayer()
    {
        var gm=GameManager.Instance;
        int balance=gm!=null?gm.currentGold:0;
        state.settlement="";
        if(Layer>=4 && Layer<=7 && state.clinic<2 && Find("glue").units>=2)state.heldDays++;
        foreach(var a in state.assets)
        {
            int delivery=Arrival(a.id,state.layer+1);
            int pct=Math.Max(-24,Math.Min(24,Bias(a)+delivery));
            var bar=new MarketBar(state.layer+1,a.price);
            a.last=Factor(a)+"  ·  "+(delivery<-6?"货车满载":delivery>6?"到货不足":"正常到货");
            a.price=Mathf.Max(1,Mathf.RoundToInt(a.price*(100+pct)/100f));
            bar.Tick(a.price);
            a.bars.Add(bar);
            a.layerStartPrice=a.price;
            a.pending=0;
            a.kills=0;
            if(a.units>=0)continue;
            int change=a.frozen+a.units*a.price;
            state.settlement+=a.name+"平仓 "+Signed(change-a.margin)+" 点    ";
            balance+=change;
            a.units=a.frozen=a.margin=0;
        }
        if(gm==null)return;
        if(Layer==7)
        {
            if(state.clinic==2)
            {
                if(gm.water!=null && !gm.water.HasKey)gm.water.keyFloor=8;
                gm.currentPlayerHp=Math.Min(gm.playerMaxHp,gm.currentPlayerHp+6);
            }
            else if(state.heldDays>=2)state.clinic=4;
            else if(state.clinic==1)state.clinic=3;
        }
        // Old saves may still contain uncollateralized shorts.
        foreach(var a in state.assets)
        {
            while(balance<0 && a.units>0)
            {
                a.ReduceLong(1);a.units--;
                balance+=a.price;
            }
        }
        gm.currentGold=Mathf.Max(0,balance);
    }

    public static MarketAsset Find(string id)
    {
        if (!ready || state.assets == null) return null;
        for (int i = 0; i < state.assets.Count; i++)
            if (state.assets[i].id == id) return state.assets[i];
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
        if (units > MaxLongUnits - a.units) return false;

        int cover = Mathf.Min(units, Mathf.Max(0, -a.units));
        int release = cover == 0 ? 0 : a.frozen * cover / -a.units;
        int cost = a.price * units - release;
        if (gm.currentGold < cost) return false;

        gm.currentGold -= cost;
        if(cover>0)a.margin-=a.margin*cover/(-a.units);
        a.frozen -= release;
        a.AddPurchase(units - cover);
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
        if(units>a.units && (!CanOpenShort || a.units-units < -ShortLimit))return false;

        int sold = Mathf.Min(units, Mathf.Max(0, a.units));
        int income = a.price * sold;
        int deposit=Margin(a)*(units-sold);
        if(gm.currentGold+income<deposit)return false;
        a.margin+=deposit;
        a.frozen+=a.price*(units-sold)+deposit;
        gm.currentGold+=income-deposit;
        a.ReduceLong(sold);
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

        return TryBuy(id, -a.units);
    }

    public static int Frozen()
    {
        int value = 0;
        if (ready) foreach (var a in state.assets) value += a.frozen;
        return value;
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

    /// <summary>净资产 = 可用现金 + 冻结款 + 持仓市值。这就是"你这局现在值多少"。</summary>
    public static int TotalEquity()
    {
        GameManager gm = GameManager.Instance;
        int cash = gm != null ? gm.currentGold : 0;
        return cash + Frozen() + PositionValue();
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

    // 公告代表订单方向，实际涨跌还受到回收、库存和到货量的影响。
    private static readonly MarketEvent[] Events =
    {
        new MarketEvent { assetId="glue",pct=-6,text="冷库断电，密封胶急售" },
        new MarketEvent { assetId="glue",pct=7,text="医务室加订封口胶" },
        new MarketEvent { assetId="ore",pct=-7,text="旧轨拆完，废矿入库" },
        new MarketEvent { assetId="ore",pct=7,text="末站加订六道闸门" },
        new MarketEvent { assetId="moth",pct=-6,text="滤网回收，蛾粉到仓" },
        new MarketEvent { assetId="moth",pct=7,text="夜班灯厂复工收粉" },
    };

    /// <summary>按「地图种子 + 层号」摇一条公告。同一张图同一层永远是同一条，读档不会换。</summary>
    private static MarketAnnounce RollAnnounce(int layer)
    {
        MarketAnnounce a = new MarketAnnounce();
        SeededRandom r = new SeededRandom(unchecked(state.seed * 73856093 + layer * 19349663));
        if (r.Next(100) < 20) return a;

        MarketEvent e = Events[r.Next(Events.Length)];
        a.assetId = e.assetId;
        a.deltaPct = e.pct;
        a.text = e.text;
        return a;
    }
}
