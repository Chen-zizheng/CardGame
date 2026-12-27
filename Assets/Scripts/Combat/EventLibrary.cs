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
        public bool StyleCard;
        public string AddCard;    // 往牌组里塞一张牌（CardLibrary 的 id）
        public int RemoveCount;   // 优先移除未强化的「普通攻击」，没有时随机移除，至少留一张
        public bool GiveRelic;    // 随机拿一件还没有的遗物；拿满了折算成补给点
        public int UpgradeCount;  // 随机强化 N 张还没强化过的牌（和篝火第三选同一套规则）
        public string Result;     // 选完之后显示的那一行

        public EventChoice(string label, string hint, string result)
        {
            Label = label; Hint = hint; Result = result;
        }
    }

    /// <summary>一个遭遇。正文用 2~4 短行，读起来像一句叙述而不是设定集。</summary>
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
    /// 独立事件，顺序随机。每次遇见都应当能独立读懂。
    ///
    /// 规矩：
    ///   1. 每个选项的代价和收益都写在 Hint 里，不玩"看起来很好其实很坑"。
    ///   2. 每个事件都留一条不扣生命的路。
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
        public const string Press = "press", Auction = "auction";

        public static readonly EventDef[] All =
        {
            new EventDef(Press, "事件 · 印刷间", "最后一张底片",
                "印刷机咬住了你的袖口。玻璃盖下，一张牌正在显影。\n值班员抬头看了你一眼。「印完这张就停电。」",
                new EventChoice("用血定影", "生命 -8 · 获得本流派的强化牌", "滚筒转了半圈。还没晾干的牌上，有你的掌纹。")
                { Hp=8, StyleCard=true },
                new EventChoice("翻印旧牌", "随机强化 2 张未强化的牌", "机器吐出旧牌。背面的折痕也一起印上去了。")
                { UpgradeCount=2 },
                new EventChoice("把袖子剪下来", "回复 24 点生命", "值班员从抽屉里翻出针线，顺便替你把伤口缝了。")
                { Heal=24 }
            ),
            new EventDef(Auction, "事件 · 失物拍卖", "无人认领",
                "台上有只不停跳动的提箱，提手上系着你的号码牌。\n拍卖员落锤前，箱子从里面敲了三下。",
                new EventChoice("认领提箱", "生命 -12 · 自选 1 件遗物，无适用遗物则 +80 补给", "箱口咬破手指，满意地松了锁。")
                { Hp=12, GiveRelic=true },
                new EventChoice("把号码牌卖给后排", "补给点 +90", "收钱时你才发现，后排坐着另一个你。")
                { Gold=90 },
                new EventChoice("把箱子放回水里", "生命上限和当前生命各 +18", "提箱游向深处。你的心跳慢慢跟上了它的拍子。")
                { MaxHp=18 }
            ),
            new EventDef(Specimen, "事件 · 培育槽", "先伸哪只手",
                "你去擦玻璃上的水印，里面也伸来一只手，跟着你擦。\n你换了只手。它犹豫了一下，费劲地把输液管绕到背后。",
                new EventChoice("卖一管自己的血", "生命 -8 · 补给点 +60", "你一手接钱，一手按着针眼。它也按住同一个地方。两团红雾同时从指缝间散开。")
                { Hp = 8, Gold = 60 },
                new EventChoice("接上输液管", "回复 22 点生命 · 获得「普通攻击」", "它熟练地替你把滴速调慢了。等你抬头，它已经把棉球贴在了玻璃上。")
                { Heal = 22, AddCard = CardLibrary.Basic },
                new EventChoice("陪它把玻璃擦完", "无消耗 · 无奖励", "你俩忙了半天。最后那道印子夹在两层玻璃中间。")
            ),

            new EventDef(Scale, "事件 · 称重站", "请把随身物品放回身上",
                "秤旁的收费表分两栏。货物按斤，人按趟。\n值班员在两栏之间又画了一条窄缝，写着「自己走上来的货物」。",
                new EventChoice("按第三栏过秤", "生命上限和当前生命各 +16", "秤台两侧的夹板合拢，把你的肩膀压得生疼。磅单上印着「宜散养」。")
                { MaxHp = 16 },
                new EventChoice("拿一张牌抵运费", "移除 1 张牌，优先普通攻击 · 补给点 +40", "机器把牌卷了进去，找回一把零钱。收据上写着「已卸下一人」。")
                { RemoveCount = 1, Gold = 40 },
                new EventChoice("替它校准空秤", "补给点 +25", "你从秤底请出来一只打盹的史莱姆。它把睡热的几枚硬币留给了你。")
                { Gold = 25 }
            ),

            new EventDef(Stash, "事件 · 通风口", "晚饭在老地方",
                "一只旧饭盒卡在百叶窗后。两张饭票，半块点心，一副磨白了边的纸牌。\n盒盖上有两行字。「今晚不等你了。」「那你给我留半块。」",
                new EventChoice("连饭盒一起收走", "补给点 +75 · 获得「普通攻击」", "盒底刻着回收价。你合上盖子，才发现那副牌里多了一张用饭票补的。")
                { Gold = 75, AddCard = CardLibrary.Basic },
                new EventChoice("只拿一张饭票", "补给点 +48", "背面有人用铅笔画了一幅去食堂的地图，还特意标了哪扇窗肯多给一勺。")
                { Gold = 48 },
                new EventChoice("拿张牌换那半块点心", "移除 1 张牌，优先普通攻击 · 回复 12 点生命", "点心里有一整颗咸蛋黄。分点心的人让刀拐了个弯，把它留在了这一半。")
                { RemoveCount = 1, Heal = 12 }
            ),

            new EventDef(Molt, "事件 · 蜕壳间", "换季",
                "一排空壳挂在更衣室里，衣架上标着肩宽和臂数。\n最边上一件还在滴水。袖口缝短了两寸，针脚很眼熟。",
                new EventChoice("试穿湿的那件", "生命上限和当前生命各 +22 · 获得「普通攻击」", "你朝镜子抬了抬手。多出来的那只手很有礼貌，替你把门带上了。")
                { MaxHp = 22, AddCard = CardLibrary.Basic },
                new EventChoice("拿旧壳生火取暖", "回复 18 点生命", "壳一烤就卷起来，满屋都是晒过的被子的味道。你在长凳上睡过了一次换班铃。")
                { Heal = 18 },
                new EventChoice("剥下壳里的银衬", "生命 -6 · 补给点 +55", "银衬割破了指尖。收购机把钱打进你的账户，顺便注销了缝在领口的那个工号。")
                { Hp = 6, Gold = 55 }
            ),

            new EventDef(Voice, "事件 · 广播室", "失物招领",
                "「请捡到一副嗓子的同事，送到广播室来。」\n播音员清了清嗓子。你喉咙里也跟着一痒。",
                new EventChoice("对着话筒说「在这儿」", "自选 1 件遗物，无适用遗物则 +80 补给", "扬声器用你的声音道了声谢。招领柜弹开一格，里面那份谢礼已经存了六年。")
                { GiveRelic = true },
                new EventChoice("替它再播一遍", "回复 14 点生命 · 补给点 +18", "念完最后一个字，一杯热水和一份代班费从窗口推了出来。水里还泡着胖大海。")
                { Heal = 14, Gold = 18 },
                new EventChoice("试试能唱多高", "生命上限和当前生命各 +16", "唱到第三个音，走廊里的玻璃一起响了。第四个音你没唱上去。那副嗓子替你唱了。")
                { MaxHp = 16 }
            ),

            new EventDef(Queue, "事件 · 夜间窗口", "前面还有三位",
                "队尾的鳞蛾递给你一张号票。它前面是两件挂在椅背上的大衣。\n「都去上厕所了。」它说，「我替他们看着。」",
                new EventChoice("挤到窗口取件", "生命 -10 · 自选 1 件遗物，无适用遗物则 +80 补给", "一只袖子绊倒了你。你抱着领到的包裹爬起来，两件大衣已经换了个座，挨得紧紧的。")
                { Hp = 10, GiveRelic = true },
                new EventChoice("替鳞蛾看一会儿", "回复 16 点生命 · 补给点 +20", "它回来时给你带了热汤和跑腿费。你俩坐在一块儿，把两件大衣的汤也喝了。")
                { Heal = 16, Gold = 20 },
                new EventChoice("把号票还给它", "无消耗 · 无奖励", "「你也去啊？」它往旁边挪了挪，给你的外套腾出地方。")
            ),

            new EventDef(Ledger, "事件 · 财务室", "家属栏",
                "你翻到自己的住院账。床位费、伙食费、玻璃更换费，都有人结过了。\n家属签名的位置，按着一枚小小的吸盘印。",
                new EventChoice("补签自费单", "生命上限和当前生命各 +20", "护士把你的腕带翻了个面。背面原先写着「样本」，现在改成了「本人」。")
                { MaxHp = 20 },
                new EventChoice("押一张牌替下一床结账", "移除 1 张牌，优先普通攻击 · 回复 26 点生命", "墙那头响了一声。广播通知七床免于拆分，按原样送回病房。")
                { RemoveCount = 1, Heal = 26 },
                new EventChoice("把票据夹回原处", "无消耗 · 无奖励", "收据背面有一张探视证。每天只准来一次，六年里它只缺了两天。")
            ),

            new EventDef(Shelf, "事件 · 标本架", "七号外出",
                "第七个罐子不在架上。空位前压着一张借条，归还日期改了六次。\n旁边六个罐子里，各有一张朝门口转去的脸。",
                new EventChoice("把六号送去估价", "生命 -7 · 补给点 +70", "六号隔着裂口咬了你一口。估价员把价钱往上调了两档，在单子上勾了「活泼」。")
                { Hp = 7, Gold = 70 },
                new EventChoice("给七号留张牌", "移除 1 张牌，优先普通攻击 · 生命上限和当前生命各 +14", "你刚写下「我来过」，六只手就贴上了玻璃。你又把那张牌翻过来，挨个儿替它们签了名。")
                { RemoveCount = 1, MaxHp = 14 },
                new EventChoice("坐下陪它们等一会儿", "回复 10 点生命", "你随口吹了两句。第三句从六个罐子里传出来，快慢不一，倒是一个音都没错。")
                { Heal = 10 }
            ),

            new EventDef(Drain, "事件 · 排水口", "一尾红鲤鱼",
                "排水沟里漂来一条红纸鱼，逆着水游。鱼肚子下头压着一卷补给券。\n又拐过来一条，背上歪歪扭扭写着「楼上收得到吗」。",
                new EventChoice("伸手拦下第一条", "生命 -11 · 补给点 +85", "鱼鳞把你的手掌划成了格子。那卷券里夹了张小票，写着「给楼上买双雨鞋」。")
                { Hp = 11, Gold = 85 },
                new EventChoice("用一张牌折条鱼回信", "移除 1 张牌，优先普通攻击 · 生命上限和当前生命各 +14", "你写了个「能」。水面静了一会儿，整条沟里都挤满了红鱼。")
                { RemoveCount = 1, MaxHp = 14 },
                new EventChoice("把拦网往上提一寸", "无消耗 · 无奖励", "鱼群从缝里钻过去。排在最后的那条拖着两只比它大得多的纸鞋。")
            ),

            new EventDef(Lamp, "事件 · 应急灯", "今晚放映",
                "灯罩里住了一窝小蛾子。它们轮流爬到灯芯前，在墙上演皮影戏。\n演到大船快沉的时候，灯开始闪。有人在后排小声骂了一句。",
                new EventChoice("取下发热的旧电池", "回复 5 点生命 · 补给点 +50", "你把旧电池揣进怀里暖手。灯灭了。黑暗里，领头的那只蛾子接着讲完了后半场。")
                { Heal = 5, Gold = 50 },
                new EventChoice("踩住漏电的接头", "生命上限和当前生命各 +16", "鞋底麻了半天。灯总算稳住，大船靠了岸。散场时，它们特地给你亮了一段路。")
                { MaxHp = 16 },
                new EventChoice("站到后排看完", "无消耗 · 无奖励", "船长一出场你就认出了它。前半场演冰山的也是它。")
            ),

            new EventDef(Hatch, "事件 · 孵化池", "第一眼",
                "池边的告示写着「幼体会跟随睁眼后见到的第一个东西」。\n一只拖把桶歪歪扭扭地往前滑，后面跟了长长一队。",
                new EventChoice("抱起掉队的那只", "生命上限和当前生命各 +18", "它的小爪子紧紧勾进你的袖口。拐过两个弯，你听见自己也开始学拖把桶吱呀吱呀地响。")
                { MaxHp = 18 },
                new EventChoice("把牌塞进轮轴，推它们回池边", "移除 1 张牌，优先普通攻击 · 回复 26 点生命", "轮子不晃了。你搭了半程便车，到站时，所有小家伙都跟着你说了声「谢谢」。")
                { Heal = 26, RemoveCount = 1 },
                new EventChoice("给拖把桶开门", "补给点 +40", "最后一只过了门槛，计数器吐出一张托运单。收款人那一栏，拖把桶替你盖了个圆印。")
                { Gold = 40 }
            ),

            new EventDef(Table, "事件 · 手术室", "会怕疼的手术台",
                "你放下包，手术台猛地缩了一下。\n墙上贴着一张术前须知。第一条，手要搓热。第二条，先告诉它你要做什么。",
                new EventChoice("说声「借过」，躺上去", "生命上限和当前生命各 +20", "缝到一半，你疼得抓紧了床沿。台子也疼，你们约好数到三就一起松手。")
                { MaxHp = 20 },
                new EventChoice("拆下卡住它的旧夹具", "生命 -6 · 自选 1 件遗物，无适用遗物则 +80 补给", "最后一颗螺丝崩在你手背上。台子舒展开四条腿，从枕头底下拱出一份谢礼。")
                { GiveRelic = true, Hp = 6 },
                new EventChoice("搓热手，摸摸它", "无消耗 · 无奖励", "你走到门口，听见四只脚轮轻轻滚了几圈。它把你送到了门边。")
            ),

            new EventDef(Roster, "事件 · 值班室", "替我看一下锅",
                "值班表下压着一张便条。「水开了浇点凉水，我去接个电话。」\n锅里的饺子已经大得快要翻不动了。游丝正费力地拧开第四瓶水。",
                new EventChoice("垫张牌，端锅下灶", "移除 1 张牌，优先普通攻击 · 回复 22 点生命", "锅底烫穿了那张牌。游丝把饺子捞出来分你一半，又替接电话的那位扣好一碗。")
                { RemoveCount = 1, Heal = 22 },
                new EventChoice("接过围裙值夜班", "生命 -9 · 补给点 +70", "你包了一夜饺子，腰都直不起来。发工钱的时候，游丝郑重地问你明晚还来不来。")
                { Hp = 9, Gold = 70 },
                new EventChoice("把火调小", "无消耗 · 无奖励", "你走出好远，才听见值班室里有人喊「我接完了，谁把饺子煮成这样？」")
            ),

            new EventDef(Echo, "事件 · 回声井", "楼上的天气",
                "你往井里丢了颗螺帽。过了一会儿，井底传来一个小心翼翼的声音。\n「刚才那一滴，算大雨还是小雨？」",
                new EventChoice("给它学一场大雨", "回复 18 点生命", "你用十根手指敲铁皮，敲得胳膊发酸。井底有人跟着敲了个响雷，把你们俩都吓了一跳。")
                { Heal = 18 },
                new EventChoice("递一张牌给它挡雨", "随机强化 1 张牌，均已强化则无变化", "它把牌还给你时，正反两面都仔细上过蜡。「你在上面，比我用得着。」")
                { UpgradeCount = 1 },
                new EventChoice("告诉它那是颗螺帽", "无消耗 · 无奖励", "「哦。」你刚要走，它又问，「那明天呢？」")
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
        public static EventDef ForFloor(int floor, IRandom rng, IList<string> happened)
        {
            var ids = floor <= 3 ? new[] { Roster, Queue, Ledger, Voice, Scale, Lamp }
                    : floor <= 6 ? new[] { Specimen, Hatch, Molt, Shelf, Scale, Lamp }
                    : floor <= 17 ? new[] { Press, Shelf, Voice, Stash, Molt, Ledger, Hatch, Specimen, Queue }
                    : new[] { Auction, Press, Table, Drain, Roster, Lamp, Echo, Scale, Stash };
            var pool = new List<string>();
            foreach (var id in ids)
                if (happened == null || !happened.Contains(id)) pool.Add(id);
            return pool.Count == 0 ? Roll(rng, happened) : Get(pool[rng.Next(pool.Count)]);
        }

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
