using System;
using System.IO;
using UnityEngine;
using CardCombat;

// 独立于单局保存。每种生物有初遇、行为、两次清场、特殊应对四页记录。
public static class ObservationBook
{
    [Serializable] public sealed class Entry { public int visits, wins, pages; }
    [Serializable] private sealed class Book { public Entry[] entries; }
    static Book book;
    static string path => Path.Combine(Path.GetDirectoryName(SaveSystem.FilePath),"observations-v1.json");
    static int marks;
    static bool session;
    public static string Latest { get; private set; }

    public static Entry Get(int index)
    {
        if (book==null)
        {
            book = Read(path) ?? Read(path+".bak") ?? new Book();
            Array.Resize(ref book.entries,EnemyLibrary.Order.Length);
            for (int i=0;i<book.entries.Length;i++) if (book.entries[i]==null) book.entries[i]=new Entry();
        }
        return book.entries[index];
    }

    static Book Read(string file)
    {
        try
        {
            if (!File.Exists(file)) return null;
            var loaded=JsonUtility.FromJson<Book>(File.ReadAllText(file));
            return loaded!=null && loaded.entries!=null && loaded.entries.Length>0 ? loaded : null;
        }
        catch (Exception e) { Debug.LogWarning("观察档案读取失败 "+e.Message); return null; }
    }

    static void Write()
    {
        try
        {
            string temp=path+".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp,JsonUtility.ToJson(book));
            if (!File.Exists(path)) File.Move(temp,path);
            else File.Replace(temp,path,Read(path)==null ? null : path+".bak");
        }
        catch (Exception e) { Debug.LogWarning("观察档案保存失败 "+e.Message); }
    }

    public static int Count(int bits)
    {
        int n=0;
        for(int i=0;i<4;i++) if ((bits & (1<<i))!=0) n++;
        return n;
    }

    public static int Total()
    {
        int n=0;
        for(int i=0;i<EnemyLibrary.Order.Length;i++) n+=Count(Get(i).pages);
        return n;
    }

    public static void Begin(bool real)
    {
        Latest=null;
        marks=0;
        session=real;
    }

    public static void See(CombatSim sim,CombatEvent e)
    {
        if (!session) return;

        bool hurt=e.Kind==CombatEventKind.PlayerHurt;
        bool hit=e.Kind==CombatEventKind.EnemyHurt;
        bool stopped=e.Kind==CombatEventKind.Interrupted || e.Kind==CombatEventKind.Blocked && e.Amount>0;
        switch(sim.Enemy.Id)
        {
            case EnemyLibrary.Slime:
                if(sim.Divided) marks|=2;
                if(stopped && e.Label.Contains("弹跳")) marks|=8;
                break;
            case EnemyLibrary.Eel:
                if (e.Kind==CombatEventKind.Field && e.Owner==ActOwner.Player) marks|=2;
                if(stopped && e.Label=="电击") marks|=8;
                break;
            case EnemyLibrary.Giant:
                if(e.Kind==CombatEventKind.Field && e.Owner==ActOwner.Enemy) marks|=2;
                if(stopped && e.Label=="锤击") marks|=8;
                break;
            case EnemyLibrary.Moth:
                if(hurt && e.Label=="鳞粉") marks|=2;
                if(hit && sim.CellAt(e.Tick)==FieldCell.Clear &&
                   sim.Acts.Exists(a=>a.Owner==ActOwner.Player && !a.Cancelled && a.Kind==CardKind.Attack && a.End==e.Tick && a.Name==e.Label)) marks|=8;
                break;
            case EnemyLibrary.Tank:
                if(e.Kind==CombatEventKind.Field && e.Owner==ActOwner.Enemy) marks|=2;
                if(e.Kind==CombatEventKind.Interrupted && e.Label=="炮击") marks|=8;
                break;
            case "angler": case "coil": case "tide":
            case "pitcher": case "orchid": case "bloom":
            case "owl": case "knight": case "seraph":
                if(sim.Phase2 || e.Kind==CombatEventKind.Enraged) marks|=2;
                if(stopped) marks|=8;
                break;
            case EnemyLibrary.Lord:
                if(e.Kind==CombatEventKind.Announced && e.Label.StartsWith("复现")) marks|=2;
                if(stopped && e.Label.StartsWith("复现")) marks|=8;
                break;
        }
    }

    public static void Finish(CombatSim sim)
    {
        if (!session || !sim.IsOver) return;
        session=false;
        int i=Array.IndexOf(EnemyLibrary.Order,sim.Enemy.Id);
        if (i<0) return;
        Entry entry=Get(i);
        int before=entry.pages;
        entry.visits++;
        if(sim.Outcome==CombatOutcome.Win)entry.wins++;
        entry.pages |= 1 | marks | (entry.wins>=2 ? 4 : 0);
        int delta=Count(entry.pages)-Count(before);
        Latest = delta>0 ? EnemyLibrary.Get(sim.Enemy.Id).Name+"   ·   新增观察记录 "+delta+" 条" : null;
        Write();
    }

    public static readonly string[] Hints = {
        "见到它分裂","挡下或卸掉弹跳",
        "让寄生吸走灵能","挡下或卸掉电击",
        "让羊巨人失衡","格挡锤击",
        "沾到鳞粉","在晴窗完成攻击",
        "目睹锈壳过热","用卸力打断炮击",
        "听见第一次复现","挡下或卸掉复现",
        "见到第二阶段","格挡或卸力一次",
        "见到第二阶段","格挡或卸力一次",
        "见到第二阶段","格挡或卸力一次",
        "见到第二阶段","格挡或卸力一次",
        "见到第二阶段","格挡或卸力一次",
        "见到第二阶段","格挡或卸力一次",
        "见到第二阶段","格挡或卸力一次",
        "见到第二阶段","格挡或卸力一次",
        "见到第二阶段","格挡或卸力一次"
    };
    public static readonly string[] Lines = {
        "雨天总在接待处等。给它一张号码纸，它会很认真地把纸泡软。",
        "分开后，一个守门，一个守着地上的水印。过了一会儿，它们换了班。",
        "今天它不肯进门。后来才发现，另一半还在外面排队。",
        "我敲了两下盾。两声回音，一边一声。",

        "停电后仍能沿走廊游动。夜班的人叫它应急灯，白班的人没见过它。",
        "表少走一秒，它背上的金线就亮一点。我在旁边多坐了一会儿。",
        "上周换了新电池。它把旧的那枚推到我脚边，像在退押金。",
        "隔着手套也能感觉到。一短，两长，是以前电梯抵达天台的铃声。",

        "每扇门上方都有两道划痕。维修科量了三遍，决定以后门框装得高一点。",
        "它跪下去的时候，我才看清。背上的结晶里封着一小片草地。",
        "换班后它还站在原地。原来一直在给身后的小东西挡雨。",
        "锤击落在盾上。它先把我扶稳，才松开手。",

        "翅膀上有四只假眼睛。真正的那两只，一直盯着玻璃外的路灯。",
        "鳞粉落在表面，擦开一看，下面那道旧划痕已经长好了。",
        "夜里把台灯调暗，它就肯落下来。今天灯罩上多了一圈细细的绒毛。",
        "那一格里没有雨。它把翅膀晾开，像两张刚写好的信纸。",

        "外壳上能读出三家工厂的铭牌。最老的一块来自食堂的蒸锅。",
        "排汽时，里面那团白色的小东西站了起来。它得踮脚才能够到阀门。",
        "今天试着给它换了一缸温水。它把我的扳手还给我了。",
        "请别把驾驶员和锅炉登记成两只生物。我们只剩一个编制了。",

        "值班表写到纸背，日期还在往后排。最末一栏留给接班的人。",
        "它把我的动作做了一遍。连抬手之前犹豫的那一下也学去了。",
        "桌上放着两只杯子。一只刚刚洗过，另一只还冒着热气。",
        "收音机安静下来。听筒那头问，这回能不能再多五分钟。",
        "灯芯浸在水里，火却朝下烧。", "它追的是影子。", "检修单上，它被归在照明一栏。", "灯灭时，水面上多了一轮月亮。",
        "管壁上留着一圈圈蓝光。", "它又游回了断电的那一段。", "工人把电表挪到了水下。", "整座泵站安静了一瞬。",
        "水位每升一寸，它就换一只脚站。", "潮水在壳里涨落。", "钳子一松，去温室的水管又响了。", "它把两只钳子轻轻碰了一下。",
        "日照灯熄了。它把一只幼体裹进了花囊。", "根须沿脚印伸展。", "花囊里找到了去年失踪的工牌。", "它吐出一把发亮的玻璃珠。",
        "它在剪掉枯花。", "落下的花瓣分成两半。", "它替我们剪开了缠住供氧管的根。", "刀刃上停着一只飞蛾。",
        "花后每舒展一次，育儿箱里就冒出一串气泡。", "停泵那晚，它用根须给十二只幼体换了一夜的气。", "屋顶裂开的地方，长出一朵小花。", "满屋的花同时闭上了眼。",
        "它左眼盯着考勤钟，右眼盯着值守员的脉搏。", "值守员一睡着，它就把报时器叼走。", "它衔来的螺丝正好配上旧表。", "一根羽毛停在半空。",
        "面甲内侧贴着一张泛黄的交班规程。", "长剑拦住了出门的人。刷过接班卡，剑才抬起来。", "脚步声和钟摆分毫不差。", "面甲下传来一声叹息。",
        "月亮闪了两下。值守员踮起脚，拧紧了投影灯。", "交班机的外壳是孩子们挑的。他们说天使不会忘了叫人下班。", "它的喉咙里卡着第 2114 张退回的请假条。", "交班机第一次念对了我的名字。值守员已经站在门口。"
    };
}
