using System.Collections.Generic;

namespace CardCombat
{
    /// <summary>
    /// 事件里的一个选项。
    ///
    /// 全部是"数值字段"而不是行为：事件是手写的数据表，后果由 UI 层
    /// （EventPanel）逐项套到 GameManager 上。这样这套表既能在游戏里跑，
    /// 也能被 headless 台子直接读出来算期望收益，不用起 Unity。
    /// </summary>
    public sealed class EventChoice
    {
        public string Label;      // 按钮主文：一行，动词开头
        public string Hint;       // 按钮下面那行，把后果直接写清楚（不给惊喜）
        public int Heal;          // 回血
        public int Hp;            // 直接扣血（保底留 1 点，不会因为一个事件直接死）
        public int Gold;          // 补给点增减
        public int MaxHp;         // 最大生命增减（涨的时候当前血跟着涨）
        public string AddCard;    // 往牌组里塞一张牌（CardLibrary 的 id）
        public int RemoveCount;   // 随机删 N 张基础牌（优先「普通攻击」，删不动就删任意一张）
        public bool GiveRelic;    // 随机拿一件还没有的遗物；拿满了折算成补给点
        public int UpgradeCount;  // 随机强化 N 张还没强化过的牌（和篝火第三选同一套规则）
        public string Result;     // 选完之后显示的那一行

        public EventChoice(string label, string hint, string result)
        {
            Label = label; Hint = hint; Result = result;
        }
    }

    /// <summary>一个遭遇。身体文案是 2~4 短行，读起来像一句叙述而不是设定集。</summary>
    public sealed class EventDef
    {
        public string Id;
        public string Kicker;   // 「事件 · 培育槽」这种小标
        public string Title;
        public string Body;
        public EventChoice[] Choices;

        public EventDef(string id, string kicker, string title, string body, params EventChoice[] choices)
        {
            Id = id; Kicker = kicker; Title = title; Body = body; Choices = choices;
        }
    }

    /// <summary>
    /// 手写的十四个事件（一局能碰到 2~3 个，同一局不重复，读完十四个才开始重复）。
    ///
    /// 规矩：
    ///   1. 每个选项的代价和收益都写在 Hint 里，不玩"看起来很好其实很坑"。
    ///   2. 至少留一个"什么都不做"的出口 —— 玩家手里血少的时候要有路可走。
    ///   3. 后果只用已有的系统（血、钱、牌组、遗物），不新增资源。
    /// </summary>
    public static class EventLibrary
    {
        public const string Specimen = "specimen";
        public const string Scale = "scale";
        public const string Stash = "stash";
        public const string Molt = "molt";
        public const string Voice = "voice";
        public const string Queue = "queue";
        public const string Ledger = "ledger";
        public const string Shelf = "shelf";
        public const string Drain = "drain";
        public const string Lamp = "lamp";
        public const string Hatch = "hatch";
        public const string Table = "table";
        public const string Roster = "roster";
        public const string Echo = "echo";

        public static readonly EventDef[] All =
        {
            new EventDef(Specimen, "事件 · 培育槽", "槽里的东西还活着",
                "培育槽里还有个活的东西，手掌贴在玻璃上，比你的小一圈。\n" +
                "管子一抽回去，它就安静一会儿，然后再把手贴上来。",
                new EventChoice("抽一管血", "生命 -8 · 补给点 +60", "你抽了一管血，血是热的。它没有挣扎，只是看着你做完。")
                { Hp = 8, Gold = 60 },
                new EventChoice("把管子接回自己身上", "生命 +22 · 牌组 +「普通攻击」", "液体输进身体，你缓了过来，心跳比之前快了一点。")
                { Heal = 22, AddCard = CardLibrary.Basic },
                new EventChoice("不管它，继续往下", "什么都不会发生", "你没管它，继续往下走。抽气声还在身后。")
            ),

            new EventDef(Scale, "事件 · 称重站", "一台还在工作的旧秤",
                "一台旧秤还在工作，托盘上有层干掉的东西，屏幕没归零。\n" +
                "旁边贴着手写的纸条：轻的往下走，重的留下来。",
                new EventChoice("站上去", "生命上限 +8 · 生命 -14", "数字停在你的体重上，停了两秒，往下掉了三格。你下来时觉得轻了些，也虚了些。")
                { MaxHp = 8, Hp = 14 },
                new EventChoice("把一张牌压上去", "随机删 1 张基础牌 · 补给点 +40", "牌被压成一张薄片，数字回了零。你的手感轻了一点。")
                { RemoveCount = 1, Gold = 40 },
                new EventChoice("记下那个数字就走", "补给点 +25", "你抄下那串数字就走了。它和你现在的体重差了两个整数。")
                { Gold = 25 }
            ),

            new EventDef(Stash, "事件 · 通风口", "有人在这里存过东西",
                "通风口后面塞着一个包，包带上的编号磨掉了一半。\n" +
                "是上一个走到这里的人留下的，他没再往下走。",
                new EventChoice("全部倒出来", "补给点 +75 · 牌组 +「普通攻击」", "包里最值钱的是一把没拆封的止血钳，其余都是些再也用不上的旧东西。")
                { Gold = 75, AddCard = CardLibrary.Basic },
                new EventChoice("只拿能带走的", "补给点 +48", "你拿了些能带走的，把包重新塞回去，压得比原来深。")
                { Gold = 48 },
                new EventChoice("留一张自己的牌给他", "随机删 1 张基础牌 · 生命 +12", "你留了一张自己的牌在包上。走的时候，心里松了一点。")
                { RemoveCount = 1, Heal = 12 }
            ),

            new EventDef(Molt, "事件 · 蜕壳", "它还立在那里",
                "通道中间立着一副半透明的壳，形状像人，关节比人多。\n" +
                "内壁很干净，它是自己走出来的，走得挺稳。",
                new EventChoice("钻进去试试", "生命上限 +10 · 牌组 +「普通攻击」", "壳比想象的窄。你钻出来时肩宽了一点，动作里多了点不属于自己的迟疑。")
                { MaxHp = 10, AddCard = CardLibrary.Basic },
                new EventChoice("烧掉它", "生命 +18", "火不大，烧了很久。你借着火烤干了外套，手指也暖了过来。")
                { Heal = 18 },
                new EventChoice("敲一块下来带走", "生命 -6 · 补给点 +55", "碎片装进罐子后一直轻轻发响。你手上被划了道口子。")
                { Hp = 6, Gold = 55 }
            ),

            new EventDef(Voice, "事件 · 广播", "有人在念你的编号",
                "头顶的格栅里有声音在念你的编号，念得不标准。\n" +
                "它停了停，像在等一个回答。",
                new EventChoice("回答它", "随机遗物 1 件（集齐则补给点 +80）", "你应了一声。格栅后面有东西放了下来，你没看清，只听见金属落地。")
                { GiveRelic = true },
                new EventChoice("捂住耳朵往下走", "生命 +14 · 补给点 +18", "你走远了，它还在念。你怀疑它念的不是编号，是个名字。")
                { Heal = 14, Gold = 18 },
                new EventChoice("用编号反问它是谁", "生命 -5 · 生命上限 +6", "它安静了。你耳朵里响了一声，身体像被拧正了什么。")
                { Hp = 5, MaxHp = 6 }
            ),

            new EventDef(Queue, "事件 · 排队", "前面还有三个人",
                "走廊里排着队，看不清脸，每个人手里都捏着一张牌。\n" +
                "队伍挪得很慢，没有一个人回头。",
                new EventChoice("插到最前面", "生命 -10 · 随机遗物 1 件（集齐则补给点 +80）", "你挤到最前面，拿走了那个人的东西。队伍没乱，只是少了一个人。")
                { Hp = 10, GiveRelic = true },
                new EventChoice("跟着排下去", "生命 +16 · 补给点 +20", "轮到你的时候窗口已经关了。你在长椅上睡了一觉，睡得很沉。")
                { Heal = 16, Gold = 20 },
                new EventChoice("数了数人数就走", "什么都不会发生", "你数了数，三个人，然后走了。")
            ),

            new EventDef(Ledger, "事件 · 账本", "这一页写着你还没付的东西",
                "桌上摊着账本，钢笔还是湿的。你的编号在最后一行，后面那栏空着。\n" +
                "再往下翻，是别人替你付掉的记录，一笔一笔全打了勾。",
                new EventChoice("把自己的名字划掉", "生命 -12 · 生命上限 +12", "你用力划掉自己的名字，纸破了。手背上多了一道同方向的旧疤。")
                { Hp = 12, MaxHp = 12 },
                new EventChoice("替下一个人付掉", "随机删 1 张基础牌 · 生命 +26", "你押上自己的牌，替下一个人付了。走出去时，账本自己翻了一页。")
                { RemoveCount = 1, Heal = 26 },
                new EventChoice("合上它", "什么都不会发生", "你合上账本，纸页粘了一下。你没再翻开。")
            ),

            new EventDef(Shelf, "事件 · 标本架", "第七个罐子是空的",
                "架子上排着六个罐子，标签朝外。第七个位置空着，落灰的形状很整齐。\n" +
                "罐子里的东西都朝着同一个方向，走廊的深处。",
                new EventChoice("拿走第六个罐子", "生命 -7 · 补给点 +70", "罐子在包里很轻。走到下一段你发现它在渗，渗出来的东西是温的。")
                { Hp = 7, Gold = 70 },
                new EventChoice("把第七个位置填上自己的东西", "随机删 1 张基础牌 · 生命上限 +8", "你放了张自己的牌进去，标签是你写的，字很丑。")
                { RemoveCount = 1, MaxHp = 8 },
                new EventChoice("按原样摆好就走", "生命 +10", "你把落灰抹平，按原样摆好就走了。手指上留了点白。")
                { Heal = 10 }
            ),

            new EventDef(Drain, "事件 · 排水口", "水是往回流的方向走的",
                "排水口没盖子，水在里面往回流，往上一层流。\n" +
                "上一层的东西泡在水里，转得很慢。",
                new EventChoice("伸手进去捞", "生命 -11 · 补给点 +85", "你捞上来一样湿的、热的、还在动的东西。按进袋子后它就不动了。")
                { Hp = 11, Gold = 85 },
                new EventChoice("把一张牌浸一下", "随机删 1 张基础牌 · 生命上限 +9", "牌沉下去又浮上来，字泡开了一半。你捞起来丢掉，手指凉了一下。")
                { RemoveCount = 1, MaxHp = 9 },
                new EventChoice("盖上井盖走", "什么都不会发生", "你盖上井盖走了。下面的转动声停了一拍，又接上了。")
            ),

            new EventDef(Lamp, "事件 · 应急灯", "它还亮着",
                "应急灯照着一小圈地面，光圈外面黑得很干净。\n" +
                "灯座侧面有道凹槽，尺寸和你手里的牌一样。",
                new EventChoice("掰下灯管带走", "生命 +5 · 补给点 +50", "灯管在包里一直温着。你走远后，身后那圈光才暗下去。")
                { Heal = 5, Gold = 50 },
                new EventChoice("关掉它再走", "生命上限 +7 · 生命 -9", "你关了灯。黑下来那一秒，你听见自己的呼吸在墙上撞了三次。")
                { MaxHp = 7, Hp = 9 },
                new EventChoice("绕开它", "什么都不会发生", "你贴着墙绕开那圈光，走远了眼睛才习惯。")
            ),

            new EventDef(Hatch, "事件 · 孵化池", "池子里还没有睁眼的东西",
                "池子里的东西还是软的，靠在一起。\n" +
                "你把手伸进去，它们让开一条缝，然后又合上。",
                new EventChoice("捞一只上来", "生命上限 +10 · 生命 -12", "它在你手臂里找到位置就不动了。之后你偶尔觉得它在里面翻身。")
                { MaxHp = 10, Hp = 12 },
                new EventChoice("把整池倒掉", "生命 +26 · 随机删 1 张基础牌", "你把整池倒掉，池底是干净的。手在裤子上擦了两遍，还是觉得黏。")
                { Heal = 26, RemoveCount = 1 },
                new EventChoice("盖上盖子走", "补给点 +40", "你压上盖子。下面轻轻顶了一下，就安静了。")
                { Gold = 40 }
            ),

            new EventDef(Table, "事件 · 手术台", "台子上还留着体温",
                "台面比手心温度高一点，中间凹下去一块，像有人侧躺过。\n" +
                "器械摆在旁边，整整齐齐，少了一把刀。",
                new EventChoice("躺上去，躺一会儿", "生命上限 +14 · 生命 -18", "你躺了一会儿，凹处刚好合上。起身时台面上留了你的形状。")
                { MaxHp = 14, Hp = 18 },
                new EventChoice("拿走台上剩下的工具", "随机遗物 1 件 · 生命 -6", "工具套进手里尺寸正好。你走出两步才想起回头看那把少掉的刀。")
                { GiveRelic = true, Hp = 6 },
                new EventChoice("关灯走", "什么都不会发生", "你关了灯走。台面还是温的，你没再摸第二次。")
            ),

            new EventDef(Roster, "事件 · 值班表", "还有三个名字没划掉",
                "墙上的值班表翻到最后一页，三个名字没划掉，笔迹一个比一个淡。\n" +
                "表下面挂着支笔，笔尖朝下，没人扶也不掉。",
                new EventChoice("划掉自己的名字", "随机删 1 张基础牌 · 生命 +22", "笔划过纸很顺。划完你确实轻了一点，像少背了件东西。")
                { RemoveCount = 1, Heal = 22 },
                new EventChoice("替它值一班", "生命 -9 · 补给点 +70", "那一班没有钟。你数着呼吸，数到七百多，天亮了。")
                { Hp = 9, Gold = 70 },
                new EventChoice("不动它，走", "什么都不会发生", "你没动它，走了。一路还在想那支笔为什么没掉。")
            ),

            new EventDef(Echo, "事件 · 回声井", "回音比你先到",
                "井口很窄。你朝下面喊了一个字，回音半路就把字还给了你，\n" +
                "比你说得更清楚，用的是它自己的嗓子。",
                new EventChoice("再朝下面喊一声", "生命 +18", "这一声它没还。声音一路沉下去，你胸口那口气才松了。")
                { Heal = 18 },
                new EventChoice("把一张牌丢下去", "随机强化 1 张牌", "牌落下去的时间比井深长。停在半空时，纸面上多了道刻痕。")
                { UpgradeCount = 1 },
                new EventChoice("捂住耳朵走", "什么都不会发生", "你捂着耳朵走了。那句回音还在后面等你，你没回头。")
            ),
        };

        public static EventDef Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id) return All[i];
            }
            return null;
        }

        /// <summary>
        /// 抽一个这一局还没出现过的事件。全出现过了就允许重复
        /// （10 层最多撞见 3~4 个事件格，5 个事件够用，但别在最后两层全是空白）。
        /// </summary>
        public static EventDef Roll(IRandom rng, IList<string> happened)
        {
            if (rng == null) rng = new SeededRandom(1);
            List<EventDef> pool = new List<EventDef>(All.Length);
            for (int i = 0; i < All.Length; i++)
            {
                if (happened != null && happened.Contains(All[i].Id)) continue;
                pool.Add(All[i]);
            }
            if (pool.Count == 0)
            {
                for (int i = 0; i < All.Length; i++) pool.Add(All[i]);
            }
            return pool[rng.Next(pool.Count)];
        }
    }
}
