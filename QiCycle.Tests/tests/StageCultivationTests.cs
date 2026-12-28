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
///   修·三【破境延寿】：寿元抬至新境上限（筑基 200 年/金丹 500 年；元婴 1000 年为未来第四境预置）。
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

    /// <summary>直推到指定年龄（绕开世界演化——测试只调年龄，不引兽）。</summary>
    private static void AgeTo(Cultivator mortal, long targetAge)
    {
        while (mortal.AgeInTicks < targetAge) mortal.AgeOneTick();
    }

    /// <summary>炼化至体内药力清空（一年丹蕴藏期满）。</summary>
    private static void SettleDigest(Cultivator mortal)
    {
        var guard = 0;
        while (mortal.Digesting.IsPositive && guard++ < 120)
        {
            mortal.AgeOneTick();
            mortal.TickDigest();
        }
    }

    /// <summary>造局：自钱包注灵凝成指定丹（丹来路正、账平），服下并（默认）炼化至可用丹气。
    /// 返回本次服下的丹气总额。</summary>
    private static long FeedPillQi(WildsWorld world, Cultivator mortal, string pillName, long need,
        bool settle = true)
    {
        var spec = GoodCatalog.Of(pillName);
        // 2026-12-25 修：按**记名实值**（折后入账）判够——原按「蕴灵全额」计数，层段折扣下记名折后
        // 不足会 NeedPill 死循环；对口丹全额修复后粒数＝need/蕴灵。批量吃完再一次消化结算（年龄只推一期）。
        long eaten = 0;
        while (mortal.PillQiStrandsOf(pillName) + mortal.DigestingPillStrandsOf(pillName) < need)
        {
            world.EndowForTest(mortal, spec.QiPerUnit);
            mortal.Spend(Qi.Of(spec.QiPerUnit));
            mortal.ReceivePill(new Pill(pillName, Qi.Of(spec.QiPerUnit), spec.Grade));
            var pill = mortal.Pills.First(p => p.Name == pillName);
            world.EatPill(mortal, pill);
            eaten += pill.Qi.Strands;
        }
        if (settle) SettleDigest(mortal);
        return eaten;
    }

    /// <summary>逐层爬（练气 1~3 层对口＝灵米/灵鱼肉/妖兽肉/纳气丹——造化用纳气丹；4-6 层凝元丹、7-9 层固元丹；
    /// 筑基期小层培元丹；金丹小层玄元丹（2026-12-25 七拍）；掷到中为止——小层败不损对口气，原地再试是规则）。
    /// 爬层先受业吐纳诀（修·一无诀不炼——诀不在手攒满也不掷）。</summary>
    private static void ClimbLayers(WildsWorld world, Cultivator mortal, int layers)
    {
        mortal.StartCultivationForTest(); // 造局开脉（十拍：吃了引气丹才修行——测试直接开脉）
        for (var l = 0; l < layers; l++)
        {
            if (world.Cultivation.IsAtSubGate(mortal.RealmIndex, mortal.Layer))
            {
                // 子门（2026-12-28 拍板）：段末层须服子门丹破门入下段——造局按「破子门成」口径
                // 炼入本层需求＋一粒子门丹丹气、层进一（子门成败本身由专项测试覆盖）
                var subPill = world.Cultivation.SubGatePillFor(mortal.RealmIndex, mortal.Layer)!;
                var pillQi = GoodCatalog.Of(subPill).QiPerUnit;
                var subNeed = world.RootNeedOf(mortal);
                world.EndowForTest(mortal, subNeed);
                FeedPillQi(world, mortal, subPill, pillQi);
                mortal.RefinePillQi(Qi.Of(pillQi), subPill);
                mortal.Refine(Qi.Of(subNeed));
                mortal.AdvanceLayer();
                mortal.ClearSubGateState();
                continue;
            }
            var need = world.RootNeedOf(mortal);
            // 层进需对口气（2026-12-24 拍板＋2026-12-25 六拍增妖兽肉）：练气 1~3 层＝灵米/灵鱼肉/妖兽肉/纳气丹；4-6 层凝元丹、7-9 层固元丹——
            // 每一缕层进灵气都须来自对口来源（吃别的不能顶用）
            var sources = world.Cultivation.LayerSourcesFor(mortal.RealmIndex, mortal.Layer);
            if (sources is { Count: 1 }) FeedPillQi(world, mortal, sources[0], need);
            else if (sources is { Count: > 1 }) FeedPillQi(world, mortal, "纳气丹", need);
            else world.EndowForTest(mortal, need);
            while (world.Cultivate(mortal) != CultivateResult.Advanced) { }
        }
    }

    /// <summary>造局：自钱包注灵买指定口粮生食（半损）并炼化——入体半额记来源（灵米/灵鱼肉/妖兽肉）。</summary>
    private static void FeedRawFood(WildsWorld world, Cultivator mortal, string crop, long need)
    {
        var raw = need * 100 / 50; // 生食转化 50%——吃下 2 倍才能得 need 缕入体
        world.EndowForTest(mortal, raw);
        world.EatRawHerb(mortal, Qi.Of(raw), 50, crop);
        SettleDigest(mortal);
    }

    [Fact]
    public void 修一_小层炼化_攒满即炼_层进一()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(10_000), new ScriptedRng(0.1));
        var mortal = world.BirthMortal("孟小楼", null, Root(1.0)); // 凡根：需求即原值
        mortal.StartCultivationForTest(); // 造局开脉（十拍：吃引气丹踏上修行路）
        FeedRawFood(world, mortal, "灵米", 160); // 练气一层需求＝base 160：灵米（1~3 层对口"丹"）生食半额入体 160 缕
        Assert.Equal(160, mortal.PillQiStrandsOf("灵米"));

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
        Assert.Empty(world.DequeueEvents().OfType<KnowledgeEmerged>()); // 十拍：首满者不憋「诀」——修行之门是引气丹

        var mortal = world.BirthMortal("孟小楼", null, Root(1.0));
        world.EndowForTest(mortal, 160); // 攒满一层需求——但没吐纳诀

        var result = world.Cultivate(mortal);

        Assert.Equal(CultivateResult.NoIgnition, result);   // 修行未启（未服引气丹）：攒满也不掷——开脉靠药不靠诀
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
        Assert.Equal(CultivateResult.NoIgnition, world.Cultivate(mortal)); // 封死在先（未开脉——无丹可蹭）

        mortal.StartCultivationForTest(); // 开脉（十拍：引气丹开脉——无「受业」入口）
        FeedRawFood(world, mortal, "灵米", 160); // 受诀后仍须对口来源：灵米半额入体 160 缕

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
        var qiBefore = mortal.Qi.Strands;
        world.EndowForTest(mortal, need);            // 攒满末层需求（含爬层余气）

        Assert.Equal(BreakthroughResult.NoPill, world.Breakthrough(mortal)); // 无丹——攒得再满也进不了门
        Assert.Equal(qiBefore + need, mortal.Qi.Strands); // 灵气分毫未动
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
        var need = world.RootNeedOf(mortal);
        var gateQi = FeedPillQi(world, mortal, "筑基丹", need); // 服够筑基丹丹气——但金丹门要结金丹

        // →金丹要结金丹：筑基丹丹气不顶用（丹名不对，吃别的都不算）
        Assert.Equal(BreakthroughResult.NoPill, world.Breakthrough(mortal));
        Assert.True(mortal.PillQiStrandsOf("筑基丹") >= need); // 筑基丹气在身，却不是对口门丹
        Assert.Equal(0, mortal.PillQiStrandsOf("结金丹"));
        Assert.Equal(85, mortal.PillQiStrandsOf("培元丹")); // 爬筑基两层余 85 缕培元丹气留体（非门丹，不顶金丹门）
        Assert.Equal(gateQi + 85, mortal.Qi.Strands); // 培元丹余气 85＋筑基丹气 3600——丹气分毫未动
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 修一_筑基期层进需培元丹_普通灵气与错丹一概不顶()
    {
        // 2026-12-24 四拍「整个筑基期也需要，筑基期专门的丹药」：筑基期小层（初→中、中→后）
        // 每一缕层进灵气须来自培元丹（三阶·公开方·650 缕/粒）——普通灵气/筑基丹/结金丹一概不顶。
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(400_000), new SeededRng(61));
        var mortal = world.BirthMortal("筑基客", null, Root(1.0));
        mortal.AdvanceRealm(2400);                   // 造局：已是筑基初期
        mortal.StartCultivationForTest(); // 造局开脉（十拍：引气丹）
        var need = world.RootNeedOf(mortal);         // 入筑基中期需 1900（基准根）

        // 普通灵气攒满也不掷
        world.EndowForTest(mortal, need);
        Assert.Equal(CultivateResult.NeedPill, world.Cultivate(mortal));
        Assert.Equal(0, mortal.Layer);
        Assert.Equal(need, mortal.Qi.Strands);

        // 错丹不顶用：筑基丹（门丹）/结金丹（金丹门丹）都不算筑基期对口
        FeedPillQi(world, mortal, "筑基丹", GoodCatalog.Of("筑基丹").QiPerUnit);   // 一粒门丹（950）
        FeedPillQi(world, mortal, "结金丹", GoodCatalog.Of("结金丹").QiPerUnit);   // 一粒门丹（2250）
        Assert.Equal(CultivateResult.NeedPill, world.Cultivate(mortal));
        Assert.Equal(0, mortal.Layer);
        Assert.True(mortal.PillQiStrandsOf("筑基丹") >= GoodCatalog.Of("筑基丹").QiPerUnit);
        Assert.True(mortal.PillQiStrandsOf("结金丹") >= GoodCatalog.Of("结金丹").QiPerUnit);

        // 培元丹 2 粒＝1300 缕＜1900：仍不掷
        FeedPillQi(world, mortal, "培元丹", 1300);
        Assert.Equal(CultivateResult.NeedPill, world.Cultivate(mortal));
        Assert.Equal(0, mortal.Layer);

        // 第 3 粒：1950 ≥ 1900——每一缕都来自培元丹，层进成（入筑基中期），对口丹气只炼入 1900 缕
        var pillsBefore = FeedPillQi(world, mortal, "培元丹", 1950); // 已服/化 1300，补 1 粒 650
        Assert.Equal(650, pillsBefore);
        Assert.Equal(CultivateResult.Advanced, world.Cultivate(mortal));
        Assert.Equal(1, mortal.Layer);
        Assert.Equal(50, mortal.PillQiStrandsOf("培元丹")); // 余 50 缕培元丹气留体
        Assert.Equal(GoodCatalog.Of("筑基丹").QiPerUnit, mortal.PillQiStrandsOf("筑基丹")); // 错丹气仍在（但不顶层进）
        Assert.Equal(GoodCatalog.Of("结金丹").QiPerUnit, mortal.PillQiStrandsOf("结金丹"));
        Assert.True(world.Audit().Passed);

        // 入筑基后期需 2565：手头 50 缕，服 4 粒＝2600＋50＝2650 ≥ 2565——层进成
        var more = FeedPillQi(world, mortal, "培元丹", 2650);
        Assert.Equal(2600, more);
        Assert.Equal(CultivateResult.Advanced, world.Cultivate(mortal));
        Assert.Equal(2, mortal.Layer);
        Assert.Equal(2650 - 2565, mortal.PillQiStrandsOf("培元丹"));
        Assert.True(world.Audit().Passed);

        // 筑基三层为末层：修炼改闯门（结金丹），不再吃培元丹（LayerSourcesFor 为 null）
        world.EndowForTest(mortal, world.RootNeedOf(mortal));
        Assert.Equal(CultivateResult.AtLastLayer, world.Cultivate(mortal));
    }

    [Fact]
    public void 修二_破境窗内成_境界晋升_丹已入口_寿元抬上限()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new ScriptedRng(0.1)); // 层层中＋门掷中
        var mortal = world.BirthMortal("孟小楼", null, Root(1.0));
        ClimbLayers(world, mortal, 8);
        var need = world.RootNeedOf(mortal);
        var pillQi = GoodCatalog.Of("筑基丹").QiPerUnit;   // 一粒门丹蕴灵（敲门砖——450 缕）
        var qiBeforeGate = mortal.Qi.Strands;
        var investedBefore = mortal.Invested.Strands;
        var gateQi = FeedPillQi(world, mortal, "筑基丹", pillQi, settle: false); // 服一粒门丹（一粒开门——2026-12-25 八拍）
        world.EndowForTest(mortal, need);                  // 末层需求攒满（普通灵气——攒满是层丹的事，门丹只管开门）
        Assert.Empty(mortal.Pills);                        // 丹入口不退
        Assert.Equal(gateQi, mortal.Digesting.Strands);    // 药力蕴藏（闭关一年）

        // 闭关中叩门：药力未化——不掷
        Assert.Equal(BreakthroughResult.Retreating, world.Breakthrough(mortal));

        AgeTo(mortal, 300);       // 25 岁——黄金窗口内（22–100）
        SettleDigest(mortal);     // 闭关一年：丹气化毕
        Assert.Equal(0, mortal.Digesting.Strands);
        Assert.Equal(qiBeforeGate + gateQi + need, mortal.Qi.Strands); // 丹气到账＋末层需求在身
        Assert.Equal(gateQi, mortal.PillQiStrandsOf("筑基丹"));

        // 一粒门丹在手＋气满——掷门
        var result = world.Breakthrough(mortal);

        Assert.Equal(BreakthroughResult.Success, result);   // 窗内 70% 成数——掷中
        Assert.Equal(1, mortal.RealmIndex);                 // 筑基
        Assert.Equal(0, mortal.Layer);                      // 新境界从初期重来
        Assert.Empty(mortal.Pills);                         // 丹已入口（吃下去就不退）
        Assert.Equal(qiBeforeGate, mortal.Qi.Strands);      // 一粒门丹＋末层需求整笔炼入修为（气陡升）
        Assert.Equal(0, mortal.PillQiStrandsOf("筑基丹"));  // 一粒门丹全炼入
        Assert.Equal(investedBefore + need + pillQi, mortal.Invested.Strands); // 末层需求＋一粒门丹炼入修为
        Assert.Equal(2400, mortal.LifespanInTicks);         // 修三：寿元抬至筑基 200 年（金丹 500 年·元婴 1000 年）
        Assert.Equal(0, mortal.GateAttempts);               // 新境界有新的门
        Assert.True(world.Audit().Passed);
        var broken = world.DequeueEvents().OfType<RealmGateBroken>().Single();
        Assert.Equal("炼气", broken.FromRealm);
        Assert.Equal("筑基", broken.ToRealm);
    }

    [Fact]
    public void 修二_破境窗内败_一粒门丹白吃归天_留层修为回吐六成_限次记一_冷却两年()
    {
        // 剧本 0.9：小层成数 92% 层层过（0.9<0.92）→ 门掷 0.9 ≥ 70%——必败
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new ScriptedRng(0.9));
        var mortal = world.BirthMortal("孟小楼", null, Root(1.0));
        ClimbLayers(world, mortal, 8);
        var need = world.RootNeedOf(mortal);
        var pillQi = GoodCatalog.Of("筑基丹").QiPerUnit;  // 一粒门丹蕴灵（敲门砖——950 缕）
        var qiBeforeGate = mortal.Qi.Strands;
        var investedBefore = mortal.Invested.Strands;
        var investLoss = need * 6 / 10;                   // 留层回吐＝本层修为六成（2026-12-27 拍板·不跌层）
        var gateQi = FeedPillQi(world, mortal, "筑基丹", pillQi); // 服一粒门丹并化毕（一粒开门——八拍）
        world.EndowForTest(mortal, need);                 // 末层需求攒满（普通灵气）
        var walletBefore = world.WalletBalance.Strands;
        AgeTo(mortal, 300);

        var result = world.Breakthrough(mortal);

        Assert.Equal(BreakthroughResult.Fail, result);      // 窗内 70%——这次没掷中
        Assert.Equal(qiBeforeGate + gateQi + need - pillQi, mortal.Qi.Strands); // 一粒门丹白吃（全额散归天）——末层攒的气留身（重修之资）
        Assert.Equal(0, mortal.PillQiStrandsOf("筑基丹")); // 门丹丹气全散（相当于没吃）
        Assert.Equal(walletBefore + pillQi + investLoss, world.WalletBalance.Strands); // 一粒药力＋留层修为回吐归还天地（守恒）
        Assert.Equal(8, mortal.Layer);                     // **不跌层**（2026-12-27 拍板·留末层重掷——筑基延寿才真生效）
        Assert.Equal(investedBefore - investLoss, mortal.Invested.Strands); // 本层修为六成回吐
        Assert.Equal(1, mortal.GateAttempts);               // 一生限次记一
        Assert.Equal(24, mortal.GateCooldown);              // 门后冷却两年（24 息）
        Assert.True(world.Audit().Passed);
        var failed = world.DequeueEvents().OfType<RealmGateFailed>().Single();
        Assert.Equal(pillQi, failed.Dissipated.Strands);

        // 留层仍是末层——冷却期内门不开（Retreating/Cooldown），冷却过后可再掷（攒回修为）
        var second = world.Breakthrough(mortal);
        Assert.True(second is BreakthroughResult.Cooldown or BreakthroughResult.Retreating
            or BreakthroughResult.NotFull, $"冷却期掷门应被挡（实得 {second}）");

        // 限次用尽：掷完即此生无门（直推到 8 次）
        for (var i = 0; i < 7; i++) mortal.SpendGateAttempt();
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
        Assert.Equal(0.07, world.GateChanceOf(young), 5);
        Assert.Equal(0.70, world.GateChanceOf(mid), 5);
        Assert.Equal(0.70 * Math.Exp(-(2000 - 1200) / 300.0), world.GateChanceOf(old), 5);
    }

    [Fact]
    public void 修二_金丹圆满即人间至境_无层可破无门可闯()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(200_000), new SeededRng(73));
        var mortal = world.BirthMortal("至境者", null, Root(1.0));
        mortal.AdvanceRealm(2400);
        mortal.AdvanceRealm(6000);                   // 造局：已是金丹（寿元上限 500 年）
        Assert.Equal(6000, mortal.LifespanInTicks);  // 2026-12-25 调整：金丹寿元 300→500 年
        Assert.Equal(12000, world.Cultivation.FutureRealmLifespanTicks(0)); // 元婴 1000 年（content/realms.yaml·futureRealms 预置，未入局）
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

    [Fact]
    public void 修一_层进需对口气_练气1至3层灵米灵鱼肉妖兽肉纳气丹_4至6凝元_7至9固元()
    {
        // 2026-12-24 二拍修正＋三拍补低段＋2026-12-25 六拍增妖兽肉：前三层提升不吃丹可以，
        // 但对口"丹"＝灵米/灵鱼肉/妖兽肉/纳气丹（每一缕层进灵气须来自此四味之一）；
        // 三层以后每一缕层进灵气必须吃对应的丹（4-6 层凝元丹、7-9 层固元丹；筑基门筑基丹）
        // ——吃别的不行，对口气不足不掷。
        var rules = CultivationRules.Standard;
        Assert.Null(rules.LayerPillFor(0, 0));             // 一层→二层：不吃丹（对口＝灵米/灵鱼肉/妖兽肉/纳气丹）
        Assert.Null(rules.LayerPillFor(0, 1));             // 二层→三层：不吃丹
        Assert.Equal(new[] { "灵米", "灵鱼肉", "妖兽肉", "纳气丹" }, rules.LayerSourcesFor(0, 0)); // 一层→二层：四味皆对口
        Assert.Equal(new[] { "灵米", "灵鱼肉", "妖兽肉", "纳气丹" }, rules.LayerSourcesFor(0, 1)); // 二层→三层：四味皆对口
        Assert.Equal("凝元丹", rules.LayerPillFor(0, 2));  // 三层→四层：凝元丹
        Assert.Equal(new[] { "凝元丹" }, rules.LayerSourcesFor(0, 2));
        Assert.Equal("凝元丹", rules.LayerPillFor(0, 3));  // 四层→五层：凝元丹
        Assert.Equal("凝元丹", rules.LayerPillFor(0, 4));  // 五层→六层：凝元丹
        Assert.Equal("固元丹", rules.LayerPillFor(0, 5));  // 六层→七层：固元丹
        Assert.Equal("固元丹", rules.LayerPillFor(0, 6));  // 七层→八层：固元丹
        Assert.Equal("固元丹", rules.LayerPillFor(0, 7));  // 八层→九层：固元丹
        Assert.Null(rules.LayerPillFor(0, 8));             // 九层末层：走闯门（筑基丹）
        Assert.Null(rules.LayerSourcesFor(0, 8));
        Assert.Equal("培元丹", rules.LayerPillFor(1, 0));  // 筑基初期→中期：培元丹
        Assert.Equal(new[] { "培元丹" }, rules.LayerSourcesFor(1, 0));
        Assert.Equal("培元丹", rules.LayerPillFor(1, 1));  // 筑基中期→后期：培元丹
        Assert.Equal(new[] { "培元丹" }, rules.LayerSourcesFor(1, 1));
        Assert.Null(rules.LayerPillFor(1, 2));             // 筑基后期末层：走闯门（结金丹）
        Assert.Null(rules.LayerSourcesFor(1, 2));
        Assert.Equal("玄元丹", rules.LayerPillFor(2, 0));   // 金丹小层：玄元丹（2026-12-25 七拍——金丹期层丹）
        Assert.Equal(new[] { "玄元丹" }, rules.LayerSourcesFor(2, 0));

        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new ScriptedRng(0.1));
        var mortal = world.BirthMortal("层丹子", null, Root(1.0));
        mortal.StartCultivationForTest(); // 造局开脉（十拍：引气丹）

        // 一层→二层：普通灵气不够——每一缕须来自对口"丹"（灵米/灵鱼肉/妖兽肉/纳气丹）
        world.EndowForTest(mortal, world.RootNeedOf(mortal));
        Assert.Equal(CultivateResult.NeedPill, world.Cultivate(mortal)); // 普通灵气不顶层进
        Assert.Equal(0, mortal.Layer);
        FeedRawFood(world, mortal, "灵米", world.RootNeedOf(mortal));    // 灵米生食半额入体 160 缕（对口）
        Assert.Equal(CultivateResult.Advanced, world.Cultivate(mortal));
        Assert.Equal(1, mortal.Layer);
        Assert.Equal(0, mortal.PillQiStrandsOf("灵米"));                 // 对口灵气已炼入修为

        // 二层→三层：灵鱼肉生食半额入体 216 缕（对口）——照样不吃丹可以
        world.EndowForTest(mortal, world.RootNeedOf(mortal));             // 普通灵气仍不顶用
        Assert.Equal(CultivateResult.NeedPill, world.Cultivate(mortal));
        FeedRawFood(world, mortal, "灵鱼肉", world.RootNeedOf(mortal));
        Assert.Equal(CultivateResult.Advanced, world.Cultivate(mortal));
        Assert.Equal(2, mortal.Layer);
        Assert.Empty(mortal.Pills);

        // 三层气满：无对口丹——不掷（NeedPill），卡层者本人悟凝元丹方；灵气分毫不动
        // （4-6 层只认凝元丹，低段三味退出对口）
        world.EndowForTest(mortal, world.RootNeedOf(mortal));
        var before = mortal.Qi.Strands;
        Assert.Equal(CultivateResult.NeedPill, world.Cultivate(mortal));
        Assert.Equal(before, mortal.Qi.Strands);
        Assert.Equal(2, mortal.Layer);
        world.DequeueEvents();
        // 九拍：丹方诀撤出涌·一——卡层不再悟「方」（配方公开，疼的是没丹）

        // 吃别的不行：固元丹（错层丹）＋纳气丹（口粮丹）＋一堆普通灵气都不顶层进
        FeedPillQi(world, mortal, "固元丹", 400);
        FeedPillQi(world, mortal, "纳气丹", 200);
        var withWrongPills = mortal.Qi.Strands;
        Assert.True(withWrongPills > world.RootNeedOf(mortal));
        Assert.Equal(CultivateResult.NeedPill, world.Cultivate(mortal));
        Assert.Equal(withWrongPills, mortal.Qi.Strands);       // 灵气/错丹气分毫不动
        Assert.Equal(2, mortal.Layer);

        // 凝元丹气不足（2 粒＝200 缕＜本层需求 292）——即便随身灵气远超需求也不掷
        var need = world.RootNeedOf(mortal);
        for (var i = 0; i < 2; i++)
        {
            world.EndowForTest(mortal, 100);
            mortal.Spend(Qi.Of(100));
            mortal.ReceivePill(new Pill("凝元丹", Qi.Of(100), 1));
            world.EatPill(mortal, mortal.Pills.Last());
        }
        SettleDigest(mortal);
        Assert.Equal(200, mortal.PillQiStrandsOf("凝元丹"));
        Assert.True(mortal.Qi.Strands >= need);
        Assert.Equal(CultivateResult.NeedPill, world.Cultivate(mortal));
        Assert.Equal(2, mortal.Layer);

        // 第 3 粒凝元丹：丹气 300 ≥ 需求 292——每一缕都来自凝元丹，层进成（只炼化对口丹气）
        world.EndowForTest(mortal, 100);
        mortal.Spend(Qi.Of(100));
        mortal.ReceivePill(new Pill("凝元丹", Qi.Of(100), 1));
        world.EatPill(mortal, mortal.Pills.Last());
        SettleDigest(mortal);
        var investedBefore = mortal.Invested.Strands;
        Assert.Equal(CultivateResult.Advanced, world.Cultivate(mortal));
        Assert.Equal(3, mortal.Layer);                      // 入四层
        Assert.Equal(300 - need, mortal.PillQiStrandsOf("凝元丹")); // 余 8 缕凝元丹气留体
        Assert.Equal(400, mortal.PillQiStrandsOf("固元丹"));        // 错丹气仍在（但不能顶层进·整粒 400 缕——七拍档位纠偏）
        Assert.Equal(200, mortal.PillQiStrandsOf("纳气丹"));
        Assert.Equal(investedBefore + need, mortal.Invested.Strands);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 修一_妖兽肉生食半损_练气1至3层对口_四层起退出对口()
    {
        // 2026-12-25 六拍原话：「动物妖兽自动分解时，还有一个妖兽肉，和灵鱼肉一样也是妖兽肉，
        // 可以练气1层到3层直接吃吸收灵气。」——妖兽肉（份·100·凡品·兽肉·野生）入册：
        // 妖兽自动分解必出（BeastMaterials 六味之一）；与灵鱼肉同为口粮，生食半损、
        // 入体半额按「妖兽肉」记对口气，练气 1~3 层对口来源四味之一；四层起退出对口。
        Assert.Equal(("妖兽肉", "份", 100, 0, GoodKind.Raw, "兽肉"),
            (GoodCatalog.BeastMeat.Crop, GoodCatalog.BeastMeat.Unit, GoodCatalog.BeastMeat.QiPerUnit,
             GoodCatalog.BeastMeat.Grade, GoodCatalog.BeastMeat.Kind, GoodCatalog.BeastMeat.Family));
        Assert.Contains(GoodCatalog.BeastMeat, GoodCatalog.BeastMaterials); // 妖兽自动分解必出
        Assert.Contains(GoodCatalog.BeastMeat, GoodCatalog.Edible);         // 可生食
        var rules = CultivationRules.Standard;
        Assert.Equal(new[] { "灵米", "灵鱼肉", "妖兽肉", "纳气丹" }, rules.LayerSourcesFor(0, 0));
        Assert.Equal(new[] { "灵米", "灵鱼肉", "妖兽肉", "纳气丹" }, rules.LayerSourcesFor(0, 1));
        Assert.Equal(new[] { "凝元丹" }, rules.LayerSourcesFor(0, 2)); // 三层→四层：妖兽肉不再对口

        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new ScriptedRng(0.1));
        var mortal = world.BirthMortal("肉食散修", null, Root(1.0));
        mortal.StartCultivationForTest(); // 造局开脉（十拍：引气丹）

        // 一层→二层：普通灵气不顶；妖兽肉生食半损——吃下 2 倍、入体半数 160 缕记「妖兽肉」对口气
        world.EndowForTest(mortal, world.RootNeedOf(mortal));
        Assert.Equal(CultivateResult.NeedPill, world.Cultivate(mortal));
        FeedRawFood(world, mortal, "妖兽肉", world.RootNeedOf(mortal));
        Assert.Equal(world.RootNeedOf(mortal), mortal.PillQiStrandsOf("妖兽肉"));
        Assert.Equal(CultivateResult.Advanced, world.Cultivate(mortal));
        Assert.Equal(1, mortal.Layer);
        Assert.Equal(0, mortal.PillQiStrandsOf("妖兽肉")); // 对口灵气已炼入修为

        // 二层→三层（练气三层）：妖兽肉照样对口
        world.EndowForTest(mortal, world.RootNeedOf(mortal));
        Assert.Equal(CultivateResult.NeedPill, world.Cultivate(mortal));
        FeedRawFood(world, mortal, "妖兽肉", world.RootNeedOf(mortal));
        Assert.Equal(CultivateResult.Advanced, world.Cultivate(mortal));
        Assert.Equal(2, mortal.Layer);

        // 三层→四层：退出低段对口——再吃妖兽肉也不顶（须凝元丹）
        var need = world.RootNeedOf(mortal);
        world.EndowForTest(mortal, need);
        FeedRawFood(world, mortal, "妖兽肉", need);
        Assert.Equal(need, mortal.PillQiStrandsOf("妖兽肉")); // 记在「妖兽肉」名下，但不在本层对口名单
        Assert.Equal(CultivateResult.NeedPill, world.Cultivate(mortal));
        Assert.Equal(2, mortal.Layer);
        Assert.True(world.Audit().Passed);
    }
}
