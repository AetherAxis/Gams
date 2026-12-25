using QiCycle.Domain.Legacy;
using QiCycle.Application.Rng;
using QiCycle.Domain;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 剧本骰：可设定的确定性随机源——生发无抖动（节律恒 12 息）、寿限恒掷下限、
/// 突破节律恒 1 息（每息可尝试）。NextDouble 可用队列编排前若干掷
/// （觉醒机缘 → 灵根 → 其后按 DoubleValue），时序由此逐息可断言。
/// </summary>
internal sealed class ScriptedRng : IRng
{
    /// <summary>默认的 NextDouble 返回值（队列耗尽后用它）。</summary>
    public double DoubleValue { get; set; } = 0.5;

    /// <summary>前若干次 NextDouble 的剧本（觉醒机缘、灵根……用完回落 DoubleValue）。</summary>
    public Queue<double>? DoubleQueue { get; set; }

    public double NextDouble() => DoubleQueue is { Count: > 0 } q ? q.Dequeue() : DoubleValue;
    public double NextRange(double min, double max) => 1.0; // 无抖动（生发与突破节律恒 1）
    public long NextLong(long min, long max) => min;         // 寿限恒为下限
}

internal static class TestWorlds
{
    public static Rulebook OneSlotRules(long total = 100_000)
        => Rulebook.Stage1(totalStrands: total) with
        {
            Flora = Rulebook.Stage1().Flora with { HerbSlots = 1 }
        };

    /// <summary>单人局：一个灵药名额、一个修士名额、无保底（觉醒全靠机缘，剧本骰让它必成）。</summary>
    public static Rulebook OneMortalRules(long total = 100_000)
        => Rulebook.Stage2(totalStrands: total) with
        {
            Flora = Rulebook.Stage2().Flora with { HerbSlots = 1 },
            Mortals = Rulebook.Stage2().Mortals with { PopCap = 1, PopFloor = 0 }
        };
}

public class RegionTests
{

    [Fact]
    public void 开局即全额_田中无药_恒等式成立()
    {
        var region = new Region(Rulebook.Stage2(), new ScriptedRng());

        Assert.Equal(Qi.Of(100_000), region.WalletBalance);
        Assert.Empty(region.Herbs);
        Assert.Empty(region.Cultivators); // 演化开局：人从零觉醒
        Assert.Equal(0, region.Tick);

        var audit = region.Audit();
        Assert.Equal(0, audit.Error);
        Assert.True(audit.Passed);
        Assert.Equal(0, audit.DrawnTotal);
        Assert.Equal(0, audit.DepositedTotal);
    }

    [Fact]
    public void 生发节律_十二息一株()
    {
        var region = new Region(TestWorlds.OneSlotRules(), new ScriptedRng());

        for (var t = 0; t < 11; t++) region.EvolveOneTick();
        Assert.Equal(0, region.SproutedTotal); // 十一息：未到

        region.EvolveOneTick(); // 第十二息：破土
        Assert.Equal(1, region.SproutedTotal);
        Assert.Single(region.Herbs);
        Assert.Equal(0, region.Herbs[0].AgeInTicks); // 新株龄零
    }

    [Fact]
    public void 满盘吐纳_首息十八缕_走Draw入账()
    {
        var region = new Region(TestWorlds.OneSlotRules(), new ScriptedRng());

        for (var t = 0; t < 12; t++) region.EvolveOneTick(); // 至生发

        // 满盘浓度 1.0 → 长势 ×1.5 → 12 × 1.5 = 18 缕，首息即入账
        var herb = region.Herbs[0];
        Assert.Equal(Qi.Of(18), herb.Stored);
        Assert.Equal(Qi.Of(100_000 - 18), region.WalletBalance);
        Assert.Equal(18, region.Ledger.DrawnTotal);
        Assert.Equal(0, region.Ledger.DepositedTotal);

        // 流水册落款：转账 钱包 → 灵药#1
        var entry = Assert.Single(region.Ledger.Entries);
        Assert.Equal("转账", entry.Op);
        Assert.Equal("钱包", entry.From);
        Assert.Equal("灵药#1", entry.To);
        Assert.Equal(Qi.Of(18), entry.Amount);
    }

    [Fact]
    public void 蕴灵上限_吸满冻结_一生恰三千()
    {
        var region = new Region(TestWorlds.OneSlotRules(), new ScriptedRng());

        // 吸满约需 3000/17.5 ≈ 172 息；跑到 300 息必然饱和且不再越界
        for (var t = 0; t < 300; t++)
        {
            region.EvolveOneTick();
            var audit = region.Audit();
            Assert.Equal(0, audit.Error);                          // 恒等式逐息为零
            Assert.True(audit.WithinCaps);                         // 单株不越 3000
        }

        var herb = region.Herbs[0];
        Assert.Equal(Qi.Of(3_000), herb.Stored);                   // 恰在上限
        Assert.True(herb.IsSaturated(3_000));
    }

    [Fact]
    public void 寿尽枯亡_蕴灵整株归还_钱包分文不差()
    {
        var region = new Region(TestWorlds.OneSlotRules(), new ScriptedRng());

        // 生发于第 12 息（龄 0），寿限 400：第 412 息龄满寿尽
        for (var t = 0; t < 411; t++) region.EvolveOneTick();
        Assert.Equal(0, region.WitheredTotal);
        Assert.Single(region.Herbs);

        region.EvolveOneTick(); // 第 412 息：枯亡

        Assert.Equal(1, region.WitheredTotal);
        Assert.Empty(region.Herbs);

        // 田空的一瞬：钱包 == 立账之盘，分文不差——灵药一生吸的三千缕全数回家
        var audit = region.Audit();
        Assert.Equal(0, audit.Error);
        Assert.Equal(Qi.Of(100_000), region.WalletBalance);
        Assert.Equal(3_000, region.Ledger.DepositedTotal); // 归还恰三千
    }

    [Fact]
    public void 枯亡事件_携带归还数额()
    {
        var region = new Region(TestWorlds.OneSlotRules(), new ScriptedRng());

        for (var t = 0; t < 411; t++) region.EvolveOneTick();
        region.DequeueEvents(); // 清空此前事件

        region.EvolveOneTick(); // 枯亡

        var events = region.DequeueEvents();
        var withered = Assert.IsType<HerbWithered>(Assert.Single(events));
        Assert.Equal(Qi.Of(3_000), withered.ReturnedQi);
        Assert.Equal(412, withered.Tick);
        Assert.Equal(new HerbId(1), withered.Herb);
    }

    [Fact]
    public void 长程随机局_恒等式逐息为零_上限不破()
    {
        var region = new Region(Rulebook.Stage1(), new SeededRng(7));

        for (var t = 0; t < 20_000; t++)
        {
            region.EvolveOneTick();
            var audit = region.Audit();
            Assert.True(audit.Passed, $"第 {audit.Tick} 息违例：{audit}");
        }

        // 账本交叉核：累计转账 − 累计归还 == 盘 − 余额（两条独立路径，同一答案）
        Assert.Equal(
            Rulebook.Stage1().TotalStrands - region.WalletBalance.Strands,
            region.Ledger.DrawnTotal - region.Ledger.DepositedTotal);
    }

    [Fact]
    public void 名额已满_生发让位()
    {
        var region = new Region(TestWorlds.OneSlotRules(), new ScriptedRng());

        for (var t = 0; t < 100; t++) region.EvolveOneTick();

        // 单名额：只有第 12 息那一株，后续节律全部让位
        Assert.Single(region.Herbs);
        Assert.Equal(1, region.SproutedTotal);
    }
}

public class RegionMortalTests
{
    /// <summary>觉醒必成的剧本（机缘掷骰落空方向）。</summary>
    private static ScriptedRng LuckyRng() => new() { DoubleValue = 0.0 };

    /// <summary>机缘必失的剧本（保底路径的对照——掷骰永远落空）。</summary>
    private static ScriptedRng UnluckyRng() => new() { DoubleValue = 0.99 };

    [Fact]
    public void 觉醒保底_人丁不足时机缘落空也必醒()
    {
        var region = new Region(Rulebook.Stage2(), UnluckyRng());

        // 觉醒节律 60 息：t=60/120/180 三次保底觉醒（骰子全落空也拦不住）
        for (var t = 0; t < 200; t++) region.EvolveOneTick();

        Assert.Equal(3, region.Cultivators.Count);
        Assert.Equal(3, region.AwakenedTotal);
        // 觉醒不走账：此时若无人采到药，钱包分文未动
        Assert.True(region.Ledger.Entries.All(e => e.From != "钱包" || e.To != "修士#1"));
    }

    [Fact]
    public void 觉醒不直接引天地灵气_新修士两手空空()
    {
        var region = new Region(Rulebook.Stage2(), LuckyRng());

        // 第 60 息觉醒（账序 ⑦ 在采集 ⑥ 之后——新生儿本息不采药）
        for (var t = 0; t < 59; t++) region.EvolveOneTick();
        region.EvolveOneTick(); // 第 60 息

        var mortal = Assert.Single(region.Cultivators);
        Assert.Equal(Qi.Zero, mortal.Qi); // 灵气从药上来，不从天上来

        region.EvolveOneTick(); // 第 61 息：第一次采集（伪根×0.5 → 5 缕）
        Assert.Equal(Qi.Of(5), mortal.Qi);
    }

    [Fact]
    public void 觉醒事件_携带灵根与名册落款()
    {
        var region = new Region(Rulebook.Stage2(), LuckyRng());

        for (var t = 0; t < 59; t++) region.EvolveOneTick();
        region.DequeueEvents();

        region.EvolveOneTick(); // 第 60 息：觉醒（同息亦有灵药生发——12 | 60）

        var awakened = Assert.IsType<CultivatorAwakened>(
            Assert.Single(region.DequeueEvents().Where(e => e is CultivatorAwakened).ToList()));
        Assert.Equal(60, awakened.Tick);
        Assert.Equal("李青山", awakened.LedgerName); // 名册第一位
        Assert.Equal(new QiCycle.Domain.Mortals.CultivatorId(1), awakened.Cultivator);
        // 剧本骰 0.0 → 灵根谱第一档：伪根 ×0.5
        Assert.Equal("伪根", awakened.Root.Name);
    }

    [Fact]
    public void 名册代次_重名加注()
    {
        // 12 人名册 + 无保底单人局：轮回让第 13 位觉醒者与李青山重名
        var rules = Rulebook.Stage2() with
        {
            Mortals = Rulebook.Stage2().Mortals with { PopCap = 1, PopFloor = 0 }
        };
        var region = new Region(rules, new ScriptedRng { DoubleValue = 0.0 });

        var awakenings = new List<CultivatorAwakened>();
        for (var t = 0; t < 10_000; t++)
        {
            region.EvolveOneTick();
            foreach (var e in region.DequeueEvents())
                if (e is CultivatorAwakened a) awakenings.Add(a);
        }

        // 单人局节拍：t=60 觉醒 #1（寿元 720）→ t=780 坐化并同息觉醒 #2 → …
        // #n 觉醒于 60+720(n−1)：#13 = 8700、#14 = 9420（皆在万息内）
        Assert.True(awakenings.Count >= 14, $"觉醒数 {awakenings.Count}");
        Assert.Equal("李青山", awakenings[0].LedgerName);
        Assert.Equal("李青山·2", awakenings.First(a => a.Cultivator.Serial == 13).LedgerName);
        Assert.Equal("王铁柱·2", awakenings.First(a => a.Cultivator.Serial == 14).LedgerName);
    }

    [Fact]
    public void 坐化归还_寿尽一瞬修士持有归零钱包回流()
    {
        var region = new Region(TestWorlds.OneMortalRules(), LuckyRng());

        // t=60 觉醒（伪根×0.5 → 采集意愿 5 缕/息），寿元 720：t=780 寿尽
        for (var t = 0; t < 779; t++)
        {
            region.EvolveOneTick();
            Assert.True(region.Audit().Passed);
        }
        Assert.Single(region.Cultivators);
        var held = region.Cultivators[0].Qi;
        Assert.True(held.Strands > 0, "一生采药，体内必有灵气");

        region.EvolveOneTick(); // 第 780 息：坐化（同息可能有新生儿觉醒——两手空空）

        Assert.Equal(1, region.PassedAwayTotal);
        // 坐化一瞬：累计坐化归还 == 累计采集（在册者皆新生儿，体内皆空）
        Assert.Equal(region.HarvestedStrandsTotal, region.MortalReturnStrandsTotal);
        var audit = region.Audit();
        Assert.Equal(0, audit.Error);
        Assert.Equal(Qi.Zero, audit.MortalHoldings);
        foreach (var m in region.Cultivators)
            Assert.Equal(Qi.Zero, m.Qi);
    }

    [Fact]
    public void 修士循环守恒_采集等于易主流水()
    {
        var region = new Region(Rulebook.Stage2(), new SeededRng(7));

        for (var t = 0; t < 30_000; t++)
        {
            region.EvolveOneTick();
            var audit = region.Audit();
            Assert.True(audit.Passed, $"第 {audit.Tick} 息违例：{audit}");
        }

        // 三条独立路径同案同答：
        // ① 修士持有 == 累计采集 − 累计坐化归还（易主账自洽）
        long mortalQi = 0;
        foreach (var m in region.Cultivators) mortalQi += m.Qi.Strands;
        Assert.Equal(region.HarvestedStrandsTotal - region.MortalReturnStrandsTotal, mortalQi);
        // ② 钱包入 == 枯亡归还 + 坐化归还（归还账自洽）
        Assert.Equal(region.WitherReturnStrandsTotal + region.MortalReturnStrandsTotal,
            region.Ledger.DepositedTotal);
        // ③ 账本口径：转账 − 归还 == 盘 −（钱包+灵田+修士）== 0
        Assert.Equal(0,
            region.Ledger.DrawnTotal - region.Ledger.DepositedTotal
            - (Rulebook.Stage2().TotalStrands - region.WalletBalance.Strands));
    }

    [Fact]
    public void 浅采留青_植株存续_薅死恒为零()
    {
        var region = new Region(Rulebook.Stage2(), new SeededRng(3));

        for (var t = 0; t < 20_000; t++)
            region.EvolveOneTick();

        // 浅采的真不变量：下手线之下不动手——植株只寿尽枯亡，从不被割到死
        Assert.Equal(0, region.StrippedTotal);
        Assert.True(region.WitheredTotal >= 1);
    }

    [Fact]
    public void 贪婪采集_薅死销名_账仍分毫不差()
    {
        // 人丁 20（胃口 ~230 缕/息 > 满盘产能 187）——贪婪必把田吃到死，机制使然非种子手气
        // 注意组合方式：从带贪婪标志的规则册自身取 Mortals 再改人口（换新 Mortals 会抹掉贪婪标志）
        var greedy = Rulebook.Stage2(greedyHarvest: true);
        var rules = greedy with { Mortals = greedy.Mortals with { PopCap = 20, PopFloor = 20 } };
        var region = new Region(rules, new SeededRng(3));

        for (var t = 0; t < 20_000; t++)
        {
            region.EvolveOneTick();
            Assert.True(region.Audit().Passed, $"第 {region.Tick} 息违例：{region.Audit()}");
        }

        Assert.True(region.StrippedTotal >= 1, "贪婪局应有薅死——见株割到死的现场");
    }
}
