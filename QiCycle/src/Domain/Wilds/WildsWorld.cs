using QiCycle.Content;
using QiCycle.Domain.Accounting;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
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
public sealed class WildsWorld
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
    private long _arrayHold; // 布阵后封入阵中的阵材蕴灵（阵旗/阵盘→阵→田/守地——计入持有侧，恒等式不破）
    private readonly Dictionary<long, long> _liegeOf = new(); // 社·附庸：附庸 Serial → 主 Serial（一人一主，链各连各）
    private long _nextId = 1;

    /// <summary>一枚灵石封灵（缕）——2026-12-24 起 1 石＝1 灵气，整枚结算更细。</summary>
    public const int StoneSealedQi = 1;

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
    /// <summary>野采青芜累计含灵气（缕）——整株易主一缕不增，与株数同记。</summary>
    public long HerbGatheredStrandsTotal { get; private set; }
    public long BeastsSlainTotal { get; private set; }
    public long DevouredTotal { get; private set; }
    public long ChiefHuntsTotal { get; private set; }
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

    /// <summary>某地野草（地点禀赋；报告与采集用）。</summary>
    public IReadOnlyList<WildsCarrier> HerbsAt(string location)
        => _herbs.Where(h => h.Location == location).ToList();

    /// <summary>某地游兽。</summary>
    public IReadOnlyList<WildsCarrier> BeastsAt(string location)
        => _beasts.Where(b => b.Location == location).ToList();

    /// <summary>某地是否已布护山阵（守地：兽威 ×75%；任何地方可布，不限矿地）。</summary>
    public bool HasGuardArrayAt(string? location)
        => location != null && _guardArraySites.Contains(location);

    /// <summary>已布护山阵的地点。</summary>
    public IReadOnlyCollection<string> GuardArraySites => _guardArraySites;

    /// <summary>在某地布下护山阵（组装成品落成；阵眼灵石耗散另由 <see cref="BurnArrayEyeStones"/> 结算）。</summary>
    public bool PlaceGuardArray(string location)
    {
        if (string.IsNullOrWhiteSpace(location)) return false;
        return _guardArraySites.Add(location);
    }

    /// <summary>嵌阵眼灵石：灵石离手、封灵归还天地钱包（运阵做功归天——逐息耗散，一缕不灭）。</summary>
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
    ///   • 另嵌阵眼灵石做功归天（聚灵阵 2 枚、护山阵 3 枚；石不足不成）。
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
            if (string.IsNullOrWhiteSpace(site) || HasGuardArrayAt(site)) return false;
            if (LocationOf(buyer) != site) return false; // 只能布所在据点
        }
        var array = buyer.Pills.FirstOrDefault(p => p.Name == arrayName);
        if (array == null) return false; // 无阵在身不成
        var eyes = ArrayRules.EyeStonesOf(arrayName);
        if (buyer.Stones < eyes) return false; // 嵌阵眼灵石不足——不成
        var placed = arrayName == ArrayRules.SpiritGatherArrayName
            ? plot!.PlaceSpiritGatherArray()
            : PlaceGuardArray(site!);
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
    /// 碎石取灵（底牌）：捏碎随身灵石，封灵直入随身灵气——石销缕存，恒等式不动。
    /// 只在荒年断炊（市无粮无丹）时作最后活路；平时丹的转化率才是正路（碎石是底牌，不是捷径）。
    /// </summary>
    public Qi CrushStones(Cultivator mortal, int count = 1)
    {
        if (count <= 0 || !_mortals.Contains(mortal)) return Qi.Zero;
        var actual = Math.Min(count, mortal.Stones);
        if (actual <= 0) return Qi.Zero;
        var released = Qi.Of(actual * StoneSealedQi);
        mortal.CrushStones(actual, Qi.Of(StoneSealedQi)); // Cultivator 口径：每枚封灵 1 缕（按枚乘）
        _ledger.RecordCrush(Tick, mortal.LedgerName, released);
        _events.Add(new StonesCrushed(Tick, mortal.LedgerName, actual, released));
        return released;
    }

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

    /// <summary>
    /// 绘符【引灵封存】（2026-12-24 拍板「灵符是储能装置、消耗品，不是被吸收的」；2026-12-25 拍板
    /// 「改成从自己引灵才能画符，这样失败了材料+自己灵气就都没有了，当有足够吸收灵气的东西」）：
    ///   • 前置：持笔（<see cref="Cultivator.HasBrush"/>——一支终身可用，不磨废）、未在锁灵期、
    ///     自身随身灵气足额（<see cref="Cultivator.Qi"/> ≥ 引灵之数——自己引灵，不抽天地钱包）；
    ///   • 符身自市粮仓取一单位（载体灵气并入符）；差额**引灵**自绘符人自身随身灵气引出；
    ///   • 代价：绘符人锁灵 <see cref="TalismanRules.LockTicks"/> 息（不闯门/不再绘/战力伤员口径）；
    ///   • 失败账（2026-12-25 拍板「符的失败帐，直接扣材料上，一个符师只需要一个笔啊」＋同拍「从自己引灵」＋
    ///     「失败不是归天啊……加一个丹药吧，补气丹，这样画符配一个补气丹，就正好了」）：
    ///     未掌握必败——**材料＋自己灵气都没了**：符身料按方扣仓、已引出的自身灵气作废，
    ///     连同废符封存于市废符残气格（耗损——**不回天地钱包**，不是归天），照常锁灵、记一败；**不磨笔**；
    ///   • 成品上成品架，对价（符价−符身料平价；火球符净方即 1445 石）自市钱袋付绘符人——
    ///     自身引灵按平价偿还，一丹补气丹 850 正好补一画之耗。
    /// </summary>
    public Pill? CraftTalisman(ChiefMarket market, Cultivator drawer, string product)
    {
        if (!_mortals.Contains(drawer)) return null;
        var recipe = CraftCatalog.Of(product);
        if (recipe == null || !CraftCatalog.IsTalisman(product)) return null;
        if (drawer.QiLockedUntil > Tick) return null;                  // 锁灵期不画（一天一画的节奏闸）
        if (!drawer.HasBrush) return null;                             // 无笔不画（门槛在笔与符身；一支笔终身用）
        if (recipe.Ingredients.Count > 0 && !market.HasCraftIngredientsFor(product))
            return null;                                                // 有符身方需符身在仓——缺符身不成符（净方符如火球符无料）
        var drawn = CraftCatalog.DrawnStrandsOf(recipe);
        if (drawn <= 0 || drawer.Qi.Strands < drawn)
            return null;                                                // 自己引灵——自身随身灵气不足则画不成（先吸收足够灵气）
        // 手艺门（2026-12-25 十拍「绘符也是靠前期失败的积累」＋同日拍板：失败直接扣材料＋自己灵气）：
        // 未掌握必败——符身料按方扣仓、自身引出的灵气作废（同封存废符残气格耗损，不回天地钱包），
        // 照常锁灵、记一败；一支符笔终身可用，绝不因失败或成符磨损。
        var mastery = ContentPack.MasteryOf(product);
        if (!drawer.IsCraftMastered(product, mastery))
        {
            market.WasteTalismanMaterials(product);                    // 符身料按方扣仓（无符身则零）封存废符
            drawer.Spend(Qi.Of(drawn));                                // 自己引灵照出——失败连灵气一并没了
            _ledger.RecordTransfer(Tick, drawer.LedgerName, $"坊市·{market.Location}", Qi.Of(drawn));
            market.RecordTalismanWaste(Qi.Of(drawn));                  // 作废灵气封存废符残气格——耗损不回天地钱包
            drawer.QiLockedUntil = Tick + TalismanRules.LockTicks;     // 锁灵照旧（画了一天）
            drawer.RegisterCraftFail(product);                         // 记一败（料已扣，不磨笔）
            return null;                                                // 废符——手艺未成
        }
        drawer.Spend(Qi.Of(drawn));                                    // 自身体内引灵入符（不抽天地钱包）
        _ledger.RecordTransfer(Tick, drawer.LedgerName, $"坊市·{market.Location}", Qi.Of(drawn));
        var good = market.DrawTalisman(drawer, product, Qi.Of(drawn));
        if (good == null)
        {   // 防御回滚：料在检查后被并发耗用（单线程不会发生，账上不留破口）
            drawer.Receive(Qi.Of(drawn));
            _ledger.RecordTransfer(Tick, $"坊市·{market.Location}", drawer.LedgerName, Qi.Of(drawn));
            return null;
        }
        drawer.QiLockedUntil = Tick + TalismanRules.LockTicks;         // 锁灵：类受伤，可用性暂锁
        var carrierQi = Qi.Of(GoodCatalog.QiFor(product, 1) - drawn);
        _events.Add(new TalismanDrawn(Tick, drawer.Id, product, carrierQi, Qi.Of(drawn)));
        return good;
    }

    /// <summary>符笔入手（架上市买——笔之灵气自丹格并入笔格：同人身故账不动，恒等式不动；一支终身可用）。</summary>
    public bool EquipBrush(Cultivator mortal, Pill brush)
    {
        if (!_mortals.Contains(mortal) || !mortal.TakePill(brush)) return false;
        mortal.EquipBrush(brush.Qi);
        return true;
    }

    /// <summary>万魂幡入手（架上市买——幡之灵气自丹格并入幡格：同人占盘不动，恒等式不动）。</summary>
    public bool EquipSoulBanner(Cultivator mortal, Pill banner)
    {
        if (!_mortals.Contains(mortal) || banner.Name != SoulRules.BannerName) return false;
        if (!mortal.TakePill(banner)) return false;
        mortal.EquipSoulBanner(banner.Qi);
        return true;
    }

    /// <summary>
    /// 开局旧藏万魂幡：自天地活气盘划出 strands 缕凝成一杆旧幡归持有人（世界局初置条件——
    /// 劫修一脉承用；一缕不增，账内易主，恒等式分毫不动）。</summary>
    public bool SeedSoulBanner(Cultivator mortal, long strands, string source)
    {
        if (!_mortals.Contains(mortal) || mortal.HasSoulBanner || strands <= 0) return false;
        if (_wallet.Balance.Strands < strands) return false;
        var qi = Qi.Of(strands);
        _wallet.Withdraw(qi);
        mortal.EquipSoulBanner(qi);
        _ledger.RecordTransfer(Tick, source, mortal.LedgerName, qi);
        return true;
    }

    /// <summary>万魂幡 · 摄魂（2026-12-25 十一拍「先买万魂幡，一开始是入不了幡，然后积累过后才入」）：
    /// 鬼修两步手艺——造幡是一步（器坊 mastery 5）、**用幡又是一步**：持幡者摄魂先过手艺门
    /// （SoulRules.UseMasteryFails 败——未掌握**入不了幡**：魂不入、灵气照旧归胜者/兽腹，记一败）；
    /// 满数后摄魂得入、自动入鬼修一途（EnableGhostPath——炼魂资格随之开通）。</summary>
    private Qi CaptureSoulIfBanner(Cultivator killer, string victim, Qi victimQi)
    {
        if (!killer.HasSoulBanner || victimQi.Strands <= 0) return Qi.Zero;
        // 用幡手艺门（第二步）：入不了幡——魂不截、账照旧流转（学费是「白杀一场没收到魂」）
        if (!killer.IsCraftMastered(SoulRules.BannerName, SoulRules.UseMasteryFails))
        {
            killer.RegisterCraftFail(SoulRules.BannerName);
            return Qi.Zero; // 入不了幡（积累过后才入）
        }
        var carrier = Qi.Of(Math.Min(victimQi.Strands, SoulRules.CarrierQiPerSoul));
        killer.CaptureSoul(carrier);
        killer.EnableGhostPath(); // 满数即入鬼修一途（炼魂资格开通——「积累过后才入」）
        _events.Add(new SoulCaptured(Tick, killer.Id, victim, carrier));
        return carrier;
    }

    /// <summary>
    /// 万魂幡 · 炼魂：化去幡中最早一魂，残灵全额转入幡主随身灵气。
    /// 非鬼修/无幡/幡中无魂皆不成（返回零，账分毫不动）。
    /// </summary>
    public Qi RefineSoul(Cultivator ghost)
    {
        if (!_mortals.Contains(ghost) || !ghost.IsGhostCultivator || !ghost.HasSoulBanner) return Qi.Zero;
        if (ghost.Souls <= 0) return Qi.Zero;
        var released = ghost.RefineOneSoul();
        _events.Add(new SoulRefined(Tick, ghost.Id, released));
        return released;
    }

    /// <summary>
    /// 用符挡劫（自动触发——消耗品做功）：持符者遇险（兽袭/拦路劫）时**符化灵气归天**、险自解；
    /// 人一缕不得——**不是被吸收的**。返回被烧掉的符（null＝身上无符）。决斗不挡（赌身家的公平斗）。
    /// </summary>
    private Pill? BurnWardTalisman(Cultivator user, string warded)
    {
        var talisman = user.Pills.FirstOrDefault(p => CraftCatalog.IsTalisman(p.Name));
        if (talisman == null) return null;
        user.TakePill(talisman);
        _wallet.Receive(talisman.Qi);
        _ledger.RecordDeposit(Tick, $"{user.LedgerName}（用{talisman.Name}·{warded}）", talisman.Qi);
        _events.Add(new TalismanUsed(Tick, user.Id, talisman.Name, talisman.Qi, warded));
        return talisman;
    }

    /// <summary>测试/编排用铸石（来路要正：钱包出封灵、人得石——石才有占盘的资格；
    /// 真世界石头只从矿里劳动铸出，测试没有矿时由此造局）。</summary>
    public void MintStonesForTest(Cultivator mortal, int count)
    {
        var sealedQi = Qi.Of(count * StoneSealedQi);
        if (count <= 0 || _wallet.Balance.Strands < sealedQi.Strands) return;
        _wallet.Withdraw(sealedQi);
        mortal.ReceiveStones(count);
        _ledger.RecordTransfer(Tick, "编排", mortal.LedgerName, sealedQi);
    }

    /// <summary>
    /// 常设坊市（市常开——不随人）：有此地则开市（测试/编排挂点；一级地点一级市）。
    /// **空钱袋开张**——灵石无初值：不预铸底金、不给人初始石；市无石可付时由卖家寄售代卖
    /// （<see cref="ChiefMarket.SellGoodsOrConsign"/>），待买主用劳动所得的石买走再结给卖家。
    /// </summary>
    public ChiefMarket OpenMarket(string location)
    {
        if (!_markets.TryGetValue(location, out var m)) _markets[location] = m = new ChiefMarket(location);
        return m;
    }

    /// <summary>测试/编排用给市备石（来路要正：钱包出封灵、市得石——用于单测工费等
    /// 需要有现石库存的场景；真世界市石只从买卖货款里来，不预铸）。</summary>
    public void EndowMarketForTest(ChiefMarket market, int count)
    {
        var sealedQi = Qi.Of(count * StoneSealedQi);
        if (count <= 0 || _wallet.Balance.Strands < sealedQi.Strands) return;
        _wallet.Withdraw(sealedQi);
        market.ReceiveStonesForTest(count);
        _ledger.RecordTransfer(Tick, "编排", $"坊市·{market.Location}", sealedQi);
    }

    /// <summary>某地坊市（市常开——开过就在；未开则 null）。</summary>
    public ChiefMarket? MarketOf(string location)
        => _markets.TryGetValue(location, out var m) ? m : null;

    /// <summary>村中开一块灵田（产业·灵田）：挂**天地之盘**——年成翻倍的增益自创世钱包划出。</summary>
    public FarmPlot OpenFarm(string name, string location, string crop = "杂粮")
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

    /// <summary>涌·一：痛点生技艺——谁疼谁悟。悟出记**一人**名册（并记**自悟名册**——教权所在，
    /// 只有自悟者可传授）；一技一悟；知识不入灵气账。</summary>
    /// <summary>测试后门：直接标记某修士自悟某诀（十拍后造局用——真实涌现走各机制触发点）。</summary>
    public void EmergeKnowledgeForTest(string manualName, Cultivator learner)
        => EmergeKnowledge(manualName, "测试造局", learner);

    private void EmergeKnowledge(string manualName, string pain, Cultivator? learner)
    {
        if (learner == null || _emergedKnowledge.Contains(manualName)) return;
        _emergedKnowledge.Add(manualName);
        learner.LearnManual(manualName);
        learner.AuthorManual(manualName);
        _events.Add(new KnowledgeEmerged(Tick, learner.Id, manualName, pain));
    }

    /// <summary>护山阵的悟者：持石最多的幸存者（石最悬的人——矿上死人他最疼）。</summary>
    private Cultivator? RichestAlive()
        => _mortals.Count == 0 ? null : _mortals.OrderByDescending(m => m.Stones).First();

    /// <summary>炼器诀的悟者：实力最强的幸存者（兽杀了同类——扛事的人找武器）。</summary>
    private Cultivator? StrongestAlive()
        => _mortals.Count == 0 ? null : _mortals.OrderByDescending(m => m.Qi.Strands + m.Invested.Strands).First();

    /// <summary>
    /// 村中开一座矿洞（产业·矿洞）：挂天地之盘——采掘增益自创世钱包；无石不下井。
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

    /// <summary>
    /// 开兽栏（三章·兽栏·世界局接线）：栏挂聚居地，共享天地钱包——
    /// 栏中吸灵/饲料自天地钱包划出，恒等式并入世界总账（世界 Audit 计入栏四项持有）。
    /// 一世界一栏（照一地一业）；重复开栏返回既有栏。
    /// 规则缺省温养档（荒年底线之上才吸灵——与田争灵时兽先饿）；九拍两轨并轨后世界局
    /// 传 <see cref="BeastPenRules.OxPastoral"/>（灵牛棚：栏容一头、吐纳过手转灵粪）。
    /// </summary>
    public BeastPen OpenBeastPen(string name, string location, BeastPenRules? rules = null)
    {
        if (_pen != null) return _pen;
        _penLocation = location;
        _pen = new BeastPen(rules ?? BeastPenRules.Pastoral, _wallet);
        return _pen;
    }

    /// <summary>
    /// 开鱼泽（捕捉型活兽·灵鱼——九拍两轨并轨）：泽挂聚居地水泽，共享天地钱包——
    /// 鱼群吸灵自钱包 Draw、宰取转人（皆易主），恒等式并入世界总账（Audit 计入鱼群蕴灵）。
    /// 一世界一泽（照一地一业）；重复开泽返回既有泽。
    /// </summary>
    public FishPond OpenFishPond(string name, string location)
    {
        if (_pond != null) return _pond;
        _pond = new FishPond(FishPondRules.Default, _wallet);
        return _pond;
    }

    /// <summary>
    /// 上山寻牛（捕捉型活兽·灵牛——九拍两轨并轨）：灵牛**捕而不杀**、整头入灵牛棚——
    /// 零蕴灵入栏（价值在管道不在身：栏中吐纳 2 缕/息过手转灵粪改土，不蓄于身）；
    /// 坐骑之用（赶路代步）游戏侧机制待接线。栏容一头——满则不再上山（负向抑制）。
    /// 账：零蕴灵随兽入栏（无转移），恒等式分毫不动。
    /// </summary>
    public bool SeekOxIntoPen(Cultivator seeker)
    {
        if (_pen == null || !_mortals.Contains(seeker)) return false;
        if (_pen.Beasts.Count >= _pen.Capacity) return false;   // 栏容一头（满则不再上山）
        _pen.AdmitCaptured(GradeRules.Low, Qi.Zero);
        _events.Add(new BeastCapturedToPen(Tick, seeker.Id, GradeRules.Low, Qi.Zero, false));
        return true;
    }

    /// <summary>某地田最多者（田·四事实首领——无权柄只带兽冲风险；无持有者之地返回 null）。</summary>
    public Cultivator? TopHolderOf(string location)
    {
        Cultivator? top = null;
        var topCount = 0;
        var counts = new Dictionary<CultivatorId, int>();
        foreach (var f in _farms)
        {
            if (f.Location != location || f.Holder is not { } h) continue;
            counts[h] = counts.TryGetValue(h, out var c) ? c + 1 : 1;
        }
        foreach (var (id, count) in counts)
        {
            if (count <= topCount) continue;
            topCount = count;
            top = _mortals.FirstOrDefault(m => m.Id == id);
        }
        return top;
    }

    /// <summary>结算各市手艺学费（九拍）：炼制废料散佚归还天地钱包——息首与审计前各结算一次（幂等）。</summary>
    public void DrainMarketsCraftWaste()
    {
        foreach (var market in _markets.Values)
        {
            var waste = market.DrainCraftWaste();
            if (waste.IsPositive)
            {
                _wallet.Receive(waste);
                _ledger.RecordDeposit(Tick, $"坊市·{market.Location}", waste);
            }
        }
    }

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
            var returned = Qi.Of(bag.Stones * StoneSealedQi + bag.PillQi);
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
            // 旧版单一旷野口径（未登记地点——向后兼容既有规则测试）
            if (Tick % _rules.HerbSproutEveryTicks == 0 && _herbs.Count < _rules.MaxWildHerbs)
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
            else if (Tick % _rules.BeastArriveEveryTicks == 0 && _beasts.Count < _rules.MaxWildBeasts)
            {
                var beast = new WildsCarrier(false, RollWildGrade());
                var qi = _rng.NextLong(_rules.WanderingBeastQiMin, _rules.WanderingBeastQiMax);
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
                    var beast = new WildsCarrier(false, RollWildGrade(), site.Name);
                    var qi = _rng.NextLong(site.WanderingBeastQiMin, site.WanderingBeastQiMax);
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

        // 荒·二：兽主动袭人（各自冷却；冲头鸟的兽认人，普通兽袭当前最弱——兽不等人进山，兽上门）
        for (var i = _beasts.Count - 1; i >= 0; i--)
        {
            var beast = _beasts[i];
            if (beast.AttackCooldown > 0)
            {
                beast.AttackCooldown--;
                continue;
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

    /// <summary>采一株野草（整株易主——一颗一颗，采完就没有；不添一缕）。</summary>
    public Qi GatherHerb(WildsCarrier herb, Cultivator gatherer)
    {
        if (!_herbs.Contains(herb)) return Qi.Zero;
        // 地点禀赋：野草长在哪个地点，就要走到哪个地点采（旧版不分区野草 Location=null 不受限）
        if (herb.Location != null && LocationOf(gatherer) != herb.Location) return Qi.Zero;
        _herbs.Remove(herb);
        var qi = herb.TakeAll();
        HerbGatheredTotal++;
        HerbGatheredStrandsTotal += qi.Strands;
        if (qi.IsPositive)
        {
            gatherer.Receive(qi);
            _ledger.RecordTransfer(Tick, "野草", gatherer.LedgerName, qi);
        }
        _events.Add(new WildsHerbGathered(Tick, gatherer.Id, herb.Grade, qi));
        return qi;
    }

    /// <summary>
    /// 青芜卖钱（青芜入货品目录）：野采一株青芜整株易主，按含灵折石——
    /// 满 <see cref="GoodCatalog.QingWu"/> 一份（100 缕＝100 石）才成一份「青芜」卖入坊市：
    /// 没长成一份的草不采不卖、计 0 份（青芜货品只从真长成的野草里来，人体余气不折青芜）；
    /// 市有现石现结；市无现石寄售入仓、记应收待买家/丹师耗用后结付（不铸初值、不添一缕）；
    /// 整株采下满份之外的余缕留在采草人身上（下次攒够再卖或自用）。
    /// 返回实采灵气、入市单位数（现结＋寄售入仓）与市现付灵石。
    /// </summary>
    public (Qi Gathered, long Units, int PaidStones) GatherHerbAndSell(ChiefMarket market, WildsCarrier herb,
        Cultivator gatherer)
    {
        var unitQi = GoodCatalog.QingWu.QiPerUnit;
        if (!_herbs.Contains(herb) || herb.Stored.Strands < unitQi) return (Qi.Zero, 0, 0); // 没长成一份＝0：不采不卖
        var gathered = GatherHerb(herb, gatherer);
        var units = gathered.Strands / unitQi;
        if (units <= 0) return (gathered, 0, 0);
        var (sold, paid) = market.SellGoodsOrConsignInUnits(gatherer, units, GoodCatalog.QingWu.Crop);
        return (gathered, sold, paid);
    }

    /// <summary>
    /// 直接服用生药（修士章）：**慢而半损**——余缕当场散佚归还天地钱包，转化份额**蕴藏**体内
    /// （原料难化，两年炼化期满才转为可用灵气）。转化率数值待拍可调。
    /// </summary>
    public (Qi Ingested, Qi Wasted) EatRawHerb(Cultivator eater, Qi herb, int conversionPercent, string? sourceName = null)
    {
        var (ingested, wasted) = eater.EatRawHerb(herb, conversionPercent, _cultRules.RawHerbDigestTicks, _cultRules.TierDiscountPercent, sourceName);
        if (wasted.IsPositive)
        {
            _wallet.Receive(wasted);
            _ledger.RecordDeposit(Tick, eater.LedgerName, wasted);
        }
        return (ingested, wasted);
    }

    /// <summary>
    /// 吃丹（丹 → 修士，日常修炼服药与闯门服药同入口）：药力蕴藏、一年炼化；
    /// **按丹的品阶折层段**——对口丹全额，低丹高人打对折。丹气按丹名记来源：练气 1~3 层层进
    /// 只认灵米/灵鱼肉/妖兽肉/辟谷丹（生食按入体半数记来源，见 EatRawHerb），三层以后层进与筑基门
    /// 只认对口丹气（每一缕均须来自对应丹，吃别的不行）。
    /// </summary>
    public (Qi Ingested, Qi Wasted) EatPill(Cultivator eater, Pill pill)
    {
        // 引气丹开脉（十拍「吃了引气丹踏上修行路」——吐纳诀废止）：一服即成、永久有效
        if (pill.Name == AlchemyRules.Standard.IgnitionPillName) eater.StartCultivation();
        // 对口丹全额（2026-12-25 七拍修——EatPill 注释「对口丹全额、低丹高人打对折」的落地）：
        // 层丹/门丹/口粮对口来源不受层段折扣（六方层丹原是阶数恰与段位齐才碰巧全额；
        // 玄元丹〔4 阶〕对金丹段〔Tier 6〕差两段被折 25%，丹气永远攒不满——NeedPill 死循环）。
        // 非对口丹（错层丹/低阶补食）照折：低丹高人打对折、越级不折。
        var sources = _cultRules.LayerSourcesFor(eater.RealmIndex, eater.Layer);
        var isCounterpart = (sources is not null && sources.Contains(pill.Name))
            || _cultRules.GatePillFor(eater.RealmIndex) == pill.Name;
        // 补气丹（绘符再拍）：全额补自身随身灵气 850——不受层段折扣、不顶层进/破门口径。
        var isReplenish = pill.Name == AlchemyRules.Standard.QiReplenishPillName;
        var (ingested, wasted) = eater.EatPill(pill, _cultRules.PillDigestTicks,
            isCounterpart || isReplenish ? 100 : _cultRules.TierDiscountPercent);
        if (wasted.IsPositive)
        {
            _wallet.Receive(wasted);
            _ledger.RecordDeposit(Tick, eater.LedgerName, wasted);
        }
        return (ingested, wasted);
    }

    /// <summary>
    /// 市·六【挂单坊市 · 喊价撮合】——挂卖单：**挂单是纯意向**（不锁货不锁金）。
    /// 挂出时先**对扫买单簿**（喊价交叉则成交——按先挂方（买单）价格结算，价降序吃对卖家最优），
    /// 余量上卖单簿等客。成交：货与石**点对点易主**；挂单人殁或拿不出对价——单消零残留。
    /// </summary>
    public (Qi Sold, int StonesEarned) PlaceSellOrder(ChiefMarket market, Cultivator seller, Qi goods,
        double pricePerStrand, string crop = ChiefMarket.QingWuCrop)
    {
        var u = GoodCatalog.Of(crop);
        var (unitsSold, earned) = PlaceSellOrderInUnits(market, seller,
            goods.Strands / u.QiPerUnit, crop, pricePerStrand * u.QiPerUnit);
        return (Qi.Of(GoodCatalog.QiFor(crop, unitsSold)), earned);
    }

    /// <summary>
    /// 按品种单位挂卖单（2026-12-24：交易按各自品种单位）——
    /// 挂单是纯意向（不锁货不锁金）；挂出先对扫买单簿，按先挂方（买单）每单位价结算，
    /// 余量上卖单簿等客。成交时按「单位数 × 单位含灵气」点对点易主。
    /// </summary>
    public (long UnitsSold, int StonesEarned) PlaceSellOrderInUnits(ChiefMarket market, Cultivator seller,
        long units, string crop = ChiefMarket.QingWuCrop, double? stonesPerUnit = null)
    {
        var u = GoodCatalog.Of(crop);
        var pricePerUnit = stonesPerUnit ?? GoodCatalog.ParityStonesPerUnit(crop);
        if (units <= 0 || pricePerUnit <= 0) return (0, 0);
        var remain = units;
        long sold = 0;
        var earned = 0;
        foreach (var order in market.BuyOrdersOf(crop).Where(o => o.Units > 0 && o.PricePerUnit >= pricePerUnit)
                     .OrderByDescending(o => o.PricePerUnit).ToList())
        {
            if (remain <= 0) break;
            if (!_mortals.Contains(order.Buyer)) // 挂买人已殁——意向作废单消
            {
                market.RemoveBuyOrder(order, crop);
                continue;
            }
            var buyer = order.Buyer;
            var affordable = (long)(buyer.Stones / order.PricePerUnit);
            var take = Math.Min(Math.Min(remain, order.Units), Math.Max(0, affordable));
            if (take <= 0)
            {
                market.RemoveBuyOrder(order, crop);
                continue;
            }
            var stones = (int)Math.Round(take * order.PricePerUnit);
            var goodsQi = Qi.Of(GoodCatalog.QiFor(crop, take));
            seller.Spend(goodsQi);        // 货：卖家 → 买家（点对点，按单位含灵气计）
            buyer.Receive(goodsQi);
            buyer.SpendStones(stones);    // 石：买家 → 卖家（枚数账体外）
            seller.ReceiveStones(stones);
            _ledger.RecordTransfer(Tick, seller.LedgerName, buyer.LedgerName, goodsQi);
            _events.Add(new OrderMatched(Tick, buyer.Id, seller.Id, crop, take, stones,
                order.PricePerUnit, goodsQi, order.PricePerStrand));
            buyer.MarkTrade();
            seller.MarkTrade();
            remain -= take;
            sold += take;
            earned += stones;
            order.Units -= take;
            if (order.Units <= 0) market.RemoveBuyOrder(order, crop);
        }
        if (remain > 0) // 余量上卖单簿（喊价等客——不锁货，成交才动）
            market.PlaceSellOrder(new SellOrder { Seller = seller, Crop = crop, Units = remain, PricePerUnit = pricePerUnit }, crop);
        return (sold, earned);
    }

    /// <summary>
    /// 市场开价（兼容旧 Qi 口径）：把含灵气折成品种单位后按单位挂买单。
    /// 新交易请直接调用 <see cref="PlaceBuyOrderInUnits"/>。
    /// </summary>
    public (Qi Bought, int StonesSpent) PlaceBuyOrder(ChiefMarket market, Cultivator buyer, Qi want,
        double pricePerStrand, string crop = ChiefMarket.QingWuCrop)
    {
        var u = GoodCatalog.Of(crop);
        var (unitsBought, spent) = PlaceBuyOrderInUnits(market, buyer,
            want.Strands / u.QiPerUnit, crop, pricePerStrand * u.QiPerUnit);
        return (Qi.Of(GoodCatalog.QiFor(crop, unitsBought)), spent);
    }

    /// <summary>
    /// 按品种单位挂买单（求购）：挂出时先对扫卖单簿，余量上买单簿等客
    /// （纯意向——喊买不核石，成交那一刻才付）。
    /// </summary>
    public (long UnitsBought, int StonesSpent) PlaceBuyOrderInUnits(ChiefMarket market, Cultivator buyer,
        long units, string crop = ChiefMarket.QingWuCrop, double? stonesPerUnit = null)
    {
        var u = GoodCatalog.Of(crop);
        var pricePerUnit = stonesPerUnit ?? GoodCatalog.ParityStonesPerUnit(crop);
        if (units <= 0 || pricePerUnit <= 0) return (0, 0);
        var remain = units;
        long bought = 0;
        var spent = 0;
        foreach (var order in market.SellOrdersOf(crop).Where(o => o.Units > 0 && o.PricePerUnit <= pricePerUnit)
                     .OrderBy(o => o.PricePerUnit).ToList())
        {
            if (remain <= 0) break;
            if (!_mortals.Contains(order.Seller)) // 挂卖人已殁——意向作废单消
            {
                market.RemoveSellOrder(order, crop);
                continue;
            }
            var seller = order.Seller;
            var affordable = (long)(buyer.Stones / order.PricePerUnit);
            var take = Math.Min(Math.Min(remain, order.Units), Math.Max(0, affordable));
            take = Math.Min(take, seller.Qi.Strands / u.QiPerUnit); // 卖家实有不足按实有整单位收缩
            if (take <= 0)
            {
                market.RemoveSellOrder(order, crop);
                continue;
            }
            var stones = (int)Math.Round(take * order.PricePerUnit);
            var goodsQi = Qi.Of(GoodCatalog.QiFor(crop, take));
            seller.Spend(goodsQi);        // 货：卖家 → 买家（点对点）
            buyer.Receive(goodsQi);
            buyer.SpendStones(stones);    // 石：买家 → 卖家
            seller.ReceiveStones(stones);
            _ledger.RecordTransfer(Tick, seller.LedgerName, buyer.LedgerName, goodsQi);
            _events.Add(new OrderMatched(Tick, buyer.Id, seller.Id, crop, take, stones,
                order.PricePerUnit, goodsQi, order.PricePerStrand));
            buyer.MarkTrade();
            seller.MarkTrade();
            remain -= take;
            bought += take;
            spent += stones;
            order.Units -= take;
            if (order.Units <= 0) market.RemoveSellOrder(order, crop);
        }
        if (remain > 0) // 余量上买单簿（喊价等客——纯意向，不锁石）
            market.PlaceBuyOrder(new BuyOrder { Buyer = buyer, Crop = crop, Units = remain, PricePerUnit = pricePerUnit }, crop);
        return (bought, spent);
    }

    /// <summary>
    /// 市·六【功法挂单 · 求购】——挂功法求购单：纯意向不锁金、重挂即换价（一人一诀一单）。
    /// 挂出时先**对扫架上孤本**（架上书在先——按先挂方即架上书价结算，点对点归在世上架者）。
    /// </summary>
    public bool PlaceManualBuyOrder(ChiefMarket market, Cultivator buyer, string manualName, int bidStones)
    {
        if (bidStones <= 0) return false;
        var order = new ManualBuyOrder { Buyer = buyer, BidStones = bidStones };
        market.PlaceManualBuyOrder(order, manualName); // 上簿/换价——求购在先
        var book = market.Shelf.FirstOrDefault(b => b.Name == manualName);
        if (book == null || book.StonePrice > bidStones) return false; // 架上无书/价不交叉——求购单挂着等
        var seller = book.Stocker?.Id; // 人殁书留架——Seller 空则对价回收（死亡那条线）
        var price = book.StonePrice;
        if (!market.SellShelfManual(buyer, manualName, price)) return false; // 付不起整笔不成——求购单继续挂
        market.RemoveManualBuyOrder(order, manualName); // 成交即消费求购单
        _events.Add(new ManualTraded(Tick, buyer.Id, manualName, price, seller));
        return true;
    }

    /// <summary>
    /// 市·六【功法挂单 · 上架即对扫】——悟出者把孤本摆上书架：上架那一刻**对扫求购簿**，
    /// 成交对价**点对点归悟者**（市不经手）；无人交叉则孤本在架上等客（挂上了就挂上了）。
    /// </summary>
    public (bool Sold, int StonesEarned) ListManualForSale(ChiefMarket market, Cultivator? stocker,
        string manualName, int askStones)
    {
        if (askStones <= 0) return (false, 0);
        market.StockManual(new ChiefManual(manualName, askStones, stocker)); // 一书一位（同名不重复上架）
        foreach (var order in market.ManualBuyOrdersOf(manualName)
                     .Where(o => o.BidStones >= askStones).OrderByDescending(o => o.BidStones).ToList())
        {
            if (!_mortals.Contains(order.Buyer)) // 挂买人已殁——意向作废单消
            {
                market.RemoveManualBuyOrder(order, manualName);
                continue;
            }
            if (order.Buyer.Stones < order.BidStones) continue; // 付不起——跳过（求购意向不灭，继续等）
            if (!market.SellShelfManual(order.Buyer, manualName, order.BidStones)) continue; // 按先挂方（求购单）价结算
            market.RemoveManualBuyOrder(order, manualName);    // 成交即消费求购单
            _events.Add(new ManualTraded(Tick, order.Buyer.Id, manualName, order.BidStones, stocker?.Id));
            return (true, order.BidStones); // 孤本一本——成交即止
        }
        return (false, 0); // 无人交叉——孤本在架上等客
    }

    /// <summary>
    /// 田·二：夺田——同地点挑战在位持有者，**实力高者胜**（无骰）。
    /// **夺产不夺命**：败者失田，人无恙、灵气分毫不动；**连株带苗带佃约**随田走；
    /// 同田冷却内不可再夺（整笔不成）。
    /// </summary>
    public bool SeizeLand(FarmPlot plot, Cultivator challenger)
    {
        if (plot.Holder is not { } holder) return SeizeFree(plot, challenger); // 无主田谈不上夺——直接占
        if (holder == challenger.Id) return false;
        var inPower = _mortals.FirstOrDefault(m => m.Id == holder);
        if (inPower == null) return SeizeFree(plot, challenger); // 持有者已不在册——田归先到者
        var challengerPower = PowerOf(challenger);
        var holderPower = PowerOf(inPower);
        var winner = challengerPower >= holderPower ? challenger : inPower; // 实力高者胜（无骰）
        if (winner == challenger)
        {
            if (!plot.Seize(challenger.Id, Tick)) return false; // 同田冷却——整笔不成
        }
        else if (_rng != null)
        {
            // 在位者守擂成功——名分不动（夺产不夺命：挑战者无伤，只是夺不走）
        }
        return winner == challenger;
    }

    private bool SeizeFree(FarmPlot plot, Cultivator challenger) => false; // 无主田走 Plant 即占

    /// <summary>实力（决斗/夺田口径）：灵气＋修为＋凡体血气——蕴藏药力不计（未化等于没有）；
    /// **锁灵期（绘符代价）随身灵气不计**（类受伤——气锁在脉里御使不动，只剩修为底子＋凡体血气）。</summary>
    private long PowerOf(Cultivator m)
        => (m.QiLockedUntil > Tick ? 0 : m.Qi.Strands) + m.Invested.Strands + _rules.MortalBloodPower;

    /// <summary>公开实力读数（劫修挑目标/测试用——同一 PowerOf 口径）。</summary>
    public long StrengthOf(Cultivator m) => PowerOf(m);

    /// <summary>拦路劫防守实力（公开读数——劫修挑「吃得下」的目标用）：苦主随身实力＋附庸互保三成。</summary>
    public long RobberyDefenseOf(Cultivator victim) => PowerOf(victim) + GuardAlliancePowerOf(victim);

    /// <summary>
    /// 田·五：雇佃——持有者雇人耕种（佃不掏本钱，收成佃五主五；佃约随田走）。
    /// </summary>
    public bool HireTenant(FarmPlot plot, Cultivator holder, Cultivator tenant)
        => plot.HireTenant(holder.Id, tenant.Id);

    /// <summary>
    /// 决斗（赌身家）：同地点任何两人可斗——**实力高者胜、败者身亡，随身尽归胜者**
    /// （灵气＋修为＋灵石＋功法＋**名下田**——实物不经袋直拿；决斗是夺田的致死升级版：
    /// 夺不走田，就把命押上全拿走）。无骰无冷却；败者名下田随胜者走（不归无主池——田·三的例外）。
    /// </summary>
    public DuelSettled Duel(Cultivator a, Cultivator b)
    {
        if (a.Id == b.Id) throw new InvalidOperationException("不可自斗");
        if (!_mortals.Contains(a) || !_mortals.Contains(b)) throw new InvalidOperationException("荒野无此人");
        var pa = PowerOf(a);
        var pb = PowerOf(b);
        var winner = pa >= pb ? a : b; // 实力高者胜（无骰）
        var loser = winner == a ? b : a;

        var totalSpoils = loser.TakeAll();      // 随身灵气＋修为＋蕴藏＋幡中残灵——尽归胜者
        var spoilsStones = loser.TakeStones(); // 灵石实物直拿（不经袋）
        var spoilsPills = loser.Pills.ToList(); // 丹药实物直拿（不经袋——随身尽归胜者）
        foreach (var p in spoilsPills) loser.TakePill(p);
        _mortals.Remove(loser);
        foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(loser); // 市·六：人殁单消
        _homeOf.Remove(loser.Id.Serial);
        ReleaseVassalLinks(loser); // 社·附庸：败者之约随人灭（主亡自散/自身之约清）
        DuelsTotal++;
        // 万魂幡：杀人摄魂——幡主从败者残灵中截取一魂入幡（不增一缕，只在亡者与幡之间易主）
        var soulCarrier = CaptureSoulIfBanner(winner, loser.LedgerName, totalSpoils);
        var spoils = Qi.Of(totalSpoils.Strands - soulCarrier.Strands);
        if (spoils.IsPositive) winner.Receive(spoils);
        if (spoilsStones > 0) winner.ReceiveStones(spoilsStones);
        foreach (var p in spoilsPills) winner.ReceivePill(p); // 丹易主——随身尽归胜者
        foreach (var name in loser.Manuals.ToList()) winner.LearnManual(name); // 功法随胜者（名分随手走）
        if (totalSpoils.IsPositive) _ledger.RecordTransfer(Tick, loser.LedgerName, winner.LedgerName, totalSpoils);

        // 田·三的例外：败者名下田随胜者走（不归无主池）；佃约随田（新主可续可换）
        foreach (var plot in _farms) plot.TransferIfHolder(loser.Id, winner.Id);

        var settled = new DuelSettled(Tick, LocationOf(winner) ?? "", a.Id, b.Id, winner.Id, loser.Id, spoils, spoilsStones);
        _events.Add(settled);
        return settled;
    }

    /// <summary>
    /// 劫修·拦路劫袋（2026-12-24 拍板「买卖东西时，有概率触发劫修事件；干掉了可以抢储物袋；
    /// 劫修继续提升修为继续干」）：同地点/任意地点的劫修与刚成交的买卖人火并——
    /// **实力高者胜**（灵气＋修为＋凡体血气，无骰）；败者身死，**只抢储物袋**（随身灵石/丹药），
    /// 不夺功法、不夺田、不吸修为：败者灵气修为照常归还天地钱包；胜者当场拾走败者落地的储物袋。
    /// 劫修或苦主殁后由各自席位补人；劫修胜了继续修炼、继续劫，败了苦主拿走劫修袋。
    /// </summary>
    public RobberyResult Ambush(Cultivator robber, Cultivator victim)
    {
        if (robber.Id == victim.Id) return RobberyResult.None;
        if (!_mortals.Contains(robber) || !_mortals.Contains(victim)) return RobberyResult.None;
        // 灵符挡劫（自动触发——消耗品做功归天）：苦主身上有符则劫修空手而退，人袋两全
        if (BurnWardTalisman(victim, "挡劫") != null)
        {
            _events.Add(new RobberyResolved(Tick, robber.Id, victim.Id, LocationOf(victim) ?? "", false, 0, 0, true));
            return new RobberyResult(true, false, 0, 0) { Warded = true };
        }
        var robberPower = PowerOf(robber);
        var victimPower = PowerOf(victim) + GuardAlliancePowerOf(victim); // 社·附庸：人祸互保——同地主/附庸三成实力入苦主一侧
        var robberWins = robberPower >= victimPower;
        var winner = robberWins ? robber : victim;
        var loser = robberWins ? victim : robber;
        var loc = LocationOf(loser) ?? "";
        PassAway(loser, "劫杀", winner);
        var bag = _bags.FirstOrDefault(b => b.Owner == loser.Id && b.Location == loc);
        var lootStones = 0;
        var lootPills = 0;
        if (bag != null)
        {
            lootStones = bag.Stones;
            lootPills = bag.Pills.Count;
            TakeBag(bag, winner);
        }
        _events.Add(new RobberyResolved(Tick, robber.Id, victim.Id, loc, robberWins, lootStones, lootPills));
        return new RobberyResult(true, robberWins, lootStones, lootPills);
    }

    // ── 社·附庸（2026-12-24 自主拍板「直接全部干完」）──────────────────────────

    /// <summary>某人的主（未投靠返回 null）。</summary>
    public Cultivator? LiegeOf(Cultivator vassal)
        => _liegeOf.TryGetValue(vassal.Id.Serial, out var liegeSerial)
            ? _mortals.FirstOrDefault(m => m.Id.Serial == liegeSerial)
            : null;

    /// <summary>某人的全体直接附庸（非传递——附庸的附庸不算）。</summary>
    public IReadOnlyList<Cultivator> VassalsOf(Cultivator liege)
        => _liegeOf.Where(kv => kv.Value == liege.Id.Serial)
            .Select(kv => _mortals.FirstOrDefault(m => m.Id.Serial == kv.Key))
            .Where(m => m != null).Cast<Cultivator>().ToList();

    /// <summary>
    /// 附庸·投靠（自愿）：同地修士投一主——一人一主（已投者整笔不成）、链各连各、
    /// 不互投（A 已投 B，B 不可反投 A）。名分私契：零对价零仪式，不立册不入账。
    /// </summary>
    public bool SwearVassal(Cultivator vassal, Cultivator liege)
    {
        if (vassal.Id == liege.Id) return false;
        if (!_mortals.Contains(vassal) || !_mortals.Contains(liege)) return false;
        if (_liegeOf.ContainsKey(vassal.Id.Serial)) return false;                    // 一人一主
        if (_liegeOf.TryGetValue(liege.Id.Serial, out var liegesLiege) && liegesLiege == vassal.Id.Serial)
            return false;                                                            // 不互投
        _liegeOf[vassal.Id.Serial] = liege.Id.Serial;
        _events.Add(new VassalSworn(Tick, vassal.Id, liege.Id));
        return true;
    }

    /// <summary>附庸·请辞（去留自由——名分不锁人）：零残留，主无追索。</summary>
    public bool LeaveLiege(Cultivator vassal)
        => _liegeOf.Remove(vassal.Id.Serial);

    /// <summary>
    /// 附庸·岁贡（每年岁首行一次）：身家一成取整点对点移石（枚数账——只移不增）；
    /// 身家不足 <see cref="VassalRules.PoorTributeExemptStones"/> 石免贡（穷附庸不掏）。
    /// 主殁的约已随主散，不会走到这里。
    /// </summary>
    public int CollectVassalTributes()
    {
        var total = 0;
        foreach (var (vassalSerial, liegeSerial) in _liegeOf.ToList())
        {
            var vassal = _mortals.FirstOrDefault(m => m.Id.Serial == vassalSerial);
            var liege = _mortals.FirstOrDefault(m => m.Id.Serial == liegeSerial);
            if (vassal == null || liege == null)
            {
                _liegeOf.Remove(vassalSerial); // 约中有人已殁——散约（主亡自散/附庸身死）
                continue;
            }
            if (vassal.Stones < VassalRules.PoorTributeExemptStones) continue; // 免贡
            var tribute = vassal.Stones * VassalRules.TributePercent / 100;
            if (tribute <= 0) continue;
            vassal.SpendStones(tribute);
            liege.ReceiveStones(tribute);
            total += tribute;
            _events.Add(new VassalTributePaid(Tick, vassal.Id, liege.Id, tribute));
        }
        return total;
    }

    /// <summary>
    /// 附庸·人祸互保出力（拦路劫专用）：同地互保——苦主的同地主与同地直接附庸各以
    /// <see cref="VassalRules.GuardAidPercent"/> 成实力计入苦主一侧（劫修作案无同伙，一侧独算）。
    /// 天灾（兽袭）走聚落互保（地点禀赋）；决斗/夺田是私约——附庸不插手。
    /// </summary>
    private long GuardAlliancePowerOf(Cultivator victim)
    {
        var aid = 0L;
        foreach (var m in _mortals)
        {
            if (m == victim) continue;
            if (LocationOf(m) != LocationOf(victim)) continue; // 同地才出力
            var isLiegeOfVictim = _liegeOf.TryGetValue(victim.Id.Serial, out var liegeSerial) && liegeSerial == m.Id.Serial;
            var isVassalOfVictim = _liegeOf.TryGetValue(m.Id.Serial, out var vassalSerial) && vassalSerial == victim.Id.Serial;
            if (!isLiegeOfVictim && !isVassalOfVictim) continue;
            aid += PowerOf(m) * VassalRules.GuardAidPercent / 100;
        }
        return aid;
    }

    /// <summary>附庸之约随人灭（主亡自散/附庸身死——名分不落账，散约零残留）。</summary>
    private void ReleaseVassalLinks(Cultivator mortal)
    {
        _liegeOf.Remove(mortal.Id.Serial); // 自身之约随灭
        foreach (var vassalSerial in _liegeOf.Where(kv => kv.Value == mortal.Id.Serial).Select(kv => kv.Key).ToList())
            _liegeOf.Remove(vassalSerial); // 主亡自散
    }

    /// <summary>
    /// 市·六：传授（受业入册）——**自悟者**收徒：师徒同地、对价点对点（枚数账），
    /// **书不出手**（孤本照旧在架/在身）；习者入名册（学会不会忘）。
    /// **受业者不可再教**（教权只在自悟名册——由 AuthoredManuals 天然把关）；
    /// 成交即记买卖标记（双方 MarkTrade——收学费的老师是劫修眼里的肥羊）。
    /// </summary>
    public bool TeachManual(Cultivator teacher, Cultivator student, string manualName, int stones)
    {
        if (teacher.Id == student.Id || stones <= 0) return false;
        if (!_mortals.Contains(teacher) || !_mortals.Contains(student)) return false;
        if (LocationOf(teacher) != LocationOf(student)) return false;   // 传授要见面——同地
        if (!teacher.AuthoredManuals.Contains(manualName)) return false; // 只有自悟者可教
        if (student.Manuals.Contains(manualName)) return false;          // 学过不重学
        if (student.Stones < stones) return false;                       // 付不起不传
        student.SpendStones(stones);
        teacher.ReceiveStones(stones);
        student.LearnManual(manualName);
        teacher.MarkTrade();
        student.MarkTrade();
        _events.Add(new ManualTaught(Tick, teacher.Id, student.Id, manualName, stones));
        return true;
    }

    /// <summary>
    /// 市·六：挂单明撤（作物侧——撤单零残留：挂单纯意向本就不锁货不锁金，
    /// 撤即清簿零残留；**改价＝撤了重挂**，同功法侧口径）。非本人挂单一根不动。
    /// </summary>
    public (long SellUnitsWithdrawn, long BuyUnitsWithdrawn) WithdrawCropOrders(
        ChiefMarket market, Cultivator owner, string crop)
        => (market.CancelSellOrdersOf(owner, crop), market.CancelBuyOrdersOf(owner, crop));

    /// <summary>
    /// 田·六 岁首夺田（世界局例行洗牌）：同地散修实力**高于田主两成**（marginPercent）
    /// 才可夺——不足两成整笔不成（与田·二随时挑战并行：岁首是例行、田·二是即时）。
    /// 夺成连株带苗随田走，同田冷却由 LandRules 管。
    /// </summary>
    public bool SeizeLandIfOutmatches(FarmPlot plot, Cultivator challenger, int marginPercent)
    {
        if (plot.Holder is not { } holderId) return SeizeLand(plot, challenger); // 无主田直接占
        if (holderId == challenger.Id) return false;
        var holder = _mortals.FirstOrDefault(m => m.Id == holderId);
        if (holder == null) return SeizeLand(plot, challenger);
        if (PowerOf(challenger) * 100 < PowerOf(holder) * (100 + marginPercent)) return false; // 不足两成整笔不成
        return SeizeLand(plot, challenger);
    }

    /// <summary>
    /// 修·一：本层需求（**灵根折算后**——需求÷倍率：资质决定消化速度，不生一缕）。
    /// </summary>
    public long RootNeedOf(Cultivator mortal)
    {
        var need = _ladder.NeedOf(mortal.RealmIndex, mortal.Layer);
        return Math.Max(1, (long)Math.Round(need / mortal.Root.Mult));
    }

    /// <summary>指定层的灵根折算需求（跌层回吐用——与层进炼入同口径，账才平）。</summary>
    private long RootNeedOfLayer(Cultivator mortal, int layer)
        => Math.Max(1, (long)Math.Round(_ladder.NeedOf(mortal.RealmIndex, layer) / mortal.Root.Mult));

    /// <summary>
    /// 修·一：小层修炼——攒满本层需求（灵根折算后）掷小层成数（92/85/75，稳步）：
    /// 成则炼入修为、层进一；败则灵气分毫不动（原地再试）。
    /// **无诀不炼**：吐纳诀不在手，攒满也不掷——灵气在身可用，但炼不成修为。
    /// **层进需对口气**（2026-12-24 二拍修正＋三拍补低段＋四拍补筑基期）：练气 1~3 层不吃丹可以，但每一缕层进
    /// 灵气必须来自对口来源——入二/三层须来自灵米/灵鱼肉/妖兽肉/辟谷丹（灵米、灵鱼肉、妖兽肉为口粮，辟谷丹同对口）；
    /// 入 4-6 层需凝元丹、入 7-9 层需固元丹；**筑基期小层（初→中→后）每一缕须来自培元丹**——吃别的不算；
    /// 攒满对口气方掷小层成数，成则炼入对口气，败则分毫不动。
    /// </summary>
    public CultivateResult Cultivate(Cultivator mortal)
    {
        if (mortal.IsCapped) return CultivateResult.Capped;
        if (_ladder.IsCap(mortal.RealmIndex) && _ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer))
            return CultivateResult.Capped; // 金丹圆满——人间至境，无层可破
        if (_ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer))
            return CultivateResult.AtLastLayer; // 末层满不满，都去闯门
        var need = RootNeedOf(mortal);
        if (mortal.Qi.Strands < need) return CultivateResult.NotFull;
        if (!mortal.HasStartedCultivation)
            return CultivateResult.NoIgnition; // 修行未启（十拍：未服引气丹——攒满也压不动层；开脉靠药不靠诀）
        // 层进需对口气（2026-12-24 拍板）：练气 1~3 层不吃丹可以，但对口"丹"＝灵米/灵鱼肉/妖兽肉/辟谷丹
        // （每一缕层进灵气皆须来自此三味）；三层以后每一缕层进灵气都必须来自对口丹药
        // （4-6 层凝元丹、7-9 层固元丹；筑基期初→中→后培元丹）——吃别的不算。对口气未攒满：不掷，
        // 练气三层（将入四层）卡层者本人悟凝元丹方（涌·一）。
        var requiredSources = _cultRules.LayerSourcesFor(mortal.RealmIndex, mortal.Layer);
        if (requiredSources != null)
        {
            if (mortal.PillQiStrandsOfAny(requiredSources) < need)
            {
                return CultivateResult.NeedPill; // 卡层之疼仍在（九拍：方公开——疼的是没丹，不是没方）
            }
        }
        var cfg = _ladder.Realms[mortal.RealmIndex];
        if (_rng.NextDouble() >= cfg.BreakChance) return CultivateResult.LayerChanceMissed; // 稳步：败不损（丹气仍在）
        if (requiredSources != null)
            mortal.RefinePillQi(Qi.Of(need), requiredSources);
        else
            mortal.Refine(Qi.Of(need));
        mortal.AdvanceLayer();
        _events.Add(new RealmLayerCultivated(Tick, mortal.Id, cfg.Name, mortal.Layer, Qi.Of(need)));
        return CultivateResult.Advanced; // 九拍：两条丹方诀撤出涌·一（配方公开——手艺靠单人烧料试错涌现）
    }

    /// <summary>受业入册（修·一知识入口——功法记入个人名册，知识不入灵气账）。</summary>
    public void ReceiveManual(Cultivator mortal, string manualName) => mortal.LearnManual(manualName);

    /// <summary>
    /// 修·二：门内成数（只读——DESIGN 修士章窗口公式）。
    /// </summary>
    public double GateChanceOf(Cultivator mortal)
    {
        if (mortal.IsCapped || _ladder.IsCap(mortal.RealmIndex)
            || !_ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer)) return 0.0; // 无门可谈（至境无上级）
        var gate = RealmGate.Standard[mortal.RealmIndex];
        double tau = _cultRules.GateTauTicksFor(mortal.RealmIndex);
        var age = mortal.AgeInTicks;
        double factor;
        if (age < gate.WindowMinTicks) factor = 0.1;
        else if (age <= gate.WindowMaxTicks) factor = 1.0;
        else factor = Math.Exp(-(age - gate.WindowMaxTicks) / tau);
        return gate.Chance * factor;
    }

    /// <summary>
    /// 修·二：闯大境界之门——**门丹一粒开门（2026-12-25 八拍「门丹每次都吃一粒就够了；
    /// 失败了相当于没吃，境界跌落是靠之前的层丹补」）**：
    ///   • 门槛三样：末层气满（普通灵气攒满末层需求——攒满是层丹的事，不再要求门需每缕皆须门丹）
    ///     ＋**一粒化毕的门丹丹气在手**（敲门砖——服丹闭关一年化毕）＋黄金窗口/一生限次/冷却；
    ///   • 门成：一粒门丹丹气＋末层需求**整笔炼入修为**（气陡升一大截）＋境界晋升（寿元/倍率/
    ///     需求量级整档跳——跨一个大境界，天差地别）；
    ///   • 门败：**一粒门丹白吃**（药力全额散归天——相当于没吃）＋**跌一层**（位置回一层＋跌回层
    ///     已炼修为回吐——元气大伤；爬回靠之前的层丹：炼气末跌→固元丹补、筑基末跌→培元丹补）
    ///     ＋限次记一＋门后冷却。原「六成溃散」废止（跌层取代——气不动、层丹重攒）。
    /// </summary>
    public BreakthroughResult Breakthrough(Cultivator mortal)
    {
        if (mortal.IsCapped
            || (_ladder.IsCap(mortal.RealmIndex) && _ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer)))
            return BreakthroughResult.Capped; // 金丹之上无境——坐化是唯一出口
        if (!_ladder.IsLastLayer(mortal.RealmIndex, mortal.Layer))
            return BreakthroughResult.NotAtLastLayer;
        var gate = RealmGate.Standard[mortal.RealmIndex];
        if (mortal.GateAttempts >= gate.MaxAttempts) return BreakthroughResult.OutOfAttempts; // 掷完即此生无门
        if (mortal.GateCooldown > 0) return BreakthroughResult.Cooldown; // 败者疗伤
        if (mortal.QiLockedUntil > Tick) return BreakthroughResult.Cooldown; // 绘符锁灵期——伤没好不掷门
        if (mortal.Digesting.IsPositive) return BreakthroughResult.Retreating; // 药力未化——闭关中
        var need = RootNeedOf(mortal);
        var pillName = _cultRules.GatePillFor(mortal.RealmIndex)!;
        var pillQi = GoodCatalog.Of(pillName).QiPerUnit;  // 一粒门丹蕴灵（敲门砖的分量）
        if (mortal.PillQiStrandsOf(pillName) < pillQi) return BreakthroughResult.NoPill; // 一粒门丹不在手（化毕丹气）
        if (mortal.Qi.Strands < need + pillQi) return BreakthroughResult.NotFull; // 末层需求＋一粒门丹俱备

        // 掷门
        if (_rng.NextDouble() < GateChanceOf(mortal))
        {
            // 破门：一粒门丹＋末层需求整笔炼入修为（气陡升）、境界晋升、寿元抬至新境上限（取 max）
            var from = _ladder.Realms[mortal.RealmIndex].Name;
            mortal.RefinePillQi(Qi.Of(pillQi), pillName); // 一粒门丹丹气入修为
            mortal.Refine(Qi.Of(need));                   // 末层需求（普通灵气）入修为
            var lifespanFloor = _cultRules.LifespanTicksFor(mortal.RealmIndex + 1);
            mortal.AdvanceRealm(lifespanFloor);
            _events.Add(new RealmGateBroken(Tick, mortal.Id, from,
                _ladder.Realms[mortal.RealmIndex].Name, Qi.Of(need + pillQi)));
            return BreakthroughResult.Success;
        }
        // 门败：一粒门丹白吃（全额散归天——相当于没吃）＋跌一层（跌回层修为回吐，靠层丹爬回）、限次记一、冷却
        var wasted = Qi.Of(pillQi);
        mortal.DissipatePillQi(wasted, pillName);
        if (wasted.IsPositive)
        {
            _wallet.Receive(wasted);
            _ledger.RecordDeposit(Tick, mortal.LedgerName, wasted);
        }
        mortal.DropLayer(RootNeedOfLayer(mortal, mortal.Layer - 1)); // 跌一层：跌回层修为回吐（该修士灵根口径——层进炼入即按此折）
        // 修为回吐归天（守恒：修为凭空消失即破账——跌落的份量归钱包；量与炼入口径一致）
        var dropped = Qi.Of(RootNeedOfLayer(mortal, mortal.Layer));
        if (dropped.IsPositive)
        {
            _wallet.Receive(dropped);
            _ledger.RecordDeposit(Tick, mortal.LedgerName, dropped);
        }
        mortal.SpendGateAttempt();
        mortal.GateCooldown = gate.CooldownTicks;
        _events.Add(new RealmGateFailed(Tick, mortal.Id, _ladder.Realms[mortal.RealmIndex].Name,
            wasted, mortal.GateAttempts));
        return BreakthroughResult.Fail;
    }

    /// <summary>
    /// 修·四：寿尽坐化（12 息＝1 年——凡人 80 年，破境延寿）：
    /// **气当场平账，物落地走钟**——灵气＋已炼修为＋蕴藏药力全额归还天地；
    /// 随身实物（灵石/丹药）打包**储物袋**掉落（死则袋律：12 息倒计时，归零消散全额归还钱包）；
    /// 名下田回归无主池（田·三）。
    /// </summary>
    private void PassAway(Cultivator mortal, string deathBy, Cultivator? killer = null)
    {
        var returned = mortal.TakeAll();
        // 万魂幡：劫杀摄魂——持幡胜者自亡者残灵截取一魂入幡（不增一缕，只在亡者与幡之间易主）
        if (killer != null && _mortals.Contains(killer))
        {
            var carrier = CaptureSoulIfBanner(killer, mortal.LedgerName, returned);
            returned = Qi.Of(returned.Strands - carrier.Strands);
        }
        if (returned.IsPositive)
        {
            _wallet.Receive(returned);
            _ledger.RecordDeposit(Tick, mortal.LedgerName, returned);
        }
        var stonesLeft = mortal.TakeStones();
        var pillsLeft = mortal.Pills.ToList();
        foreach (var p in pillsLeft) mortal.TakePill(p); // 丹上袋（随身实物打包）
        var home = _homeOf.TryGetValue(mortal.Id.Serial, out var h) ? h : "";
        _mortals.Remove(mortal);
        foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(mortal); // 市·六：人殁单消
        _homeOf.Remove(mortal.Id.Serial);
        ReleaseVassalLinks(mortal); // 社·附庸：主亡自散（其附庸之约尽数解除）、自身之约随灭
        // 田·三：人死田荒（决斗败者例外——决斗已先 TransferIfHolder，此处 Holder 已不是死者）
        foreach (var plot in _farms)
        {
            plot.RevertIfHolder(mortal.Id);
            plot.ClearTenantIf(mortal.Id);
        }
        PassedAwayTotal++;
        _events.Add(new WildsMortalPassedAway(Tick, mortal.Id, mortal.LedgerName, home, returned, stonesLeft));
        // 死则袋律：袋落原地（坐化/劫杀——灵石/丹药打包，倒计时 12 息；兽杀走兽舔袋）
        if ((deathBy == "坐化" || deathBy == "劫杀") && (stonesLeft > 0 || pillsLeft.Count > 0))
        {
            long pillQi = 0;
            foreach (var p in pillsLeft) pillQi += p.Qi.Strands;
            _bags.Add(new DeathBag(mortal.Id, home, stonesLeft, pillsLeft, pillQi, DeathBagCountdown));
            _events.Add(new DeathBagDropped(Tick, mortal.Id, home, stonesLeft, pillsLeft.Count));
        }
    } // 十一拍：护山阵撤出涌·一（阵是成品——买阵直接布）

    /// <summary>袋落倒计时（息）——死则袋律参数（12 息＝1 年；参数可调）。</summary>
    public int DeathBagCountdown { get; set; } = 12;

    /// <summary>
    /// 死则袋律：整袋拾取（计时内任何到达者可整袋拾取——先到先得；
    /// 袋内封灵/蕴灵随人走——枚数账与丹易主，灵气账不动）。
    /// </summary>
    public bool TakeBag(DeathBag bag, Cultivator picker)
    {
        if (!_bags.Remove(bag)) return false;
        if (bag.Stones > 0) picker.ReceiveStones(bag.Stones);
        foreach (var p in bag.Pills) picker.ReceivePill(p);
        _events.Add(new DeathBagTaken(Tick, picker.Id, bag.Owner, bag.Stones, bag.Pills.Count));
        return true;
    }

    /// <summary>
    /// 兽袭指定的人（田·四：冲头鸟的兽不挑最弱——被冲者恒为该地田最多者；
    /// 荒·二：普通游兽袭当前最弱）。胜负只看实力：人＝灵气＋修为＋凡体血气，兽＝蕴灵。
    /// </summary>
    /// <summary>
    /// 修士主动猎兽（猎户行为——兽在哪个地点就要走到那个地点）：胜负口径与兽袭相同
    /// （人胜吞兽躯、人败身亡）；兽已不在/不同地则不成。返回是否搏杀成功（人还活着）。
    /// </summary>
    public bool HuntBeast(WildsCarrier beast, Cultivator hunter)
    {
        if (!_beasts.Contains(beast) || !_mortals.Contains(hunter)) return false;
        if (beast.Location != null && LocationOf(hunter) != beast.Location) return false;
        AttackTarget(beast, hunter);
        return _mortals.Contains(hunter);
    }

    /// <summary>
    /// 兽栏·捕获入栏（三章·兽栏·世界局接线）：猎户驯服活兽——兽离野**整头入栏**（蕴灵随兽易主，
    /// **不杀不吞**——不走灵符挡兽/聚落互保/阵：是驯服不是搏杀；实力不及整笔不成）。
    /// 栏满不捕（负向抑制）；兽舔之袋落地成本地无主袋（袋律：挂兽身不计时，落地起消散倒计时——
    /// 栏只收活兽不收袋）。账：兽躯蕴灵自「游兽」转入「栏中灵兽」（皆载体持有，恒等式分毫不动）。
    /// </summary>
    public bool CaptureBeast(WildsCarrier beast, Cultivator hunter)
    {
        if (_pen == null || !_beasts.Contains(beast) || !_mortals.Contains(hunter)) return false;
        if (beast.Location != null && LocationOf(hunter) != beast.Location) return false;
        if (_pen.Beasts.Count >= _pen.Capacity) return false;      // 栏满不捕
        if (PowerOf(hunter) < beast.Stored.Strands) return false;  // 驯得服才捕得着
        _beasts.Remove(beast);
        var helper = _rng.NextLong(1, 100) <= 30;                  // 三成是种田好手（灵牛一类——涌现口径）
        _pen.AdmitCaptured(beast.Grade, beast.Stored, helper);
        if (beast.CarriedBag is { } bag)
        {   // 袋随兽到不了栏（栏只收活兽）——落地成无主袋，倒计时重启（照死则袋律）
            _bags.Add(new DeathBag(bag.Owner, beast.Location ?? _penLocation, bag.Stones, bag.Pills,
                bag.PillQi, DeathBagCountdown));
            beast.CarriedBag = null;
        }
        _events.Add(new BeastCapturedToPen(Tick, hunter.Id, beast.Grade, beast.Stored, helper));
        return true;
    }

    /// <summary>
    /// 兽栏·改土沉淀（三章·兽栏·世界局接线）：肥池施入药圃——土壤品阶推升一档
    /// （下→中 1000 缕、中→上 2000 缕，上品封顶）。灵肥是转移不是产出：肥池 → 土壤沉淀
    /// （皆载体持有，恒等式不动）；改土把该田种苗上限推升到中/上品（品阶的来路）。
    /// 肥不够/已至上品/栏未开整笔不成（false）。
    /// </summary>
    public bool ImproveSoilWithPen(FarmPlot plot)
    {
        if (_pen == null || !_farms.Contains(plot) || plot.SoilGrade >= 2) return false;
        var cost = plot.SoilGrade == 0
            ? FarmRules.Standard.SoilUpgradeCostToMid
            : FarmRules.Standard.SoilUpgradeCostToHigh;
        if (_pen.FertilizerPool.Strands < cost) return false;
        var applied = _pen.ApplyToSoil(Qi.Of(cost));
        return plot.ImproveSoil(applied);
    }

    /// <summary>
    /// 兽袭指定的人（田·四：冲头鸟的兽不挑最弱——被冲者恒为该地田最多者；
    /// 荒·二：普通游兽袭当前最弱）。胜负只看实力：人＝灵气＋修为＋凡体血气，兽＝蕴灵。
    /// 功法实效：炼器诀（对兽战力 +25%，至少 +30）· 护山阵（在矿地守阵，兽威 ×75%）；
    /// 聚落互保（地点禀赋：同地最强邻里按比例援护——有人烟的地方兽难逞凶）。
    /// </summary>
    private void AttackTarget(WildsCarrier beast, Cultivator target)
    {
        // 灵符挡兽（自动触发——消耗品做功归天）：被袭者身上有符则符化轰退，兽遁走（蕴灵归天）、人无伤无战利品
        if (BurnWardTalisman(target, "挡兽") != null)
        {
            var fled = beast.TakeAll();
            if (beast.CarriedBag is { } bag)
            {   // 袋随兽遁——无人拾起即消散归天（一物不凭空消失，一缕不灭）
                fled += Qi.Of(bag.Stones * StoneSealedQi + bag.PillQi);
                beast.CarriedBag = null;
            }
            if (fled.IsPositive)
            {
                _wallet.Receive(fled);
                _ledger.RecordDeposit(Tick, $"妖兽{beast.Grade}阶（被符轰退）", fled);
            }
            _beasts.Remove(beast);
            beast.AttackCooldown = _rules.BeastAttackCooldownTicks;
            return;
        }
        var targetPower = PowerOf(target);
        var beastPower = beast.Stored.Strands;
        if (HasGuardArrayAt(beast.Location))
            beastPower = beastPower * 75 / 100; // 护山阵实效：守地兽威 ×75%（布阵落成——任何地方可布）
        if (beast.Location != null && SiteOf(beast.Location) is { SettlementAidPercent: > 0 } site)
        {
            long strongestAlly = 0;
            foreach (var ally in _mortals)
            {
                if (ReferenceEquals(ally, target) || LocationOf(ally) != beast.Location) continue;
                strongestAlly = Math.Max(strongestAlly, PowerOf(ally));
            }
            targetPower += strongestAlly * site.SettlementAidPercent / 100; // 聚落互保
        }
        if (targetPower >= beastPower)
        {
            // 人胜兽亡：兽躯蕴灵易主为人——**杀兽即吞（当场进入炼化·修炼中）**；
            // 蕴藏期间不计战力；高段修士吞低阶妖兽按层段折扣吸收，折掉的当场散佚归天。
            var loot = beast.TakeAll();
            _beasts.Remove(beast);
            BeastsSlainTotal++;
            // 万魂幡：猎兽摄魂——幡主从兽躯残灵中截取一魂入幡（不增一缕）
            var soulCarrier = CaptureSoulIfBanner(target, $"妖兽{beast.Grade}阶", loot);
            var afterSoul = Qi.Of(loot.Strands - soulCarrier.Strands);
            var (ingested, wastedLoot) = target.Absorb(afterSoul, _cultRules.BeastLootDigestTicks, _cultRules.TierDiscountPercent);
            _ledger.RecordTransfer(Tick, "游兽", target.LedgerName, loot);
            if (wastedLoot.IsPositive)
            {
                _wallet.Receive(wastedLoot);
                _ledger.RecordDeposit(Tick, target.LedgerName, wastedLoot);
            }
            // 死则袋律：兽舔袋——毙兽者连袋尽得（袋挂兽身不计时）
            if (beast.CarriedBag is { } bag)
            {
                if (bag.Stones > 0) target.ReceiveStones(bag.Stones);
                foreach (var p in bag.Pills) target.ReceivePill(p);
                beast.CarriedBag = null;
                _events.Add(new DeathBagTaken(Tick, target.Id, bag.Owner, bag.Stones, bag.Pills.Count));
            }
            _events.Add(new WildsBeastSlain(Tick, target.Id, beast.Grade, loot));
        }
        else
        {
            // 兽胜人亡：随身灵气＋修为转入兽腹（兽愈凶），装不下的溢出尸解归还钱包；
            // 随身实物入储物袋**被兽舔走**（袋挂兽身不计时——毙兽者连袋尽得）
            var eaten = target.TakeAll();
            var stonesLeft = target.TakeStones();
            var pillsLeft = target.Pills.ToList();
            foreach (var p in pillsLeft) target.TakePill(p);
            _mortals.Remove(target);
            foreach (var mkt in _markets.Values) mkt.RemoveOrdersOf(target); // 市·六：人殁单消
            DevouredTotal++;
            _homeOf.Remove(target.Id.Serial);
            // 田·三：被兽噬亦人死田荒（佃约随人消散）——名分不随死者滞留
            foreach (var plot in _farms)
            {
                plot.RevertIfHolder(target.Id);
                plot.ClearTenantIf(target.Id);
            }
            var room = Math.Max(0, beast.Cap.Strands - beast.Stored.Strands);
            var absorbed = Math.Min(eaten.Strands, room);
            if (absorbed > 0)
            {
                beast.Grow(Qi.Of(absorbed));
                _ledger.RecordTransfer(Tick, target.LedgerName, "游兽", Qi.Of(absorbed));
            }
            var overflow = Qi.Of(eaten.Strands - absorbed);
            if (overflow.IsPositive)
            {
                _wallet.Receive(overflow);
                _ledger.RecordDeposit(Tick, target.LedgerName, overflow);
            }
            if (stonesLeft > 0 || pillsLeft.Count > 0)
            {
                // 死则袋律：袋挂兽身——兽已有袋则**并袋**（旧袋内容不灭——一物不凭空消失）
                var old = beast.CarriedBag;
                var mergedStones = (old?.Stones ?? 0) + stonesLeft;
                var mergedPills = new List<Pill>(old?.Pills ?? Array.Empty<Pill>());
                mergedPills.AddRange(pillsLeft);
                beast.CarriedBag = new DeathBag(old?.Owner ?? target.Id, "", mergedStones, mergedPills,
                    (old?.PillQi ?? 0) + pillsLeft.Sum(p => p.Qi.Strands), int.MaxValue);
                _events.Add(new DeathBagLicked(Tick, target.Id, stonesLeft, pillsLeft.Count));
            }
            _events.Add(new WildsCultivatorDevoured(Tick, target.Id, beast.Grade, Qi.Of(absorbed), overflow, stonesLeft));
        }
        beast.AttackCooldown = _rules.BeastAttackCooldownTicks; // 袭后饱食冷却
    }

    private void BeastArrives(WildsCarrier beast, Qi qi, bool openingWave)
    {
        var actual = Qi.Min(qi, _wallet.Balance);
        if (actual.IsPositive)
        {
            _wallet.Withdraw(actual);
            beast.Grow(actual);
            _ledger.RecordDraw(Tick, "游兽", actual);
        }
        _beasts.Add(beast);
        beast.AttackCooldown = 1; // 荒·二：兽至一息窥地——初至不袭、次息方动（否则互保之地兽到即死于自卫，猎户永不见活兽）
        _events.Add(new WildsBeastArrived(Tick, beast.Grade, actual, openingWave));
    }

    /// <summary>
    /// 兽袭当前最弱的人。胜负只看实力：人＝灵气＋修为＋凡体血气，兽＝蕴灵（凶性）。
    /// 兽越强，人越必须修炼——这条威胁就是修炼与功法需求（后续规则）的引擎。
    /// </summary>
    private void AttackWeakest(WildsCarrier beast, bool localScope)
    {
        Cultivator? weakest = null;
        long weakestPower = long.MaxValue;
        foreach (var m in _mortals)
        {
            if (localScope && LocationOf(m) != beast.Location) continue; // 地点口径：兽只袭本地人
            var power = PowerOf(m);
            if (power < weakestPower)
            {
                weakestPower = power;
                weakest = m;
            }
        }
        if (weakest == null) return;
        AttackTarget(beast, weakest);
    }

    private void SlowIntake(WildsCarrier herb, long microPerTick)
    {
        var want = herb.AccumulateIntake(microPerTick);
        if (want <= 0) return;
        var room = herb.Cap.Strands - herb.Stored.Strands;
        if (room <= 0) return;
        var give = Math.Min(Math.Min(want, room), _wallet.Balance.Strands);
        if (give <= 0) return;
        _wallet.Withdraw(Qi.Of(give));
        herb.Grow(Qi.Of(give));
        _ledger.RecordDraw(Tick, "野草", Qi.Of(give));
    }

    /// <summary>野外品阶分布：下品为主，中品渐少，上品偶见（70% / 25% / 5%）。</summary>
    private int RollWildGrade()
    {
        var roll = _rng.NextLong(1, 100);
        return roll <= 70 ? 0 : roll <= 95 ? 1 : 2;
    }

    public FieldAudit Audit()
    {
        DrainMarketsCraftWaste(); // 审计前：结算挂账废料归天（任何时点核账都平——九拍手艺学费）
        long herbHold = 0;
        foreach (var h in _herbs) herbHold += h.Stored.Strands;
        long beastHold = 0;
        foreach (var b in _beasts)
        {
            beastHold += b.Stored.Strands;
            if (b.CarriedBag is { } licked) beastHold += licked.Stones * StoneSealedQi + licked.PillQi; // 兽舔袋——袋是躺着的载体（挂兽身）
        }
        long mortalHold = 0;
        foreach (var m in _mortals)
        {
            mortalHold += m.Qi.Strands + m.Invested.Strands + m.Digesting.Strands; // 蕴藏药力占盘
            mortalHold += m.BannerQi.Strands + m.SoulBannerQi.Strands; // 万魂幡中残魂残灵＋幡身灵气——载体占盘（不增一缕）
            mortalHold += m.BrushQi.Strands;  // 符笔之灵气——工具实物占盘（一支终身可用；人亡归天）
            foreach (var pill in m.Pills) mortalHold += pill.Qi.Strands; // 随身丹——载体占盘
            mortalHold += m.Stones * StoneSealedQi; // 随身灵石——每枚封灵 1 缕（灵石是载体，占盘）
        }
        // 常设坊市：收的货（坊市本质是修士——粮仓＋丹架＋钱库存石计入市持有）
        long granaryHold = 0;
        foreach (var mkt in _markets.Values)
        {
            granaryHold += mkt.Granary.Strands;
            foreach (var pill in mkt.PillShelf) granaryHold += pill.Qi.Strands; // 丹架——成品亦载体
            granaryHold += mkt.TalismanWasteStrands; // 绘符失败封存废符残气——耗损载体占盘（不回天地钱包）
            granaryHold += mkt.StoneStock * StoneSealedQi; // 市的钱库存石——每枚封灵 1（石是载体，占盘）
        }
        // 死则袋律：地面袋是第四格口袋（袋内封灵计入载体持有——袋是躺着的载体）
        long bagHold = 0;
        foreach (var bag in _bags) bagHold += bag.Stones * StoneSealedQi + bag.PillQi;
        // 产：田株蕴灵＋洞内工石封灵（生长期不吸灵——但占盘，与野草同族）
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

/// <summary>劫修拦路结果：是否成事、劫修是否得手、所夺灵石/丹药数；Warded＝被苦主灵符挡下（空手而退）。</summary>
public sealed record RobberyResult(bool Resolved, bool RobberWon, int StonesLooted, int PillsLooted, bool Warded = false)
{
    public static RobberyResult None => new(false, false, 0, 0);
}

/// <summary>
/// 死则袋律：地面储物袋（第四格口袋——袋内封灵计入载体持有，袋是躺着的载体）。
/// 坐化袋落倒计时（归零消散全额归还钱包）；兽舔袋不计时（挂兽身——毙兽者连袋尽得）。
/// </summary>
public sealed class DeathBag
{
    public CultivatorId Owner { get; }
    public string Location { get; }
    public int Stones { get; }
    public IReadOnlyList<Pill> Pills { get; }
    public long PillQi { get; }
    internal int Countdown { get; set; }

    internal DeathBag(CultivatorId owner, string location, int stones, IReadOnlyList<Pill> pills,
        long pillQi, int countdown)
    {
        Owner = owner;
        Location = location;
        Stones = stones;
        Pills = pills;
        PillQi = pillQi;
        Countdown = countdown;
    }
}
