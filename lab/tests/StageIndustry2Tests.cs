using QiCycle.Domain.Commerce;
using QiCycle.Domain.Common;
using QiCycle.Domain.Industry;
using QiCycle.Domain.Knowledge;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// v13「灵气争夺」第五阶（DESIGN.md 2.11 第 7、8、11 条）验收：
///   1) 炼丹/画符：加工守恒（成品＋边角余料 == 原料，不增一缕）、配方知识不入账、
///      成品按品阶溢价售予坊市（溢价灵石来自坊市库存、枚数守恒、库存不足拒收）；
///   2) 野矿脉：守护兽尸解归还环境、斩兽才能占据、矿脉凝石自环境 Draw、
///      雇工采矿（矿脉→雇主库房）、工钱（雇主灵气→雇工）、雇工坐化 Deposit 归还、守业；
///   3) 底层雇工：终身止步炼气（三层/六层/九层上限）、工钱微薄、突破失败四成归还、
///      被妖兽吃掉转入兽腹（溢出归环境）——全程账平。
/// </summary>
public class StageIndustry2Tests
{
    private static Cultivator NewCultivator(long id, string name)
        => new(new CultivatorId(id), name, new SpiritRoot("凡品灵根", 1.0, 34), 960);

    [Fact]
    public void 炼丹画符_加工守恒_配方知识白得_成品溢价售石来自坊市库存()
    {
        var market = new Market();
        market.Open();
        market.ReceiveStones(50); // 坊市库存 50 枚（卖家/买家之外已有的灵石）

        var tradition = new HeritageTradition();
        var workshop = new Workshop();
        var recipe = RecipeCatalog.QiPill;
        var input = Qi.Of(500);

        // 未习得配方：不能炼（知识是门槛，不是灵气）
        Assert.Null(workshop.Process(recipe, tradition, input));

        // 秘境白得丹方：知识不入灵气账（不碰灵石、不碰灵气）
        Assert.True(tradition.LearnFromSecretRealm(recipe.Knowledge));
        var good = workshop.Process(recipe, tradition, input);
        Assert.NotNull(good);
        // 加工守恒：成品 400 + 余料 100 == 原料 500，一缕不增不减
        Assert.Equal(400, good!.ProductQi.Strands);
        Assert.Equal(100, good.ResidueQi.Strands);
        Assert.Equal(input.Strands, good.ProductQi.Strands + good.ResidueQi.Strands);
        Assert.Equal(0, workshop.Ledger.DrawnTotal);
        Assert.Equal(0, workshop.Ledger.DepositedTotal);

        // 原料不足：拒绝；原料更多则余料承接，成品不超 OutputQi
        Assert.Null(workshop.Process(recipe, tradition, Qi.Of(499)));
        var rich = workshop.Process(recipe, tradition, Qi.Of(700));
        Assert.NotNull(rich);
        Assert.Equal(400, rich!.ProductQi.Strands);
        Assert.Equal(300, rich.ResidueQi.Strands);
        Assert.Equal(700, rich.ProductQi.Strands + rich.ResidueQi.Strands);

        // 售予坊市：标价 8 灵石（封灵 800）> 原料平价 5 灵石（500 缕）——高附加值
        var seller = NewCultivator(2, "炼丹师");
        var rawParity = (int)(input.Strands / 100);
        Assert.True(recipe.StonePrice > rawParity, $"成品价 {recipe.StonePrice} 未高于原料平价 {rawParity}");
        var sold = workshop.Sell(good, market, seller);
        Assert.Equal(8, sold);
        Assert.Equal(42, market.StoneStock);       // 坊市库存 -8
        Assert.Equal(8, seller.Stones);            // 卖家 +8
        Assert.Equal(400, market.Granary.Strands); // 成品蕴灵入坊市粮仓
        // 灵石枚数守恒：初始库存 50 == 坊市库存 42 + 卖家 8（溢价只是换手，不增一枚）
        Assert.Equal(50, market.StoneStock + seller.Stones);
        // 系统灵气守恒：原料 500 == 成品 400（坊市粮仓） + 余料 100（卖家）
        Assert.Equal(500, market.Granary.Strands + good.ResidueQi.Strands);

        // 坊市库存不足：整笔拒收，不凭空生石
        var poorMarket = new Market();
        poorMarket.Open();
        poorMarket.ReceiveStones(5);
        var seller2 = NewCultivator(3, "画符师");
        var talisman = workshop.Process(RecipeCatalog.SpiritTalisman, Learn(tradition), Qi.Of(1_000));
        Assert.NotNull(talisman);
        Assert.Equal(0, workshop.Sell(talisman!, poorMarket, seller2)); // 标价 18 > 库存 5
        Assert.Equal(5, poorMarket.StoneStock);
        Assert.Equal(0, seller2.Stones);
        Assert.Equal(0, poorMarket.Granary.Strands);
    }

    private static HeritageTradition Learn(HeritageTradition tradition)
    {
        tradition.LearnFromSecretRealm(RecipeCatalog.TalismanKnowledge);
        return tradition;
    }

    [Fact]
    public void 野矿脉_斩守护兽尸解归环境_雇工采矿发工钱_坐化归还_守业()
    {
        Assert.Equal(20, new MineVein(MineVeinRules.Low, Qi.Of(1)).CapStones);
        Assert.Equal(40, new MineVein(MineVeinRules.Mid, Qi.Of(1)).CapStones);
        Assert.Equal(60, new MineVein(MineVeinRules.High, Qi.Of(1)).CapStones);

        var vein = new MineVein(MineVeinRules.Mid, Qi.Of(100_000)); // 中品矿脉：矿容 40
        Assert.Equal(40, vein.CapStones);
        vein.Discover(guardianGrade: 1, guardianStored: Qi.Of(1_500));
        Assert.True(vein.HasGuardian);
        Assert.Equal(1_500, vein.GuardianStored.Strands);
        Assert.True(vein.Audit().Passed);

        // 实力不足不能斩守护兽
        var weak = NewCultivator(1, "弱修");
        weak.Receive(Qi.Of(500));
        Assert.False(vein.AttackGuardian(weak));
        Assert.True(vein.HasGuardian);
        Assert.False(vein.Claimed);

        // 实力压过守卫：斩兽占据；守护兽蕴灵 1500 全额尸解归还环境（不入胜者之体）
        var owner = NewCultivator(2, "矿主");
        owner.Receive(Qi.Of(5_000));
        var walletBefore = vein.WalletBalance.Strands;
        Assert.True(vein.AttackGuardian(owner));
        Assert.True(vein.Claimed);
        Assert.False(vein.HasGuardian);
        Assert.Equal(walletBefore + 1_500, vein.WalletBalance.Strands);
        Assert.Equal(5_000, owner.Qi.Strands); // 矿主未得守护兽一缕
        Assert.True(vein.Audit().Passed, $"占据后账不平：{vein.Audit()}");

        // 矿脉凝石：自环境钱包 Draw 封灵，每 20 息一枚，受矿容 40 钳制
        for (var t = 0; t < 400; t++)
        {
            vein.EvolveOneTick();
            Assert.True(vein.Audit().Passed, $"第 {vein.Tick} 息矿脉账违例：{vein.Audit()}");
        }
        Assert.Equal(20, vein.VeinStones); // 400/20 = 20 枚（未到 40 上限）
        Assert.True(vein.Ledger.DrawnTotal > 0);

        // 雇底层散修采矿：矿脉→雇主库房，工钱=雇主灵气→雇工；雇工只出劳力，不产灵气
        var worker = new WorkerCultivator(1, "矿工甲", grade: 0, lifespanTicks: 300, WorkerJob.Mine);
        vein.HireWorker(worker);
        var ownerQi0 = owner.Qi.Strands;
        var ownerStones0 = owner.Stones;
        for (var t = 0; t < 100; t++)
        {
            vein.EvolveOneTick(); // 100 息：矿脉新凝 5 枚（2×20 一凝），加上旧矿 20 枚共 25 枚
            vein.WorkOneTick();
            Assert.True(vein.Audit().Passed, $"第 {t} 工账违例：{vein.Audit()}");
        }
        Assert.Equal(ownerStones0 + 25, owner.Stones); // 采矿 25 枚 → 雇主库房（雇工不挥镐，矿主也不挥镐）
        Assert.Equal(0, vein.VeinStones);              // 凝出即被雇工采走
        Assert.Equal(25, vein.ExtractedStonesTotal);
        Assert.True(worker.WagesPaidTotal.Strands > 0, "雇工没拿到工钱");
        Assert.True(owner.Qi.Strands < ownerQi0, "雇主未支付工钱");
        Assert.True(worker.Qi.Strands > 0, "雇工未收到工钱");
        Assert.Equal(worker.WagesPaidTotal.Strands, ownerQi0 - owner.Qi.Strands);

        // 雇工寿尽（300 息）自动坐化：随身灵气＋修为全额 Deposit 归还环境，岗位空出
        var walletBeforeDeath = vein.WalletBalance.Strands;
        for (var t = 0; t < 210; t++)
        {
            vein.WorkOneTick();
            Assert.True(vein.Audit().Passed, $"雇工长岁账违例：{vein.Audit()}");
        }
        Assert.True(worker.Dead, "雇工未在短寿内自动坐化");
        Assert.Empty(vein.Workers);
        Assert.Equal(1, vein.WorkerDeathsTotal);
        // 死亡当息把随身灵气归还环境（工钱的一部分，矿脉/环境总账仍平）
        Assert.True(vein.WalletBalance.Strands > walletBeforeDeath, "雇工坐化未归还环境钱包");
        Assert.True(vein.Audit().Passed, $"雇工坐化后账不平：{vein.Audit()}");

        // 守业：实力足够守得住；远强于己的来犯则失矿——账仍分毫不差
        Assert.True(vein.DefendAgainstRaid(1));
        Assert.True(vein.Claimed);
        Assert.Equal(1, vein.RaidsRepelledTotal);
        Assert.False(vein.DefendAgainstRaid(999_999));
        Assert.False(vein.Claimed);
        Assert.True(vein.LostClaim);
        Assert.Equal(1, vein.RaidsLostTotal);
        Assert.True(vein.Audit().Passed, $"失矿后账不平：{vein.Audit()}");
    }

    [Fact]
    public void 底层雇工_低上限短寿_工钱微薄_突破失败四成归还_被妖兽吃掉转入兽腹溢出归环境()
    {
        // 品阶上限：下品炼气三层 / 中品六层 / 上品九层，永不筑基
        Assert.Equal(3, new WorkerCultivator(1, "下", 0, 240).MaxLayer);
        Assert.Equal(6, new WorkerCultivator(2, "中", 1, 240).MaxLayer);
        Assert.Equal(9, new WorkerCultivator(3, "上", 2, 240).MaxLayer);

        // 工钱微薄：下品 0.5 缕/息（两息一缕），中品 0.75，上品 1 缕/息
        var low = new WorkerCultivator(4, "雇工", 0, 240, WorkerJob.Field);
        Assert.Equal(0, low.AccumulateWage());
        Assert.Equal(1, low.AccumulateWage());
        var high = new WorkerCultivator(5, "上品雇工", 2, 240);
        Assert.Equal(1, high.AccumulateWage());

        // 升级：会升级，但到本品阶上限即止
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var ledger = new QiCycle.Domain.Accounting.Ledger();
        var grow = new WorkerCultivator(6, "成长雇工", 0, 240);
        for (var layer = 0; layer < 3; layer++)
        {
            grow.ReceiveWage(grow.Need());
            Assert.True(grow.TryBreakthrough(0.1, wallet, ledger)); // 成功：灵气炼入修为
            Assert.Equal(layer + 1, grow.Layer);
        }
        Assert.Equal(3, grow.Layer);
        grow.ReceiveWage(Qi.Of(1_000));
        Assert.False(grow.TryBreakthrough(0.1, wallet, ledger)); // 止步炼气三层
        Assert.Equal(3, grow.Layer);
        Assert.Equal(0, grow.RealmIndex);
        Assert.Equal(grow.WagesPaidTotal.Strands, grow.Qi.Strands + grow.Invested.Strands);

        // 突破失败：四成溃散 Deposit 归还环境
        var fail = new WorkerCultivator(7, "失败雇工", 0, 240);
        fail.ReceiveWage(Qi.Of(100));
        var wallet0 = wallet.Balance.Strands;
        Assert.False(fail.TryBreakthrough(0.99, wallet, ledger));
        Assert.Equal(80, fail.Qi.Strands);                 // 需求 50 的四成 = 20 溃散
        Assert.Equal(wallet0 + 20, wallet.Balance.Strands); // 回归环境钱包
        Assert.Equal(100, fail.Qi.Strands + wallet.Balance.Strands - wallet0);

        // 坐化：随身灵气＋已炼修为全额 Deposit 归还环境
        var dying = new WorkerCultivator(8, "短寿雇工", 0, 240);
        dying.ReceiveWage(Qi.Of(60));
        Assert.True(dying.TryBreakthrough(0.1, wallet, ledger)); // 炼入 50 修为，Layer 1
        for (var t = 0; t < 239; t++)
        {
            Assert.False(dying.HasLivedOut());
            dying.AgeOneTick();
        }
        Assert.False(dying.HasLivedOut());
        dying.AgeOneTick();
        Assert.True(dying.HasLivedOut());
        var w1 = wallet.Balance.Strands;
        var returned = dying.Die(wallet, ledger, 240);
        Assert.Equal(60, returned.Strands); // 余 10 灵气 + 50 修为
        Assert.Equal(w1 + 60, wallet.Balance.Strands);
        Assert.True(dying.Dead);

        // 被妖兽吃掉：转入兽腹，妖兽装不下的溢出部分 Deposit 归环境——一缕不生
        var prey = new WorkerCultivator(9, "被吃雇工", 0, 240);
        prey.ReceiveWage(Qi.Of(500));
        var beastStored = Qi.Of(200);
        var beastCap = Qi.Of(300); // 兽腹只装得下 100
        var w2 = wallet.Balance.Strands;
        var eaten = prey.BeEatenByBeast(ref beastStored, beastCap, wallet, ledger, 10);
        Assert.True(prey.Dead);
        Assert.Equal(100, eaten.EatenByBeast.Strands);
        Assert.Equal(400, eaten.OverflowToEnvironment.Strands);
        Assert.Equal(300, beastStored.Strands);
        Assert.Equal(w2 + 400, wallet.Balance.Strands);
        Assert.Equal(500, eaten.EatenByBeast.Strands + eaten.OverflowToEnvironment.Strands);
    }
}
