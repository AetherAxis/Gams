using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;

using QiCycle.Domain.Wallet;

namespace QiCycle.Domain;

/// <summary>
/// 天下（阶梯六聚合根 + v17 一郡一账）——三级区划：青禾村隶属临江镇隶属云都。
/// <b>村⊂镇⊂市皆地盘（嵌套子集），没有区级灵气上限一说</b>：一郡一账（1045 万唯一钱包），
/// 区划不分账、灵气无墙——地盘大小只体现在生态产能（灵田/矿/兽/人口）。
/// 全图恒等式：立账全郡 == 唯一钱包 + 三区持有之和（总量式归 World；区级为流量式）。
/// 跨地盘仍唯人、货、税可携（账户级转移，与钱包无关——人的修为随身、货入商路、税入坐镇者腰包）。
///
/// 一息之账（世界的账序）：
///   ① 三区各自演化（村 → 镇 → 市——区内十五步见 Region，次序不变）；
///   ② 封顶上行（村→镇、镇→市：盘桓数息束装启程，修为随身；上级人满再候；
///       上级天地更宽则解封续攀；市即金丹之巅——至境坐化，不徙）；
///   ③ 游方轮回（玩家代理的完整攀登：村→镇→市，峰后坐化转世——归乡回村，
///       灵石随身下行；每一世都是「村→镇→市」的完整一轮）；
///   ④ 商队下行收货（镇收村货、市收镇货：只割熟药、只收余石——货物上行，
///       无对价下行；买方坊市未开张则商队不来）；
///   ⑤ 人口税（村→镇、镇→市：受庇护居民按人头缴税，取自随身灵气、不动修为；
///       上级有坐镇者（封顶最强者）才开征——无人坐镇则税断；跨区两笔互抵）。
///
/// 三区与天下共用一条随机流（同一息内调用次序固定：村→镇→市→迁徙→游方→商队——
/// 确定性不受影响，分区随机流不作单区复现之用）。
/// </summary>
public sealed class World
{
    private readonly WorldRulebook _rules;
    private readonly IRng _rng;
    private readonly Region _village;
    private readonly Region _town;
    private readonly Region _city;
    private double _townCaravanTimer; // 镇商队节律（下乡收村货）
    private double _cityCaravanTimer; // 市商队节律（下乡收镇货）
    private double _villagePollTimer;  // 村人口税纳期（村→镇）
    private double _townPollTimer;     // 镇人口税纳期（镇→市）
    private Region? _wandererHost;    // 游方修士当前所在区（null = 无游方之局）

    /// <summary>全郡唯一钱包（v17 一郡一账）：村⊂镇⊂市皆地盘（嵌套子集），
    /// 区划不分账、灵气无墙——地盘大小只体现在生态产能（灵田/矿/兽/人口），
    /// 不体现在灵气配额。跨地盘仍唯人、货、税可携（账户级转移，与钱包无关）。</summary>
    public GenesisWallet Wallet { get; }

    public long WorldTotal { get; }

    public World(WorldRulebook rules, IRng rng)
    {
        _rules = rules;
        _rng = rng;
        WorldTotal = rules.Village.TotalStrands + rules.Town.TotalStrands + rules.City.TotalStrands;
        Wallet = new GenesisWallet(Qi.Of(WorldTotal)); // 一郡一账：开局即全额（1045 万）
        _village = new Region(rules.Village, rng, Wallet, WorldTotal);
        _town = new Region(rules.Town, rng, Wallet, WorldTotal);
        _city = new Region(rules.City, rng, Wallet, WorldTotal);
        _townCaravanTimer = rules.Hierarchy.CaravanEvery; // 首趟约一个节律后上路
        _cityCaravanTimer = rules.Hierarchy.CaravanEvery;
        _villagePollTimer = rules.Hierarchy.Poll.EveryTicks; // 首期约一个纳期后开征
        _townPollTimer = rules.Hierarchy.Poll.EveryTicks;
        _wandererHost = rules.Village.Wanderer.Present ? _village : null;
    }

    public string Name => _rules.WorldName;
    public long Tick { get; private set; }
    public Region Village => _village;
    public Region Town => _town;
    public Region City => _city;

    /// <summary>游方修士当前所在区（null = 无游方之局）。</summary>
    public Region? WandererHost => _wandererHost;

    /// <summary>游方修士累计跨区步数（封顶上行 + 转世归乡——完整攀登的足迹）。</summary>
    public long WandererJourneySteps { get; private set; }

    /// <summary>演化一息（世界的账序见类注释）。</summary>
    public void EvolveOneTick()
    {
        Tick++;
        _village.EvolveOneTick();
        _town.EvolveOneTick();
        _city.EvolveOneTick();
        MigrateUp(_village, _town);                 // ② 村→镇：筑基圆满束装入镇
        MigrateUp(_town, _city);                    // ② 镇→市：金丹圆满徙入云都
        WandererJourney();                          // ③ 游方轮回：上行攀登、坐化归乡
        Caravan(_town, _village, ref _townCaravanTimer); // ④ 镇商队下乡收村货
        Caravan(_city, _town, ref _cityCaravanTimer);    // ④ 市商队下乡收镇货
        PollTax(_village, _town, ref _villagePollTimer); // ⑤ 村人口税：村→镇坐镇者
        PollTax(_town, _city, ref _townPollTimer);       // ⑤ 镇人口税：镇→市坐镇者
    }

    /// <summary>全图恒等式（从实体状态独立重算，<b>不含跨区项</b>——跨区两笔互抵）：
    /// 立账三盘 == 三区（钱包 + 万物 + 修士）；灵石枚数账同构（Σ凝−Σ炼 == Σ持石）。
    /// 逐区执法是 Region.Audit（含跨区项）；两式皆零，账才两清。</summary>
    public (long Error, long StoneCountError) GlobalAudit()
    {
        // v17 一郡一账：唯一钱包的总量式（区级为流量式，见 Region.Audit）
        //   立账全郡（1045 万） == 唯一钱包余额 + 三区持有之和
        long holdings = 0, minted = 0, crushed = 0, stonesHeld = 0;
        foreach (var region in new[] { _village, _town, _city })
        {
            var audit = region.Audit();
            holdings += audit.HerbHoldings.Strands + audit.BeastHoldings.Strands
                        + (long)audit.MineStones * region.Rules.Stones.SealedQi
                        + audit.MortalHoldings.Strands // 灵气 + 修为 + 持石封灵（含游方）
                        + audit.MarketGranary.Strands
                        + (long)audit.MarketStones * region.Rules.Stones.SealedQi;
            minted += region.MintedStonesTotal;
            crushed += region.CrushedStonesTotal;
            stonesHeld += audit.MineStones + audit.MortalStones + audit.MarketStones;
        }
        return (WorldTotal - Wallet.Balance.Strands - holdings, minted - crushed - stonesHeld);
    }

    // ================== 世界的账序（内部步骤） ==================

    /// <summary>② 封顶上行：本地之巅只是上级半山——盘桓数息束装启程（修为随身）；
    /// 上级人满则老家窝着再候（EmigrateRetry 息后再试）；上级天地更宽则解封续攀
    ///（市即金丹之巅：金丹圆满徙入，至境坐化，不再解封）。</summary>
    private void MigrateUp(Region from, Region to)
    {
        foreach (var mortal in from.Cultivators.ToArray()) // 迭代中销名，快照保序
        {
            if (!mortal.IsCapped) continue;
            if (mortal.LeaveTimer < 0)
                mortal.LeaveTimer = _rules.Hierarchy.EmigrateAfter
                    * _rng.NextRange(1.0 - _rules.Hierarchy.EmigrateJitter,
                                     1.0 + _rules.Hierarchy.EmigrateJitter);
            mortal.LeaveTimer -= 1.0;
            if (mortal.LeaveTimer > 0) continue; // 还在盘桓

            if (to.Cultivators.Count >= to.Rules.Mortals.PopCap)
            {
                mortal.LeaveTimer = _rules.Hierarchy.EmigrateRetry; // 上级人满：老家窝着老修士
                continue;
            }

            var carried = from.ReleaseEmigrant(mortal, to.Name);
            to.ReceiveImmigrant(mortal, from.Name, carried);
            if (!to.Ladder.IsCap(mortal.RealmIndex))
                mortal.UnmarkCapped(); // 上级天地更宽：解封续攀
            mortal.LeaveTimer = -1;
        }
    }

    /// <summary>③ 游方轮回：封顶则上行（村→镇→市，市即巅峰——至境坐化）；
    /// 坐化转世则归乡（转世之魂回村，灵石随身下行——再来一轮完整攀登）。</summary>
    private void WandererJourney()
    {
        var host = _wandererHost;
        if (host?.Wanderer is not { } wanderer) return; // 无游方之局

        // 转世归乡：本息坐化已在所在区完成（修为归还当地钱包、灵根重掷、灵石随身）
        if (host.ConsumeWandererRebirth())
        {
            if (host == _village) return; // 客死故乡：魂已在家，无事可做
            var carried = host.DepartWanderer(_village.Name); // 事件与流水挂在离乡区
            _village.ReceiveWanderer(wanderer, host.Name, carried);
            _wandererHost = _village;
            WandererJourneySteps++;
            wanderer.LeaveTimer = -1;
            return;
        }

        // 封顶上行：市即金丹之巅，无上级可徙（至境坐化，静待归乡）
        if (!wanderer.IsCapped || host == _city) return;
        if (wanderer.LeaveTimer < 0)
            wanderer.LeaveTimer = _rules.Hierarchy.EmigrateAfter
                * _rng.NextRange(1.0 - _rules.Hierarchy.EmigrateJitter,
                                 1.0 + _rules.Hierarchy.EmigrateJitter);
        wanderer.LeaveTimer -= 1.0;
        if (wanderer.LeaveTimer > 0) return; // 还在盘桓

        var to = host == _village ? _town : _city; // 游方无名额之忧：天地任他行
        var moving = host.DepartWanderer(to.Name); // 事件与流水挂在离乡区
        to.ReceiveWanderer(wanderer, host.Name, moving);
        _wandererHost = to;
        WandererJourneySteps++;
        if (!to.Ladder.IsCap(wanderer.RealmIndex))
            wanderer.UnmarkCapped(); // 上级天地更宽（市即巅峰则不解）
        wanderer.LeaveTimer = -1;
    }

    /// <summary>④ 商队下行收货：买方坊市未开张则不来（无市可赶）；节律到点，
    /// 割下级田间熟药（≤300 缕、只动浅采线之上）入买方粮仓、收下级坊市余石
    ///（库存 > 30 才收、至多 2 枚）入买方库存——货物上行，无对价下行。</summary>
    private void Caravan(Region buyer, Region seller, ref double timer)
    {
        if (!buyer.Market.IsOpen) return;
        timer -= 1.0;
        if (timer > 0) return;
        var jitter = _rng.NextRange(1.0 - _rules.Hierarchy.CaravanJitter,
                                    1.0 + _rules.Hierarchy.CaravanJitter);
        timer = _rules.Hierarchy.CaravanEvery * jitter;

        var herbs = seller.SellMatureHerbsToCaravan(_rules.Hierarchy.CaravanPlantQiCap, buyer.Name);
        if (herbs.IsPositive) buyer.ReceiveCaravanHerbs(herbs, seller.Name);
        var stones = seller.GiveMarketStonesToCaravan(
            _rules.Hierarchy.CaravanStonesCap, _rules.Hierarchy.CaravanStoneFloor, buyer.Name);
        if (stones > 0) buyer.ReceiveCaravanStones(stones, seller.Name);
    }

    /// <summary>⑤ 人口税（v15）：每到纳期，下级若受庇护（数人成村或合力压兽）且上级有坐镇者
    /// （封顶最强者），下级在册居民按人头缴纳——取自随身灵气、不动修为；税银两区各记一笔
    ///（本区出项、上级入项），入上级坐镇者腰包。无人坐镇或不受庇护则不开征。</summary>
    private void PollTax(Region payer, Region collector, ref double timer)
    {
        var poll = _rules.Hierarchy.Poll;
        if (!poll.Enabled) return;
        timer -= 1.0;
        if (timer > 0) return;
        timer = poll.EveryTicks;

        var lord = collector.SeatedLord();
        if (lord is null) return; // 权力真空：无人坐镇则无人来收，税断
        var amount = payer.PayPollTax(poll.PerHeadStrands, poll.ProtectedCultivatorCount, collector.Name);
        if (amount.IsZero) return;
        collector.ReceivePollTax(lord, amount, payer.Name);
    }
}
