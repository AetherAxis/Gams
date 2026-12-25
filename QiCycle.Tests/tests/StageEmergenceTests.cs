using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯七「荒野垦殖」涌·一验收（DESIGN.md 市与交易·痛点生技艺——一条规则一组单元测试）：
///   知识不白给（功法不随位子、书架空架）——技艺进世界的唯一来路是**痛点显形，谁疼谁悟**
///   （2026-12-23 拍板：「矿死人→阵法、被妖兽杀→炼器、灵田→灵农、练气三层卡→炼丹——
///   这样到练气4层时4个职业就都涌现出来了」；吐纳诀节点同日「触发器换一种方式」——
///   带气者被噬撤换为**气满者本人憋出**）：
///   悟出记**一人**名册（一人独得，扩散靠上架售诀/传授）、一技一悟（首次触发之后不再生）、
///   知识不入灵气账（天地法则 4——恒等式分毫不动）。
/// </summary>
public class StageEmergenceTests
{
    /// <summary>剧本骰（掷骰确定性：按序出值、用尽粘滞末值）。</summary>
    private sealed class ScriptedRng(params double[] rolls) : IRng
    {
        private int _i;
        public double NextDouble() => rolls[Math.Min(_i++, rolls.Length - 1)];
        public double NextRange(double min, double max) => min;
        public long NextLong(long min, long max) => min;
    }

    /// <summary>测试用根（倍率定值——掷骰谱是 BirthMortal 的事）。</summary>
    private static SpiritRoot Root(double mult) => new($"测试根×{mult}", mult, 100);

    /// <summary>静世（无草无兽——只留岁月，专测单一痛点触发）。</summary>
    private static WildsRules QuietWorld => WildsRules.Standard with
    {
        FirstBeastAtTick = long.MaxValue,
        MaxWildBeasts = 0,
        MaxWildHerbs = 0,
    };

    [Fact]
    public void 涌一_灵田之苦_首次丰收收获者悟聚灵阵()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new ScriptedRng(0.5));
        var farmer = world.BirthMortal("孟小楼", null, Root(1.0));
        var plot = world.OpenFarm("灵田", "旷野", "灵谷");
        world.EndowForTest(farmer, 100);

        Assert.Equal(100, plot.Plant(farmer, Qi.Of(100)).Strands);
        for (var t = 0; t < 12; t++) plot.EvolveOneTick();
        var harvest = plot.HarvestAll(farmer);

        Assert.True(harvest.IsPositive);                          // 一年一熟——收成到手
        Assert.Contains(EmergenceCatalog.SpiritGatherArrayManual, farmer.Manuals); // 痛点显形：一年才一熟——收获者悟
        var e = world.DequeueEvents().OfType<KnowledgeEmerged>().Single();
        Assert.Equal(EmergenceCatalog.SpiritGatherArrayManual, e.ManualName);
        Assert.Equal(farmer.Id, e.Id);
        Assert.True(world.Audit().Passed);                        // 知识不入灵气账——恒等式分毫不动

        // 一技一悟：技艺已在世，第二次丰收不再生；悟得布阵之法后布阵于田——季长 12→8
        Assert.True(plot.PlaceSpiritGatherArray());
        world.EndowForTest(farmer, 100);
        Assert.Equal(100, plot.Plant(farmer, Qi.Of(100)).Strands);
        for (var t = 0; t < 8; t++) plot.EvolveOneTick();
        Assert.True(plot.HarvestAll(farmer).IsPositive);          // 聚灵阵布田——季长 12→8
        Assert.Empty(world.DequeueEvents().OfType<KnowledgeEmerged>());
    }

    [Fact]
    public void 涌一_矿死人灵石遗落_持石最多幸存者悟护山阵()
    {
        var world = new WildsWorld(QuietWorld, Qi.Of(10_000), new ScriptedRng(0.5));
        var doomed = world.BirthMortal("王短命", null, Root(1.0));
        world.MintStonesForTest(doomed, 2); // 带石之人——寿尽遗落原地（矿上死人的痛点显形）
        for (var t = 1L; t <= 900; t++) world.EvolveOneTick();    // 短命者先活 75 年

        var miner = world.BirthMortal("石大坚", null, Root(1.0)); // 后生（还年轻，活得过这一窗）
        world.MintStonesForTest(miner, 5);                                   // 持石最多的幸存者——石最悬的人
        for (var t = 0; t < 60; t++) world.EvolveOneTick();       // 再 5 年：短命者寿尽坐化、灵石遗落

        Assert.DoesNotContain(doomed, world.Cultivators);         // 坐化归天（石遗落原地）
        Assert.Contains(EmergenceCatalog.MineGuardArray, miner.Manuals); // 谁疼谁悟——石最悬的人憋出护山阵
        var e = world.DequeueEvents().OfType<KnowledgeEmerged>().Single();
        Assert.Equal(EmergenceCatalog.MineGuardArray, e.ManualName);
        Assert.Equal(miner.Id, e.Id);
        Assert.True(world.Audit().Passed);                        // 知识不入灵气账
    }

    [Fact]
    public void 涌一_人被妖兽杀_最强幸存者悟炼器诀()
    {
        // 首波饿兽加重（50 缕——凡体血气 5 挡不住）：杀人显形，逼出武器
        var rules = WildsRules.Standard with { FirstBeastQi = 50, MaxWildBeasts = 0, MaxWildHerbs = 0 };
        var world = new WildsWorld(rules, Qi.Of(10_000), new ScriptedRng(0.5));
        var weak = world.BirthMortal("孟弱", null, Root(1.0));    // 零灵气零石——被兽杀（无遗石，不触发护山阵）
        var strong = world.BirthMortal("石强", null, Root(1.0));
        world.EndowForTest(strong, 500);                          // 最强幸存者——扛事的人

        for (var t = 1L; t <= 2; t++) world.EvolveOneTick();      // 首波兽至、袭最弱——当场噬人

        Assert.DoesNotContain(weak, world.Cultivators);           // 被妖兽杀
        Assert.Contains(EmergenceCatalog.SmithingManual, strong.Manuals); // 血债逼出武器——最强者悟炼器诀
        var e = world.DequeueEvents().OfType<KnowledgeEmerged>().Single();
        Assert.Equal(EmergenceCatalog.SmithingManual, e.ManualName);
        Assert.Equal(strong.Id, e.Id);
        Assert.True(world.Audit().Passed);                        // 知识不入灵气账
    }

    [Fact]
    public void 涌一_气满压不动_憋出吐纳诀_悟出即解封()
    {
        // 2026-12-23 拍板「触发器换一种方式」：带气者被噬撤换——气满者本人憋出（谁满谁疼谁悟）
        var world = new WildsWorld(QuietWorld, Qi.Of(10_000), new ScriptedRng(0.1));
        var full = world.BirthMortal("孟气满", null, Root(1.0));
        world.EndowForTest(full, 160);                      // 攒满一层需求——压不动（无诀）

        var result = world.Cultivate(full);

        Assert.Equal(CultivateResult.NoManual, result);     // 这一掷仍不掷——败后才开窍
        Assert.Contains(EmergenceCatalog.BreathingManual, full.Manuals); // 气满者本人悟出吐纳诀
        var e = world.DequeueEvents().OfType<KnowledgeEmerged>().Single();
        Assert.Equal(EmergenceCatalog.BreathingManual, e.ManualName);
        Assert.Equal(full.Id, e.Id);
        Assert.Equal(160, full.Qi.Strands);                 // 涌现不耗气——账分毫不动
        Assert.True(world.Audit().Passed);

        // 悟出后仍须对口来源：练气 1~3 层每一缕层进灵气须来自灵米/灵鱼肉/辟谷丹
        world.EndowForTest(full, 320);
        world.EatRawHerb(full, Qi.Of(320), 50, "灵米"); // 灵米生食半额入体 160 缕
        while (full.Digesting.IsPositive) { full.AgeOneTick(); full.TickDigest(); } // 嚼化入对口气（生药炼化期）
        Assert.Equal(160, full.PillQiStrandsOf("灵米"));
        Assert.Equal(CultivateResult.Advanced, world.Cultivate(full)); // 悟出即解封——下一息层进
        Assert.Equal(1, full.Layer);

        // 一技一悟：第二个气满者再无涌现（封死如旧——后来者只能靠交易得诀）
        var latecomer = world.BirthMortal("石后来", null, Root(1.0));
        world.EndowForTest(latecomer, 160);
        Assert.Equal(CultivateResult.NoManual, world.Cultivate(latecomer));
        Assert.DoesNotContain(EmergenceCatalog.BreathingManual, latecomer.Manuals);
        Assert.Empty(world.DequeueEvents().OfType<KnowledgeEmerged>());
        Assert.True(world.Audit().Passed);                  // 知识不入灵气账
    }

    [Fact]
    public void 涌一_练气三层卡_卡层者本人悟凝元丹方()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new ScriptedRng(0.1));
        var mortal = world.BirthMortal("孟小楼", null, Root(1.0));
        world.ReceiveManual(mortal, ChiefManual.BreathingName);   // 受业吐纳诀——能层进（无诀不炼）

        // 练气 1~3 层对口"丹"＝灵米/灵鱼肉/辟谷丹——造局服辟谷丹（全额入丹气）
        void FeedRation()
        {
            var need = world.RootNeedOf(mortal);
            var have = mortal.PillQiStrandsOf("辟谷丹") + mortal.DigestingPillStrandsOf("辟谷丹");
            while (have < need)
            {
                world.EndowForTest(mortal, 200);
                mortal.Spend(Qi.Of(200));
                mortal.ReceivePill(new Pill("辟谷丹", Qi.Of(200), 0));
                world.EatPill(mortal, mortal.Pills.Last());
                have += 200;
            }
            while (mortal.Digesting.IsPositive) { mortal.AgeOneTick(); mortal.TickDigest(); }
        }

        FeedRation();
        while (world.Cultivate(mortal) != CultivateResult.Advanced) { }
        Assert.Empty(world.DequeueEvents().OfType<KnowledgeEmerged>()); // 一二层不触发——痛点未显形

        FeedRation();                                             // 二层
        while (world.Cultivate(mortal) != CultivateResult.Advanced) { }
        Assert.Empty(world.DequeueEvents().OfType<KnowledgeEmerged>());

        world.EndowForTest(mortal, world.RootNeedOf(mortal));     // 三层气满——将入四层（中期）需凝元丹：无丹卡层
        var blocked = world.Cultivate(mortal);
        Assert.Equal(CultivateResult.NeedPill, blocked);          // 层进需丹——无对口层丹不掷
        Assert.Equal(2, mortal.Layer);                            // 仍在三层（未层进）

        Assert.Contains(EmergenceCatalog.Tier1PillRecipe, mortal.Manuals); // 卡层者本人悟丹方
        var e = world.DequeueEvents().OfType<KnowledgeEmerged>().Single();
        Assert.Equal(EmergenceCatalog.Tier1PillRecipe, e.ManualName);
        Assert.Equal(mortal.Id, e.Id);
        Assert.True(world.Audit().Passed);                        // 知识不入灵气账
    }
}
