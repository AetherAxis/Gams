using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯七「荒野垦殖」逐条验收（DESIGN.md 2.16——从零重立，一条规则一组单元测试）：
///   荒·一【野草自生】冷启动的活路：散生慢长、限株封顶、无人不产溢、采即整株易主；
///   荒·一【野生资源经载体】（R1·2026-12-29）：野药/野矿/安家补给不钱包直付——生成带蕴灵载体、采集整株易主；
///   荒·二【饿兽上门 · 游兽噬人】需求引擎：冷启动第一息饿兽必至（自走棋野怪波），
///   凡体血气毙之、蕴灵归人；强兽噬人则随身归兽、溢出归天——胜败两路账皆平。
/// </summary>
public class StageWildsTests
{
    [Fact]
    public void 荒一_野草自生_慢而封顶_无人不产溢()
    {
        var rules = WildsRules.Standard;
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(7));
        // 上品草 cap 3000、一息两缕——要 1500 息才长满，跑 1600 息让三株都到顶
        for (var t = 0; t < 1_600; t++)
        {
            world.EvolveOneTick();
            Assert.True(world.Audit().Passed, $"第 {world.Tick} 息荒野账违例：{world.Audit()}");
        }

        // 限株：荒野容量封顶（1_200 息给了 50 次破土机会，只留 MaxWildHerbs 株）
        Assert.Equal(rules.MaxWildHerbs, world.Herbs.Count);
        // 每株长满自停：蕴灵到自己的品阶上限就不再吸
        foreach (var herb in world.Herbs)
            Assert.Equal(herb.Cap.Strands, herb.Stored.Strands);

        // 慢：草一息两缕，三株封顶合计不过九千缕——野生的活路，不是主路
        long herbHold = 0, beastHold = 0;
        foreach (var h in world.Herbs) herbHold += h.Stored.Strands;
        foreach (var b in world.Beasts) beastHold += b.Stored.Strands;
        Assert.True(herbHold > 0, "野草一缕未生");
        Assert.True(herbHold <= 3 * GradeRules.CarrierCap(GradeRules.High), "野草吸灵越封顶");
        // 钱包仅有两个出口：野草与游兽（无人时人持有为零）
        Assert.Equal(herbHold + beastHold, world.Ledger.DrawnTotal);

        // 草满之后：再跑一百息一滴不多——无人劳动，荒野不白给
        var drawn = world.Ledger.DrawnTotal;
        for (var t = 0; t < 100; t++) world.EvolveOneTick();
        Assert.Equal(drawn, world.Ledger.DrawnTotal);
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 荒一_采草即易主_整株归人不添一缕()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(11));
        for (var t = 0; t < 600; t++) world.EvolveOneTick();
        var mortal = world.BirthMortal("陈守拙");
        var herb = world.Herbs.First(h => h.Stored.IsPositive);
        var expect = herb.Stored.Strands;

        var got = world.GatherHerb(herb, mortal);

        Assert.Equal(expect, got.Strands);
        Assert.Equal(expect, mortal.Qi.Strands);           // 整株入体
        Assert.DoesNotContain(herb, world.Herbs);          // 采完就没有
        Assert.True(world.Audit().Passed, $"采后账违例：{world.Audit()}");
        var last = world.Ledger.Entries[^1];
        Assert.Equal("易主", last.Op);
        Assert.Equal("野草", last.From);
        Assert.Equal("陈守拙", last.To);
        Assert.Equal(expect, last.Amount.Strands);
    }

    [Fact]
    public void 荒一_野生资源经载体_生成即整株易主_钱包不直付修士()
    {
        // R1·2026-12-29「劳动产出亦经载体」：野药/野矿/安家补给不再钱包直付——
        // 天地生成带蕴灵野载体（转账科目）、采集整株易主（易主科目）——修士无一缕来路不正
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(7));
        var mortal = world.BirthMortal("李采药");
        var walletBefore = world.WalletBalance.Strands;

        var herb = world.SpawnWildResource(900, world.LocationOf(mortal), "筑基采药");
        Assert.NotNull(herb);
        Assert.Equal(900, herb!.Stored.Strands);                        // 载体带蕴灵落地
        Assert.Equal(walletBefore - 900, world.WalletBalance.Strands);  // 钱包已抽——灵进了载体
        Assert.Equal(0, mortal.Qi.Strands);                             // 修士未得一缕：无直通
        Assert.True(world.Audit().Passed);

        var gathered = world.GatherHerb(herb, mortal, "筑基采药", tally: false); // 采集：整株易主（生产流口径）
        Assert.Equal(900, gathered.Strands);
        Assert.Equal(900, mortal.Qi.Strands);
        Assert.True(world.Audit().Passed, $"采后账违例：{world.Audit()}");

        // 账目两笔：转账「钱包→筑基采药」＋易主「筑基采药→李采药」——无「劳动」直付科目
        var entries = world.Ledger.Entries;
        Assert.Contains(entries, e => e.Op == "转账" && e.From == "钱包" && e.To == "筑基采药" && e.Amount.Strands == 900);
        Assert.Contains(entries, e => e.Op == "易主" && e.From == "筑基采药" && e.To == "李采药" && e.Amount.Strands == 900);

        // 钱包付不起按实折（不足一整份由调用方按旧律处置）
        var poor = new WildsWorld(WildsRules.Standard, Qi.Of(50), new SeededRng(7));
        var m2 = poor.BirthMortal("王穷人");
        var h2 = poor.SpawnWildResource(900, poor.LocationOf(m2), "采药");
        Assert.NotNull(h2);
        Assert.Equal(50, h2!.Stored.Strands);                           // 只有 50——按实折
        Assert.True(poor.Audit().Passed);
    }

    /// <summary>荒·一·采【一岁一采】（2026-12-31 拍板「去一次只能采一株·防一人竭泽而渔」）。</summary>
    [Fact]
    public void 荒一_一岁一采_冷却内不添一缕_十二息期满可再采()
    {
        var rules = WildsRules.Standard;
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(13));
        world.RegisterSite(new WildsSiteRules("旷野", "测试",
            MaxWildHerbs: 5, HerbSproutEveryTicks: 1, WildHerbIntakePerTick: 2,
            MaxWildBeasts: 0, BeastArriveEveryTicks: 99999));
        for (var t = 0; t < 60; t++) world.EvolveOneTick();   // 五株草长起（120 缕上下）
        var m = world.BirthMortal("贪采人", "旷野");
        var herbs = world.HerbsAt("旷野").Where(h => h.Stored.IsPositive).ToList();
        Assert.True(herbs.Count >= 2, "备两株可采之草");

        var first = world.GatherHerb(herbs[0], m);
        Assert.True(first.IsPositive, "首采成功");
        var qiAfter = m.Qi.Strands;

        var second = world.GatherHerb(herbs[1], m);
        Assert.Equal(0, second.Strands);                       // 冷却内再采：一缕不出
        Assert.Contains(herbs[1], world.Herbs);                // 草还在（未被消耗）
        Assert.Equal(qiAfter, m.Qi.Strands);                   // 人不动
        Assert.True(world.WildGatherCooldownLeft(m) > 0, "冷却计时中");

        for (var t = 0; t < rules.WildGatherCooldownTicks; t++) world.EvolveOneTick();
        Assert.Equal(0, world.WildGatherCooldownLeft(m));      // 期满（草也又长了 12 息）
        var third = world.GatherHerb(herbs[1], m);
        Assert.True(third.IsPositive, "期满可再采");
        Assert.True(world.Audit().Passed, $"账违例：{world.Audit()}");
    }

    /// <summary>一岁一采只约真采（tally）——系统过手（安家种本/野药年采·生成即采）不受节律，
    /// 筑基岁采两味（一息两株）照旧；过手也不占野采节律。</summary>
    [Fact]
    public void 荒一_一岁一采_系统过手不受节律_一息两株照旧()
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(100_000), new SeededRng(13));
        var m = world.BirthMortal("采药人");
        // 同息两株（筑基岁采两味口径）：生成即采（tally=false）
        var a = world.SpawnWildResource(900, null, "筑基采药");
        var b = world.SpawnWildResource(500, null, "九叶凝神芝");
        Assert.NotNull(a);
        Assert.NotNull(b);
        var drawnA = world.GatherHerb(a!, m, "筑基采药", tally: false);
        var drawnB = world.GatherHerb(b!, m, "九叶凝神芝", tally: false);
        Assert.Equal(900, drawnA.Strands);
        Assert.Equal(500, drawnB.Strands);
        // 过手不占节律：紧接着真采（tally=true）照常可采
        var wild = world.SpawnWildResource(100, null, "野草");
        Assert.NotNull(wild);
        var drawn = world.GatherHerb(wild!, m, "野草");
        Assert.Equal(100, drawn.Strands);
        Assert.True(world.Audit().Passed, $"账违例：{world.Audit()}");
    }

    /// <summary>原生草甸（2026-12-31 拍板）：从零开局一地满株成株立旷野（经载体过手·守恒不破）；
    /// 稳态局不铺——均衡由破土节律自定。</summary>
    [Fact]
    public void 荒一_原生草甸_从零满株成株_稳态不铺()
    {
        var zero = QiCycle.Application.Sim.WildsSteadySim.WildsSimSession.Create(7, fromZero: true, output: System.IO.TextWriter.Null);
        var herbs = zero.world.HerbsAt("聚居地");
        Assert.True(herbs.Count >= 40, $"从零开局应满株：实际 {herbs.Count}");
        Assert.All(herbs, h => Assert.True(h.Stored.Strands >= 100, "草甸株株成株（≥100 缕）"));
        Assert.True(zero.world.Audit().Passed, $"草甸账违例：{zero.world.Audit()}");

        var steady = QiCycle.Application.Sim.WildsSteadySim.WildsSimSession.Create(7, fromZero: false, output: System.IO.TextWriter.Null);
        Assert.Equal(0, steady.world.Herbs.Count);   // 稳态不预铺——破土节律自定均衡
    }

    [Fact]
    public void 荒二_冷启动野怪波_一息饿兽上门_凡人毙之得蕴灵()
    {
        var rules = WildsRules.Standard;
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(23));
        var mortal = world.BirthMortal("陈守拙", null, new SpiritRoot("凡品灵根", 1.0, 100)); // 凡根：兽躯两年炼化即原值

        world.EvolveOneTick(); // 第一息：野怪波——饿兽至而窥一息（荒·二：初至不袭）
        world.EvolveOneTick(); // 次息：饿兽上门——凡体血气毙之

        var events = world.DequeueEvents();
        var arrivals = events.OfType<WildsBeastArrived>().ToList();
        Assert.Single(arrivals);                                  // 冷启动波必至
        Assert.True(arrivals[0].IsOpeningWave);
        Assert.Equal(rules.FirstBeastAtTick, arrivals[0].Tick);
        Assert.Equal(rules.FirstBeastQi, arrivals[0].Qi.Strands); // 饿兽只带三缕

        var slain = events.OfType<WildsBeastSlain>().Single();
        Assert.Equal(rules.FirstBeastQi, slain.Loot.Strands);     // 凡体血气毙之，蕴灵归人
        Assert.Equal(0, mortal.Qi.Strands);                       // 吞下未化——可用灵气分毫未涨（修炼中）
        Assert.Equal(rules.FirstBeastQi, mortal.Digesting.Strands); // 杀兽即吞：兽躯蕴藏两年才化
        Assert.Empty(world.Beasts);
        Assert.Equal(1, world.BeastsSlainTotal);
        Assert.True(world.Audit().Passed, $"第 {world.Tick} 息荒野账违例：{world.Audit()}");

        for (var i = 0; i < 24; i++) { mortal.AgeOneTick(); mortal.TickDigest(); } // 两年炼化期满

        Assert.Equal(rules.FirstBeastQi, mortal.Qi.Strands);      // 冷启动的第一笔进项到账
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 荒二_杀兽即吞蕴藏未化_不计战力_强兽再至人殁()
    {
        // 吸收即炼化（2026-12-23 拍板「所有吸收灵气，都有一个炼化的时间，修炼中」）：
        // 吞下的兽躯未化前不计战力——上一餐的力气救不了下一场架
        var rules = WildsRules.Standard with
        {
            BeastArriveEveryTicks = 8, WanderingBeastQiMin = 7, WanderingBeastQiMax = 7
        };
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(41));
        var mortal = world.BirthMortal("孟小楼");

        world.EvolveOneTick(); // 第一息：饿兽（3 缕）至——窥一息不袭（荒·二）
        world.EvolveOneTick(); // 次息：饿兽上门——凡体血气 5 毙之，杀兽即吞（蕴藏 3）
        Assert.Equal(0, mortal.Qi.Strands);
        Assert.Equal(3, mortal.Digesting.Strands);

        for (var t = 0; t < 7; t++) world.EvolveOneTick(); // 第 8 息游兽（7 缕）至、第 9 息袭当前最弱

        // 战力只认已炼化灵气：5（血气）＜ 7——人殁（若战利品即时入体，8 ＞ 7 可活）
        Assert.Equal(0, world.Cultivators.Count);
        var devoured = world.DequeueEvents().OfType<WildsCultivatorDevoured>().Single();
        Assert.Equal(3, devoured.Absorbed.Strands); // 吞下未化的 3 缕随死亡转入兽腹——一缕不灭
        Assert.True(world.Audit().Passed);
    }

    [Fact]
    public void 荒二_强兽噬人_随身归兽_溢出归天_账平()
    {
        var rules = WildsRules.Standard with { WanderingBeastQiMin = 200, WanderingBeastQiMax = 200 };
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(31));
        var mortal = world.BirthMortal("孟小楼");

        for (var t = 0; t < 42; t++)
        {
            world.EvolveOneTick();
            Assert.True(world.Audit().Passed, $"第 {world.Tick} 息荒野账违例：{world.Audit()}");
        }

        // 时间线：第 1 息饿兽至、第 2 息被毙（血气 5 ≥ 3），人得 3 缕；第 40 息强兽游荡而至（蕴灵 200），
        // 窥一息、第 41 息袭当前最弱——人 3 缕＋血气 5 不敌 200：随身全数入兽腹
        Assert.Equal(1, world.BeastsSlainTotal);
        Assert.Equal(1, world.DevouredTotal);
        Assert.Empty(world.Cultivators);                      // 人亡除名
        var beast = Assert.Single(world.Beasts);              // 行凶的兽还在游荡
        Assert.Equal(200 + 3, beast.Stored.Strands);          // 兽愈凶：吸收随身 3 缕

        var events = world.DequeueEvents();
        var devoured = events.OfType<WildsCultivatorDevoured>().Single();
        Assert.Equal(3, devoured.Absorbed.Strands);
        Assert.Equal(0, devoured.Overflow.Strands);           // 兽腹装得下，无溢出
        var wandering = events.OfType<WildsBeastArrived>().Single(e => !e.IsOpeningWave);
        Assert.Equal(rules.BeastArriveEveryTicks, wandering.Tick); // 游荡节律：40 息一头
        Assert.False(wandering.IsOpeningWave, "野怪波不占游荡节律");

        // 兽祸不误草长：第 24 息破土的那株照长（42−24+1，破土当息即吸灵）——账各归各
        var herb = Assert.Single(world.Herbs);
        Assert.Equal((42 - rules.HerbSproutEveryTicks + 1) * rules.WildHerbIntakePerTick,
            herb.Stored.Strands);
        Assert.True(world.Audit().Passed, $"第 {world.Tick} 息荒野账违例：{world.Audit()}");
    }

    [Fact]
    public void 荒二_兽噬带灵晶修士_灵晶遗落原地_不随兽腹蒸发()
    {
        // 死亡结算总则「物品可以拿走」——兽吃灵气不吃实物：带灵晶修士被噬，灵晶应遗落原地（事件记账），
        // 而不是跟着人从世上蒸发（枚数账守恒——谁到谁拿是拾遗规则的事）
        var rules = WildsRules.Standard with { WanderingBeastQiMin = 200, WanderingBeastQiMax = 200 };
        var world = new WildsWorld(rules, Qi.Of(100_000), new SeededRng(31));
        var mortal = world.BirthMortal("孟小楼");
        world.MintStonesForTest(mortal, 7); // 随身 7 枚（封灵占盘走钱包——账才核得平）

        for (var t = 0; t < 42; t++)
        {
            world.EvolveOneTick();
            Assert.True(world.Audit().Passed, $"第 {world.Tick} 息荒野账违例：{world.Audit()}");
        }

        Assert.Equal(1, world.DevouredTotal);
        var devoured = world.DequeueEvents().OfType<WildsCultivatorDevoured>().Single();
        Assert.Equal(7, devoured.StonesLeft);                 // 7 枚遗落原地——账上留痕，一环不蒸发
        Assert.Equal(3, devoured.Absorbed.Strands);           // 兽腹只收灵气（3 缕随身）
        var beast = Assert.Single(world.Beasts);
        Assert.Equal(200 + 3, beast.Stored.Strands);          // 灵晶不入兽腹——兽愈凶只凶在灵气
    }
}
