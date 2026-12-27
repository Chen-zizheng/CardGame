using System;
using System.Collections.Generic;

namespace CardCombat
{
    /// <summary>
    /// 遗物：跨战斗保留的被动。和职业被动不一样，职业被动是"你是谁"，
    /// 遗物是"这一局你捡到了什么"，所以它必须能被存档带走、也能被命令行模拟器算胜率。
    /// </summary>
    public sealed class RelicDef
    {
        public string Id;
        public string Name;
        public string Desc;
        public string Route, Tag;
        public string Note;  // 只在图鉴里展开的物件来历
        public int Flag;
    }

    public static partial class RelicLibrary
    {
        public const string Stopwatch = "stopwatch";
        public const string Gloves = "gloves";
        public const string Bucket = "bucket";
        public const string Mask = "mask";
        public const string Neon = "neon";
        public const string Invoice = "invoice";

        public const int FlagStopwatch = 1 << 0;
        public const int FlagGloves = 1 << 1;
        public const int FlagBucket = 1 << 2;
        public const int FlagMask = 1 << 3;
        public const int FlagNeon = 1 << 4;
        public const int FlagInvoice = 1 << 5;

        /// <summary>结算单每点剩余灵能换多少补给点。</summary>
        public const int InvoiceGoldPerEnergy = 3;

        public static readonly RelicDef[] All =
        {
            new RelicDef { Id = Stopwatch, Route="重锤", Tag="长攻击", Name = "秒表", Note = "表背上刻着「代班用」。分针只能往回拨。", Flag = FlagStopwatch,
                Desc = "每战首张长攻击缩短 1 格。" },
            new RelicDef { Id = Gloves, Route="盾反", Tag="格挡", Name = "橡胶手套", Note = "领料单上，左手七只，右手一只。库管核过两遍。", Flag = FlagGloves,
                Desc = "格挡牌每格的格挡值 +2。" },
            new RelicDef { Id = Bucket, Route="回收", Tag="清运", Name = "拖把桶", Note = "桶底一圈小脚印。它走得慢，偶尔还要停下来等谁。", Flag = FlagBucket,
                Desc = "格挡有余回 1 灵能。有 8 点废料时，清运提前一格可截击，过载时保留伤害。" },
            new RelicDef { Id = Mask, Route="追猎", Tag="通用", Name = "防毒面具", Note = "滤罐上写着「茉莉花」。里面真有一小包干花。", Flag = FlagMask,
                Desc = "每场首次受到敌方伤害时抵消最多 5 点，不占时间格。" },
            new RelicDef { Id = Neon, Route="连刺", Tag="多段", Name = "霓虹灯牌", Note = "原来挂在食堂门口。六年了，「今日有鱼」还亮着。", Flag = FlagNeon,
                Desc = "多段攻击每段伤害 +1。" },
            new RelicDef { Id = Invoice, Route="残响", Tag="通用", Name = "结算单", Note = "末行小字印着「如对本人收购价有异议，请于生前提出」。", Flag = FlagInvoice,
                Desc = "战斗胜利后，每剩 1 点灵能，获得 " + InvoiceGoldPerEnergy + " 补给点。" },
            new RelicDef { Id=Brace, Name="延展盾", Desc="格挡牌多挡 1 格。", Flag=FlagBrace, Route="盾反", Tag="格挡" },
            new RelicDef { Id=Counter, Name="刺盾", Desc="完全挡住一击，反伤 5 点。", Flag=FlagCounter, Route="盾反", Tag="格挡" },
            new RelicDef { Id=Scavenge, Name="拾荒磁铁", Desc="格挡回收时，多得 2 点废料。", Flag=FlagScavenge, Route="回收", Tag="格挡" },
            new RelicDef { Id=Stock, Name="储料箱", Desc="铸盾挡 18。废料上限 +15，超出 30 自动抵伤。", Flag=FlagStock, Route="回收", Tag="回收" },
            new RelicDef { Id=Interrupt, Name="卸力刃", Desc="卸力打断敌招时，造成 7 点伤害。", Flag=FlagInterrupt, Route="通用", Tag="卸力" },
            new RelicDef { Id=Tempo, Name="节拍器", Desc="每打出一张牌，获得 1 点废料。", Flag=FlagTempo, Route="回收", Tag="回收" },
            new RelicDef { Id=Light, Name="轻羽", Desc="只占 1 格的攻击伤害 +2。", Flag=FlagLight, Route="快攻", Tag="短牌" },
            new RelicDef { Id=Multi, Name="三棱针", Desc="多段攻击每段伤害 +1。", Flag=FlagMulti, Route="连刺", Tag="多段" },
            new RelicDef { Id=Echo, Name="音叉", Desc="用牌抽到新牌后，下次攻击首段 +4。", Flag=FlagEcho, Route="残响", Tag="抽牌" },
            new RelicDef { Id=Read, Name="义眼", Desc="每战首张需要灵能的牌免费。", Flag=FlagRead, Route="通用", Tag="灵能" },
            new RelicDef { Id=Sprint, Name="疾走靴", Desc="连续打出两张 1 格牌，回复 2 生命。", Flag=FlagSprint, Route="快攻", Tag="短牌" },
            new RelicDef { Id=Piston, Name="反冲活塞", Desc="完全格挡后，接下来 3 格内首次命中伤害 +4。", Flag=FlagPiston, Route="盾反", Tag="格挡" },
            new RelicDef { Id=Tank, Name="回流罐", Desc="清运消耗至少 8 点废料，返还 3 点。下次长攻击缩短 1 格。", Flag=FlagTank, Route="回收", Tag="清运" },
            new RelicDef { Id=Anvil, Name="落锤", Desc="原本至少 3 格的单段攻击，伤害 +5。", Flag=FlagAnvil, Route="重锤", Tag="长攻击" },
            new RelicDef { Id=Spool, Name="缝合线", Desc="多段攻击收招时，额外叠 1 层标记。", Flag=FlagSpool, Route="连刺", Tag="多段" },
            new RelicDef { Id=Lens, Name="猎镜", Desc="一次引爆至少 3 层标记，抽 1 张牌。", Flag=FlagLens, Route="追猎", Tag="引爆" },
            new RelicDef { Id=Bell, Name="回声铃", Desc="敌招命中前 2 格内打出残影，复制伤害额外 +5。", Flag=FlagBell, Route="残响", Tag="残影" },
            new RelicDef { Id=Glass, Name="逆流沙漏", Desc="用卸力打断敌招，抽 1 张牌。", Flag=FlagGlass, Route="通用", Tag="卸力" },
        };

        public static RelicDef Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Length; i++) if (All[i].Id == id) return All[i];
            return null;
        }

        public static bool Has(int mask, int flag)
        {
            return (mask & flag) != 0;
        }

        public static int MaskOf(IList<string> ids)
        {
            int mask = 0;
            if (ids == null) return 0;
            for (int i = 0; i < ids.Count; i++)
            {
                RelicDef d = Get(ids[i]);
                if (d != null) mask |= d.Flag;
            }
            return mask;
        }

    }
}
