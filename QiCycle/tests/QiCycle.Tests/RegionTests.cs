using QiCycle.Domain;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 剧本骰：生发无抖动（节律恒为 12 息）、寿限恒掷下限。
/// 时序由此可被逐息断言——「账的次序就是规格」的测试化。
/// </summary>
internal sealed class ScriptedRng : IRng
{
    public double NextDouble() => 0.5;
    public double NextRange(double min, double max) => 1.0; // 无抖动
    public long NextLong(long min, long max) => min;         // 寿限恒为下限
}

public class RegionTests
{
    private static Rulebook OneSlotRules(long total = 100_000)
        => Rulebook.Stage1(totalStrands: total) with { HerbSlots = 1 };

    [Fact]
    public void 开局即全额_田中无药_恒等式成立()
    {
        var region = new Region(Rulebook.Stage1(), new ScriptedRng());

        Assert.Equal(Qi.Of(100_000), region.WalletBalance);
        Assert.Empty(region.Herbs);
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
        var region = new Region(OneSlotRules(), new ScriptedRng());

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
        var region = new Region(OneSlotRules(), new ScriptedRng());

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
        var region = new Region(OneSlotRules(), new ScriptedRng());

        // 吸满约需 3000/17.5 ≈ 172 息；跑到 300 息必然饱和且不再越界
        for (var t = 0; t < 300; t++)
        {
            region.EvolveOneTick();
            var audit = region.Audit();
            Assert.Equal(0, audit.Error);                          // 恒等式逐息为零
            Assert.True(audit.HerbsWithinCap);                     // 单株不越 3000
        }

        var herb = region.Herbs[0];
        Assert.Equal(Qi.Of(3_000), herb.Stored);                   // 恰在上限
        Assert.True(herb.IsSaturated(3_000));
    }

    [Fact]
    public void 寿尽枯亡_蕴灵整株归还_钱包分文不差()
    {
        var rules = OneSlotRules();
        var region = new Region(rules, new ScriptedRng());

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
        var region = new Region(OneSlotRules(), new ScriptedRng());

        for (var t = 0; t < 411; t++) region.EvolveOneTick();
        region.DequeueEvents(); // 清空此前事件

        region.EvolveOneTick(); // 枯亡

        var events = region.DequeueEvents();
        var withered = Assert.IsType<HerbWithered>(Assert.Single(events));
        Assert.Equal(Qi.Of(3_000), withered.ReturnedQi);
        Assert.Equal(412, withered.Tick);
        Assert.Equal(new QiCycle.Domain.Flora.HerbId(1), withered.Herb);
    }

    [Fact]
    public void 长程随机局_恒等式逐息为零_上限不破()
    {
        var region = new Region(Rulebook.Stage1(), new QiCycle.Application.Rng.SeededRng(7));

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
        var region = new Region(OneSlotRules(), new ScriptedRng());

        for (var t = 0; t < 100; t++) region.EvolveOneTick();

        // 单名额：只有第 12 息那一株，后续节律全部让位
        Assert.Single(region.Herbs);
        Assert.Equal(1, region.SproutedTotal);
    }
}
