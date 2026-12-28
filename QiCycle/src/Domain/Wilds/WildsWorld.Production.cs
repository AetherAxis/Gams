namespace QiCycle.Domain.Wilds;

using QiCycle.Content;
using QiCycle.Domain.Accounting;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

/// <summary>
/// 荒野世界 · 产业卷（partial）——田/矿开立、聚灵/护山阵阵材封灵与布阵。
/// </summary>
public sealed partial class WildsWorld
{
    /// <summary>某地是否已布护山阵（守地：兽威 ×75%；任何地方可布，不限矿地）。</summary>
    public bool HasGuardArrayAt(string? location)
        => location != null && _guardArraySites.Contains(location);

    /// <summary>已布护山阵的地点。</summary>
    public IReadOnlyCollection<string> GuardArraySites => _guardArraySites;

    /// <summary>在某地布下护山阵（组装成品落成；阵眼灵晶耗散另由 <see cref="BurnArrayEyeStones"/> 结算）。</summary>
    public bool PlaceGuardArray(string location)
    {
        if (string.IsNullOrWhiteSpace(location)) return false;
        return _guardArraySites.Add(location);
    }

    /// <summary>某地是否已布迷雾阵（守地：兽袭 50% 概率迷失不袭——2026-12-28 拍板）。</summary>
    public bool HasMistArrayAt(string? location)
        => location != null && _mistArraySites.Contains(location);

    /// <summary>已布迷雾阵的地点。</summary>
    public IReadOnlyCollection<string> MistArraySites => _mistArraySites;

    /// <summary>在某地布下迷雾阵（组装成品落成；阵眼灵晶耗散另由 <see cref="BurnArrayEyeStones"/> 结算）。</summary>
    public bool PlaceMistArray(string location)
    {
        if (string.IsNullOrWhiteSpace(location)) return false;
        return _mistArraySites.Add(location);
    }

    /// <summary>某地是否已布困兽阵（守转猎：游兽受困滞留待人猎之——2026-12-28 拍板·阵④）。</summary>
    public bool HasTrapArrayAt(string? location)
        => location != null && _trapArraySites.Contains(location);

    /// <summary>已布困兽阵的地点。</summary>
    public IReadOnlyCollection<string> TrapArraySites => _trapArraySites;

    /// <summary>在某地布下困兽阵（组装成品落成；阵眼灵晶耗散另由 <see cref="BurnArrayEyeStones"/> 结算）。</summary>
    public bool PlaceTrapArray(string location)
    {
        if (string.IsNullOrWhiteSpace(location)) return false;
        return _trapArraySites.Add(location);
    }

    /// <summary>某地是否已布三才防御阵（高阶守阵：守地兽威 ×50%——2026-12-28 拍板）。</summary>
    public bool HasSanCaiArrayAt(string? location)
        => location != null && _sanCaiArraySites.Contains(location);

    /// <summary>已布三才防御阵的地点。</summary>
    public IReadOnlyCollection<string> SanCaiArraySites => _sanCaiArraySites;

    /// <summary>在某地布下三才防御阵（组装成品落成；阵眼灵晶耗散另由 <see cref="BurnArrayEyeStones"/> 结算）。</summary>
    public bool PlaceSanCaiArray(string location)
    {
        if (string.IsNullOrWhiteSpace(location)) return false;
        return _sanCaiArraySites.Add(location);
    }

    /// <summary>嵌阵眼灵晶：灵晶离手、封灵归还天地钱包（运阵做功归天——逐息耗散，一缕不灭）。</summary>
    public Qi BurnArrayEyeStones(Cultivator mortal, int count, string arrayName)
    {
        if (count <= 0 || !_mortals.Contains(mortal)) return Qi.Zero;
        var actual = Math.Min(count, mortal.Stones);
        if (actual <= 0) return Qi.Zero;
        mortal.SpendStones(actual);
        var returned = Qi.Of(actual * StoneSealedQi);
        _wallet.Receive(returned);
        _ledger.RecordDeposit(Tick, $"{mortal.LedgerName}（{arrayName}·阵眼做功归天）", returned);
        return returned;
    }

    /// <summary>
    /// 买阵自布（2026-12-25 拍板修正「买好阵法可以自己布」）：阵由阵法师合阵上成品架
    /// （每阵各自 4 败的手艺账记在阵法师身上，成阵后是摆在架上待售的成品）；买家买下阵后
    /// 自带阵者可自行布置——
    ///   • 聚灵阵布于自家灵田（田主本人在田）——阵材蕴灵封入阵中（计入持有侧）；
    ///   • 护山阵守于所在据点（当地住户）——同守地兽威 ×75%；
    ///   • 迷雾阵守于所在据点——兽袭 50% 概率迷失不袭（2026-12-28 拍板）；
    ///   • 困兽阵守于所在据点——游兽受困滞留不袭人待人猎之、困久自破遁走（2026-12-28 拍板·阵④）；
    ///   • 三才防御阵守于所在据点——守地兽威 ×50%（2026-12-28 拍板·高阶守阵）；
    ///   • 另嵌阵眼灵晶做功归天（聚灵阵 2 枚、护山阵 3 枚、迷雾阵 2 枚、困兽阵 2 枚、三才防御阵 4 枚；灵晶不足不成）。
    /// 无阵在身/条件不符整笔不动（阵留袋中、不耗阵眼）。
    /// </summary>
    public bool PlaceArrayFromBag(Cultivator buyer, string arrayName, FarmPlot? plot = null, string? site = null)
    {
        if (!_mortals.Contains(buyer) || !ArrayRules.IsArray(arrayName)) return false;
        if (arrayName == ArrayRules.SpiritGatherArrayName)
        {
            if (plot == null || !_farms.Contains(plot) || plot.HasSpiritGatherArray) return false;
            if (plot.Holder != buyer.Id) return false; // 只能布自家灵田
            if (LocationOf(buyer) != plot.Location) return false;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(site)) return false;
            // 护山阵与迷雾阵/困兽阵/三才防御阵可共存（一防威一防窥一困兽一高防——不同阵型不互斥）
            if (arrayName == ArrayRules.GuardArrayName && HasGuardArrayAt(site)) return false;
            if (arrayName == ArrayRules.MistArrayName && HasMistArrayAt(site)) return false;
            if (arrayName == ArrayRules.TrapArrayName && HasTrapArrayAt(site)) return false;
            if (arrayName == ArrayRules.SanCaiArrayName && HasSanCaiArrayAt(site)) return false;
            if (LocationOf(buyer) != site) return false; // 只能布所在据点
        }
        var array = buyer.Pills.FirstOrDefault(p => p.Name == arrayName);
        if (array == null) return false; // 无阵在身不成
        var eyes = ArrayRules.EyeStonesOf(arrayName);
        if (buyer.Stones < eyes) return false; // 嵌阵眼灵晶不足——不成
        var placed = arrayName switch
        {
            ArrayRules.SpiritGatherArrayName => plot!.PlaceSpiritGatherArray(),
            ArrayRules.MistArrayName => PlaceMistArray(site!),
            ArrayRules.TrapArrayName => PlaceTrapArray(site!),
            ArrayRules.SanCaiArrayName => PlaceSanCaiArray(site!),
            _ => PlaceGuardArray(site!),
        };
        if (!placed) return false;
        buyer.TakePill(array);
        _arrayHold += array.Qi.Strands; // 阵材蕴灵封入阵中
        if (eyes > 0) BurnArrayEyeStones(buyer, eyes, arrayName);
        buyer.MarkTrade();
        return true;
    }

    /// <summary>某地有无矿洞（护山阵实效的落点：实验室现行口径——守地之阵只在矿地生效）。</summary>
    public bool HasMineAt(string? location)
        => location != null && _mines.Any(m => m.Location == location);

    /// <summary>村中开一块灵田（产业·灵田）：挂**天地之盘**——年成翻倍的增益自创世钱包划出。缺省作物＝主粮（GoodCatalog.StapleCrop·自包派生）。</summary>
    public FarmPlot OpenFarm(string name, string location, string? crop = null)
    {
        var site = SiteOf(location);
        var plot = new FarmPlot(FarmRules.Standard, _wallet, name, location, crop, _land,
            site?.FarmYieldPercent ?? 100);
        // 十一/十二拍：涌·一诀谱清空——「首次丰收悟聚灵阵」随知识体系撤出（阵是成品，买阵直接布），
        // 丰收钩子不再接线（OnHarvested 留空）
        plot.OnHarvestSplit = (tenant, tenantShare, holderShare) =>
        {
            // 田·五：佃五主五——两笔易主（佃得、主得），灵气账零新增（租不产灵气只分收成）
            if (tenantShare.IsPositive)
            {
                tenant.Receive(tenantShare);
                _ledger.RecordTransfer(Tick, plot.Name, tenant.LedgerName, tenantShare);
            }
            if (plot.Holder is { } holderId)
            {
                var holder = _mortals.FirstOrDefault(m => m.Id == holderId);
                if (holder != null && holderShare.IsPositive)
                {
                    holder.Receive(holderShare);
                    _ledger.RecordTransfer(Tick, plot.Name, holder.LedgerName, holderShare);
                }
            }
        };
        _farms.Add(plot);
        return plot;
    }

    /// <summary>
    /// 村中开一座矿洞（产业·矿洞）：挂天地之盘——采掘增益自创世钱包；无灵晶不下井。
    /// 地点禀赋可改矿丰与矿脉衰退（未登记地点＝旧口径 100%、不衰退）。
    /// </summary>
    public StoneMine OpenMine(string name, string location = "", int? yieldPercent = null,
        int? depletionPerHarvestPercent = null)
    {
        var site = SiteOf(location);
        var mine = new StoneMine(MineRules.Standard, _wallet, name, location,
            yieldPercent ?? site?.MineYieldPercent ?? 100,
            depletionPerHarvestPercent ?? site?.MineDepletionPerHarvestPercent ?? 0);
        _mines.Add(mine);
        return mine;
    }

}
