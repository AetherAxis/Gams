using QiCycle.Domain.Legacy;
using QiCycle.Application.Rng;
using QiCycle.Application.Sim;
using QiCycle.Domain;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯四（灵石/妖兽——同族载体 + 枚数账）的单元验收——剧本骰逐息断言：
/// 妖兽冻死期存款、凝石三钳、挖矿碎石精确入账、无人开环对照、转世传承。
/// </summary>
public class RegionCarrierTests
{
    /// <summary>纯矿之局：只有钱包与灵石矿（田林人皆禁）——凝石节律可逐息断言。</summary>
    private static Rulebook MineOnlyRules(long total = 100_000)
        => Rulebook.Stage4(totalStrands: total) with
        {
            Flora = Rulebook.Stage4().Flora with { HerbSlots = 0 },
            Beasts = BeastRules.Disabled,
            Wanderer = WandererRules.Disabled,
            Mortals = MortalRules.Disabled,
        };

    /// <summary>游方独局：只有游方修士与灵石矿（无田无兽）——挖矿碎石可精确断言。</summary>
    private static Rulebook WandererMineRules(long total = 100_000)
        => Rulebook.Stage4(totalStrands: total) with
        {
            Flora = Rulebook.Stage4().Flora with { HerbSlots = 0 },
            Beasts = BeastRules.Disabled,
        };

    private static ScriptedRng AlwaysFailRng() => new() { DoubleValue = 0.99 };

    [Fact]
    public void 天然灵石_开局播种走账()
    {
        var region = new Region(MineOnlyRules(), new ScriptedRng());

        // 天地初开：5 枚天然灵石入矿，钱包划转 500 缕——一枚不多、一枚不少
        Assert.Equal(5, region.Mine.Count);
        Assert.Equal(Qi.Of(99_500), region.WalletBalance);
        Assert.Equal(500, region.Ledger.DrawnTotal);
        var audit = region.Audit();
        Assert.Equal(0, audit.Error);
        Assert.Equal(0, audit.StoneCountError); // 枚数账：凝 5 − 炼 0 == 矿 5 + 持石 0
    }

    [Fact]
    public void 凝石节律_矿容为钳_凝满即止()
    {
        var region = new Region(MineOnlyRules(total: 20_000), new ScriptedRng());

        // 凝速 20 息一枚（无抖动）：天然 5 + 35 枚凝至矿容 40 —— 第 700 息凝满
        for (var t = 0; t < 1_000; t++) region.EvolveOneTick();

        Assert.Equal(40, region.Mine.Count);
        Assert.Equal(40, region.MintedStonesTotal);
        Assert.Equal(Qi.Of(20_000 - 4_000), region.WalletBalance); // 盘 − 矿藏封灵

        for (var t = 0; t < 500; t++) region.EvolveOneTick();
        Assert.Equal(40, region.MintedStonesTotal); // 矿容为钳：一枚不再多凝

        var audit = region.Audit();
        Assert.True(audit.Passed);
    }

    [Fact]
    public void 凝石夹断_余额不足一枚则不凝()
    {
        // 小盘：播种 5 枚后钱包归零——凝石永久停摆（凝半枚的钱不能凭空蒸发）
        var region = new Region(MineOnlyRules(total: 500), new ScriptedRng());

        Assert.Equal(5, region.Mine.Count);
        Assert.Equal(Qi.Zero, region.WalletBalance);

        for (var t = 0; t < 2_000; t++) region.EvolveOneTick();

        Assert.Equal(5, region.MintedStonesTotal);
        Assert.Equal(Qi.Zero, region.WalletBalance);
        Assert.True(region.Audit().Passed);
    }

    [Fact]
    public void 妖兽不死_无人猎则冻结死期存款()
    {
        // 无人开环局：妖兽吸满即冻（DESIGN.md 六：死期存款，实测 2×3000）
        var rules = Rulebook.Stage4(withWanderer: false) with
        {
            Mortals = MortalRules.Disabled, // 只留田与兽——最干净的冻结观测
        };
        var region = new Region(rules, new SeededRng(3));

        for (var t = 0; t < 20_000; t++)
        {
            region.EvolveOneTick();
            var audit = region.Audit();
            Assert.True(audit.Passed, $"第 {audit.Tick} 息违例：{audit}");
        }

        Assert.Equal(2, region.Beasts.Count);
        foreach (var beast in region.Beasts)
            Assert.Equal(Qi.Of(3_000), beast.Stored); // 冻结在上限
        Assert.Equal(0, region.HuntedBeastsTotal);
        Assert.Equal(40, region.Mine.Count); // 矿也冻满（无人挖无人炼）
    }

    [Fact]
    public void 挖矿碎石_精确入账()
    {
        // 游方独局：无田无兽，灵气唯石可来——挖矿碎石逐息可断言
        var region = new Region(WandererMineRules(), new ScriptedRng { DoubleValue = 0.0, DoubleQueue = new Queue<double>(new[] { 0.0, 0.34 }) });

        // 灵根 0.0 掷出伪根（无田无兽，灵根速率无碍）；一层需求 160。第 30 息镐冷却到点：
        // 挖 ceil(160/100)=2 枚、碎石 2 枚
        for (var t = 0; t < 29; t++) region.EvolveOneTick(); // 第 1–29 息：镐未冷却
        var wanderer = region.Wanderer!;
        Assert.Equal(0, region.DugStonesTotal);
        Assert.Equal(Qi.Zero, wanderer.Qi);

        region.EvolveOneTick(); // 第 30 息：挥镐 + 碎石

        Assert.Equal(2, region.DugStonesTotal);
        Assert.Equal(2, region.CrushedStonesTotal);
        Assert.Equal(6, region.MintedStonesTotal); // 5 天然 + 第 20 息凝 1
        Assert.Equal(4, region.Mine.Count);        // 6 − 2 挖走
        Assert.Equal(0, wanderer.Stones);         // 碎尽——底牌烧完了
        Assert.Equal(Qi.Of(200), wanderer.Qi);    // 2 枚封灵入体

        // 矿 → 持石（易主 200）→ 碎石（账户内 200）——两笔流水各就各位
        Assert.Contains(region.Ledger.Entries, e => e.Op == "易主" && e.From == "灵石矿" && e.To == "游方修士" && e.Amount.Strands == 200);
        Assert.Contains(region.Ledger.Entries, e => e.Op == "碎石" && e.From == "游方修士灵石" && e.To == "游方修士" && e.Amount.Strands == 200);

        var audit = region.Audit();
        Assert.True(audit.Passed);
        Assert.Equal(0, audit.StoneCountError);   // 凝 5 − 炼 2 == 矿 3 + 持石 0
    }

    [Fact]
    public void 猎妖_整头易主_枚数与恒等式不破()
    {
        var region = new Region(Rulebook.Stage4(), new SeededRng(7));

        for (var t = 0; t < 30_000; t++)
        {
            region.EvolveOneTick();
            Assert.True(region.Audit().Passed, $"第 {region.Tick} 息违例：{region.Audit()}");
        }

        Assert.True(region.HuntedBeastsTotal >= 10, $"被猎 {region.HuntedBeastsTotal}");
        Assert.True(region.CrushedStonesTotal >= 10, $"碎石 {region.CrushedStonesTotal}");
        Assert.True(region.WandererRebirthsTotal >= 1, "游方修士应已转世至少一次");

        // 猎妖账自洽：累计被猎精气 == 游方修士累计所得中来自妖兽的部分（易主流水对得上）
        var huntedJournal = region.Ledger.Entries.Count(e => e.From.StartsWith("妖兽#"));
        // （流水册是 256 笔滚动窗口——只验不违例的恒等式与计数，不对逐笔）
        Assert.True(huntedJournal <= region.HuntedBeastsTotal);
    }

    [Fact]
    public void 转世_修为归还灵根重掷境界归零()
    {
        var region = new Region(Rulebook.Stage4(), new SeededRng(7));

        WandererReborn? reborn = null;
        for (var t = 0; t < 30_000 && reborn is null; t++)
        {
            region.EvolveOneTick();
            foreach (var e in region.DequeueEvents())
                if (e is WandererReborn w) reborn = w;
        }

        Assert.NotNull(reborn);
        Assert.True(reborn!.ReturnedQi.Strands > 0, "转世归还：一生修为全额回家");
        var wanderer = region.Wanderer!;
        Assert.Equal(0, wanderer.RealmIndex);      // 境界归零，回村再攀
        Assert.Equal(Qi.Zero, wanderer.Invested);
    }

    [Fact]
    public void 双账随机长跑_枚数账恒为零()
    {
        var region = new Region(Rulebook.Stage4(), new SeededRng(11));

        for (var t = 0; t < 30_000; t++)
        {
            region.EvolveOneTick();
            var audit = region.Audit();
            Assert.True(audit.Passed, $"第 {audit.Tick} 息违例：{audit}");
        }

        // 枚数账独立复核：凝 − 炼 == 矿 + 持石（修士与游方合计）
        var mortalStones = region.Cultivators.Sum(m => m.Stones) + region.Wanderer!.Stones;
        Assert.Equal(region.MintedStonesTotal - region.CrushedStonesTotal,
            region.Mine.Count + mortalStones);
        // 钱包入账分解（三条归路同账）
        Assert.Equal(region.WitherReturnStrandsTotal + region.MortalReturnStrandsTotal + region.DissipatedStrandsTotal,
            region.Ledger.DepositedTotal);
    }
}

/// <summary>
/// 阶梯四的模拟级验收——万物皆环、账两清（钱包恒等式 + 灵石枚数账）。
/// </summary>
public class Stage4SimulationTests
{
    private static readonly SimulationRunner Runner = new();

    public static TheoryData<ulong> Seeds => new() { 1UL, 7UL, 42UL, 2026UL };

    [Theory]
    [MemberData(nameof(Seeds))]
    public void 万物局_双账逐息为零_双环皆开且稳态(ulong seed)
    {
        var report = Runner.Run(Rulebook.Stage4(), seed, 200_000, RunOptions.Realm);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);

        Assert.NotNull(report.Steady);
        var steady = report.Steady!;
        Assert.True(steady.Converged);

        // 双环皆开（RingsOpen 判据的独立复核）
        Assert.True(steady.WindowHunted >= 10, $"妖兽被猎 {steady.WindowHunted}");
        Assert.True(steady.WindowCrushed >= 10, $"灵石被炼 {steady.WindowCrushed}");

        // 妖兽环开着：妖兽林不冻（远低于 2×3000 死期存款）
        Assert.True(steady.BeastQiMean < 5_500, $"妖兽林 {steady.BeastQiMean:F0} 缕——环没开");

        // 凝 ⇄ 炼动态平衡：矿藏不空转（凝石被持续挖炼）
        Assert.True(steady.MineStonesMean >= 1.0, "矿藏见底——凝炼失衡");

        // 金字塔仍在
        Assert.True(steady.MortalInvestedMean >= 1_000);
        Assert.True(Math.Abs(steady.NetPerTick) <= 2.0, $"净流 {steady.NetPerTick:F2} 超容差");
    }

    [Fact]
    public void 无人开环局_双环冻结是设计_账仍两清()
    {
        var report = Runner.Run(Rulebook.Stage4(withWanderer: false), 7UL, 200_000, RunOptions.Realm);

        // 无人开环：环冻结是设计不是失败——判据豁免，账必须两清
        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);

        var steady = report.Steady!;
        Assert.Equal(0, report.Totals.HuntedBeasts);
        Assert.Equal(0, report.Totals.CrushedStones);
        // 死期存款：妖兽冻满 2×3000、矿冻满 40 枚（DESIGN.md 六的「无人猎杀时冻结」实测）
        Assert.True(steady.BeastQiMean >= 5_900, $"妖兽林 {steady.BeastQiMean:F0} 未冻满");
        Assert.True(steady.MineStonesMean >= 39.5, $"矿藏 {steady.MineStonesMean:F1} 未冻满");
    }

    [Fact]
    public void 开环对照_游方修士激活双环()
    {
        var open = Runner.Run(Rulebook.Stage4(withWanderer: true), 7UL, 200_000, RunOptions.Realm);
        var frozen = Runner.Run(Rulebook.Stage4(withWanderer: false), 7UL, 200_000, RunOptions.Realm);

        Assert.True(open.Passed, string.Join("；", open.FailReasons));
        Assert.True(frozen.Passed, string.Join("；", frozen.FailReasons));

        // 唯修士可开环：有游方修士，妖兽林从死期存款变流动账户
        Assert.True(open.Steady!.BeastQiMean < frozen.Steady!.BeastQiMean,
            "开环后妖兽林没瘦下来——环没开");
        Assert.True(open.Totals.HuntedBeasts >= 10 && frozen.Totals.HuntedBeasts == 0);
        // 修为大坑更深（游方修士的攀登也入账）
        Assert.True(open.Steady.MortalInvestedMean > frozen.Steady.MortalInvestedMean,
            "开环后修为反而更少——环白开了");
    }

    [Fact]
    public void 贫瘠小盘_万物局_守恒与活口()
    {
        var report = Runner.Run(Rulebook.Stage4(totalStrands: 6_000), 7UL, 60_000, RunOptions.Barren);

        Assert.True(report.Passed, string.Join("；", report.FailReasons));
        Assert.Empty(report.InvariantViolations);
    }

    [Fact]
    public void 多种子扫局_三十二局全过()
    {
        var reports = Runner.Sweep(Rulebook.Stage4(), 32, 200_000, RunOptions.Realm);

        foreach (var r in reports)
            Assert.True(r.Passed, $"种子 {r.Seed}：{string.Join("；", r.FailReasons)}");

        var wallets = reports.Select(r => r.Steady!.WalletMean).Order().ToArray();
        Assert.InRange(wallets[^1] - wallets[0], 0, 8_000);
    }
}
