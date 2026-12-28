using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Wilds;

/// <summary>
/// 垦·二【矿洞挖掘 · 按年产出灵晶】规则（2026-12-22 拍板「挖掘了按年获取灵石」（时称灵石·今灵晶）——2026-12-28 货币改制：
/// 原「石」改称**灵晶**（1 缕封灵），新增大单位 1 灵石＝100 灵晶；与垦·一灵田同构——劳动才有产出，矿不自吐）：
/// 一年（12 息）一采；投工下一份矿种（SeedQi 灵气，可折成等值灵晶投晶或徒手以灵气投工）；
/// 一个矿洞同时 2 枚工灵晶；年增益＝投工封灵×GainMultiple×矿脉丰度；
/// 增益自钱包，余额不足按实折（矿脉贫瘠歉收）。
/// 2026-12-24 改币值：**一枚灵晶含灵气 1**（整枚结算更细，物价按灵气差异化定价）；
/// 投工工本仍为 100 灵气（SeedQi），投晶＝100 枚灵晶、投工＝100 缕灵气，两者同构。
/// 产出是灵晶（实物·每枚封灵 1 缕），落袋按封灵折枚。
/// **挖矿分层（2026-12-28 拍板「引气之前，挖的只能是灵晶，1灵石＝100灵晶。引气后才能挖矿，挖灵石」）**：
/// 未开脉者无灵力深采——只做**浅挖灵晶**（MortalSeedQi＝10 缕工本·年产约 20 灵晶＝0.2 灵石的副业小钱）；
/// 开脉后灵力投工深采（SeedQi＝100 缕·增益档四倍——单工收 500 缕＝5 灵石·七拍「塔尖供养得起」；浅挖凡人两倍不动年产 30 枚）。
/// **灵石实物化（2026-12-28 追拍「我想挖矿也会挖出灵石」）**：深采产出**灵石实物**（每枚封灵 100 缕＝
/// 100 灵晶·LingShiStoneContent）——大块出灵石、碎块出灵晶（余缕折灵晶、矿尘随身）；浅挖照旧全折灵晶。
/// 面额天然按境界分层：凡人一辈子摸灵晶，修士才摸灵石。铸/破皆守恒中性（唯一锚＝灵晶 1 缕封灵）。
/// </summary>
public sealed record MineRules(
    int SeasonTicks = 12,
    int ShaftCapacity = 2,
    int StoneSealedQi = 1,
    int GainMultiple = 2,
    int DeepGainMultiple = 4, // 深采增益档（2026-12-28 七拍「深采产出也调一下，塔尖供养得起」）：开脉矿工灵力深采增益四倍——浅挖凡人两倍不动（层差即矿脉层差）
    int SeedQi = 100,
    int MortalSeedQi = 10,
    int LingShiStoneContent = Cultivator.LingShiSealedQi)
{
    public static MineRules Standard => new();

    /// <summary>按身份取投工工本（缕）：未开脉浅挖灵晶（MortalSeedQi）·开脉深采灵石（SeedQi）。</summary>
    public int SeedQiOf(bool hasStartedCultivation)
        => hasStartedCultivation ? SeedQi : MortalSeedQi;
}

/// <summary>洞内的一枚工晶：投下的封灵缕＋投工时刻。采掘期不凝灵（矿只是容器，不是载体）。</summary>
public sealed class ShaftStone
{
    public long SeedStrands { get; }
    public long InvestedTick { get; }

    internal ShaftStone(long seedStrands, long investedTick)
    {
        SeedStrands = seedStrands;
        InvestedTick = investedTick;
    }
}

/// <summary>
/// 矿洞（地点工种·挖掘）：**矿不自凝**——没人投工，矿一缕不出；采掘期**不凝灵**。
/// 到年才采：熟晶整批易主归人，年增益自钱包 Draw（余额不足按实折——矿脉贫瘠歉收）。
/// 产出是实物币（2026-12-28 灵石实物化）：每枚灵晶恒封灵 1 缕（原「石」改称灵晶）；
/// **开脉矿工收成出灵石实物**（每枚封灵 LingShiStoneContent＝100 缕——大块出灵石、碎块折灵晶），
/// 未开脉浅挖照旧全折灵晶。挖矿分层：未开脉浅挖（工本 10 缕）·开脉深采（工本 100 缕）。
///
/// 账：投工是「人持晶 → 矿」的易主（枚数账换手＋缕账记封灵易主）；收成是
/// 「钱包 → 矿」的 Draw（增益）加「矿 → 人」的易主（整批）——三笔皆平，恒等式：
/// 立账之盘 == 钱包 + 洞内工晶封灵 + 人持有（灵气＋修为＋持晶封灵＋持石封灵）。
/// </summary>
public sealed class StoneMine
{
    private readonly MineRules _rules;
    private readonly GenesisWallet _wallet;
    private readonly int _depletionPerHarvestPercent;
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();
    private readonly List<ShaftStone> _stones = new();

    public string Name { get; }

    /// <summary>矿洞所在地点（地点禀赋——矿丰/矿脉衰退挂在这里）。</summary>
    public string Location { get; }

    /// <summary>当前矿脉丰度（百分比：采得越多越薄，下限 25——多了要抑制）。</summary>
    public int YieldPercent { get; private set; }

    public long Tick { get; private set; }
    public Ledger Ledger => _ledger;
    public IReadOnlyList<ShaftStone> Shaft => _stones;

    /// <summary>洞内工晶封灵合计（缕——采掘期不涨不落）。</summary>
    public long ShaftHoldings
    {
        get
        {
            long hold = 0;
            foreach (var s in _stones) hold += s.SeedStrands;
            return hold;
        }
    }

    public StoneMine(MineRules rules, GenesisWallet wallet, string name,
        string location = "", int yieldPercent = 100, int depletionPerHarvestPercent = 0)
    {
        _rules = rules;
        _wallet = wallet;
        Name = name;
        Location = location;
        YieldPercent = Math.Clamp(yieldPercent, 25, 500);
        BaseYieldPercent = YieldPercent;
        _depletionPerHarvestPercent = Math.Max(0, depletionPerHarvestPercent);
    }

    /// <summary>地点矿脉禀赋（初始丰度——报告用）。</summary>
    public int BaseYieldPercent { get; private set; }

    /// <summary>
    /// 投工：付出随身灵晶下井为工晶（人持晶 → 矿易主——付出，不是收获）。
    /// 挖矿分层：未开脉浅挖（MortalSeedQi＝10 缕工本＝10 灵晶）·开脉深采（SeedQi＝100 缕＝100 灵晶）。
    /// 洞满则不下井；支付力不够也不下井（破石随时可为付——灵石按 100:1 计入支付力）。返回实投封灵缕（0＝未投）。
    /// </summary>
    public long InvestStone(Cultivator miner)
    {
        if (_stones.Count >= _rules.ShaftCapacity) return 0;   // 一洞同时两枚
        var seedQi = _rules.SeedQiOf(miner.HasStartedCultivation);
        var seedStones = Math.Max(1, seedQi / _rules.StoneSealedQi); // 一份矿种＝工本灵气折成整枚灵晶
        if (miner.LiquidStones < seedStones) return 0;         // 支付力不够——空手下不了井
        miner.SpendStones(seedStones);
        var sealedQi = Qi.Of(seedQi);
        _stones.Add(new ShaftStone(sealedQi.Strands, Tick));
        _ledger.RecordTransfer(Tick, miner.LedgerName, Name, sealedQi);
        _events.Add(new MineStoneInvested(Tick, miner.Id, sealedQi));
        return sealedQi.Strands;
    }

    /// <summary>
    /// 徒手起挖（2026-12-23 拍板「灵石无初值——第一枚必从劳动挖出」（时称灵石·今灵晶）——第一枚必从劳动挖出，挖得的是灵晶）：
    /// 工本按身份取（SeedQiOf——未开脉浅挖 10 缕·开脉深采百缕灵气，与一枚灵晶同构）。矿工体内灵气攒足工本
    /// 即可投工，年满同样三倍折晶（增益自钱包、余额不足按实折）——世界第一枚灵晶
    /// 从劳动诞生，无需任何初值；灵草蕴灵经矿成晶（灵草→灵气→灵晶）。
    /// 账：人灵气 → 矿 的易主（缕账；枚数账不动——晶尚未铸出）。
    /// </summary>
    public long InvestLabour(Cultivator miner)
    {
        if (_stones.Count >= _rules.ShaftCapacity) return 0;   // 一洞同时两枚
        var labour = Qi.Of(_rules.SeedQiOf(miner.HasStartedCultivation));
        if (miner.Qi.Strands < labour.Strands) return 0;       // 灵气不足——下不了井
        miner.Spend(labour);
        _stones.Add(new ShaftStone(labour.Strands, Tick));
        _ledger.RecordTransfer(Tick, miner.LedgerName, Name, labour);
        _events.Add(new MineLabourInvested(Tick, miner.Id, labour));
        return labour.Strands;
    }

    /// <summary>矿洞演化一息：只计岁月——矿不凝灵（采掘期钱包分毫不动）。熟与不熟看年满。</summary>
    public void EvolveOneTick() => Tick++;

    /// <summary>
    /// 年产出：采走全部熟晶（未熟不采——一年一采，急不来）。每枚产出＝投工封灵＋年增益
    /// （增益＝投工封灵×GainMultiple×矿脉丰度，自钱包 Draw，余额不足按实折——矿脉贫瘠歉收）。
    /// **铸形分层（2026-12-28 灵石实物化·拍板「我想挖矿也会挖出灵石」）**：开脉矿工收成按
    /// 灵石铸形——整石（LingShiStoneContent＝100 缕）出灵石实物、余缕折灵晶（大块出石·碎块出晶）；
    /// 未开脉浅挖照旧全折灵晶（石不被凡人掂量）。矿尘（石径以下零头）随身归矿工灵气。
    /// 返回灵晶当量总枚数（灵晶枚＋灵石×100——收成规模口径，供副产闸等读数）。
    /// </summary>
    public int HarvestAll(Cultivator miner)
    {
        var stones = 0;
        var lingShi = 0;
        long dustStrands = 0;
        long totalOut = 0;
        var matured = 0;
        for (var i = _stones.Count - 1; i >= 0; i--)
        {
            var shaftStone = _stones[i];
            if (Tick - shaftStone.InvestedTick < _rules.SeasonTicks) continue; // 未熟不采
            // 增益（工本×增益档×矿脉丰度），钳钱包——深采增益档按矿工身份取（七拍：开脉四倍·浅挖两倍）
            var gainMultiple = miner.HasStartedCultivation ? _rules.DeepGainMultiple : _rules.GainMultiple;
            var gain = Math.Min(shaftStone.SeedStrands * gainMultiple * YieldPercent / 100, _wallet.Balance.Strands);
            if (gain > 0)
            {
                _wallet.Withdraw(Qi.Of(gain));
                _ledger.RecordDraw(Tick, Name, Qi.Of(gain));
            }
            totalOut += shaftStone.SeedStrands + gain;        // 本枚工晶连增益的封灵缕
            _stones.RemoveAt(i);
            matured++;
        }
        if (matured > 0)
        {
            if (miner.HasStartedCultivation)
            {
                // 深采铸形：整石出灵石、余缕折灵晶（灵晶恒 1 缕/枚——StoneSealedQi＝1，石径以下即矿尘）
                lingShi = (int)(totalOut / _rules.LingShiStoneContent);
                stones = (int)(totalOut % _rules.LingShiStoneContent);
            }
            else
            {
                // 浅挖铸形：全折灵晶（每枚 1 缕封 1 灵晶——整枚成交，余缕是矿尘随身）
                stones = (int)(totalOut / _rules.StoneSealedQi);
                dustStrands = totalOut % _rules.StoneSealedQi;
            }
            if (stones > 0) miner.ReceiveStones(stones);
            if (lingShi > 0) miner.ReceiveLingShi(lingShi);
            if (dustStrands > 0) miner.Receive(Qi.Of(dustStrands)); // 矿尘入体（缕账，钱袋子粒归人）
            _ledger.RecordTransfer(Tick, Name, miner.LedgerName, Qi.Of(totalOut));
            _events.Add(new MineStonesHarvested(Tick, miner.Id, stones, lingShi));
            // 地点抑制：矿脉越采越薄（采一次衰一档，下限 25%——不封死，但不再无限肥）
            if (_depletionPerHarvestPercent > 0)
                YieldPercent = Math.Max(25, YieldPercent - _depletionPerHarvestPercent);
        }
        return stones + lingShi * _rules.LingShiStoneContent; // 灵晶当量总枚数（收成规模）
    }

    /// <summary>恒等式核验：立账之盘 == 钱包 + 洞内工晶封灵 + 人持有（灵气＋修为＋持晶封灵＋持石封灵）。</summary>
    public FieldAudit Audit(Qi initialPool, params Cultivator[] people)
    {
        long mortalHold = 0;
        foreach (var p in people)
        {
            mortalHold += p.Qi.Strands + p.Invested.Strands;
            mortalHold += p.Stones * _rules.StoneSealedQi;    // 持晶占盘（每枚封灵 1——灵晶是载体）
            mortalHold += p.LingShi * _rules.LingShiStoneContent; // 持石占盘（每枚封灵 100——灵石是大面额载体）
        }
        var error = initialPool.Strands
                    - _wallet.Balance.Strands
                    - ShaftHoldings
                    - mortalHold;
        return new FieldAudit(Tick, error);
    }

    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        var snapshot = _events.ToArray();
        _events.Clear();
        return snapshot;
    }
}
