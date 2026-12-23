using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯七「荒野垦殖」垦·一验收（DESIGN.md 2.16——一条规则一组单元测试）：
/// 垦·一【灵田种植 · 按年收成】（拍板「村不再每息获取灵气，只有种植了才能按年获取灵气」）：
/// 田不自启、生长期不吸灵（字面事实）；播种是付出（人 → 田易主）；一年（12 息）一熟，
/// 熟时整季归人、年增益＝种苗蕴灵翻倍自钱包（余额不足按实折——荒年歉收）；恒等式全程为零。
/// </summary>
public class StageFarmTests
{
    private static Cultivator NewFarmer(long id)
        => new(new CultivatorId(id), $"农夫{id}", new SpiritRoot("凡品灵根", 1.0, 34), 960);

    /// <summary>给农夫注入随身灵气（来路要正：自钱包 Withdraw，恒等式才核得平）。</summary>
    private static void Endow(GenesisWallet wallet, Cultivator farmer, long strands)
    {
        wallet.Withdraw(Qi.Of(strands));
        farmer.Receive(Qi.Of(strands));
    }

    [Fact]
    public void 垦一_播种到年收_翻倍自钱包_账平()
    {
        var rules = FarmRules.Standard; // 一年 12 息一熟 · 一块田 3 株 · 种苗至多 1000 缕
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var plot = new FarmPlot(rules, wallet, "青禾村灵田");
        var farmer = NewFarmer(1);
        Endow(wallet, farmer, 500);

        var planted = plot.Plant(farmer, Qi.Of(100));
        Assert.Equal(100, planted.Strands);                 // 播种是付出：整株下田
        Assert.Equal(400, farmer.Qi.Strands);               // 身上少了 100
        Assert.Equal(100, plot.SeedHoldings);
        Assert.Single(plot.Crops);

        // 生长期：一年未满，逐息核账——钱包分毫不动（田不吸灵；Endow 预支的 500 已在农夫身上）
        for (var t = 0; t < 11; t++)
        {
            plot.EvolveOneTick();
            Assert.True(plot.Audit(Qi.Of(10_000), farmer).Passed,
                $"第 {plot.Tick} 息灵田账违例：{plot.Audit(Qi.Of(10_000), farmer)}");
            Assert.Equal(9_500, wallet.Balance.Strands);
            Assert.Equal(100, plot.SeedHoldings);           // 种苗不涨不落
        }
        Assert.Equal(0, plot.HarvestAll(farmer).Strands);   // 未熟不收——急不来
        Assert.Single(plot.Crops);

        plot.EvolveOneTick(); // 第 12 息：年满
        var harvest = plot.HarvestAll(farmer);
        Assert.Equal(200, harvest.Strands);                 // 种 100 收 200：增益自钱包
        Assert.Equal(600, farmer.Qi.Strands);               // 400 ＋ 年收成 200
        Assert.Equal(9_400, wallet.Balance.Strands);        // 9_500 再出增益 100
        Assert.Empty(plot.Crops);
        Assert.True(plot.Audit(Qi.Of(10_000), farmer).Passed);
        Assert.Equal(100, plot.Ledger.DrawnTotal);          // 钱包仅出增益这一笔
        var last = plot.Ledger.Entries[^1];
        Assert.Equal("易主", last.Op);
        Assert.Equal("青禾村灵田", last.From);
        Assert.Equal("农夫1", last.To);
        Assert.Equal(200, last.Amount.Strands);
    }

    [Fact]
    public void 垦一_生长期不吸灵_未熟不收_种苗有上限()
    {
        var rules = FarmRules.Standard;
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var plot = new FarmPlot(rules, wallet, "柳溪村灵田");
        var farmer = NewFarmer(2);
        Endow(wallet, farmer, 5_000);

        // 种苗上限：一株之量至多 1000 缕——撒一捧钱也只算一株种苗
        var planted = plot.Plant(farmer, Qi.Of(5_000));
        Assert.Equal(1_000, planted.Strands);
        Assert.Equal(4_000, farmer.Qi.Strands);
        Assert.Equal(1_000, plot.SeedHoldings);

        for (var t = 0; t < 11; t++)
        {
            plot.EvolveOneTick();
            Assert.Equal(5_000, wallet.Balance.Strands);    // 生长期不吸灵：字面事实（Endow 后的余额恒定）
            Assert.Equal(1_000, plot.SeedHoldings);
        }
        Assert.Equal(0, plot.HarvestAll(farmer).Strands);   // 不到年，一颗不收
        Assert.Single(plot.Crops);
        Assert.True(plot.Audit(Qi.Of(10_000), farmer).Passed);
    }

    [Fact]
    public void 垦一_田限三株_错峰熟收_收后再种()
    {
        var rules = FarmRules.Standard;
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var plot = new FarmPlot(rules, wallet, "清泉村灵田");
        var farmer = NewFarmer(3);
        Endow(wallet, farmer, 3_000);

        Assert.Equal(100, plot.Plant(farmer, Qi.Of(100)).Strands);   // 株甲：第 0 息下田
        for (var t = 0; t < 4; t++) plot.EvolveOneTick();
        Assert.Equal(100, plot.Plant(farmer, Qi.Of(100)).Strands);   // 株乙：第 4 息
        for (var t = 0; t < 4; t++) plot.EvolveOneTick();
        Assert.Equal(100, plot.Plant(farmer, Qi.Of(100)).Strands);   // 株丙：第 8 息
        Assert.Equal(0, plot.Plant(farmer, Qi.Of(100)).Strands);     // 第四株：田满了
        Assert.Equal(3, plot.Crops.Count);
        Assert.Equal(2_700, farmer.Qi.Strands);

        // 第 12 息：只有甲满年（12−0）——乙 8、丙 4，未熟不收
        for (var t = 0; t < 4; t++) plot.EvolveOneTick();
        Assert.Equal(200, plot.HarvestAll(farmer).Strands);
        Assert.Equal(2, plot.Crops.Count);
        // 第 16 息：乙满年；第 20 息：丙满年——错峰各收各的
        for (var t = 0; t < 4; t++) plot.EvolveOneTick();
        Assert.Equal(200, plot.HarvestAll(farmer).Strands);
        Assert.Equal(1, plot.Crops.Count);
        for (var t = 0; t < 4; t++) plot.EvolveOneTick();
        Assert.Equal(200, plot.HarvestAll(farmer).Strands);
        Assert.Empty(plot.Crops);

        Assert.Equal(3_300, farmer.Qi.Strands);            // 2_700 ＋ 三熟各 200
        Assert.Equal(6_700, wallet.Balance.Strands);       // 10_000 − Endow 3_000 − 三笔增益 300
        Assert.True(plot.Audit(Qi.Of(10_000), farmer).Passed);

        // 收后田位腾出：可以再种（轮作）
        Assert.Equal(50, plot.Plant(farmer, Qi.Of(50)).Strands);
        Assert.True(plot.Audit(Qi.Of(10_000), farmer).Passed);
    }

    [Fact]
    public void 垦一_钱包薄收成按实折_荒年歉收_账仍平()
    {
        var rules = FarmRules.Standard;
        var wallet = new GenesisWallet(Qi.Of(160)); // 薄田薄钱包
        var plot = new FarmPlot(rules, wallet, "黄泥村灵田");
        var farmer = NewFarmer(4);
        Endow(wallet, farmer, 100); // 钱包只剩 60

        Assert.Equal(100, plot.Plant(farmer, Qi.Of(100)).Strands);
        for (var t = 0; t < 12; t++)
        {
            plot.EvolveOneTick();
            Assert.True(plot.Audit(Qi.Of(160), farmer).Passed,
                $"第 {plot.Tick} 息灵田账违例：{plot.Audit(Qi.Of(160), farmer)}");
        }

        // 年满应收 200（翻倍），但钱包只剩 60——增益按实折：荒年歉收，收 160
        var harvest = plot.HarvestAll(farmer);
        Assert.Equal(160, harvest.Strands);
        Assert.Equal(0, wallet.Balance.Strands);            // 钱包见了底，账仍平
        Assert.Equal(160, farmer.Qi.Strands);
        Assert.Empty(plot.Crops);
        Assert.True(plot.Audit(Qi.Of(160), farmer).Passed);
        var last = plot.Ledger.Entries[^1];
        Assert.Equal("易主", last.Op);
        Assert.Equal(160, last.Amount.Strands);
    }

    [Fact]
    public void 垦一_田契接线_无契不种_种一块占一张契()
    {
        var rules = FarmRules.Standard;
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var market = new ChiefMarket("青禾村");      // 村长的市——田契登记处
        var plot = new FarmPlot(rules, wallet, "青禾村灵田", market);
        var farmer = NewFarmer(5);
        Endow(wallet, farmer, 500);

        // 无契：拒种（地归村长——买地才有耕种权）
        Assert.Equal(0, plot.Plant(farmer, Qi.Of(100)).Strands);
        var rejected = plot.DequeueEvents().OfType<FarmPlantRejected>().Single();
        Assert.Equal("无契不种——地归村长", rejected.Reason);

        // 买契（20 石）→ 种成 → 契被占一张
        farmer.ReceiveStones(20);
        market.BuyLandDeed(farmer, 0);
        Assert.Equal(1, market.DeedCount(farmer));
        Assert.Equal(100, plot.Plant(farmer, Qi.Of(100)).Strands);
        Assert.Equal(0, market.DeedCount(farmer));  // 种一块占一张

        // 契没了：再种再拒
        Assert.Equal(0, plot.Plant(farmer, Qi.Of(100)).Strands);
        Assert.True(plot.DequeueEvents().OfType<FarmPlantRejected>().Any());
        // 田契是名分不是载体——不入灵气账，恒等式分毫不动
        Assert.True(plot.Audit(Qi.Of(10_000), farmer).Passed);
    }

    [Fact]
    public void 垦一_灵农诀在手_季长缩短_年化加快()
    {
        var rules = FarmRules.Standard;             // 常季 12 息 · 灵农诀 8 息
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var market = new ChiefMarket("柳溪村");
        var plot = new FarmPlot(rules, wallet, "柳溪村灵田");
        var plain = NewFarmer(6);                   // 没买书的
        var skilled = NewFarmer(7);                 // 灵农诀在手
        var discoverer = NewFarmer(9);              // 悟出者（上架售诀——书必有主）
        Endow(wallet, plain, 300);
        Endow(wallet, skilled, 300);
        skilled.ReceiveStones(10);
        market.StockManual(new ChiefManual("灵农诀", 10, discoverer)); // 悟出者上架（涌现落点——价随书走）
        Assert.True(market.BuyManual(skilled, "灵农诀"));
        Assert.Contains("灵农诀", skilled.Manuals); // 习得记名册（知识不入灵气账）

        // 同刻下田各一株（一块田混着快慢株——季长记在株上）
        Assert.Equal(100, plot.Plant(plain, Qi.Of(100)).Strands);
        Assert.Equal(100, plot.Plant(skilled, Qi.Of(100)).Strands);
        Assert.Equal(2, plot.Crops.Count);

        // 第 8 息：灵农株已熟（收 200），凡株未到年——留田
        for (var t = 0; t < 8; t++) plot.EvolveOneTick();
        Assert.Equal(200, plot.HarvestAll(skilled).Strands);
        Assert.Single(plot.Crops);
        // 第 12 息：凡株才熟
        for (var t = 0; t < 4; t++) plot.EvolveOneTick();
        Assert.Equal(200, plot.HarvestAll(plain).Strands);
        Assert.Empty(plot.Crops);
        Assert.True(plot.Audit(Qi.Of(10_000), plain, skilled).Passed);
    }

    [Fact]
    public void 渔泽_投苗按年翻倍_同灵田型()
    {
        var rules = FarmRules.Standard;
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var fishery = new FarmPlot(rules, wallet, "白鹭村渔泽"); // 渔泽=灵田同型（地点名录·按年收成同型）
        var fisher = NewFarmer(8);
        Endow(wallet, fisher, 500);

        Assert.Equal(100, fishery.Plant(fisher, Qi.Of(100)).Strands); // 投苗即播种（付出）
        for (var t = 0; t < 12; t++) fishery.EvolveOneTick();
        Assert.Equal(200, fishery.HarvestAll(fisher).Strands);        // 年末翻倍：苗 100＋增益 100 自钱包
        Assert.True(fishery.Audit(Qi.Of(10_000), fisher).Passed);
    }
}
