using QiCycle.Domain.Accounting;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Wilds;

/// <summary>
/// 鱼泽规则（wiki·灵兽养殖·灵鱼——2026-12-24 拍板入册；2026-12-25 九拍两轨并轨入世界局）：
/// 留存上限＝潭容 16 尾＋鱼群蕴灵 1200（饱和不食）；季末鱼群蕴灵 ≥200 则繁殖。
/// </summary>
public sealed record FishPondRules(
    int PopCap = 16,                     // 潭容（条数留存上限——翻倍至此不再繁）
    long QiCap = 1_200,                  // 鱼群蕴灵上限（饱和不食）
    long BreedMinQi = 200,               // 季末鱼群蕴灵 ≥200 则繁殖（条数翻倍）
    long IntakePerFishPerTick = 2,       // 吸灵（温养档——与兽栏同：荒年底线之上才食）
    long WalletFloorForIntake = 2_000,   // 荒年底线（兽先饿田后荒——与兽栏同口径）
    long SlaughterQi = 220)              // 宰一尾所得：灵鱼肉 1 份（100）＋鱼骨＝兽骨 1 根（120）
{
    public static FishPondRules Default => new();
}

/// <summary>
/// 鱼泽（捕捉型活兽·灵鱼——世界局一泽，共享天地钱包）：野钓之鱼**捕而不杀**、入泽自繁——
/// 「季末鱼群蕴灵 ≥200 则繁殖（条数翻倍至潭容 16 尾——新鱼苗零蕴灵、一缕不增）；
/// 秋收**捞大留小**入宝鱼仓，可售予坊市」；野鱼不分解（杀之无肉无骨——捕而不杀是唯一来路），
/// 灵鱼肉与鱼骨（＝兽骨）皆**家养之宰**的产出。
/// 账：鱼群蕴灵是载体持有（吸灵自钱包 Draw、宰取转人——皆易主，恒等式逐息为零，
/// 世界 Audit 计入鱼群蕴灵一项）。
/// </summary>
public sealed class FishPond
{
    private readonly FishPondRules _rules;
    private readonly GenesisWallet _wallet;
    private readonly Ledger _ledger = new();

    public long Tick { get; private set; }

    /// <summary>潭中尾数（带籽宝鱼开局零尾——野钓入泽起潭；季末繁殖翻倍至潭容）。</summary>
    public int FishCount { get; private set; }

    /// <summary>鱼群蕴灵（潭中合计，缕——载体持有；饱和不食）。</summary>
    public Qi FishStored { get; private set; }

    /// <summary>累计繁殖尾数（新鱼苗零蕴灵——只计数不添缕）。</summary>
    public long BredTotal { get; private set; }

    /// <summary>累计宰取尾数（捞大留小——灵鱼肉＋鱼骨由此出）。</summary>
    public long SlaughteredTotal { get; private set; }

    public Ledger Ledger => _ledger;
    public Qi WalletBalance => _wallet.Balance;

    public FishPond(FishPondRules rules, GenesisWallet sharedWallet)
    {
        _rules = rules;
        _wallet = sharedWallet;
    }

    /// <summary>野钓入泽（捕而不杀）：野鱼带籽入潭——零蕴灵（灵气全凭泽中自吸长大）；潭满不钓。</summary>
    public bool AddWildFish()
    {
        if (FishCount >= _rules.PopCap) return false;
        FishCount++;
        return true;
    }

    /// <summary>
    /// 演化一息：鱼群自天地钱包吸灵（荒年底线之上才食、饱和不食）；季满（12 息）繁殖——
    /// 鱼群蕴灵 ≥200 则条数翻倍至潭容（新鱼苗零蕴灵、一缕不增）。
    /// </summary>
    public void EvolveOneTick()
    {
        Tick++;
        if (FishCount > 0)
        {
            var want = Math.Min(_rules.IntakePerFishPerTick * FishCount, _rules.QiCap - FishStored.Strands);
            var avail = _wallet.Balance.Strands - _rules.WalletFloorForIntake; // 兽先饿：不食底线之内的存灵
            var give = Math.Min(want, Math.Max(0, avail));
            if (give > 0)
            {
                _wallet.Withdraw(Qi.Of(give));
                FishStored += Qi.Of(give);
                _ledger.RecordDraw(Tick, "鱼泽灵鱼", Qi.Of(give));
            }
        }
        if (Tick % 12 == 0 && FishCount > 0 && FishCount < _rules.PopCap
            && FishStored.Strands >= _rules.BreedMinQi)
        {
            var before = FishCount;
            FishCount = Math.Min(FishCount * 2, _rules.PopCap);
            BredTotal += FishCount - before;
        }
    }

    /// <summary>
    /// 秋收捞大留小（家养之宰）：宰一尾——灵鱼肉 1 份（100 缕）＋鱼骨＝兽骨 1 根（120 缕），
    /// 鱼身蕴灵整笔转宰取人（转移不添一缕）。**留小**＝至少留一尾在泽续繁（捞大留小）；
    /// 蕴灵不足一整尾（220 缕）则整笔不成——留在潭里再养。
    /// </summary>
    public Qi SlaughterOne(Cultivator keeper)
    {
        if (FishCount <= 1 || FishStored.Strands < _rules.SlaughterQi) return Qi.Zero;
        FishCount--;
        FishStored -= Qi.Of(_rules.SlaughterQi);
        SlaughteredTotal++;
        var yieldQi = Qi.Of(_rules.SlaughterQi);
        keeper.Receive(yieldQi);
        _ledger.RecordTransfer(Tick, "鱼泽宰取", keeper.LedgerName, yieldQi);
        return yieldQi;
    }
}
