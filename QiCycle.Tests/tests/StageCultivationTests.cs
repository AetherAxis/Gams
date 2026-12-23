using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯七「荒野垦殖」修士章验收（DESIGN.md 修士章——一条规则一组单元测试）：
///   修·一【小层炼化】：攒满本层需求（base×1.35^层÷灵根倍率）掷小层成数（92/85/75）
///   ——成则炼入修为层进一；败则灵气分毫不动（稳步，同境之内无门只有台阶）；
///   **无诀不炼**（修炼入门必须知识）：吐纳诀不在手攒满也不掷——层进封死，受诀解封。
///   修·二【大境界之门】：吃丹硬前置（不吃丹攒得再满也进不了门）＋黄金窗口
///   （窗前×0.1/窗内×1.0/窗后指数衰减）＋一生限次＋门后冷却＋败散六成。
///   修·三【破境延寿】：寿元抬至新境上限（筑基 200 年/金丹 300 年）。
///   修·四【寿尽坐化】：12 息＝1 年——寿尽全额归还天地、位子悬空（位子不随人走）。
///   修·五【灵根＝消化收率】：需求÷倍率（资质决定消化速度，不生一缕）。
/// </summary>
public class StageCultivationTests
{
    /// <summary>剧本骰（掷骰确定性：按序出值、用尽粘滞末值——层成数与门成数都可控）。</summary>
    private sealed class ScriptedRng(params double[] rolls) : IRng
    {
        private int _i;
        public double NextDouble() => rolls[Math.Min(_i++, rolls.Length - 1)];
        public double NextRange(double min, double max) => min;
        public long NextLong(long min, long max) => min;
    }

    /// <summary>测试用根（倍率定值——掷骰谱是 BirthMortal 的事）。</summary>
    private static SpiritRoot Root(double mult) => new($"测试根×{mult}", mult, 100);

    /// <summary>直推年龄（绕开世界演化——测试只调年龄，不引兽）。</summary>
    private static void AgeTo(Cultivator mortal, long ticks)
    {
        for (var i = 0; i < ticks; i++) mortal.AgeOneTick();
    }

    /// <summary>逐层爬（每层 Endow 本层需求，掷到中为止——小层败不损灵气，原地再试是规则）。
    /// 爬层先受业吐纳诀（修·一无诀不炼——诀不在手攒满也不掷）。</summary>
    private static void ClimbLayers(WildsWorld world, Cultivator mortal, int layers)
    {
        world.ReceiveManual(mortal, ChiefManual.BreathingName); // 受业入册（去重——多次爬层只记一次）
        for (var l = 0; l < layers; l++)
        {
            world.EndowForTest(mortal, world.RootNeedOf(mortal));
            while (world.Cultivate(mortal) != CultivateResult.Advanced) { }
        }
    }

    [Fact]
    public void 修一_小层炼化_攒满即炼_层进一()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new ScriptedRng(0.1));
        var mortal = world.BirthMortal("孟小楼", null, Root(1.0)); // 凡根：需求即原值
        world.ReceiveManual(mortal, ChiefManual.BreathingName); // 受业吐纳诀——修炼入门
        world.EndowForTest(mortal, 160); // 炼气一层需求＝base 160

        var result = world.Cultivate(mortal);

        Assert.Equal(CultivateResult.Advanced, result);    // 92% 成数——掷中
        Assert.Equal(0, mortal.Qi.Strands);                // 炼入修为（Qi→Invested，账户内转移）
        Assert.Equal(160, mortal.Invested.Strands);
        Assert.Equal(1, mortal.Layer);                     // 炼气一层已破——层进一
        Assert.True(world.Audit().Passed);                 // 灵气账分毫不动
        var e = world.DequeueEvents().OfType<RealmLayerCultivated>().Single();
        Assert.Equal("炼气", e.RealmName);
        Assert.Equal(1, e.NewLayer);
        Assert.Equal(160, e.Refined.Strands);
    }

    [Fact]
    public void 修一_无诀不炼_攒满也不掷层进封死()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new ScriptedRng(0.1));
        // 一诀既出：世上第一个气满者已憋出吐纳诀（涌·一，一技一悟烧掉）——本测的是后来者的封死
        var first = world.BirthMortal("王首满", null, Root(1.0));
        world.EndowForTest(first, 160);
        world.Cultivate(first);
        Assert.Single(world.DequeueEvents().OfType<KnowledgeEmerged>()); // 首满者憋出

        var mortal = world.BirthMortal("孟小楼", null, Root(1.0));
        world.EndowForTest(mortal, 160); // 攒满一层需求——但没吐纳诀

        var result = world.Cultivate(mortal);

        Assert.Equal(CultivateResult.NoManual, result);   // 无诀不炼：攒满也不掷
        Assert.Equal(160, mortal.Qi.Strands);             // 灵气原地不动（在身可用——防身/交易）
        Assert.Equal(0, mortal.Invested.Strands);          // 炼不成修为——散气不入脉
        Assert.Equal(0, mortal.Layer);                     // 层进封死
        Assert.Empty(world.DequeueEvents().OfType<RealmLayerCultivated>()); // 没有层进事件
        Assert.Empty(world.DequeueEvents().OfType<KnowledgeEmerged>());     // 也没有涌现——只能靠交易
        Assert.True(world.Audit().Passed);                 // 知识不入灵气账——账分毫不动
    }

    [Fact]
    public void 修一_受诀解封_攒满即炼层进恢复()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new ScriptedRng(0.1));
        // 一诀既出（首满者已憋出，一技一悟烧掉）——本测者无涌现可蹭，只能受业
        var first = world.BirthMortal("王首满", null, Root(1.0));
        world.EndowForTest(first, 160);
        world.Cultivate(first);
        world.DequeueEvents(); // 清掉首满者的涌现事件

        var mortal = world.BirthMortal("孟小楼", null, Root(1.0));
        world.EndowForTest(mortal, 160);
        Assert.Equal(CultivateResult.NoManual, world.Cultivate(mortal)); // 封死在先（无涌现可蹭）

        world.ReceiveManual(mortal, ChiefManual.BreathingName); // 受业（涌现事件与买诀同型入口）

        Assert.Equal(CultivateResult.Advanced, world.Cultivate(mortal)); // 解封——层进恢复
        Assert.Equal(1, mortal.Layer);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 修一_未满不炼_末层修炼改去闯门()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new ScriptedRng(0.1));
        var mortal = world.BirthMortal("孟小楼", null, Root(1.0));
        world.EndowForTest(mortal, 100); // 不够一层

        Assert.Equal(CultivateResult.NotFull, world.Cultivate(mortal));
        Assert.Equal(100, mortal.Qi.Strands);             // 攒的还在——先去劳动
        Assert.Equal(0, mortal.Invested.Strands);

        // 爬满八层（一层→九层；末层 index 8）
        ClimbLayers(world, mortal, 8);
        Assert.Equal(8, mortal.Layer);
        world.EndowForTest(mortal, world.RootNeedOf(mortal));
        Assert.Equal(CultivateResult.AtLastLayer, world.Cultivate(mortal)); // 末层已破满——修炼改闯门
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 修五_灵根消化收率_需求随倍率折()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(47));
        var fake = world.BirthMortal("伪根子", null, new SpiritRoot("伪根", 0.5, 30));
        var plain = world.BirthMortal("凡根子", null, new SpiritRoot("凡品灵根", 1.0, 34));
        var heaven = world.BirthMortal("天根子", null, new SpiritRoot("天品灵根", 2.2, 11));

        // 灵根＝消化收率（定标：挂炼化需求——资质决定消化速度，不生一缕）
        Assert.Equal(320, world.RootNeedOf(fake));   // 160/0.5——伪根爬得慢
        Assert.Equal(160, world.RootNeedOf(plain));  // 凡根即原值
        Assert.Equal(73, world.RootNeedOf(heaven));  // round(160/2.2)——天根爬得快
    }

    [Fact]
    public void 修二_破境吃丹硬前置_无丹不入门()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(53));
        var mortal = world.BirthMortal("孟小楼", null, Root(1.0));
        ClimbLayers(world, mortal, 8);               // 炼气九层（末层）
        var need = world.RootNeedOf(mortal);
        world.EndowForTest(mortal, need);            // 攒满末层需求

        Assert.Equal(BreakthroughResult.NoPill, world.Breakthrough(mortal)); // 无丹——攒得再满也进不了门
        Assert.Equal(need, mortal.Qi.Strands);       // 灵气分毫未动
        Assert.Equal(0, mortal.GateAttempts);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 修二_金丹门丹名_筑基丹不顶用()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(200_000), new SeededRng(59));
        var mortal = world.BirthMortal("金丹客", null, Root(1.0));
        mortal.AdvanceRealm(2400);                   // 造局：已是筑基
        ClimbLayers(world, mortal, 2);               // 筑基初→后期（末层）
        world.EndowForTest(mortal, world.RootNeedOf(mortal) + 300);
        mortal.Spend(Qi.Of(300)); // 造局来路：随身灵气让位给丹（账才平——丹不凭空生）
        mortal.ReceivePill(new Pill("筑基丹", Qi.Of(300), 3)); // 带错了丹

        // →金丹要九转金丹：筑基丹不顶用（丹方与品阶对应——金丹丹方待炼制扩产拍板）
        Assert.Equal(BreakthroughResult.NoPill, world.Breakthrough(mortal));
        Assert.Single(mortal.Pills);                 // 丹没被吃（没进门先没吃药）
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 修二_破境窗内成_境界晋升_丹已入口_寿元抬上限()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new ScriptedRng(0.1)); // 层层中＋门掷中
        var mortal = world.BirthMortal("孟小楼", null, Root(1.0));
        ClimbLayers(world, mortal, 8);
        var need = world.RootNeedOf(mortal);
        var investedBefore = mortal.Invested.Strands;
        world.EndowForTest(mortal, need + 300);
        mortal.Spend(Qi.Of(300)); // 造局来路：随身灵气让位给丹（账才平——丹不凭空生）
        AgeTo(mortal, 300);       // 25 岁——黄金窗口内（22–80）
        mortal.ReceivePill(new Pill("筑基丹", Qi.Of(300), 3));

        // 两段式第一段：服丹即蕴藏——闭关，本息不掷（炼化期是突破的时间瓶颈）
        var take = world.Breakthrough(mortal);
        Assert.Equal(BreakthroughResult.Retreating, take);
        Assert.Empty(mortal.Pills);                     // 丹入口不退
        Assert.Equal(300, mortal.Digesting.Strands);   // 药力蕴藏（闭关一年）

        // 闭关中再叩门：药力未化——仍不掷
        Assert.Equal(BreakthroughResult.Retreating, world.Breakthrough(mortal));

        for (var i = 0; i < 12; i++) { mortal.AgeOneTick(); mortal.TickDigest(); } // 闭关一年（312 息仍窗内）
        Assert.Equal(need + 300, mortal.Qi.Strands);   // 药力到账——丹力并入随身灵气
        Assert.Equal(0, mortal.Digesting.Strands);

        // 两段式第二段：门丹在身（HadGatePill）——掷门
        var result = world.Breakthrough(mortal);

        Assert.Equal(BreakthroughResult.Success, result);   // 窗内 60% 成数——掷中
        Assert.Equal(1, mortal.RealmIndex);                 // 筑基
        Assert.Equal(0, mortal.Layer);                      // 新境界从初期重来
        Assert.Empty(mortal.Pills);                         // 丹已入口（吃下去就不退）
        Assert.Equal(300, mortal.Qi.Strands);               // 丹力到账后掷门：need 炼入修为，300 留体
        Assert.Equal(investedBefore + need, mortal.Invested.Strands); // 末层需求炼入修为
        Assert.Equal(2400, mortal.LifespanInTicks);         // 修三：寿元抬至筑基 200 年
        Assert.Equal(0, mortal.GateAttempts);               // 新境界有新的门
        Assert.False(mortal.HadGatePill);                   // 晋升即清——新门要新钥匙
        Assert.True(world.Audit().Passed);
        var broken = world.DequeueEvents().OfType<RealmGateBroken>().Single();
        Assert.Equal("炼气", broken.FromRealm);
        Assert.Equal("筑基", broken.ToRealm);
    }

    [Fact]
    public void 修二_破境窗内败_六成溃散归天_限次记一_冷却三年()
    {
        // 剧本 0.9：小层成数 92% 层层过（0.9<0.92）→ 门掷 0.9 ≥ 60%——必败
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new ScriptedRng(0.9));
        var mortal = world.BirthMortal("孟小楼", null, Root(1.0));
        ClimbLayers(world, mortal, 8);
        var need = world.RootNeedOf(mortal);
        world.EndowForTest(mortal, need + 300);
        mortal.Spend(Qi.Of(300)); // 造局来路：丹不凭空生
        AgeTo(mortal, 300);
        mortal.ReceivePill(new Pill("筑基丹", Qi.Of(300), 3));
        var walletBefore = world.WalletBalance.Strands;

        // 两段式：服丹闭关 → 一年炼化 → 掷门
        Assert.Equal(BreakthroughResult.Retreating, world.Breakthrough(mortal));
        for (var i = 0; i < 12; i++) { mortal.AgeOneTick(); mortal.TickDigest(); }
        var result = world.Breakthrough(mortal);

        Assert.Equal(BreakthroughResult.Fail, result);      // 窗内 60%——这次没掷中
        var dissipated = need * 60 / 100;
        Assert.Equal(need + 300 - dissipated, mortal.Qi.Strands); // 攒份六成散、四成留体、丹力在体内
        Assert.Equal(walletBefore + dissipated, world.WalletBalance.Strands); // 溃散归还天地
        Assert.Equal(1, mortal.GateAttempts);               // 一生限次记一
        Assert.Equal(36, mortal.GateCooldown);              // 门后冷却三年（36 息）
        Assert.False(mortal.HadGatePill);                   // 掷毕清名——再闯再服新丹
        Assert.True(world.Audit().Passed);
        var failed = world.DequeueEvents().OfType<RealmGateFailed>().Single();
        Assert.Equal(dissipated, failed.Dissipated.Strands);

        // 冷却未过：疗伤未毕，门不开
        world.EndowForTest(mortal, need + 300);
        mortal.Spend(Qi.Of(300));
        mortal.ReceivePill(new Pill("筑基丹", Qi.Of(300), 3));
        Assert.Equal(BreakthroughResult.Cooldown, world.Breakthrough(mortal));

        // 限次用尽：掷完即此生无门（直推到 5 次）
        for (var i = 0; i < 4; i++) mortal.SpendGateAttempt();
        world.EndowForTest(mortal, need);
        Assert.Equal(BreakthroughResult.OutOfAttempts, world.Breakthrough(mortal)); // 此生无门
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 修二_黄金窗口曲线_窗前窗内窗后()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(200_000), new SeededRng(71));
        var young = world.BirthMortal("早慧子", null, Root(1.0));
        var mid = world.BirthMortal("正当年", null, Root(1.0));
        var old = world.BirthMortal("迟暮客", null, Root(1.0));
        foreach (var m in new[] { young, mid, old }) ClimbLayers(world, m, 8); // 各自到炼气末层
        AgeTo(young, 100);  // 8 岁——窗前（火候未到）
        AgeTo(mid, 300);    // 25 岁——窗内（黄金窗口）
        AgeTo(old, 2000);   // 166 岁——窗后（指数衰减）

        // 成数＝门 p × factor：窗前 ×0.1 · 窗内 ×1.0 · 窗后 exp(−(age−w1)/τ)
        Assert.Equal(0.06, world.GateChanceOf(young), 5);
        Assert.Equal(0.60, world.GateChanceOf(mid), 5);
        Assert.Equal(0.60 * Math.Exp(-(2000 - 960) / 300.0), world.GateChanceOf(old), 5);
    }

    [Fact]
    public void 修二_金丹圆满即人间至境_无层可破无门可闯()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(200_000), new SeededRng(73));
        var mortal = world.BirthMortal("至境者", null, Root(1.0));
        mortal.AdvanceRealm(2400);
        mortal.AdvanceRealm(3600);                   // 造局：已是金丹
        ClimbLayers(world, mortal, 2);               // 金丹初→后期（末层）
        world.EndowForTest(mortal, world.RootNeedOf(mortal));

        Assert.Equal(CultivateResult.Capped, world.Cultivate(mortal));       // 无层可破
        Assert.Equal(BreakthroughResult.Capped, world.Breakthrough(mortal)); // 金丹之上无境——坐化是唯一出口
        Assert.Equal(0.0, world.GateChanceOf(mortal));                       // 至境无门可谈（不越界取门表）
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 修四_寿尽坐化_全额归天_田归无主池()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(79));
        var chief = world.BirthMortal("陈守拙", "旷野", Root(1.0));
        var market = world.OpenMarket("旷野"); // 常设市（拾取编织用——本测不涉）
        var plot = world.OpenFarm("旷野灵田", "旷野");
        world.EndowForTest(chief, 500);              // 强过荒野诸兽——寿尽是唯一死法
        plot.Plant(chief, Qi.Of(100));               // 下种即占（田·一）——名下有田
        Assert.Equal(chief.Id, plot.Holder);

        for (var t = 0; t < 960; t++) world.EvolveOneTick(); // 80 年（凡人寿元）

        Assert.Equal(0, world.Cultivators.Count);    // 人不在了
        Assert.Equal(1, world.PassedAwayTotal);
        Assert.Null(plot.Holder);                    // 人死田荒（田·三——名下田归无主池）
        var passed = world.DequeueEvents().OfType<WildsMortalPassedAway>().Single();
        Assert.Equal("陈守拙", passed.Name);
        Assert.True(passed.Returned.IsPositive);     // 灵气＋修为全额归还
        Assert.True(world.Audit().Passed);           // 一缕不灭
    }

    [Fact]
    public void 修四_坐化时蕴藏药力未化_随全额归还天地()
    {
        // 药力蕴藏占盘——人没了药力还在账上（一缕不灭，只是没等到化）
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new SeededRng(83));
        var mortal = world.BirthMortal("带药坐化者");
        world.EndowForTest(mortal, 100);
        world.EatRawHerb(mortal, Qi.Of(100), 50);    // 吃时散半归天、半额蕴藏（两年才化）
        Assert.Equal(50, mortal.Digesting.Strands);
        var walletBefore = world.WalletBalance.Strands;

        AgeTo(mortal, mortal.LifespanInTicks - 1);   // 直推寿元前夜（不引兽）
        world.EvolveOneTick();                       // 下一息寿尽坐化（aging 段先于兽袭——人已不在）

        Assert.Equal(0, world.Cultivators.Count);    // 人不在了
        // 钱包＋场上兽合计（那一息首波饿兽也上门划走 3 缕——账各归各）
        var holdAll = world.WalletBalance.Strands + world.Beasts.Sum(b => b.Stored.Strands);
        Assert.Equal(walletBefore + 50, holdAll);    // 蕴藏未化也全额归还
        var passed = world.DequeueEvents().OfType<WildsMortalPassedAway>().Single();
        Assert.Equal(50, passed.Returned.Strands);   // 归还额里含那半份药力
        Assert.True(world.Audit().Passed);           // 蕴藏离盘——账仍平
    }
}
