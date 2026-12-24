using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 兽栏·世界局接线验收（三章·兽栏，2026-12-24「继续」入局）：
///   捕获——驯服不是搏杀：兽离野整头入栏（蕴灵随兽易主、**不杀不吞**）、栏满不捕、
///         实力不及整笔不成、兽舔之袋落地成无主袋（袋律照旧——栏只收活兽不收袋）；
///   栏中吸灵——自天地钱包 Draw（共享钱包口径）、灵肥入池（转移非产出）——世界恒等式逐息为零；
///   改土沉淀——肥池施入药田：下→中 1000 缕、中→上 2000 缕、上品封顶、肥不够整笔不成；
///         种苗上限随品阶（1000→2000→3000 缕/株，照三品总表），年增益随种苗翻倍。
///   账：立账之盘 == 钱包＋万物持有＋人持有＋市持有＋袋＋田株＋洞工＋**栏（灵兽/肥池/饲料/改土沉淀）**。
/// 造局：兽到「猎林」、人住「山脚」——本地作用域内无人可袭（猎户进林捕获、捕完出林）。
/// </summary>
public class StagePenWorldTests
{
    private static WildsWorld NewWorld(ulong seed = 11, long pool = 100_000, int arriveEvery = 2)
    {
        var world = new WildsWorld(WildsRules.Standard with
        {
            FirstBeastAtTick = 1, BeastArriveEveryTicks = int.MaxValue // 世界级游荡关（走地点口径）
        }, Qi.Of(pool), new SeededRng(seed));
        world.RegisterSite(new WildsSiteRules("猎林", "测试猎林",
            MaxWildHerbs: 0, MaxWildBeasts: 6, BeastArriveEveryTicks: arriveEvery,
            WanderingBeastQiMin: 100, WanderingBeastQiMax: 120, OpeningBeastQi: 100));
        return world;
    }

    private static Cultivator NewMan(WildsWorld world, string name)
        => world.BirthMortal(name, "山脚", new SpiritRoot("凡品灵根", 1.0, 34));

    /// <summary>进林擒兽（捕完出林——兽到点时林中无人，兽不袭人、人不杀兽）。</summary>
    private static WildsCarrier CaptureNext(WildsWorld world, Cultivator hunter)
    {
        var beast = world.Beasts.First(b => !b.IsHerb);
        world.MoveMortal(hunter, "猎林");
        Assert.True(world.CaptureBeast(beast, hunter));
        world.MoveMortal(hunter, "山脚");
        return beast;
    }

    [Fact]
    public void 兽栏世界_捕获入栏_不杀不吞蕴灵随兽_栏满不捕_账平()
    {
        var world = NewWorld();
        var pen = world.OpenBeastPen("猎野兽栏", "猎林");
        var hunter = NewMan(world, "猎户");
        world.EndowForTest(hunter, 300);                    // 实力 305——游兽（≤120）皆驯得服

        world.EvolveOneTick();                              // 开野兽至猎林（100 缕·无人可袭）
        var beast = world.Beasts.FirstOrDefault(b => !b.IsHerb);
        Assert.NotNull(beast);
        var stored = beast!.Stored.Strands;
        world.MoveMortal(hunter, "猎林");
        Assert.True(world.CaptureBeast(beast, hunter));     // 捕获成——驯服不是搏杀
        world.MoveMortal(hunter, "山脚");
        Assert.Single(pen.Beasts);                          // 整头入栏
        Assert.Equal(stored, pen.BeastHoldings.Strands);    // 蕴灵随兽易主——不杀不吞
        Assert.DoesNotContain(world.Beasts, b => ReferenceEquals(b, beast)); // 兽离野
        Assert.Equal(0, world.BeastsSlainTotal);            // 没杀——不计毙兽
        Assert.Single(world.DequeueEvents().OfType<BeastCapturedToPen>());
        Assert.True(world.Audit().Passed);                  // 游兽→栏中灵兽：皆载体持有——恒等式不动

        for (var i = 0; i < 3; i++)                         // 再捕三头——栏容四头喂满
        {
            world.EvolveOneTick();
            world.EvolveOneTick();
            CaptureNext(world, hunter);
            Assert.True(world.Audit().Passed);
        }
        Assert.Equal(4, pen.Beasts.Count);
        Assert.Equal(pen.Capacity, pen.Beasts.Count);

        world.EvolveOneTick();
        world.EvolveOneTick();                              // 第五头到——栏满
        var fifth = world.Beasts.FirstOrDefault(b => !b.IsHerb);
        Assert.NotNull(fifth);
        world.MoveMortal(hunter, "猎林");
        Assert.False(world.CaptureBeast(fifth!, hunter));   // 栏满不捕（负向抑制）
        world.MoveMortal(hunter, "山脚");
        Assert.Contains(world.Beasts, b => ReferenceEquals(b, fifth));      // 兽仍在野
        Assert.Equal(4, pen.Beasts.Count);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 兽栏世界_栏中吸灵自天地钱包_灵肥入池_恒等式逐息为零()
    {
        var world = NewWorld(arriveEvery: int.MaxValue);    // 只开野一头（不再续来）
        var pen = world.OpenBeastPen("猎野兽栏", "猎林");
        var hunter = NewMan(world, "猎户");
        world.EndowForTest(hunter, 300);
        world.EvolveOneTick();
        CaptureNext(world, hunter);

        var wallet0 = world.WalletBalance.Strands;
        var beast0 = pen.BeastHoldings.Strands;
        for (var t = 0; t < 60; t++)
        {
            world.EvolveOneTick();
            Assert.True(world.Audit().Passed, $"第 {world.Tick} 息世界账违例：{world.Audit()}");
        }
        Assert.True(pen.BeastHoldings.Strands > beast0);    // 栏中灵兽吸灵长身（至品阶上限自停）
        Assert.True(pen.Ledger.DrawnTotal > 0);             // 吸的是天地钱包的 Draw——不是凭空生灵
        Assert.True(world.WalletBalance.Strands < wallet0); // 钱包真实划出（共享钱包口径）
        Assert.True(pen.FertilizerPool.IsPositive);         // 灵肥入池——自灵兽蕴灵挪出（转移非产出）
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 兽栏世界_改土沉淀_种苗上限随品阶_肥不够整笔不成()
    {
        var world = NewWorld(arriveEvery: int.MaxValue);    // 只开野一头
        var pen = world.OpenBeastPen("猎野兽栏", "猎林");
        var hunter = NewMan(world, "猎户");
        world.EndowForTest(hunter, 300);
        world.EvolveOneTick();
        CaptureNext(world, hunter);

        for (var t = 0; t < 1_100; t++)                     // 1100 息肥池＝温养档 1 缕/息×1100＝1100（世界局温养档 2026-12-24）
        {
            world.EvolveOneTick();
            if (t % 50 == 0) Assert.True(world.Audit().Passed, $"第 {world.Tick} 息世界账违例：{world.Audit()}");
        }
        Assert.True(pen.FertilizerPool.Strands >= 1_000, $"肥池 {pen.FertilizerPool.Strands} 缕——不够改土");
        var farmer = NewMan(world, "农人");                 // 农人生在长跑后（1100 息＝91 岁——凡人熬不过）
        world.EndowForTest(farmer, 2_500);

        var plot = world.OpenFarm("旷野药田", "旷野", "碧穗参");
        Assert.Equal(0, plot.SoilGrade);                    // 初始皆下品
        Assert.True(world.ImproveSoilWithPen(plot));        // 改土成：下→中（1000 缕）
        Assert.Equal(1, plot.SoilGrade);
        Assert.Equal(1_000, pen.AppliedToSoil.Strands);     // 灵肥沉淀入土——转移非产出
        Assert.Single(plot.DequeueEvents().OfType<PlotSoilImproved>());
        Assert.True(world.Audit().Passed);

        var planted = plot.Plant(farmer, Qi.Of(2_500));     // 种苗上限随品阶：下品 1000 → 中品 2000
        Assert.Equal(2_000, planted.Strands);
        Assert.Equal(2_000, plot.SeedHoldings);

        Assert.False(world.ImproveSoilWithPen(plot));       // 肥不够（余 200 ＜ 中→上 2000）——整笔不成
        Assert.Equal(1, plot.SoilGrade);

        for (var t = 0; t < 12; t++)
        {
            world.EvolveOneTick();
            Assert.True(world.Audit().Passed);
        }
        var harvested = plot.HarvestAll(farmer);            // 年满整收
        Assert.Equal(4_000, harvested.Strands);             // 种苗 2000＋年增益 2000（翻倍自钱包）
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 兽栏世界_捕获时兽舔袋落地成无主袋_账平()
    {
        var world = new WildsWorld(WildsRules.Standard with
        {
            FirstBeastAtTick = 1, FirstBeastQi = 500,       // 凶兽——噬得动凡人（旧版不分区：兽不限地袭最弱）
            BeastArriveEveryTicks = int.MaxValue,
            BeastAttackCooldownTicks = 30
        }, Qi.Of(100_000), new SeededRng(23));
        var pen = world.OpenBeastPen("旷野兽栏", "旷野");
        var weak = world.BirthMortal("苦主", "旷野", new SpiritRoot("凡品灵根", 1.0, 34));
        world.MintStonesForTest(weak, 7);                   // 随身 7 石——被噬入袋
        var hunter = world.BirthMortal("猎户", "旷野", new SpiritRoot("凡品灵根", 1.0, 34));
        world.EndowForTest(hunter, 1_000);                  // 实力 1005 ≥ 兽 500——驯得服

        for (var t = 0; t < 12; t++) world.EvolveOneTick();
        Assert.DoesNotContain(world.Cultivators, m => m.Id == weak.Id); // 苦主被噬（袋被兽舔走）

        var beast = world.Beasts.First(b => !b.IsHerb);
        Assert.True(world.CaptureBeast(beast, hunter));     // 捕获——袋随兽到不了栏（栏只收活兽）
        Assert.Single(pen.Beasts);
        Assert.Single(world.GroundBags);                    // 袋落地成无主袋（倒计时重启——照袋律）
        Assert.Equal(7, world.GroundBags[0].Stones);
        Assert.True(world.Audit().Passed);                  // 袋内封灵计持——账平
    }
}
