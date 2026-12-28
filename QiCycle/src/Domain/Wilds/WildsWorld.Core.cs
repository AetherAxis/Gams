using QiCycle.Content;
using QiCycle.Domain.Accounting;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Audit;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Wilds;


/// <summary>
/// 荒野世界（阶梯七，DESIGN.md）——唯一钱包＋荒野＋人，别无他物：
/// 没有预设区划、没有预设灵田/矿/兽，没有每息自动吐纳。
///
/// 账（一条一条立）：野草/游兽自钱包 Draw 慢生慢长（封顶限株）；采草是「野草 → 人」的
/// 整株易主；兽主动袭人（各自冷却、袭当前最弱）：人胜则兽躯蕴灵易主为人（战利品），
/// 兽胜则人随身灵气＋修为转入兽腹（兽愈凶），装不下的溢出 Deposit 归还钱包——
/// 人胜人亡皆不添一缕。人的实力＝灵气＋修为＋凡体血气。
///
/// 田与家族（2026-12-23 拍板「没有村长」——占有制）：
///   田·一 无主之田下种即占；田·二 夺田（实力高者胜、夺产不夺命、连株带苗带佃约、同田冷却）；
///   田·三 人死田荒（决斗败者例外随胜者）；田·四 事实首领（田最多者——兽冲直冲它，
///   无权柄只带风险）；田·五 雇佃（五五分账、佃不掏本钱、佃约随田）。
///   决斗（赌身家）：任何两人同地可斗——实力高者胜、败者身亡，随身尽归胜者（含田与功法）。
///   市（常设设施）：市常开、不随人——收货/卖货/挂单/炼制照旧；坊市是修士（法则 5）。
///   死则袋律：气当场平账，物落地走钟——坐化袋落倒计时拾取/归零消散归钱包；兽杀兽舔袋。
///
/// 恒等式（逐息核验）：立账之盘 == 钱包 + 野草蕴灵 + 游兽蕴灵 + 人持有（灵气＋修为＋蕴藏＋丹）
/// + 市持有（粮仓＋丹架）+ 地面袋封灵（第四格口袋）。
/// </summary>
public sealed partial class WildsWorld
{
    private readonly WildsRules _rules;
    private readonly LandRules _land;
    private readonly IRng _rng;
    private readonly GenesisWallet _wallet;
    private BeastPen? _pen;               // 兽栏（三章·兽栏·世界局接线——一世界一栏，共享天地钱包）
    private string _penLocation = "";     // 栏所在地点（捕获时兽舔之袋落地归此）
    private FishPond? _pond;              // 鱼泽（捕捉型活兽·灵鱼——九拍两轨并轨：牛鱼入栏、游兽不捕）
    private readonly Ledger _ledger = new();
    private readonly List<IDomainEvent> _events = new();
    private readonly List<WildsCarrier> _herbs = new();
    private readonly List<WildsCarrier> _beasts = new();
    private readonly List<Cultivator> _mortals = new();
    private readonly Dictionary<string, ChiefMarket> _markets = new(); // 常设设施——一级地点一级市
    private readonly Dictionary<long, string> _homeOf = new(); // 人 → 所在地点
    private readonly RealmLadder _ladder;          // 修：三境天梯（金丹圆满即人间至境）
    private readonly CultivationRules _cultRules;  // 修：破境门参数（窗口/丹/寿元/衰减）
    private readonly List<FarmPlot> _farms = new();   // 产：开的田（占有制——增益自创世钱包）
    private readonly List<StoneMine> _mines = new();  // 产：开的矿（同上）
    private readonly List<DeathBag> _bags = new();    // 死则袋律：地面袋（第四格口袋）
    private readonly HashSet<string> _emergedKnowledge = new(); // 涌·一：已入世的技艺（一技一悟）
    private readonly List<WildsSiteRules> _sites = new(); // 地点禀赋（空＝旧版单一旷野）
    private readonly Dictionary<string, WildsSiteRules> _siteByName = new();
    private readonly HashSet<string> _guardArraySites = new(); // 已布护山阵的地点（布阵落成——守地兽威 ×75%）
    private readonly HashSet<string> _mistArraySites = new(); // 已布迷雾阵的地点（布阵落成——兽袭 50% 迷失不袭）
    private readonly HashSet<string> _trapArraySites = new(); // 已布困兽阵的地点（布阵落成——游兽受困滞留待人猎之）
    private readonly HashSet<string> _sanCaiArraySites = new(); // 已布三才防御阵的地点（布阵落成——守地兽威 ×50%）
    private long _arrayHold; // 布阵后封入阵中的阵材蕴灵（阵旗/阵盘→阵→田/守地——计入持有侧，恒等式不破）
    private readonly Dictionary<long, long> _liegeOf = new(); // 社·附庸：附庸 Serial → 主 Serial（一人一主，链各连各）
    private long _nextId = 1;
    private readonly Dictionary<string, long> _lastTideTick = new(); // 兽潮冷却（每地·冷却期内不再来潮）

    /// <summary>一枚灵晶封灵（缕）——2026-12-24 起 1 灵晶＝1 灵气，整枚结算更细。</summary>
    public const int StoneSealedQi = 1;

    /// <summary>一枚灵石封灵（缕）——2026-12-28 拍板「挖矿也会挖出灵石」：灵石升格实物币种，
    /// 1 灵石＝100 灵晶＝100 缕（唯一锚仍是灵晶 1 缕封灵；铸/破皆守恒中性，不出第二套账）。</summary>
    public const int LingShiSealedQi = Cultivator.LingShiSealedQi;

    public Qi InitialPool { get; }
    public long Tick { get; private set; }
    public Qi WalletBalance => _wallet.Balance;

    /// <summary>兽栏（三章·兽栏——世界局接线后非空：捕获入栏/栏中吸灵/灵肥/改土沉淀）。</summary>
    public BeastPen? Pen => _pen;

    /// <summary>鱼泽（捕捉型活兽·灵鱼——野钓入泽自繁/季末繁殖/捞大留小宰取）。</summary>
    public FishPond? Pond => _pond;
    public Ledger Ledger => _ledger;
    public IReadOnlyList<WildsCarrier> Herbs => _herbs;
    public IReadOnlyList<WildsCarrier> Beasts => _beasts;
    public IReadOnlyList<Cultivator> Cultivators => _mortals;
    public RealmLadder Ladder => _ladder;
    public CultivationRules Cultivation => _cultRules;
    public IReadOnlyList<FarmPlot> Farms => _farms;
    public IReadOnlyList<StoneMine> Mines => _mines;
    public IReadOnlyList<DeathBag> GroundBags => _bags;
    public IReadOnlyList<WildsSiteRules> Sites => _sites;
    public bool HasRegisteredSites => _sites.Count > 0;
    public long HerbGatheredTotal { get; private set; }
    /// <summary>野采野粟累计含灵气（缕）——整株易主一缕不增，与株数同记。</summary>
    public long HerbGatheredStrandsTotal { get; private set; }
    public long BeastsSlainTotal { get; private set; }
    public long DevouredTotal { get; private set; }
    public long ChiefHuntsTotal { get; private set; }
    public long BeastTideTotal { get; private set; } // 兽潮来兽累计（2026-12-26 拍板——人口阶梯×兽潮阶梯）
    internal const int TideChancePerTickPercent = 1; // 兽潮概率/档/息（1%/档·8 人≈0.8%/息·82 人≈8%/息·封顶 90%）
    public long PassedAwayTotal { get; private set; }
    public long DuelsTotal { get; private set; }

    public WildsWorld(WildsRules rules, Qi initialPool, IRng rng, CultivationRules? cultivation = null,
        LandRules? land = null)
    {
        _rules = rules;
        _land = land ?? LandRules.Standard;
        _rng = rng;
        InitialPool = initialPool;
        _wallet = new GenesisWallet(initialPool);
        _ladder = new RealmLadder(Codex.TownLadder); // 炼气→筑基→金丹全梯（至境无上级）
        _cultRules = cultivation ?? CultivationRules.Standard;
    }

    /// <summary>
    /// 登记一处带禀赋的地点（世界局「几个带禀赋的地点」）——一旦登记，野草生发、游兽来去
    /// 与兽袭都按地点各走各的账；未登记任何地点时仍走旧版单一旷野（向后兼容）。
    /// </summary>
    public WildsSiteRules RegisterSite(WildsSiteRules site)
    {
        if (string.IsNullOrWhiteSpace(site.Name)) throw new ArgumentException("地点须有名", nameof(site));
        if (_siteByName.ContainsKey(site.Name)) throw new InvalidOperationException($"地点已登记：{site.Name}");
        _sites.Add(site);
        _siteByName[site.Name] = site;
        return site;
    }

    /// <summary>某地禀赋（未登记返回 null）。</summary>
    public WildsSiteRules? SiteOf(string? location)
        => location != null && _siteByName.TryGetValue(location, out var site) ? site : null;

    /// <summary>迁居/落脚（世界局模拟在册之人可在地点间移动；移动不携灵气账外之物）。</summary>
    public void MoveMortal(Cultivator mortal, string location)
    {
        if (!_mortals.Contains(mortal)) return;
        _homeOf[mortal.Id.Serial] = location;
    }

    /// <summary>
    /// 凡人降生荒野（0 灵气——人不开局带盘，冷启动全靠野草与野怪波）。
    /// 灵根降生掷定（按谱权重——资质是命，一生不移；测试可显式传根）。
    /// </summary>
    public Cultivator BirthMortal(string name, string? location = null, SpiritRoot? root = null)
    {
        var mortal = new Cultivator(new CultivatorId(_nextId++), name,
            root ?? RollRoot(), 960); // 凡人寿元 80 年（炼气上限——破境才延寿）
        _mortals.Add(mortal);
        if (location != null) _homeOf[mortal.Id.Serial] = location;
        return mortal;
    }

    /// <summary>灵根掷骰（DESIGN 修士章灵根谱权重合计 100——资质是命，不是选择）。</summary>
    private SpiritRoot RollRoot()
    {
        var roots = Codex.StandardRoots;
        var total = 0;
        foreach (var r in roots) total += r.Weight;
        var roll = _rng.NextDouble() * total;
        var acc = 0.0;
        foreach (var r in roots)
        {
            acc += r.Weight;
            if (roll < acc) return r;
        }
        return roots[^1];
    }

    /// <summary>人的所在地（未落脚下则 null——荒野游民）。</summary>
    public string? LocationOf(Cultivator mortal)
        => _homeOf.TryGetValue(mortal.Id.Serial, out var loc) ? loc : null;

    /// <summary>
    /// 劳动产出自钱包：自创世钱包抽灵归劳动者（与灵田/矿脉增益同源——一切显性产出皆自钱包劳动所得，账恒平）。
    /// 世界局用于矿脉副产（矿石）、符材采集等劳动产出；钱包余额不足按实折。
    /// </summary>
    public Qi DrawForWork(Cultivator mortal, long strands, string source = "劳动")
    {
        if (!_mortals.Contains(mortal) || strands <= 0) return Qi.Zero;
        var actual = Math.Min(strands, _wallet.Balance.Strands);
        if (actual <= 0) return Qi.Zero;
        _wallet.Withdraw(Qi.Of(actual));
        mortal.Receive(Qi.Of(actual));
        _ledger.RecordTransfer(Tick, source, mortal.LedgerName, Qi.Of(actual));
        return Qi.Of(actual);
    }

    /// <summary>测试/编排用的灵气注入（来路要正：自钱包 Withdraw——账平才核得过）。</summary>
    public void EndowForTest(Cultivator mortal, long strands) => DrawForWork(mortal, strands, "编排");

    /// <summary>测试/编排用：直接推进行程息数（不跑生态，验锁灵/冷却等时窗用）。</summary>
    internal void AdvanceTicksForTest(long ticks) => Tick += ticks;

    /// <summary>测试/编排用铸灵晶（来路要正：钱包出封灵、人得灵晶——灵晶才有占盘的资格；
    /// 真世界灵晶只从矿里劳动铸出，测试没有矿时由此造局）。</summary>
    public void MintStonesForTest(Cultivator mortal, int count)
    {
        var sealedQi = Qi.Of(count * StoneSealedQi);
        if (count <= 0 || _wallet.Balance.Strands < sealedQi.Strands) return;
        _wallet.Withdraw(sealedQi);
        mortal.ReceiveStones(count);
        _ledger.RecordTransfer(Tick, "编排", mortal.LedgerName, sealedQi);
    }

    /// <summary>测试/编排用铸灵石（来路要正：钱包出封灵 100 缕/枚、人得灵石实物——真世界灵石只从深采出）。</summary>
    public void MintLingShiForTest(Cultivator mortal, int count)
    {
        var sealedQi = Qi.Of(count * LingShiSealedQi);
        if (count <= 0 || _wallet.Balance.Strands < sealedQi.Strands) return;
        _wallet.Withdraw(sealedQi);
        mortal.ReceiveLingShi(count);
        _ledger.RecordTransfer(Tick, "编排", mortal.LedgerName, sealedQi);
    }

    /// <summary>铸灵石（百晶一石）：100 灵晶 → 1 灵石——守恒中性，封灵分毫不动（免手续费·无地点限制）。</summary>
    public bool CastLingShi(Cultivator mortal, int count) => _mortals.Contains(mortal) && mortal.CastLingShi(count);

    /// <summary>破灵石（一石百晶）：1 灵石 → 100 灵晶——守恒中性（破石随时可为付的显式版）。</summary>
    public bool CrackLingShi(Cultivator mortal, int count) => _mortals.Contains(mortal) && mortal.CrackLingShi(count);

    public void EvolveOneTick()
    {
        DrainMarketsCraftWaste(); // 息首：上息炼制废料归天（九拍·手艺学费散佚）
        Tick++;

        // 修·四：岁月不饶人——年龄长一息、药力炼化到账、门后冷却递减；寿尽坐化（袋落走钟）
        for (var i = _mortals.Count - 1; i >= 0; i--)
        {
            var m = _mortals[i];
            m.AgeOneTick();
            var settled = m.TickDigest();
            if (settled.IsPositive) _events.Add(new WildsDigestSettled(Tick, m.Id, settled));
            if (m.GateCooldown > 0) m.GateCooldown--;
            if (m.HasLivedOut()) PassAway(m, deathBy: "坐化");
        }

        // 死则袋律：地面袋走钟（倒计时归零消散——袋内封灵全额归还钱包）
        for (var i = _bags.Count - 1; i >= 0; i--)
        {
            var bag = _bags[i];
            bag.Countdown--;
            if (bag.Countdown > 0) continue;
            _bags.RemoveAt(i);
            var returned = Qi.Of(bag.Stones * StoneSealedQi + bag.PillQi + bag.LingShi * LingShiSealedQi);
            if (returned.IsPositive)
            {
                _wallet.Receive(returned);
                _ledger.RecordDeposit(Tick, "储物袋", returned);
            }
            _events.Add(new DeathBagDissolved(Tick, bag.Owner, returned));
        }

        // 三章·兽栏：栏中灵兽演化一息（吸灵自天地钱包 Draw＋灵肥转移入池——共享钱包口径）
        _pen?.EvolveOneTick();
        // 鱼泽（九拍两轨）：鱼群吸灵＋季满繁殖（新鱼苗零蕴灵——一缕不增）
        _pond?.EvolveOneTick();

        if (_sites.Count == 0)
        {
            // 旧版单一旷野口径（未登记地点——向后兼容既有规则测试）。
            // **破土节律掷骰**（随机性优先·JitterCadence）：每息按 1/基律 概率破土——期望节律不变、分布活；
            // 默认关（单域规则测试锁定时序），世界局开。
            if (_herbs.Count < _rules.MaxWildHerbs &&
                (_rules.JitterCadence ? _rng.NextLong(0, _rules.HerbSproutEveryTicks) == 0 : Tick % _rules.HerbSproutEveryTicks == 0))
            {
                var herb = new WildsCarrier(true, RollWildGrade());
                _herbs.Add(herb);
                _events.Add(new WildsHerbSprouted(Tick, herb.Grade));
            }
            var herbMicro = _rules.WildHerbIntakePerTick * Qi.MicroPerStrand;
            foreach (var herb in _herbs) SlowIntake(herb, herbMicro);
            if (Tick == _rules.FirstBeastAtTick)
            {
                BeastArrives(new WildsCarrier(false, GradeRules.Low), Qi.Of(_rules.FirstBeastQi), openingWave: true);
            }
            else if ((_rules.JitterCadence
                        ? _rng.NextLong(0, _rules.BeastArriveEveryTicks) == 0
                        : Tick % _rules.BeastArriveEveryTicks == 0)
                     && _beasts.Count < _rules.MaxWildBeasts)
            {
                // 兽段对齐：游兽掷段（T1 荒狼为主 80%/12%/6%/2%），段挂兽身——杀兽分解按段出料；
                // 兽躯蕴灵：T1 游荡范围（弱兽·15~40 缕），T2+ 饱兽蕴灵＝掉落合计（同段多兽按掷数轮出——
                // 火狐/黄皮子 800、铁背猪/穿山甲 1100、蛮牛王 1010、蛟龙/黑羚雷牛 1400）
                // ——T2+ 强兽皮厚肉多、材料丰厚，但战力也高（需武装/护阵/聚落互保方能猎）。
                // **来兽节律掷骰**（随机性优先·JitterCadence）：每息 1/基律 概率——
                // 期望节律不变、分布活；默认关（单域规则测试锁定时序），世界局开。
                var beast = new WildsCarrier(false, RollWildGrade(), speciesTier: RollBeastTier());
                var species = BeastCatalog.SpeciesOfTier(beast.SpeciesTier, (int)_rng.NextLong(0, 1_000_000));
                var qi = beast.SpeciesTier >= 2 && species != null && _rules.BeastTierQiScaling
                    ? BeastCatalog.QiOf(species)
                    : _rng.NextLong(_rules.WanderingBeastQiMin, _rules.WanderingBeastQiMax);
                BeastArrives(beast, Qi.Of(qi), openingWave: false);
            }
        }
        else
        {
            // 地点禀赋口径：野草各生各地、游兽各来各去——限株/节律/兽压/开野波皆由地点自带
            foreach (var site in _sites)
            {
                if (Tick % site.HerbSproutEveryTicks == 0
                    && _herbs.Count(h => h.Location == site.Name) < site.MaxWildHerbs)
                {
                    var herb = new WildsCarrier(true, RollWildGrade(), site.Name);
                    _herbs.Add(herb);
                    _events.Add(new WildsHerbSprouted(Tick, herb.Grade));
                }
                var micro = site.WildHerbIntakePerTick * Qi.MicroPerStrand;
                foreach (var herb in _herbs)
                    if (herb.Location == site.Name) SlowIntake(herb, micro);

                if (Tick == _rules.FirstBeastAtTick && site.OpeningBeastQi > 0)
                {
                    BeastArrives(new WildsCarrier(false, GradeRules.Low, site.Name),
                        Qi.Min(Qi.Of(site.OpeningBeastQi), _wallet.Balance), openingWave: true);
                }

                if (Tick % site.BeastArriveEveryTicks == 0
                    && _beasts.Count(b => b.Location == site.Name) < site.MaxWildBeasts)
                {
                    var beast = new WildsCarrier(false, RollWildGrade(), site.Name, speciesTier: RollBeastTier());
                    var species = BeastCatalog.SpeciesOfTier(beast.SpeciesTier, (int)_rng.NextLong(0, 1_000_000));
                    var qi = beast.SpeciesTier >= 2 && species != null && _rules.BeastTierQiScaling
                        ? BeastCatalog.QiOf(species)
                        : _rng.NextLong(site.WanderingBeastQiMin, site.WanderingBeastQiMax);
                    BeastArrives(beast, Qi.Of(qi), openingWave: false);
                }
            }
        }

        // 田·四：兽波冲事实首领——有主之地的兽波额外一头直冲该地田最多者
        //（不占游荡上限；冲的是田账上涌现的出头鸟不是实力，胜负仍只看实力；无持有者之地不冲）。
        {
            var locations = new HashSet<string>();
            foreach (var f in _farms) locations.Add(f.Location);
            foreach (var location in locations)
            {
                var site = SiteOf(location);
                var cadence = site?.BeastArriveEveryTicks ?? _rules.BeastArriveEveryTicks;
                if (Tick % cadence != 0) continue;
                var chief = TopHolderOf(location);
                if (chief == null) continue; // 无持有者之地不冲
                var qi = _rng.NextLong(_rules.ChiefHuntQiMin, _rules.ChiefHuntQiMax);
                var hunt = new WildsCarrier(false, RollWildGrade(), site != null ? location : null);
                BeastArrives(hunt, Qi.Min(Qi.Of(qi), _wallet.Balance), openingWave: false);
                hunt.HuntTarget = chief.Id; // 直冲事实首领：袭人时认人不挑最弱
                ChiefHuntsTotal++;
                _events.Add(new ChiefHuntArrived(Tick, chief.Id, location, hunt.Stored));
            }
        }

        // 兽潮（2026-12-26 拍板「人口达到多少，增加兽潮——修士靠修炼/防御/攻击螺旋上升」·
        // 追拍三连「按总人数给强度·搞概率·不要一下子死」＋「兽潮过后没死的修士有战利品——
        // 每修士一头对应级妖兽·杀死狠狠发育·没杀死自己死·武装自己（攻符/攻装）促产业·螺旋上升」）：
        //   ① **概率触发＋冷却**——潮概率 = 阶段×1%/息（封顶 90%）；每地冷却
        //     BeastTideCooldownTicks（600 息＝50 年——潮是世代之考，不是年年收割）；
        //   ② **人手一头对应级**——潮头数 = min(人口, 1+阶段)（10 人小潮 2 头·82 人大潮 9 头·
        //     每人面对自己那头·不是灭顶洪峰）；护山阵守地潮减半（阵是硬防线）；
        //   ③ **杀潮大发育**——潮兽蕴灵×3、段随人口爬坡（阶段 1=T1/2=T2/3+=T2~T3 混编），
        //     杀死＝兽躯蕴灵＋分解兽材入怀（杀兽即分解线）——潮后一轮大补（正反馈的正向半边）；
        //   ④ 打不过＝被噬（负向半边）——武装（剑/符/炼体丹）决定站哪边。
        {
            var locations = new HashSet<string>();
            foreach (var f in _farms) locations.Add(f.Location);
            foreach (var m in _mortals) { var loc = LocationOf(m); if (loc != null) locations.Add(loc); }
            foreach (var location in locations)
            {
                var site = SiteOf(location);
                if (site is not { BeastTidePerPop: > 0 }) continue;
                var pop = _mortals.Count(x => LocationOf(x) == location);
                if (pop < site.BeastTidePerPop) continue;               // 不足一档不来潮
                if (_lastTideTick.TryGetValue(location, out var last)
                    && Tick - last < site.BeastTideCooldownTicks) continue; // 冷却期内不来
                var tideStage = pop / site.BeastTidePerPop;
                var chance = Math.Min(90, tideStage * TideChancePerTickPercent);
                if (_rng.NextLong(1, 100) > chance) continue;            // 掷骰——本息不来
                var guarded = HasGuardArrayAt(location);                 // 防御回吐：有阵潮减半
                var tideSize = Math.Max(1, Math.Min(pop, 1 + tideStage) * (guarded ? 1 : 2) / 2);
                _lastTideTick[location] = Tick;                          // 记潮（冷却起算）
                // 人手一头对应级（2026-12-26 追拍「每修士一头对应级别的妖兽」）：潮兽蕴灵 ≈
                // 本地修士平均实力（武装加成计入 PowerOf——武装越高潮兽越强·但杀得动）；
                // 杀死＝兽躯蕴灵（×3 潮加成）＋分解兽材入怀——潮后一轮大补（正反馈正向半边）。
                var avgPower = _mortals.Count(x => LocationOf(x) == location) == 0 ? 0
                    : _mortals.Where(x => LocationOf(x) == location).Sum(x => StrengthOf(x)) / Math.Max(1, _mortals.Count(x => LocationOf(x) == location));
                for (var k = 0; k < tideSize; k++)
                {
                    // 炼气三段套娃（2026-12-27 拍板「练气也细分——初期/中期/后期各配对应级妖兽」）：
                    // 本地修士平均段（Cultivator.Tier·0~8）定潮兽段——平均 T0~T1 出 T1 兽（荒狼档·
                    // 对口口粮段），平均 T2~T3 出 T2 兽（凝元丹段），平均 T4+ 混 T3（固元丹段）；
                    // 段即 SpeciesOfTier 的物种表——环境随文明修行进度升格（套娃换环境·规律复用）。
                    var avgTier = _mortals.Count(x => LocationOf(x) == location) == 0 ? 0
                        : _mortals.Where(x => LocationOf(x) == location).Sum(x => x.Tier) / Math.Max(1, _mortals.Count(x => LocationOf(x) == location));
                    var grade = avgTier switch
                    {
                        >= 4 => k % 3 == 0 ? 2 : 1,   // 平均筑基段——T3 兽为主
                        >= 2 => k % 2 == 0 ? 2 : 1,   // 平均炼气中后段——T2/T1 混
                        _ => k % 4 == 3 ? 1 : 0,      // 平均炼气初段/凡人——T1 为主·偶 T0
                    };
                    var beast = new WildsCarrier(false, grade, location);
                    var matched = Math.Max(_rules.WanderingBeastQiMin, avgPower * (80 + (int)(_rng.NextLong(0, 41))) / 100);
                    var qi = Math.Min(matched, _wallet.Balance.Strands);
                    BeastArrives(beast, Qi.Of(qi), openingWave: false);
                    BeastTideTotal++;
                    _events.Add(new BeastTideArrived(Tick, location, pop, tideStage, beast.Stored));
                }
            }
        }

        // 荒·二：兽主动袭人（各自冷却；冲头鸟的兽认人，普通兽袭当前最弱——兽不等人进山，兽上门）
        for (var i = _beasts.Count - 1; i >= 0; i--)
        {
            var beast = _beasts[i];
            if (beast.AttackCooldown > 0)
            {
                beast.AttackCooldown--;
                continue;
            }
            // 困兽阵实效（2026-12-28 拍板·阵④）：布阵据点的游兽袭人时受困——不袭人亦不遁走，
            // 滞留阵中作困兽之斗、待人猎之（猎杀/驯服照常）；阵力有尽：困久自破——
            // 困满 TrapArrayHoldTicks 破困遁走，兽躯蕴灵归天（同迷雾迷失口径，一缕归天一笔记账）。
            if (HasTrapArrayAt(beast.Location))
            {
                if (beast.TrappedSinceTick < 0) beast.TrappedSinceTick = Tick;
                if (Tick - beast.TrappedSinceTick >= _rules.TrapArrayHoldTicks)
                {
                    var freed = beast.TakeAll();
                    if (freed.IsPositive)
                    {
                        _wallet.Receive(freed);
                        _ledger.RecordDeposit(Tick, $"妖兽{beast.Grade}阶（困兽阵破困遁走）", freed);
                    }
                    _beasts.Remove(beast);
                    beast.AttackCooldown = _rules.BeastAttackCooldownTicks;
                    beast.TrappedSinceTick = -1;
                    continue;
                }
                continue; // 受困不袭——滞留阵中待人猎之
            }
            if (_mortals.Count == 0) break;
            var scoped = beast.Location != null;
            if (beast.HuntTarget is { } tid)
            {
                var prey = _mortals.FirstOrDefault(m => m.Id == tid);
                if (prey == null || (scoped && LocationOf(prey) != beast.Location))
                {
                    beast.HuntTarget = null;
                    AttackWeakest(beast, scoped);
                }
                else AttackTarget(beast, prey);
            }
            else AttackWeakest(beast, scoped);
        }

        // 产：田与矿随世界心跳走息（只走时间——播种/收成/投工/采掘仍是人的行为）
        foreach (var farm in _farms) farm.EvolveOneTick();
        foreach (var mine in _mines) mine.EvolveOneTick();
    }

    public FieldAudit Audit()
    {
        DrainMarketsCraftWaste(); // 审计前：结算挂账废料归天（任何时点核账都平——九拍手艺学费）
        return AuditRaw();
    }

    /// <summary>无副作用的审计快照（不结算废料）——用于调试时在 tick 内部做前后对比。</summary>
    public FieldAudit AuditRaw()
    {
        long herbHold = 0;
        foreach (var h in _herbs) herbHold += h.Stored.Strands;
        long beastHold = 0;
        foreach (var b in _beasts)
        {
            beastHold += b.Stored.Strands;
            if (b.CarriedBag is { } licked) beastHold += licked.Stones * StoneSealedQi + licked.PillQi
                + licked.LingShi * LingShiSealedQi; // 兽舔袋——袋是躺着的载体（挂兽身）
        }
        long mortalHold = 0;
        foreach (var m in _mortals)
        {
            mortalHold += m.Qi.Strands + m.Invested.Strands + m.Digesting.Strands; // 蕴藏药力占盘
            mortalHold += m.BannerQi.Strands + m.SoulBannerQi.Strands; // 万魂幡中残魂残灵＋幡身灵气——载体占盘（不增一缕）
            mortalHold += m.BrushQi.Strands;  // 符笔之灵气——工具实物占盘（一支终身可用；人亡归天）
            foreach (var pill in m.Pills) mortalHold += pill.Qi.Strands; // 随身丹——载体占盘
            mortalHold += m.Stones * StoneSealedQi; // 随身灵晶——每枚封灵 1 缕（灵晶是载体，占盘）
            mortalHold += m.LingShi * LingShiSealedQi; // 随身灵石——每枚封灵 100 缕（大面额实物币，占盘）
        }
        // 常设坊市：收的货（坊市本质是修士——粮仓＋丹架＋钱库存灵晶计入市持有）
        long granaryHold = 0;
        foreach (var mkt in _markets.Values)
        {
            granaryHold += mkt.Granary.Strands;
            foreach (var pill in mkt.PillShelf) granaryHold += pill.Qi.Strands; // 丹架——成品亦载体
            granaryHold += mkt.TalismanWasteStrands; // 绘符失败封存废符残气——耗损载体占盘（不回天地钱包）
            granaryHold += mkt.StoneStock * StoneSealedQi; // 市的钱库存灵晶——每枚封灵 1（灵晶是载体，占盘）
        }
        // 死则袋律：地面袋是第四格口袋（袋内封灵计入载体持有——袋是躺着的载体）
        long bagHold = 0;
        foreach (var bag in _bags) bagHold += bag.Stones * StoneSealedQi + bag.PillQi + bag.LingShi * LingShiSealedQi;
        // 产：田株蕴灵＋洞内工灵晶封灵（生长期不吸灵——但占盘，与野草同族）
        long farmSeed = 0;
        foreach (var f in _farms) farmSeed += f.SeedHoldings;
        long mineShaft = 0;
        foreach (var g in _mines) mineShaft += g.ShaftHoldings;
        // 兽栏（三章·兽栏·世界局接线）：栏中灵兽蕴灵＋灵肥池＋饲料＋改土沉淀——皆载体持有
        //（栏吸灵自天地钱包 Draw——四项并入持有侧，恒等式不动）；鱼泽鱼群蕴灵同入持有侧
        long penHold = 0;
        if (_pen != null)
            penHold += _pen.BeastHoldings.Strands + _pen.FertilizerPool.Strands
                     + _pen.OwnerFeed.Strands + _pen.AppliedToSoil.Strands;
        if (_pond != null)
            penHold += _pond.FishStored.Strands;
        var error = InitialPool.Strands
                    - _wallet.Balance.Strands
                    - herbHold - beastHold - mortalHold - granaryHold - bagHold
                    - farmSeed - mineShaft - penHold - _arrayHold;
        return new FieldAudit(Tick, error);
    }

    public IReadOnlyList<IDomainEvent> DequeueEvents()
    {
        var snapshot = _events.ToArray();
        _events.Clear();
        return snapshot;
    }
}

