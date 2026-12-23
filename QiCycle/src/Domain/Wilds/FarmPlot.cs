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
/// 灵农诀在手季长缩短（12 → 8 息，年化 ×1.5——「买了灵农诀，种田真的变快」，数值可调）。
/// 渔泽同型复用（白鹭村——投苗按年翻倍收成，见 StageFarmTests）。
/// </summary>
public sealed record FarmRules(
    int SeasonTicks = 12,
    int PlotCapacity = 3,
    long SeedCapStrands = 1_000,
    int SkilledSeasonTicks = 8,
    string SkilledManualName = "灵农诀")
{
    public static FarmRules Standard => new();
}

/// <summary>田里的一株庄稼：种下的蕴灵＋播种时刻＋这株自己的季长。生长期不吸灵（田只是容器，不是载体）。</summary>
public sealed class PlotCrop
{
    public long SeedStrands { get; }
    public long PlantedTick { get; }

    /// <summary>这一株的季长（灵农诀在手者的株熟得快——同田可以混着快慢株）。</summary>
    public int SeasonTicks { get; }

    internal PlotCrop(long seedStrands, long plantedTick, int seasonTicks)
    {
        SeedStrands = seedStrands;
        PlantedTick = plantedTick;
        SeasonTicks = seasonTicks;
    }
}

/// <summary>
/// 灵田（地点工种·种植——地点名录里的青禾村/柳溪村/清泉村）：
/// **田不自启**——没人播种，田一缕不出；生长期**不吸灵**
/// （「村不再每息获取灵气」在田上是字面事实，与旧野生灵田的每息吐纳根本不同）。
/// 到年才收：熟株整季易主归人，年增益自钱包 Draw（余额不足按实折——荒年歉收）。
///
/// 品种（<paramref name="crop"/>）是地点的第二层禀赋：一块田只长一味——
/// 青禾·碧穗参 / 柳溪·垂柳芝 / 清泉·寒泉莲（筑基丹三味由此分流）。
///
/// 账：播种是「人 → 田」的易主（付出）；收成是「钱包 → 田」的 Draw（增益）
/// 加「田 → 人」的易主（整季）——三笔皆平，恒等式：
/// 立账之盘 == 钱包 + 田株蕴灵 + 人持有（灵气＋修为＋丹蕴灵）。
/// </summary>
public sealed class FarmPlot
{
    private readonly FarmRules _rules;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();
    private readonly List<PlotCrop> _crops = new();
    private readonly ChiefMarket? _deedMarket; // 政·四接线：村子的田——地归村长，契是耕种权

    public string Name { get; }

    /// <summary>这一块田只长这一味（地点第二层禀赋——播种收割账上皆带品种）。</summary>
    public string Crop { get; }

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

    /// <summary>
    /// 灵田（渔泽同型）。<paramref name="deedMarket"/> 挂上即启用「无契不种」
    /// （政·四：村子的田地归村长——从村长的市买契才有耕种权，种一块占一张；
    /// 不挂则不限——测试／未开市之地自由耕种）。
    /// <paramref name="crop"/> 品种默认「杂粮」——卖村的粮走杂货仓，药村三味各自成仓。
    /// </summary>
    public FarmPlot(FarmRules rules, GenesisWallet wallet, string name, ChiefMarket? deedMarket = null,
        string crop = "杂粮")
    {
        _rules = rules;
        _wallet = wallet;
        Name = name;
        Crop = crop;
        _deedMarket = deedMarket;
    }

    /// <summary>
    /// 播种：付出随身灵气为种苗（人 → 田易主）。田满、身无分文或零种子则不下田；
    /// 挂了田契市则**无契不种**（政·四前置——种一块占一张契）。
    /// 灵农诀在手者的株季长缩短（8 息——年化 ×1.5）。
    /// </summary>
    public Qi Plant(Cultivator farmer, Qi seed)
    {
        if (_deedMarket != null && _deedMarket.DeedCount(farmer) <= 0)
        {
            _events.Add(new FarmPlantRejected(Tick, farmer.Id, "无契不种——地归村长"));
            return Qi.Zero;
        }
        if (_crops.Count >= _rules.PlotCapacity) return Qi.Zero; // 一块田同时三株
        var actual = Math.Min(Math.Min(seed.Strands, _rules.SeedCapStrands), farmer.Qi.Strands);
        if (actual <= 0) return Qi.Zero;
        farmer.Spend(Qi.Of(actual));
        var season = farmer.Manuals.Contains(_rules.SkilledManualName)
            ? _rules.SkilledSeasonTicks
            : _rules.SeasonTicks;
        _crops.Add(new PlotCrop(actual, Tick, season));
        if (_deedMarket != null) _deedMarket.ConsumeDeed(farmer); // 种一块占一张契
        _ledger.RecordTransfer(Tick, farmer.LedgerName, Name, Qi.Of(actual));
        _events.Add(new FarmCropPlanted(Tick, farmer.Id, Crop, Qi.Of(actual)));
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
            if (Tick - crop.PlantedTick < crop.SeasonTicks) continue; // 未熟不收（快株看快株的年）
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
            _events.Add(new FarmCropHarvested(Tick, farmer.Id, Crop, harvest));
        }
        if (total > 0)
        {
            farmer.Receive(Qi.Of(total));
            OnHarvested?.Invoke(farmer); // 涌·一：灵田之苦——丰收之刻（世界挂钩：首次丰收，收获者悟灵农诀）
        }
        return Qi.Of(total);
    }

    /// <summary>丰收钩子（涌·一痛点生技艺——由 WildsWorld.OpenFarm 接线：首次丰收，收获者悟灵农诀）。</summary>
    internal Action<Cultivator>? OnHarvested;

    /// <summary>恒等式核验：立账之盘 == 钱包 + 田株蕴灵 + 人持有（灵气＋修为＋丹蕴灵——丹是载体）。</summary>
    public FieldAudit Audit(Qi initialPool, params Cultivator[] people)
    {
        long mortalHold = 0;
        foreach (var p in people)
        {
            mortalHold += p.Qi.Strands + p.Invested.Strands;
            foreach (var pill in p.Pills) mortalHold += pill.Qi.Strands; // 随身丹——载体占盘
        }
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
