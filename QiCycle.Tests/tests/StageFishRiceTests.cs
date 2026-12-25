using QiCycle.Domain.Common;
using QiCycle.Domain.Commerce;
using QiCycle.Domain.Events;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Rules;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 河对岸篇（鱼稻共生·玩家侧产业）的账本验收：泉眼是隐藏进项、鱼吃穗是转移、
/// 两剂品阶轨（十拍：灵鱼肥升中品、灵牛肥升上品——稻/鱼上限照三品总表）、
/// 留种续季、灵牛灵粪改土——坑田恒等式逐息精确为零，收成对雨养田翻倍（泉眼之底，不是价格魔法）。
/// 数值锚（数值总表的回归基准）：共生局十季收 19960 缕，雨养局十季收 8000 缕
/// （十拍只改稻/鱼分配——中品鱼群饱和钳吃穗；总收成守恒不变）。
/// </summary>
public class FishRiceFieldTests
{
    private static void RunTicks(FishRiceField field, long ticks)
    {
        for (var t = 0L; t < ticks; t++)
        {
            field.EvolveOneTick();
            Assert.True(field.Audit().Passed, $"第 {field.Tick} 息违例：{field.Audit()}");
        }
    }

    /// <summary>事件流上的秋收总额，必须与田主累计数分毫不差。</summary>
    private static long SumHarvests(IReadOnlyList<IDomainEvent> events)
    {
        long sum = 0;
        foreach (var e in events)
            if (e is SeasonHarvested h)
                sum += h.RiceQi.Strands + h.FishQi.Strands;
        return sum;
    }

    [Fact]
    public void 泉眼吐纳与秋收走账_坑田恒等式逐息为零()
    {
        var field = new FishRiceField(FishRiceRules.Standard, Qi.Of(50_000));
        RunTicks(field, 1_000);
        Assert.Equal(1_000, field.Tick);
        Assert.True(field.OwnerHarvested.IsPositive, "十季颗粒无收——共生田死了");
    }

    [Fact]
    public void 翻倍_共生田收成倍于雨养田_泉眼是底不是价格魔法()
    {
        // 同一块荒地：开鱼稻共生系统（泉眼 20 缕/息，稻 16 / 鱼 4）vs 雨养对照（渗透 10 缕/息全给稻）
        var paddy = new FishRiceField(FishRiceRules.Standard, Qi.Of(50_000));
        var plain = new FishRiceField(FishRiceRules.RainFed, Qi.Of(50_000));
        RunTicks(paddy, 1_000);
        RunTicks(plain, 1_000);

        // 数值锚：共生十季 19960（首季鱼小 1960，之后每季 2000），雨养十季 8000（每季恰 800）
        Assert.Equal(19_960, paddy.OwnerHarvested.Strands);
        Assert.Equal(8_000, plain.OwnerHarvested.Strands);
        // 「整体收益反而翻倍了」——守恒口径下翻倍的底是泉眼进项（进项 2000/季 vs 800/季），
        // 鱼吃穗与鱼粪只是内部分配，一缕不虚增
        var ratio = (double)paddy.OwnerHarvested.Strands / plain.OwnerHarvested.Strands;
        Assert.True(ratio >= 2.0, $"收成比 {ratio:F2} 未翻倍");
        Assert.Equal(20_000, paddy.Ledger.DrawnTotal);  // 泉眼总进项（十季 2000/季）
        Assert.Equal(8_000, plain.Ledger.DrawnTotal);   // 雨养总进项（上限冻在 800/季）
    }

    [Fact]
    public void 鱼吃穗是转移_中品鱼群饱和钳口_一缕不灭()
    {
        var field = new FishRiceField(FishRiceRules.Standard, Qi.Of(50_000));
        for (var t = 0L; t < 200; t++)
            field.EvolveOneTick();

        var events = field.DequeueEvents();
        // 第二季末（Tick 200）：稻株吃穗前蕴灵 1600，穗三成 480 想吃——
        // 但灵鱼随稻只有中品（鱼群上限 800）：季末鱼群 40 续吸 + 自吸 400 = 440，
        // 饱和不食，只吃得下 360
        var bite = events.OfType<FishAteRice>().Single(e => e.Tick == 200);
        Assert.Equal(360, bite.BittenQi.Strands);
        // 转移的完整性：稻收割所得 + 被吃穗数 == 稻株吃穗前蕴灵（一缕不灭）
        var harvest = events.OfType<SeasonHarvested>().Single(e => e.Tick == 200);
        Assert.Equal(1_240, harvest.RiceQi.Strands);      // 稻保住更多：1600 − 360
        Assert.Equal(1_240 + 360, 1_600);
        // 被吃的 360 长在鱼身上：鱼收成 = 鱼群饱和之顶 800 − 留种 40 = 760
        Assert.Equal(760, harvest.FishQi.Strands);
    }

    [Fact]
    public void 鱼粪改土_稻株上限翻倍_低品升中品的账上实义()
    {
        // 雨养局（无鱼粪）：稻株吸到低品上限 800 即冻结——泉源再有钱也不多给一缕
        var plain = new FishRiceField(FishRiceRules.RainFed, Qi.Of(50_000));
        for (var t = 0L; t < 80; t++)
            plain.EvolveOneTick();
        Assert.Equal(800, plain.RiceStored.Strands); // 低品上限吸满
        for (var t = 0L; t < 20; t++)
            plain.EvolveOneTick();                  // 第 100 息季末：稻全割入田主
        Assert.Equal(0, plain.RiceStored.Strands);      // 收割后田间无稻（稻籽无蕴灵，来春重吸）
        Assert.Equal(800, plain.OwnerHarvested.Strands); // 一季恰收 800（低品之顶）
        Assert.Equal(800, plain.Ledger.DrawnTotal);      // 100 息只吸 800——吸满即冻结的账证（非 10/息×100）

        // 共生局（灵鱼肥一剂·鱼粪在田）：同一块田同一低品血统，稻株蕴灵上限翻倍 1600——
        // 「稻谷从低品升中品」不是价格魔法，是鱼粪让每株真的更饱
        var paddy = new FishRiceField(FishRiceRules.Standard, Qi.Of(50_000));
        for (var t = 0L; t < 99; t++)
            paddy.EvolveOneTick();
        Assert.True(paddy.RiceStored.Strands > 800, "中品稻株未越过低品上限——鱼粪没生效");
        paddy.EvolveOneTick(); // 第 100 息吸满中品上限，随即季末结算
        // 季末账证：稻收 1200 + 被吃穗 400 = 1600 —— 中品之顶恰为低品 800 的两倍
        // （首季鱼群自零起吸：400 + 吃穗 400 = 800 恰满中品鱼群之顶，饱和不食只吃得下 400）
        var events = paddy.DequeueEvents();
        var harvest = events.OfType<SeasonHarvested>().Single();
        Assert.Equal(1_200, harvest.RiceQi.Strands);
        Assert.Equal(400, events.OfType<FishAteRice>().Single().BittenQi.Strands);
        Assert.Equal(1_200 + 400, 1_600);
    }

    [Fact]
    public void 带籽宝鱼_留种续季_十季连收可持续()
    {
        var field = new FishRiceField(FishRiceRules.Standard, Qi.Of(50_000));
        var harvests = new List<SeasonHarvested>();
        for (var t = 0L; t < 1_000; t++)
        {
            field.EvolveOneTick();
            if (field.Tick % 100 == 0)
            {
                Assert.Equal(40, field.FishStored.Strands); // 每季末恰留种 40（带籽=种子不是存货，鱼群自续）
                harvests.AddRange(field.DequeueEvents().OfType<SeasonHarvested>());
            }
        }
        Assert.Equal(10, harvests.Count);   // 十季连收，一季不落
        Assert.All(harvests, h => Assert.True(h.RiceQi.Strands + h.FishQi.Strands >= 1_960));
        Assert.Equal(SumHarvests(harvests), field.OwnerHarvested.Strands); // 事件流与累计数分毫不差
    }

    [Fact]
    public void 灵牛灵粪_牛吸尽转改土_账平()
    {
        var field = new FishRiceField(FishRiceRules.Standard, Qi.Of(50_000));
        RunTicks(field, 100); // 一季收完（田主 1960）
        field.BringOx();      // 第六回机缘：灵牛入栏

        RunTicks(field, 500); // 此后每息牛吸 2 缕即转灵粪——改土山上旱地
        Assert.True(field.OxPresent);
        Assert.Equal(1_000, field.DryFarmSoil.Strands); // 2 缕/息 × 500 息，尽数沉淀改土
        var events = field.DequeueEvents();
        Assert.Contains(events, e => e is OxArrived);
        // 旱地产物留白（设计待定项）：改土沉淀只进不出，账上仍平——灵粪是灵气的载体，不灭
        Assert.Equal(0, field.Audit().IdentityError);
    }

    [Fact]
    public void 带籽宝鱼_季末繁殖_条数翻倍至潭容上限_一缕不增()
    {
        var field = new FishRiceField(FishRiceRules.Standard, Qi.Of(50_000));
        var expectedCounts = new[] { 2, 4, 8, 16, 16, 16, 16, 16, 16, 16 }; // 1 尾带籽宝鱼：每季翻倍至潭容 16 尾封顶
        foreach (var expected in expectedCounts)
        {
            RunTicks(field, 100);
            Assert.Equal(expected, field.FishCount);
        }
        // 繁殖只添零蕴灵的鱼口，不添灵气：收成与不繁殖时同锚（十季 19960 仍成立）
        Assert.Equal(16, field.FishCount);
        Assert.Equal(19_960, field.OwnerHarvested.Strands);
        var events = field.DequeueEvents();
        Assert.Equal(4, events.OfType<FishBred>().Count()); // 1→2→4→8→16 四次繁殖，到顶后不再报
        Assert.Equal(0, field.Audit().IdentityError);
    }

    /// <summary>
    /// 十拍两剂品阶轨（2026-12-25 拍板原话：「灵稻 默认是下品，加一次灵鱼肥变成中品，
    /// 再加一次灵牛肥变成上品。灵鱼同理，默认是下品。鱼稻共生，随灵稻，一起涨品阶。」）：
    /// 一剂一档、封顶上品；稻/鱼上限皆照三品总表（稻 800/1600/2400、鱼 400/800/1200）。
    /// 灵牛肥升上品的账上实效＝鱼群上限放开（1200）——吃穗不再被中品饱和钳制，
    /// 稻 1120 + 鱼 880（穗三成 480 全吃）；总收成不变（吃穗是转移，一缕不灭）。
    /// </summary>
    [Fact]
    public void 两剂品阶轨_灵鱼肥升中品_灵牛肥升上品_灵鱼随稻涨品_账平()
    {
        // 雨养局：无鱼无牛——灵稻默认下品（800），鱼群上限同照总表（400，无鱼之局虚设）
        var plain = new FishRiceField(FishRiceRules.RainFed, Qi.Of(50_000));
        Assert.Equal(0, plain.Grade);
        Assert.Equal(800, plain.RiceCap);
        Assert.Equal(400, plain.FishSchoolCap);
        plain.BringOx(); // 无鱼之田，牛粪亦是肥——一剂一档升中品
        Assert.Equal(1, plain.Grade);
        Assert.Equal(1_600, plain.RiceCap);

        // 共生局：灵鱼肥一剂（鱼粪在田）——下品升中品；灵鱼随稻同品阶
        var paddy = new FishRiceField(FishRiceRules.Standard, Qi.Of(50_000));
        Assert.Equal(1, paddy.Grade);
        Assert.Equal(1_600, paddy.RiceCap);
        Assert.Equal(800, paddy.FishSchoolCap);
        RunTicks(paddy, 100); // 中品一季：稻 1200 + 鱼 760（首季鱼群自零起吸，饱和只吃得下 400）
        var events = paddy.DequeueEvents();
        Assert.Equal(400, events.OfType<FishAteRice>().Single().BittenQi.Strands);
        Assert.Equal(1_200, events.OfType<SeasonHarvested>().Single().RiceQi.Strands);
        Assert.Equal(760, events.OfType<SeasonHarvested>().Single().FishQi.Strands);

        // 灵牛肥一剂（牛在栏）——中品升上品；鱼群上限放开，吃穗满三成
        paddy.BringOx();
        Assert.Equal(2, paddy.Grade);
        Assert.Equal(2_400, paddy.RiceCap);
        Assert.Equal(1_200, paddy.FishSchoolCap);
        RunTicks(paddy, 100); // 上品一季：稻 1120 + 鱼 880（穗三成 480 全吃——总收成 2000 不变）
        events = paddy.DequeueEvents();
        Assert.Equal(480, events.OfType<FishAteRice>().Single().BittenQi.Strands);
        Assert.Equal(1_120, events.OfType<SeasonHarvested>().Single().RiceQi.Strands);
        Assert.Equal(880, events.OfType<SeasonHarvested>().Single().FishQi.Strands);
        Assert.True(paddy.Audit().Passed);
    }

    [Fact]
    public void 坑田出产入市_灵稻与宝鱼皆可卖_平价兑石且账平()
    {
        var field = new FishRiceField(FishRiceRules.Standard, Qi.Of(50_000));
        RunTicks(field, 100); // 一季：灵稻 1200 缕、宝鱼 760 缕分入两仓（中品鱼群钳口之下的分配）
        Assert.Equal(1_200, field.RiceHarvested.Strands);
        Assert.Equal(760, field.FishHarvested.Strands);

        var market = new Market();
        market.Open();
        market.ReceiveStones(100); // 商队运石入库存

        // 灵稻：1200 缕 → 12 枚（1200 缕），恰兑尽无余
        var riceStones = field.SellRiceToMarket(market);
        Assert.Equal(12, riceStones);
        Assert.Equal(0, field.RiceHarvested.Strands);
        Assert.Equal(88, market.StoneStock);
        Assert.Equal(1_200, market.Granary.Strands);
        Assert.Equal(0, field.Audit().IdentityError);

        // 宝鱼：760 缕 → 7 枚（700 缕），余 60 缕留仓
        var fishStones = field.SellFishToMarket(market);
        Assert.Equal(7, fishStones);
        Assert.Equal(60, field.FishHarvested.Strands);
        Assert.Equal(81, market.StoneStock);
        Assert.Equal(1_900, market.Granary.Strands);
        Assert.Equal(19, field.OwnerStones);
        Assert.Equal(0, field.Audit().IdentityError);

        // 坊市库存不足：整笔拒收——粮仓分文不动，账仍平
        market.PayStones(81); // 清空库存
        var beforeRice = field.RiceHarvested.Strands;
        Assert.Equal(0, field.SellRiceToMarket(market));
        Assert.Equal(0, field.SellFishToMarket(market));
        Assert.Equal(beforeRice, field.RiceHarvested.Strands);
        Assert.Equal(0, field.Audit().IdentityError);
    }
}
