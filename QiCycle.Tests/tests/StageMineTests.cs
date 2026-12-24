using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;
using QiCycle.Domain.Wilds;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 阶梯七「荒野垦殖」垦·二验收（一条规则一组单元测试）：
/// 垦·二【矿洞挖掘 · 按年产出灵石】（拍板「挖掘了按年获取灵石」，与垦·一灵田同构）：
/// 矿不自凝、采掘期不凝灵（字面事实）；投工是付出（人持石 → 矿易主）；一年（12 息）一采，
/// 熟石整批归人、年增益＝投工封灵×2 自钱包（余额不足按实折——矿脉贫瘠歉收）；
/// 2026-12-24 改币值：**每枚灵石封灵 1 缕（1 石＝1 灵气）**，投工工本仍为 100 灵气
/// （投石＝100 枚、徒手投工＝100 缕）；产出按封灵折枚、余缕归矿工。
/// </summary>
public class StageMineTests
{
    private static Cultivator NewMiner(long id)
        => new(new CultivatorId(id), $"矿工{id}", new SpiritRoot("凡品灵根", 1.0, 34), 960);

    /// <summary>给矿工注入灵石（实物——枚数账体外入石；持石封灵占盘：审计盘须含 枚×1）。</summary>
    private static void GiveStones(Cultivator miner, int count) => miner.ReceiveStones(count);

    /// <summary>审计盘 = 钱包 + 体外带来的灵石封灵（投工/收成只是枚与封灵的换手，盘不变）。</summary>
    private static long Pool(long walletStrands, int stonesGiven)
        => walletStrands + stonesGiven * WildsWorld.StoneSealedQi;

    [Fact]
    public void 垦二_投工到年采_三倍自钱包_账平()
    {
        var rules = MineRules.Standard; // 一年 12 息一采 · 一洞 2 枚 · 每枚封灵 1 · 一份矿种 100 灵气
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var mine = new StoneMine(rules, wallet, "石桥村矿洞");
        var miner = NewMiner(1);
        GiveStones(miner, 500);

        Assert.Equal(100, mine.InvestStone(miner));         // 投工是付出：100 枚石下井（封灵 100 缕）
        Assert.Equal(400, miner.Stones);                    // 手里少了 100 枚
        Assert.Equal(100, mine.ShaftHoldings);
        Assert.Single(mine.Shaft);

        // 采掘期：一年未满，逐息核账——钱包分毫不动（矿不凝灵）
        for (var t = 0; t < 11; t++)
        {
            mine.EvolveOneTick();
            Assert.True(mine.Audit(Qi.Of(Pool(10_000, 500)), miner).Passed,
                $"第 {mine.Tick} 息矿洞账违例：{mine.Audit(Qi.Of(Pool(10_000, 500)), miner)}");
            Assert.Equal(10_000, wallet.Balance.Strands);
            Assert.Equal(100, mine.ShaftHoldings);          // 工石不涨不落
        }
        Assert.Equal(0, mine.HarvestAll(miner));            // 未熟不采——急不来
        Assert.Single(mine.Shaft);

        mine.EvolveOneTick(); // 第 12 息：年满
        var stones = mine.HarvestAll(miner);
        Assert.Equal(300, stones);                          // 投 100 缕收 300 缕：1 石＝1 灵气，折 300 枚（增益 200 自钱包）
        Assert.Equal(700, miner.Stones);                    // 400 ＋ 年产出 300 枚
        Assert.Equal(9_800, wallet.Balance.Strands);        // 10_000 − 增益 200
        Assert.Empty(mine.Shaft);
        Assert.True(mine.Audit(Qi.Of(Pool(10_000, 500)), miner).Passed);
        Assert.Equal(200, mine.Ledger.DrawnTotal);          // 钱包仅出增益这一笔
        var last = mine.Ledger.Entries[^1];
        Assert.Equal("易主", last.Op);
        Assert.Equal("石桥村矿洞", last.From);
        Assert.Equal("矿工1", last.To);
        Assert.Equal(300, last.Amount.Strands);             // 三百枚整石＝300 缕封灵
    }

    [Fact]
    public void 垦二_采掘期不凝灵_未熟不采_洞限两枚()
    {
        var rules = MineRules.Standard;
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var mine = new StoneMine(rules, wallet, "黑山村矿洞");
        var miner = NewMiner(2);
        GiveStones(miner, 500);

        Assert.Equal(100, mine.InvestStone(miner));   // 工石甲：第 0 息下井
        Assert.Equal(100, mine.InvestStone(miner));   // 工石乙：第 0 息下井
        Assert.Equal(0, mine.InvestStone(miner));     // 第三枚：洞满了
        Assert.Equal(300, miner.Stones);
        Assert.Equal(2, mine.Shaft.Count);

        for (var t = 0; t < 11; t++)
        {
            mine.EvolveOneTick();
            Assert.Equal(10_000, wallet.Balance.Strands);   // 采掘期不凝灵：字面事实（余额恒定）
            Assert.Equal(200, mine.ShaftHoldings);
        }
        Assert.Equal(0, mine.HarvestAll(miner));            // 不到年，一枚不采
        Assert.Equal(2, mine.Shaft.Count);
        Assert.True(mine.Audit(Qi.Of(Pool(10_000, 500)), miner).Passed);
    }

    [Fact]
    public void 垦二_错峰熟采_采后再投()
    {
        var rules = MineRules.Standard;
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var mine = new StoneMine(rules, wallet, "黄泥村矿洞");
        var miner = NewMiner(3);
        GiveStones(miner, 500);

        Assert.Equal(100, mine.InvestStone(miner));   // 工石甲：第 0 息
        for (var t = 0; t < 5; t++) mine.EvolveOneTick();
        Assert.Equal(100, mine.InvestStone(miner));   // 工石乙：第 5 息
        Assert.Equal(300, miner.Stones);

        // 第 12 息：只有甲满年（12−0）——乙 7，未熟不采
        for (var t = 5; t < 12; t++) mine.EvolveOneTick();
        Assert.Equal(300, mine.HarvestAll(miner));    // 甲连增益 300 缕折 300 枚
        Assert.Single(mine.Shaft);
        // 第 17 息：乙满年
        for (var t = 12; t < 17; t++) mine.EvolveOneTick();
        Assert.Equal(300, mine.HarvestAll(miner));    // 乙连增益 300 缕折 300 枚
        Assert.Empty(mine.Shaft);

        Assert.Equal(900, miner.Stones);              // 300 ＋ 两熟各 300 枚
        Assert.Equal(9_600, wallet.Balance.Strands);  // 10_000 − 两笔增益各 200
        Assert.True(mine.Audit(Qi.Of(Pool(10_000, 500)), miner).Passed);

        // 收后洞位腾出：可以再投（轮作）
        Assert.Equal(100, mine.InvestStone(miner));
        Assert.True(mine.Audit(Qi.Of(Pool(10_000, 500)), miner).Passed);
    }

    [Fact]
    public void 垦二_钱包薄产出按实折_矿脉贫瘠歉收_账仍平()
    {
        var rules = MineRules.Standard;
        var wallet = new GenesisWallet(Qi.Of(60)); // 薄矿薄钱包（增益只折得动 60 缕）
        var mine = new StoneMine(rules, wallet, "贫瘠矿洞");
        var miner = NewMiner(4);
        GiveStones(miner, 100); // 一份矿种：100 枚石

        Assert.Equal(100, mine.InvestStone(miner));
        for (var t = 0; t < 12; t++)
        {
            mine.EvolveOneTick();
            Assert.True(mine.Audit(Qi.Of(Pool(60, 100)), miner).Passed,
                $"第 {mine.Tick} 息矿洞账违例：{mine.Audit(Qi.Of(Pool(60, 100)), miner)}");
        }

        // 年满应三倍收 300 缕（折 300 枚），但钱包只剩 60——增益按实折：产出 160 缕
        // 1 石＝1 灵气：折 160 整枚归矿工，钱包见底，账仍平
        var stones = mine.HarvestAll(miner);
        Assert.Equal(160, stones);
        Assert.Equal(160, miner.Stones);                     // 投出 100（归零）＋ 年产出 160 枚
        Assert.Equal(0, miner.Qi.Strands);
        Assert.Equal(0, wallet.Balance.Strands);             // 钱包见了底
        Assert.Empty(mine.Shaft);
        Assert.True(mine.Audit(Qi.Of(Pool(60, 100)), miner).Passed);
    }

    [Fact]
    public void 垦二_无石不下井_空手开不了工()
    {
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var mine = new StoneMine(MineRules.Standard, wallet, "无名矿洞");
        var poorMiner = NewMiner(5); // 0 石

        Assert.Equal(0, mine.InvestStone(poorMiner));        // 手里没石——空手下不了井
        Assert.Empty(mine.Shaft);
        Assert.Equal(10_000, wallet.Balance.Strands);
        Assert.True(mine.Audit(Qi.Of(10_000), poorMiner).Passed);
    }

    [Fact]
    public void 垦二_徒手起挖_百缕灵气为工本_年满三倍折石_账平()
    {
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var mine = new StoneMine(MineRules.Standard, wallet, "黑山村矿洞");
        var miner = NewMiner(1);
        wallet.Withdraw(Qi.Of(300));
        miner.Receive(Qi.Of(300)); // 灵气自备在身（采草炼化所得——审计盘仍 10_000）

        // 灵石无初值（2026-12-23 拍板）：一枚灵石也没有——工本＝100 缕灵气徒手下井
        Assert.Equal(100, mine.InvestLabour(miner));         // 工本百缕灵气下井
        Assert.Equal(200, miner.Qi.Strands);                 // 身上少了 100
        Assert.Equal(100, mine.ShaftHoldings);               // 洞内工本封灵 100
        Assert.Equal(0, miner.Stones);                       // 全程无一枚灵石——纯劳动开工

        for (var t = 0; t < 12; t++)
        {
            mine.EvolveOneTick();
            Assert.True(mine.Audit(Qi.Of(10_000), miner).Passed, "采掘期账违例");
        }

        Assert.Equal(300, mine.HarvestAll(miner));           // 年满：本金 100＋增益 200（自钱包）折 300 枚
        Assert.Equal(300, miner.Stones);                     // 世界第一批灵石从劳动诞生（0 → 300 枚，封灵全在盘内）
        Assert.Equal(9_500, wallet.Balance.Strands);         // 10_000 − 矿工自备 300 − 年增益 200
        Assert.Empty(mine.Shaft);
        Assert.True(mine.Audit(Qi.Of(10_000), miner).Passed);
        Assert.Equal(200, mine.Ledger.DrawnTotal);           // 钱包仅出增益这一笔

        var events = mine.DequeueEvents();
        Assert.Equal(2, events.Count);                       // 起挖（灵气工本）＋ 年采
        Assert.IsType<MineLabourInvested>(events[0]);
        Assert.IsType<MineStonesHarvested>(events[1]);
    }

    [Fact]
    public void 垦二_徒手起挖_灵气不足或洞满_不下井()
    {
        var wallet = new GenesisWallet(Qi.Of(10_000));
        var mine = new StoneMine(MineRules.Standard, wallet, "无名矿洞");
        var weakMiner = NewMiner(7);
        wallet.Withdraw(Qi.Of(99));
        weakMiner.Receive(Qi.Of(99)); // 只攒了 99 缕——不够工本

        Assert.Equal(0, mine.InvestLabour(weakMiner));       // 灵气不足——下不了井
        Assert.Empty(mine.Shaft);
        Assert.Equal(99, weakMiner.Qi.Strands);

        var richMiner = NewMiner(8);
        wallet.Withdraw(Qi.Of(300));
        richMiner.Receive(Qi.Of(300));
        Assert.Equal(100, mine.InvestLabour(richMiner));     // 第一工：劳动下井
        richMiner.ReceiveStones(100);                        // 外部带来的 100 枚石（枚数账体外）
        Assert.Equal(100, mine.InvestStone(richMiner));      // 第二工：投 100 枚石下井
        Assert.Equal(2, mine.Shaft.Count);                   // 洞满两枚
        Assert.Equal(200, richMiner.Qi.Strands);             // 灵气还剩 200——洞满也下不去
        Assert.Equal(0, mine.InvestLabour(richMiner));       // 洞满——劳动也下不去了
        // 审计盘 = 钱包 9601 + 洞内 200 + weak 99 + rich（qi 200）= 10_000 + 外部石 100
        Assert.True(mine.Audit(Qi.Of(10_100), richMiner, weakMiner).Passed);
    }
}
