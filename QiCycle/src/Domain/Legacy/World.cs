using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;

using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Legacy;

/// <summary>
/// 天下（阶梯六聚合根 + v17 一郡一账）——三级区划：青禾村隶属临江镇隶属云都。
/// <b>村⊂镇⊂市皆地盘（嵌套子集），没有区级灵气上限一说</b>：一郡一账（唯一钱包＝全郡总盘，随规模走
/// ——代表局 1+1+1 合计 1045 万，全量局 81+9+1 合计 2645 万，郡大了账仍是一本），
/// 区划不分账、灵气无墙——地盘大小只体现在生态产能（灵田/矿/兽/人口）。
/// 全图恒等式：立账全郡 == 唯一钱包 + 三区持有之和（总量式归 World；区级为流量式）。
/// 跨地盘仍唯人、货、税可携（账户级转移，与钱包无关——人的修为随身、货入商路、税入上级坊市）。
///
/// 一息之账（世界的账序）：
///   ① 三区各自演化（村 → 镇 → 市——区内十五步见 Region，次序不变）；
///   ② 封顶上行（村→镇、镇→市：盘桓数息束装启程，修为随身；上级人满再候；
///       上级天地更宽则解封续攀；市即金丹之巅——至境坐化，不徙）；
///   ③ 游方轮回（玩家代理的完整攀登：村→镇→市，峰后坐化转世——归乡回村，
///       灵石随身下行；每一世都是「村→镇→市」的完整一轮）；
///   ④ 商队下乡收购（镇买村药、市买镇货——v18 有对价：平价整枚、灵石付账，
///       货上行、钱下行；消费者层级卖的是粮仓余粮，口粮留软线之下；
///       买方坊市未开张或无钱则白跑一趟）；
///   ⑤ 实物保护费（v18：村→镇、镇→市：受庇护居民按人头折实物——药、兽、灵石，
///       不缴灵气；生产者自田林缴、消费者自粮仓缴；上级有坐镇者（封顶最强者）
///       才开征——无人坐镇则税断；税粮入上级粮仓、税石入上级库存；跨区两笔互抵）。
///
/// 三区与天下共用一条随机流（同一息内调用次序固定：村→镇→市→迁徙→游方→商队——
/// 确定性不受影响，分区随机流不作单区复现之用）。
/// </summary>
public sealed class World
{
    private readonly WorldRulebook _rules;
    private readonly IRng _rng;
    private readonly Region[] _villages;
    private readonly Region[] _towns;
    private readonly Region _city;
    private readonly int[] _villageParent;          // 村 → 所属镇下标（round-robin 均衡）
    private readonly double[] _townCaravanTimers;   // 每镇一支商队（轮访其下辖村）
    private readonly int[] _townCaravanCursors;     // 各镇商队轮到哪个村
    private readonly double[] _townPollTimers;      // 每镇一个税期（下辖村一并征收）
    private double _cityCaravanTimer; // 市商队节律（下乡收镇货——轮访诸镇）
    private int _cityCaravanCursor;
    private double _townPollTimer;   // 镇保护费纳期（镇→市——诸镇一并征收）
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
        WorldTotal = rules.Villages.Sum(v => v.TotalStrands)
                     + rules.Towns.Sum(t => t.TotalStrands)
                     + rules.City.TotalStrands;
        Wallet = new GenesisWallet(Qi.Of(WorldTotal)); // 一郡一账：开局即全额（全郡总盘）
        _villages = rules.Villages.Select(r => new Region(r, rng, Wallet, WorldTotal)).ToArray();
        _towns = rules.Towns.Select(r => new Region(r, rng, Wallet, WorldTotal)).ToArray();
        _city = new Region(rules.City, rng, Wallet, WorldTotal);
        _villageParent = new int[_villages.Length]; // 村 → 镇：round-robin 均衡（现实口径 81/9 → 每镇恰 9 村）
        for (var i = 0; i < _villages.Length; i++) _villageParent[i] = _towns.Length == 0 ? 0 : i % _towns.Length;
        _townCaravanTimers = new double[_towns.Length];
        _townCaravanCursors = new int[_towns.Length];
        _townPollTimers = new double[_towns.Length];
        for (var j = 0; j < _towns.Length; j++)
        {
            _townCaravanTimers[j] = rules.Hierarchy.CaravanEvery; // 首趟约一个节律后上路
            _townPollTimers[j] = rules.Hierarchy.Poll.EveryTicks; // 首期约一个纳期后开征
        }
        _cityCaravanTimer = rules.Hierarchy.CaravanEvery;
        _townPollTimer = rules.Hierarchy.Poll.EveryTicks;
        _wandererHost = rules.Village.Wanderer.Present ? _villages[0] : null;

        // 村→镇分组缓存（每息不再重建：大世界性能位）
        _townVillages = new Region[_towns.Length][];
        for (var j = 0; j < _towns.Length; j++)
        {
            var list = new List<Region>();
            for (var i = 0; i < _villages.Length; i++)
                if (_villageParent[i] == j) list.Add(_villages[i]);
            _townVillages[j] = list.ToArray();
        }
    }

    private readonly Region[][] _townVillages; // 各镇下辖的村（构造期定格）

    public string Name => _rules.WorldName;
    public long Tick { get; private set; }
    public Region Village => _villages[0];
    public Region Town => _towns[0];
    public Region City => _city;

    /// <summary>全郡诸村（v17 多村=配置——第一个是青禾村）。</summary>
    public IReadOnlyList<Region> Villages => _villages;

    /// <summary>全郡诸镇（第一个是临江镇）。</summary>
    public IReadOnlyList<Region> Towns => _towns;

    /// <summary>全郡所有地盘（村 + 镇 + 市）。</summary>
    public IEnumerable<Region> AllRegions
    {
        get
        {
            foreach (var v in _villages) yield return v;
            foreach (var t in _towns) yield return t;
            yield return _city;
        }
    }

    /// <summary>游方修士当前所在区（null = 无游方之局）。</summary>
    public Region? WandererHost => _wandererHost;

    /// <summary>游方修士累计跨区步数（封顶上行 + 转世归乡——完整攀登的足迹）。</summary>
    public long WandererJourneySteps { get; private set; }

    /// <summary>演化一息（世界的账序见类注释）。</summary>
    public void EvolveOneTick()
    {
        Tick++;
        foreach (var v in _villages) v.EvolveOneTick();
        foreach (var t in _towns) t.EvolveOneTick();
        _city.EvolveOneTick();

        for (var i = 0; i < _villages.Length; i++)          // ② 村→所属镇：筑基圆满束装入镇
            MigrateUp(_villages[i], _towns[_villageParent[i]]);
        foreach (var t in _towns)                            // ② 镇→市：金丹圆满徙入云都
            MigrateUp(t, _city);
        WandererJourney();                                   // ③ 游方轮回（代表村口径）

        for (var j = 0; j < _towns.Length; j++)              // ④ 各镇商队轮访其下辖村（游标随趟走）
        {
            var myVillages = _townVillages[j];
            if (myVillages.Length == 0) continue;
            var cursor = _townCaravanCursors[j] % myVillages.Length;
            if (Caravan(_towns[j], myVillages[cursor], ref _townCaravanTimers[j]))
                _townCaravanCursors[j]++; // 出发一趟才轮到下一村（每息自增会把轮访变随机跨步）
        }
        {   // ④ 市商队轮访诸镇（游标随趟走）
            var town = _towns[_cityCaravanCursor % _towns.Length];
            if (Caravan(_city, town, ref _cityCaravanTimer))
                _cityCaravanCursor++;
        }

        for (var j = 0; j < _towns.Length; j++)              // ⑤ 各镇税期：到期下辖村一并征收（村→镇坊市）
        {
            if (!PollTick(ref _townPollTimers[j])) continue;  // 税期每息走一格——不随村数加倍
            foreach (var v in _townVillages[j])
                Levy(v, _towns[j]);
        }
        if (PollTick(ref _townPollTimer))                     // ⑤ 镇保护费：到期诸镇一并缴市（镇→市坊市）
            foreach (var t in _towns)
                Levy(t, _city);
    }

    /// <summary>税期走一格；到点（≤0）则重置一期并返回 true（当日开征）。
    /// 计时在调用方、每镇每息只走一格——下辖村再多，纳期仍是 EveryTicks 息一期。</summary>
    private bool PollTick(ref double timer)
    {
        if (!_rules.Hierarchy.Poll.Enabled) return false;
        timer -= 1.0;
        if (timer > 0) return false;
        timer = _rules.Hierarchy.Poll.EveryTicks;
        return true;
    }

    /// <summary>全图恒等式（从实体状态独立重算，<b>不含跨区项</b>——跨区两笔互抵）：
    /// 立账三盘 == 三区（钱包 + 万物 + 修士）；灵石枚数账同构（Σ凝−Σ炼 == Σ持石）。
    /// 逐区执法是 Region.Audit（含跨区项）；两式皆零，账才两清。</summary>
    public (long Error, long StoneCountError) GlobalAudit()
    {
        // v17 一郡一账：唯一钱包的总量式（区级为流量式，见 Region.Audit）
        //   立账全郡（WorldTotal，随规模走） == 唯一钱包余额 + 三区持有之和
        // 无分配直walk（大世界性能位：每息全郡核账不造 108 个 AuditResult）
        long holdings = 0, minted = 0, crushed = 0, stonesHeld = 0;
        foreach (var region in AllRegions)
        {
            foreach (var herb in region.Herbs) holdings += herb.Stored.Strands;
            foreach (var beast in region.Beasts) holdings += beast.Stored.Strands;
            long mortalQi = 0, mortalStones = 0;
            foreach (var m in region.Cultivators)
            {
                mortalQi += m.Qi.Strands + m.Invested.Strands;
                mortalStones += m.Stones;
            }
            if (region.Wanderer is { } w)
            {
                mortalQi += w.Qi.Strands + w.Invested.Strands;
                mortalStones += w.Stones;
            }
            var sealedQi = region.Rules.Stones.SealedQi;
            holdings += mortalQi + mortalStones * sealedQi
                        + region.Market.Granary.Strands + (long)region.Market.StoneStock * sealedQi
                        + (long)region.Mine.Count * sealedQi;
            minted += region.MintedStonesTotal;
            crushed += region.CrushedStonesTotal;
            stonesHeld += region.Mine.Count + (int)mortalStones + region.Market.StoneStock;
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
            if (host == Village) return; // 客死故乡：魂已在家，无事可做
            var carried = host.DepartWanderer(Village.Name); // 事件与流水挂在离乡区
            Village.ReceiveWanderer(wanderer, host.Name, carried);
            _wandererHost = Village;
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

        var to = host == Village ? Town : _city; // 游方无名额之忧：天地任他行
        var moving = host.DepartWanderer(to.Name); // 事件与流水挂在离乡区
        to.ReceiveWanderer(wanderer, host.Name, moving);
        _wandererHost = to;
        WandererJourneySteps++;
        if (!to.Ladder.IsCap(wanderer.RealmIndex))
            wanderer.UnmarkCapped(); // 上级天地更宽（市即巅峰则不解）
        wanderer.LeaveTimer = -1;
    }

    /// <summary>④ 商队下乡收购（v18 有对价）：买方坊市未开张则不来（无市可赶）；
    /// 节律到点，按买方库存折预算（平价：一枚封灵 100 缕，穷镇少买），割下级熟货
    ///（村卖田头熟药、镇卖粮仓余粮——口粮留软线之下）入买方粮仓，整枚平价付灵石
    /// 给下级坊市——货上行、钱下行，皆有对价。预算一枚不剩则白跑一趟（这一趟没买到东西）。
    /// 返回是否真的出发了一趟（调用方据此轮转游标——轮访随趟不随息）。</summary>
    private bool Caravan(Region buyer, Region seller, ref double timer)
    {
        if (!buyer.Market.IsOpen) return false;
        timer -= 1.0;
        if (timer > 0) return false;
        var jitter = _rng.NextRange(1.0 - _rules.Hierarchy.CaravanJitter,
                                    1.0 + _rules.Hierarchy.CaravanJitter);
        timer = _rules.Hierarchy.CaravanEvery * jitter;

        // 买方预算：坊市库存整枚折缕（饭可以吃到最后一枚灵石——钱是拿来换粮的）
        var budget = (long)buyer.Market.StoneStock * buyer.Rules.Stones.SealedQi;
        var cap = Math.Min(_rules.Hierarchy.CaravanPlantQiCap, budget);
        var herbs = cap > 0 ? seller.SellMatureHerbsToCaravan(cap, buyer.Name) : Qi.Zero;
        if (!herbs.IsPositive) return true;
        buyer.ReceiveCaravanHerbs(herbs, seller.Name);
        var paid = buyer.PayCaravanForHerbs(herbs, seller.Name); // 平价整枚（抹零归买方）
        seller.ReceiveCaravanPayment(paid, buyer.Name);
        return true;
    }

    /// <summary>⑤ 实物保护费征收（v18，税期归调用方 PollTick）：下级若受庇护（数人成村或合力压兽）
    /// 且上级有坐镇者（封顶最强者——无人坐镇则无人来收，税断），下级缴实物：
    /// 生产者先割熟药、荒年交兽、另缴每期 flat 枚灵石；纯消费者自粮仓缴税粮、自库存缴税石。
    /// 税粮入上级坊市粮仓（镇民的口粮）、税石入上级坊市库存（镇的采购金）。
    /// 两区各记一笔（本区出项、上级入项），数额同一。无人坐镇或不受庇护则不开征。</summary>
    private void Levy(Region payer, Region collector)
    {
        var poll = _rules.Hierarchy.Poll;
        if (!poll.Enabled) return;

        if (collector.SeatedLord() is null) return; // 权力真空：无人坐镇则无人来收，税断
        var (goods, stones) = payer.PayLevyInKind(
            poll.PerHeadStrands, poll.FlatStonesPerPeriod, poll.ProtectedCultivatorCount, collector.Name);
        if (goods.IsZero && stones == 0) return;
        collector.ReceiveLevyInKind(goods, stones, payer.Name);
    }
}
