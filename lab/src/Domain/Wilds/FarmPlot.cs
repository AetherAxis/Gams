using QiCycle.Domain.Accounting;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Wilds;

/// <summary>
/// 垦·一【灵田种植 · 按年收成】规则（DESIGN.md 2.16，2026-12-22 拍板：
/// 「村不再每息获取灵气。只有种植了才能按年获取灵气啊」）：
/// 一年（12 息）一熟；种苗至多 1000 缕/株（一株之量）；一块田同时 3 株；
/// 年增益＝种苗蕴灵（翻倍收成——河对岸坑田「泉眼 2×」同型先例）。
/// </summary>
public sealed record FarmRules(
    int SeasonTicks = 12,
    int PlotCapacity = 3,
    long SeedCapStrands = 1_000)
{
    public static FarmRules Standard => new();
}

/// <summary>田里的一株庄稼：种下的蕴灵＋播种时刻。生长期不吸灵（田只是容器，不是载体）。</summary>
public sealed class PlotCrop
{
    public long SeedStrands { get; }
    public long PlantedTick { get; }

    internal PlotCrop(long seedStrands, long plantedTick)
    {
        SeedStrands = seedStrands;
        PlantedTick = plantedTick;
    }
}

/// <summary>
/// 灵田（地点工种·种植——地点名录里的青禾村/柳溪村/清泉村）：
/// **田不自启**——没人播种，田一缕不出；生长期**不吸灵**
/// （「村不再每息获取灵气」在田上是字面事实，与旧野生灵田的每息吐纳根本不同）。
/// 到年才收：熟株整季易主归人，年增益自钱包 Draw（余额不足按实折——荒年歉收）。
///
/// 账：播种是「人 → 田」的易主（付出）；收成是「钱包 → 田」的 Draw（增益）
/// 加「田 → 人」的易主（整季）——三笔皆平，恒等式：
/// 立账之盘 == 钱包 + 田株蕴灵 + 人持有（灵气＋修为）。
/// </summary>
public sealed class FarmPlot
{
    private readonly FarmRules _rules;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();
    private readonly List<PlotCrop> _crops = new();

    public string Name { get; }
    public long Tick { get; private set; }
    public Ledger Ledger => _ledger;
    public IReadOnlyList<PlotCrop> Crops => _crops;

    /// <summary>田株蕴灵合计（种苗——生长期不涨不落）。</summary>
    public long SeedHoldings
    {
        get
        {
            long hold = 0;
            foreach (var c in _crops) hold += c.SeedStrands;
            return hold;
        }
    }

    public FarmPlot(FarmRules rules, GenesisWallet wallet, string name)
    {
        _rules = rules;
        _wallet = wallet;
        Name = name;
    }

    /// <summary>播种：付出随身灵气为种苗（人 → 田易主）。田满、身无分文或零种子则不下田。</summary>
    public Qi Plant(Cultivator farmer, Qi seed)
    {
        if (_crops.Count >= _rules.PlotCapacity) return Qi.Zero; // 一块田同时三株
        var actual = Math.Min(Math.Min(seed.Strands, _rules.SeedCapStrands), farmer.Qi.Strands);
        if (actual <= 0) return Qi.Zero;
        farmer.Spend(Qi.Of(actual));
        _crops.Add(new PlotCrop(actual, Tick));
        _ledger.RecordTransfer(Tick, farmer.LedgerName, Name, Qi.Of(actual));
        _events.Add(new FarmCropPlanted(Tick, farmer.Id, Qi.Of(actual)));
        return Qi.Of(actual);
    }

    /// <summary>田演化一息：只计岁月——田不吸灵（生长期钱包分毫不动）。熟与不熟看年满。</summary>
    public void EvolveOneTick() => Tick++;

    /// <summary>
    /// 年收成：收走全部熟株（未熟不收——一年一熟，急不来）。每株收成＝种苗蕴灵＋年增益
    /// （增益＝种苗蕴灵，自钱包 Draw，余额不足按实折）。收后田位腾出、可再种。
    /// </summary>
    public Qi HarvestAll(Cultivator farmer)
    {
        long total = 0;
        var harvestedCrops = 0;
        for (var i = _crops.Count - 1; i >= 0; i--)
        {
            var crop = _crops[i];
            if (Tick - crop.PlantedTick < _rules.SeasonTicks) continue; // 未熟不收
            var gain = Math.Min(crop.SeedStrands, _wallet.Balance.Strands); // 翻倍增益，钳钱包
            if (gain > 0)
            {
                _wallet.Withdraw(Qi.Of(gain));
                _ledger.RecordDraw(Tick, Name, Qi.Of(gain));
            }
            var harvest = Qi.Of(crop.SeedStrands + gain);
            _crops.RemoveAt(i);
            total += harvest.Strands;
            harvestedCrops++;
            _ledger.RecordTransfer(Tick, Name, farmer.LedgerName, harvest);
            _events.Add(new FarmCropHarvested(Tick, farmer.Id, harvest));
        }
        if (total > 0) farmer.Receive(Qi.Of(total));
        return Qi.Of(total);
    }

    /// <summary>恒等式核验：立账之盘 == 钱包 + 田株蕴灵 + 人持有（从实体状态重算）。</summary>
    public FieldAudit Audit(Qi initialPool, params Cultivator[] people)
    {
        long mortalHold = 0;
        foreach (var p in people) mortalHold += p.Qi.Strands + p.Invested.Strands;
        var error = initialPool.Strands
                    - _wallet.Balance.Strands
                    - SeedHoldings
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
