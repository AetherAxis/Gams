using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;

namespace QiCycle.Domain.Wilds;

/// <summary>
/// 阶梯七「荒野垦殖」（DESIGN.md 2.16，2026-12-22 拍板：从零重立，逐条设定）总规则：
/// 撤掉预设区划（村/镇/市留给将来涌现）与每息自动吐纳——天地只是一潭沉睡的灵气
/// （唯一钱包），一切显性产出都是劳动的结果。
///
/// 荒·一【野草自生】（2026-12-22 拍板「荒野留灵草，冷启动用」）：
/// 散生灵草慢自生（一息两缕）、限株封顶——野采是活路，不是主路。
/// 荒·二【饿兽上门 · 游兽噬人】（2026-12-22 拍板「荒野留灵兽，灵兽会攻击人类，
/// 逼人修炼、买功法」）：冷启动第一息必至一头饿兽（自走棋野怪波——上门被打死，
/// 蕴灵归人为冷启动首笔进项）；之后灵兽游荡而来、主动袭人——威胁催生修炼的需求。
/// 政·一【首领承威】（2026-12-23 拍板「兽波额外一头冲首领」）：有首领的地点，
/// 每次兽波额外多来一头直冲首领的兽——位子是实的：领功法之权，也顶更强的兽祸；
/// 兽冲首领看的是位子不是实力（被冲者恒为在位首领），胜负仍只看实力。
/// 挑战（政·二）：同地点决斗，实力高者胜——败者身亡，随身灵气＋修为尽数归胜者
/// （胜者装不下则溢出归还钱包），不添一缕。
/// </summary>
public sealed record WildsRules(
    int HerbSproutEveryTicks = 24,
    int MaxWildHerbs = 3,
    long WildHerbIntakePerTick = 2,
    long FirstBeastAtTick = 1,
    long FirstBeastQi = 3,
    int BeastArriveEveryTicks = 40,
    int MaxWildBeasts = 2,
    long WanderingBeastQiMin = 20,
    long WanderingBeastQiMax = 120,
    int BeastAttackCooldownTicks = 30,
    long MortalBloodPower = 5,
    long ChiefHuntQiMin = 80,
    long ChiefHuntQiMax = 240)
{
    public static WildsRules Standard => new();
}

/// <summary>
/// 荒野载体（一株野草 / 一头游兽）——蕴灵容器，上限按三品总表。
/// 草慢吸灵（荒·一）；兽不吐纳，只是荒野里的蕴灵行走者（荒·二）。
/// </summary>
public sealed class WildsCarrier
{
    private long _carryMicro;

    public bool IsHerb { get; }
    public int Grade { get; }
    public Qi Stored { get; private set; }
    public Qi Cap => Qi.Of(GradeRules.CarrierCap(Grade));

    /// <summary>袭击冷却（息）——兽专用，草恒 0。</summary>
    internal int AttackCooldown { get; set; }

    /// <summary>冲首领的兽记着要冲的人（政·一——冲的是位子；人亡则退回袭最弱）。</summary>
    internal CultivatorId? HuntTarget { get; set; }

    internal WildsCarrier(bool isHerb, int grade)
    {
        IsHerb = isHerb;
        Grade = GradeRules.Clamp(grade);
    }

    internal long AccumulateIntake(long microPerTick)
    {
        _carryMicro += microPerTick;
        var whole = _carryMicro / Qi.MicroPerStrand;
        _carryMicro %= Qi.MicroPerStrand;
        return whole;
    }

    internal void Grow(Qi amount) => Stored += amount;

    internal Qi TakeAll()
    {
        var stored = Stored;
        Stored = Qi.Zero;
        return stored;
    }
}

/// <summary>聚落名分（政·一：名分跟随功能，跟着人走——不预设、不占账）。
/// 村长 / 镇长 / 市长同构——镇·一立镇长、市·一立市长（政·三「一级首领一级市」的逐级落地）。</summary>
public enum ChiefKind
{
    None = 0,
    VillageChief = 1,
    TownMayor = 2,
    CityLord = 3,
}

/// <summary>
/// 聚落名分册（政·一/政·二，2026-12-23 拍板「村长自带功法权」）——
/// 地点是事实存在，聚落自然形成，名分不占灵气账、不是灵气载体：
///   • <see cref="Claim"/>：人人都可自立为村长（谁都可以当——位子不认实力只认口气）；
///   • <see cref="Challenge"/>：同地点决斗挑战在位者，实力高者胜——败者身亡，
///     随身灵气＋修为尽数归胜者（装不下的溢出归还钱包），一缕不生不灭；
///   • 功法权是村子「自带的」：有了村长，村子就有功法可售（政·一之权，
///     知识不入灵气账——灵石枚数账对接传承目录，后续规则）。
/// </summary>
public sealed class SettlementRegistry
{
    private readonly Dictionary<string, ChiefSeat> _seats = new(StringComparer.Ordinal);

    /// <summary>某地的名分座（无册则空座）。</summary>
    public ChiefSeat SeatOf(string location)
        => _seats.TryGetValue(location, out var s) ? s : new ChiefSeat(ChiefKind.None, null);

    /// <summary>某地在位首领的编号（未设位则 null）。</summary>
    public CultivatorId? ChiefOf(string location) => SeatOf(location).Chief;

    /// <summary>某人在某地是否在位。</summary>
    public bool IsChief(string location, CultivatorId who)
        => _seats.TryGetValue(location, out var s) && s.HasChief && s.Chief == who;

    /// <summary>自立为王：村子的名分「自带」——谁都可以当，位子立刻生效。
    /// 镇·一：镇长同构（ClaimMayor——位子自带，谁都可以当）。</summary>
    public ChiefSeat Claim(string location, CultivatorId who)
    {
        var seat = new ChiefSeat(ChiefKind.VillageChief, who);
        _seats[location] = seat;
        return seat;
    }

    /// <summary>镇·一：自立为镇长——位子自带，谁都可以当（与村长同构，名分是镇型）。</summary>
    public ChiefSeat ClaimMayor(string location, CultivatorId who)
    {
        var seat = new ChiefSeat(ChiefKind.TownMayor, who);
        _seats[location] = seat;
        return seat;
    }

    /// <summary>市·一：自立为市长——位子自带，谁都可以当（与村长/镇长同构，名分是市型）。</summary>
    public ChiefSeat ClaimCity(string location, CultivatorId who)
    {
        var seat = new ChiefSeat(ChiefKind.CityLord, who);
        _seats[location] = seat;
        return seat;
    }

    /// <summary>同地点决斗挑战（政·二）：实力高者胜——败者身亡，随身全数归胜者。
    /// 聚合根（WildsWorld）负责走账与除名；本册只裁决位子归属（村长/镇长同席异座）。
    /// 返回胜者编号；败者 ID 与战利品由事件带出。</summary>
    public CultivatorId Challenge(string location, CultivatorId challenger, CultivatorId chief,
        long challengerPower, long chiefPower)
    {
        var winner = challengerPower >= chiefPower ? challenger : chief;
        if (winner == challenger)
        {
            var kind = _seats.TryGetValue(location, out var s) ? s.Kind : ChiefKind.VillageChief;
            _seats[location] = new ChiefSeat(kind, challenger); // 名分种类不变——换的是人
        }
        return winner;
    }

    /// <summary>首领亡故（被兽噬/坐化）：位子悬空——村子回归无主，谁都可以再当。</summary>
    public void Vacate(string location, CultivatorId who)
    {
        if (_seats.TryGetValue(location, out var s) && s.HasChief && s.Chief == who)
            _seats[location] = s with { Chief = null };
    }

    /// <summary>全部名分座快照（聚合根兽波冲首领用）。</summary>
    public IReadOnlyDictionary<string, ChiefSeat> Seats() => _seats;

    /// <summary>某人是否在任一地点在位；在则报出地名。</summary>
    public bool IsChiefAt(Cultivator who, out string location)
    {
        foreach (var (loc, s) in _seats)
        {
            if (s.HasChief && s.Chief == who.Id) { location = loc; return true; }
        }
        location = "";
        return false;
    }
}

/// <summary>聚落名分的在位记录（kind ＋ 人在——无人在即悬空）。</summary>
public sealed record ChiefSeat(ChiefKind Kind, CultivatorId? Chief)
{
    public bool HasChief => Chief is not null;
}

/// <summary>
/// 政·五【首领即坊市 · 供养走交易 · 田契】规则参数（2026-12-23 拍板）：
///   • **功法不随位子白给**（2026-12-23 拍板「把村长有功法的这个功能去掉」）——书架空架开张，
///     知识进入世界的唯一来路是**涌现**（节点待拍板）：悟出者经 <see cref="ChiefMarket.StockManual"/>
///     上架售诀（价由上架书自带），买卖换手机制照旧；
///   • 田契价（政·四地归村长——买地才有耕种权）：一块田契 20 石；
///   • 供养走交易（政·三）：村民买功法/买田契的对价就是供养——不立税、不强制。
/// </summary>
public sealed record ChiefMarketRules(
    int LandDeedStonePrice = 20)
{
    public static ChiefMarketRules Standard => new();
}

/// <summary>坊市功法书（孤本——一人一本，卖出即易主）。知识不入灵气账——只有灵石枚数账在动；
/// 价随书走由上架者自带（位子不再白给书，原价目 10/30/120 石作废——涌现时由悟出者自定）。
/// Stocker：上架者——挂上了就挂上了（2026-12-23 拍板「书不随人灭……这样的话，知识永远不会灭」）：
/// 在世成交对价**点对点归他**（市不经手）；人殁则书**留架**（对价权随人灭——Stocker 置空），
/// 此后成交对价**归死亡那条线＝回收**（入坊市库存，政·三口径——不归任何活人）。
/// 知识永不灭：书在架上，谁攒够对价谁学。</summary>
public sealed record ChiefManual(string Name, int StonePrice, Cultivator? Stocker = null)
{
    /// <summary>吐纳诀名（修·一硬前置——无诀不炼：诀不在手，攒满也不掷）。</summary>
    public const string BreathingName = "吐纳诀";
}

/// <summary>功法求购单（喊价——「我要诀，出这个价」）：纯意向不锁金（石在挂买人身上，
/// 成交那一刻才付）；一人一诀一单（重挂即换价）。悟出者一上架，来单对扫——
/// 没悟出来前，世上一直有人求购（2026-12-23 拍板）。</summary>
public sealed class ManualBuyOrder
{
    public required Cultivator Buyer { get; init; }
    public required int BidStones { get; set; }   // 喊价（枚——孤本按本计，一本一价）
}

/// <summary>
/// 涌·一【痛点生技艺】四业四诀（2026-12-23 拍板：「矿死人→阵法、被妖兽杀→炼器、
/// 灵田→灵农、练气三层卡→炼丹——这样到练气4层时4个职业就都涌现出来了」）。
/// 知识不白给（功法不随位子、书架空架）——技艺进世界的唯一来路是**痛点显形，谁疼谁悟**：
/// 悟出记一人名册（一人独得，扩散靠上架售诀/传授），一技一悟（首次触发，之后不再生）。
/// </summary>
public static class EmergenceCatalog
{
    /// <summary>灵农诀：灵田之苦（一年才一熟——产出慢）。首次丰收时**收获者**悟——实效已落地（季长 12→8，年化 ×1.5）。</summary>
    public const string FarmingManual = "灵农诀";

    /// <summary>护矿阵（低阶阵法）：矿上死人、灵石遗落。首次带石殒命时**持石最多的幸存者**悟（石最悬的人）——布阵安全挖矿，实效待落。</summary>
    public const string MineGuardArray = "护矿阵";

    /// <summary>炼器诀：人被妖兽杀。首次兽杀人时**最强幸存者**悟（扛事的人找武器）——铸法器与兽斗，实效待落。</summary>
    public const string SmithingManual = "炼器诀";

    /// <summary>凝元丹方：练气三层卡住（层段折扣——灵稻半效显形，中期无饭）。**首个到三层者本人**悟——丹谱已落地（一味碧穗参成凝元丹），无方不炼门槛待接。</summary>
    public const string Tier1PillRecipe = "凝元丹方";

    /// <summary>吐纳诀：气满压不成修（攒满本层需求却压不动——无诀不炼的封门之疼）。
    /// 世上第一个气满者**本人**悟（憋出——谁满谁疼谁悟，悟出即解封）；
    /// 一技一悟：此后气满者再无涌现，后来者只能靠交易（孤本/受业）得诀。</summary>
    public const string BreathingManual = "吐纳诀";
}

/// <summary>
/// 田契（政·四：耕种权——名分，不是灵气载体，不入灵气账）。
/// 契随位走：村长易主，田契权随位子走（<see cref="ChiefMarket.ClearDeeds"/>——新村长重新分配）。
/// </summary>
public sealed record LandDeed(CultivatorId Holder, long IssuedTick);

/// <summary>
/// 挂卖单（喊价——「我有货，这个价卖」）：**纯意向，不锁货不锁金**（知识不是灵气、
/// 意向不入任何账）；货还在挂单人身上，成交那一刻才点对点易主（撮合见 WildsWorld——
/// 来人对扫，按先挂方价格结算）。挂单人殁则意向作废单消（货随死亡结算走，零残留）。
/// </summary>
public sealed class SellOrder
{
    public required Cultivator Seller { get; init; }
    public long Strands { get; set; }            // 喊卖量（成交递减；实有不足按实有收缩）
    public required double PricePerStrand { get; init; }
}

/// <summary>挂买单（喊价——「我要货，这个价收」）：纯意向同上；石在挂买人身上，
/// 成交那一刻才付（石不够这笔就跳过——口头喊价、成交时验货付钱）。</summary>
public sealed class BuyOrder
{
    public required Cultivator Buyer { get; init; }
    public long Strands { get; set; }            // 喊收量（成交递减）
    public required double PricePerStrand { get; init; }
}

/// <summary>
/// 首领坊市（政·三/政·四/政·五）——村长的市：卖功法（政·一——**空架开张**：功法不随位子
/// 白给，悟出者经 <see cref="StockManual"/> 上架售诀）、卖田契（政·四）、
/// 收村民的货（供养走交易——村民卖收成，对价是村长的灵石，即供养的回流形态）。
/// 两格库房：灵石库存（枚——村长卖功法/田契攒下的「钱」）与粮仓（缕——收来的货，
/// **按品种分仓**：杂货默认仓＋三味药各自成仓，镇·炼制按味取料）。
/// 坊市计入村长持有（DESIGN.md 2.2：坊市本质是修士——村长的库存就是村长的身家）。
/// 账：买功法/买田契是「村民灵石 → 坊市库存」（枚数账换手，灵气账不动一缕）；
/// 卖货是「坊市库存 → 村民」＋「货 → 粮仓」对价两笔皆平；没有征收环节——全是自愿交易。
/// </summary>
public sealed class ChiefMarket
{
    /// <summary>默认仓（无品种之货——粮、杂产走此仓；镇·二旧账不变）。</summary>
    public const string MiscCrop = "杂货";

    private readonly List<ChiefManual> _shelf;
    private readonly Dictionary<long, List<LandDeed>> _deeds = new(); // 修士编号 → 名下田契
    private readonly Dictionary<string, long> _granary = new(); // 品种 → 缕（分仓收货）
    private readonly List<Pill> _pillShelf = new();             // 丹架（镇·炼制成品——市持有）
    private readonly Dictionary<string, List<SellOrder>> _sellBook = new(); // 品种 → 卖单（喊价意向）
    private readonly Dictionary<string, List<BuyOrder>> _buyBook = new();  // 品种 → 买单（喊价意向）
    private readonly Dictionary<string, List<ManualBuyOrder>> _manualBuyBook = new(); // 诀名 → 求购单（求购在先——没悟出来前就一直有人求购）

    /// <summary>某品种的卖单簿（喊价意向——价升序由撮合方扫，簿本身按挂单次序）。</summary>
    public IReadOnlyList<SellOrder> SellOrdersOf(string crop)
        => _sellBook.TryGetValue(crop, out var list) ? list : Array.Empty<SellOrder>();

    /// <summary>某诀的求购簿（纯意向——成交那一刻才付）。</summary>
    public IReadOnlyList<ManualBuyOrder> ManualBuyOrdersOf(string manualName)
        => _manualBuyBook.TryGetValue(manualName, out var list) ? list : Array.Empty<ManualBuyOrder>();

    /// <summary>某品种的买单簿（喊价意向）。</summary>
    public IReadOnlyList<BuyOrder> BuyOrdersOf(string crop)
        => _buyBook.TryGetValue(crop, out var list) ? list : Array.Empty<BuyOrder>();

    /// <summary>挂卖单上簿（意向——不锁货：货还在卖家身上，成交才易主）。</summary>
    internal void PlaceSellOrder(SellOrder order, string crop)
    {
        if (order.Strands <= 0) return;
        if (!_sellBook.TryGetValue(crop, out var list)) _sellBook[crop] = list = new();
        list.Add(order);
    }

    /// <summary>挂买单上簿（意向——不锁金：石还在买家身上，成交才付）。</summary>
    internal void PlaceBuyOrder(BuyOrder order, string crop)
    {
        if (order.Strands <= 0) return;
        if (!_buyBook.TryGetValue(crop, out var list)) _buyBook[crop] = list = new();
        list.Add(order);
    }

    /// <summary>功法求购单上簿/换价（意向——不锁金；一人一诀一单：先撤旧单再上新）。</summary>
    internal void PlaceManualBuyOrder(ManualBuyOrder order, string manualName)
    {
        if (!_manualBuyBook.TryGetValue(manualName, out var list)) _manualBuyBook[manualName] = list = new();
        list.RemoveAll(o => o.Buyer == order.Buyer); // 重挂即换价
        list.Add(order);
    }

    /// <summary>撮合方删求购单。</summary>
    internal void RemoveManualBuyOrder(ManualBuyOrder order, string manualName)
    {
        if (_manualBuyBook.TryGetValue(manualName, out var list)) list.Remove(order);
    }

    /// <summary>清掉某人的全部挂单（意向作废——人殁/位子易主时市随人清；货与石都没动过，零残留）；
    /// 同时**孤本归市**：人殁上架者的对价权随人灭（书留市上——对价改入坊市库存，政·三口径）。</summary>
    internal void RemoveOrdersOf(Cultivator mortal)
    {
        foreach (var list in _sellBook.Values) list.RemoveAll(o => o.Seller == mortal);
        foreach (var list in _buyBook.Values) list.RemoveAll(o => o.Buyer == mortal);
        foreach (var list in _manualBuyBook.Values) list.RemoveAll(o => o.Buyer == mortal);
        for (var i = _shelf.Count - 1; i >= 0; i--) // 挂上了就挂上了——人殁书留架（2026-12-23 拍板）
            if (ReferenceEquals(_shelf[i].Stocker, mortal))
                _shelf[i] = _shelf[i] with { Stocker = null }; // 对价权随人灭——此后成交对价回收
    }

    /// <summary>撮合方删单（跳过的死单/空单——意向作废）。</summary>
    internal void RemoveSellOrder(SellOrder order, string crop)
    {
        if (_sellBook.TryGetValue(crop, out var list)) list.Remove(order);
    }

    /// <summary>撮合方删单（跳过的死单/空单——意向作废）。</summary>
    internal void RemoveBuyOrder(BuyOrder order, string crop)
    {
        if (_buyBook.TryGetValue(crop, out var list)) list.Remove(order);
    }

    public string Location { get; }
    public ChiefMarketRules Rules { get; private set; }
    public int StoneStock { get; private set; }
    public IReadOnlyList<ChiefManual> Shelf => _shelf;
    public long ManualsSoldTotal { get; private set; }
    public long DeedsIssuedTotal { get; private set; }
    public long PillsCraftedTotal { get; private set; }

    /// <summary>粮仓合计（各品种仓之和——读数向后兼容；分仓见 <see cref="GranaryOf"/>）。</summary>
    public Qi Granary => Qi.Of(_granary.Values.Sum());

    /// <summary>某品种仓的持有（镇·炼制按味取料：碧穗参/垂柳芝/寒泉莲各自成仓）。</summary>
    public Qi GranaryOf(string crop) => Qi.Of(_granary.TryGetValue(crop, out var v) ? v : 0);

    /// <summary>丹架（成品丹待售——蕴灵计入市持有：坊市本质是修士）。</summary>
    public IReadOnlyList<Pill> PillShelf => _pillShelf;

    public ChiefMarket(string location, ChiefMarketRules? rules = null)
    {
        Location = location;
        Rules = rules ?? ChiefMarketRules.Standard;
        _shelf = new List<ChiefManual>(); // 空架开张——功法不随位子白给（涌现者上架售诀）
    }

    /// <summary>市随位开：村长在位即有市（聚合根在 Claim 时调用）。架上书是市持的知识——
    /// 位子易手不灭（与库存同性命：位子在市就在书就在）。</summary>
    internal void OpenFor(ChiefMarketRules? rules = null)
    {
        if (rules != null && !ReferenceEquals(Rules, rules)) Rules = rules;
    }

    /// <summary>
    /// 功法上架（政·一撤白给后的知识入口——**涌现的落点**）：悟出者把诀摆上书架售，
    /// 价随书走。买诀（BuyManual）照旧——灵石枚数换手、习得记买家名册。
    /// 一书一位：同名不再重复上架。
    /// </summary>
    public void StockManual(ChiefManual book)
    {
        if (_shelf.Any(b => b.Name == book.Name)) return;
        _shelf.Add(book);
    }

    /// <summary>市·六：在架者撤架（收回孤本——降价重挂的前置；一书一位故改价＝撤架再上）。
    /// 对价权在人在架时：只有架上书的 stocker 本人可撤；人殁后书留架（Stocker 空——
    /// 挂上了就挂上了），无主书无人可撤，价定格等买主一口价直取。非本人或架上无此书则不成。</summary>
    public bool WithdrawManual(Cultivator stocker, string manualName)
    {
        var book = _shelf.FirstOrDefault(b => b.Name == manualName);
        if (book == null || !ReferenceEquals(book.Stocker, stocker)) return false;
        _shelf.Remove(book);
        return true;
    }

    /// <summary>
    /// 政·一/政·五：村民买功法——**孤本制**（2026-12-23 拍板「学会了就可以卖掉。一个人只能
    /// 卖一份。卖了它就没有了」）：书是孤本，一人一本——卖出即易主（当场过户），**架上
    /// 再无此书**（没有第二份）；**习得永在**（学会不会忘——名册不随书走）。买者日后可
    /// 转手再上架（孤本流转——一次一手，线性扩散）。**对价点对点归在世上架者**（市六
    /// 口径——市不碰钱不经手书）；人殁书留架（2026-12-23 拍板「挂上了就挂上了」——
    /// 知识永远不会灭），此后成交对价**归死亡那条线＝回收**（入坊市库存，政·三口径）；
    /// 知识不入任何灵气账，习得记入买家功法名册（灵农诀在手，种田真的变快）。
    /// 无此书或灵石不足则整笔不成。
    /// </summary>
    public bool BuyManual(Cultivator buyer, string manualName)
    {
        var book = _shelf.FirstOrDefault(b => b.Name == manualName);
        return book != null && SellShelfManual(buyer, manualName, book.StonePrice); // 一口价直取——按架上书价
    }

    /// <summary>架上孤本成交原语（撮合双方共用）：按成交价结算——**点对点归在世上架者**；
    /// 上架者已殁（书留架、Stocker 空）则对价**归死亡那条线＝回收**（入坊市库存——政·三
    /// 口径，不归任何活人）。孤本卖出即易主（架上再无此书）、习得永在（名册不随书走）。
    /// 付不起整笔不成。</summary>
    internal bool SellShelfManual(Cultivator buyer, string manualName, int stones)
    {
        var book = _shelf.FirstOrDefault(b => b.Name == manualName);
        if (book == null || buyer.Stones < stones) return false;
        buyer.SpendStones(stones);
        if (book.Stocker != null) book.Stocker.ReceiveStones(stones); // 点对点——悟者得利（市不经手）
        else StoneStock += stones;                                    // 人殁书留架——对价回收（死亡那条线）
        ManualsSoldTotal++;
        _shelf.Remove(book);          // 孤本卖出即易主——架上再无此书（一人一本，卖了就没）
        buyer.LearnManual(book.Name); // 习得永在（名册不随书走——学会不会忘）
        return true;
    }

    /// <summary>
    /// 政·四：村民从村长那里买地——对价灵石入坊市库存，田契记在买主名下。
    /// 无契不种（垦·一播种的前置由此核）。
    /// </summary>
    public LandDeed BuyLandDeed(Cultivator buyer, long tick)
    {
        if (buyer.Stones < Rules.LandDeedStonePrice)
            throw new InvalidOperationException("灵石不足——地契不是白给的");
        buyer.SpendStones(Rules.LandDeedStonePrice);
        StoneStock += Rules.LandDeedStonePrice;
        var deed = new LandDeed(buyer.Id, tick);
        if (!_deeds.TryGetValue(buyer.Id.Serial, out var list)) _deeds[buyer.Id.Serial] = list = new List<LandDeed>();
        list.Add(deed);
        DeedsIssuedTotal++;
        return deed;
    }

    /// <summary>某人在此地名下田契数（垦·一无契不种的前置核验口）。</summary>
    public int DeedCount(Cultivator holder)
        => _deeds.TryGetValue(holder.Id.Serial, out var list) ? list.Count : 0;

    /// <summary>用掉一张田契（播种占田——契是耕种权，种一块占一张）。</summary>
    public bool ConsumeDeed(Cultivator holder)
    {
        if (!_deeds.TryGetValue(holder.Id.Serial, out var list) || list.Count == 0) return false;
        list.RemoveAt(list.Count - 1);
        return true;
    }

    /// <summary>
    /// 政·三：村民向村长的市卖货（供养走交易——卖收成，村长以灵石付对价）。
    /// <paramref name="crop"/> 品种入对应仓（三味药各村各仓——合炼按味取料）。
    /// 库存不足则只收装得下的部分（现实约束：村长的钱袋有限）。
    /// 返回实收灵气（入粮仓）与实付灵石。
    /// </summary>
    public (Qi Received, int PaidStones) SellGoods(Cultivator seller, Qi goods, double stonesPerStrand,
        string crop = MiscCrop)
    {
        if (!goods.IsPositive || stonesPerStrand <= 0) return (Qi.Zero, 0);
        var goodsStrands = goods.Strands;
        var affordable = Math.Min(goodsStrands, (long)(StoneStock / stonesPerStrand));
        if (affordable <= 0) return (Qi.Zero, 0); // 村长的钱袋见底——货留在卖家身上，下次再卖
        var taken = Qi.Of(affordable);
        seller.Spend(taken);           // 货从卖家身上易主（聚合根账本记易主）
        _granary[crop] = (_granary.TryGetValue(crop, out var v) ? v : 0) + affordable; // 入村长的粮仓
        var paid = (int)(affordable * stonesPerStrand);
        StoneStock -= paid;
        seller.ReceiveStones(paid);    // 对价灵石归卖家——供养的回流形态
        return (taken, paid);
    }

    /// <summary>
    /// 政·三·补半环：村长的市**卖货**（市 → 人——灵石换货）。收货是「人 → 市」（供养回流），
    /// 卖货是回程——**矿工铸石买粮修炼、粮石对流，村里的经济才成环**（2026-12-23 拍板
    /// 「挖矿的人需要灵稻修炼——就经济流通起来了」）。钳三方：粮仓（有货才卖）、
    /// 买家石（买得起多少卖多少）、求购量；品种出对应仓。返回实得灵气（入买家体内）与实付灵石。
    /// 价口径与收货同参（stonesPerStrand：一缕几石；平价即封灵 1:100 → 0.01）。
    /// </summary>
    public (Qi Sold, int PaidStones) BuyGoods(Cultivator buyer, Qi want, double stonesPerStrand,
        string crop = MiscCrop)
    {
        if (!want.IsPositive || stonesPerStrand <= 0) return (Qi.Zero, 0);
        var stock = _granary.TryGetValue(crop, out var v) ? v : 0;
        if (stock <= 0) return (Qi.Zero, 0); // 粮仓空——无货可卖
        var affordable = Math.Min(Math.Min(want.Strands, stock),
            (long)(buyer.Stones / stonesPerStrand));
        if (affordable <= 0) return (Qi.Zero, 0); // 买家的石不够——整笔不成
        var sold = Qi.Of(affordable);
        _granary[crop] = stock - affordable; // 出粮仓
        buyer.Receive(sold);                 // 货易主归买家（入体灵气——买粮为修炼）
        var paid = (int)(affordable * stonesPerStrand);
        buyer.SpendStones(paid);
        StoneStock += paid;                  // 石入村长的钱袋——收付两清
        return (sold, paid);
    }

    /// <summary>契随位走：村长易主，田契权随位子走——新村长重新分配（旧契全部作废）。</summary>
    public void ClearDeeds() => _deeds.Clear();

    /// <summary>政·五：政·三测试编排——村长的市凭空入石（枚数账体外守恒，不涉灵气账）。</summary>
    public void ReceiveStonesForTest(int count) => StoneStock += count;

    /// <summary>镇·二测试造局——货白送入仓（绕开卖方对价，只造库存；灵气账仍要来路正）。</summary>
    internal void DonateGoodsForTest(Qi goods, string crop = MiscCrop)
        => _granary[crop] = (_granary.TryGetValue(crop, out var v) ? v : 0) + goods.Strands;

    /// <summary>镇·二：从粮仓出货（上行交易——按品种仓出货；实取 = min(cap, 该品种持有)）。</summary>
    internal Qi PullGranary(Qi cap, string crop = MiscCrop)
    {
        if (!_granary.TryGetValue(crop, out var hold) || hold <= 0) return Qi.Zero;
        var give = Math.Min(cap.Strands, hold);
        _granary[crop] = hold - give;
        return Qi.Of(give);
    }

    /// <summary>镇·二：收货付石（对价下行——库存支付，调用方已验足额）。</summary>
    internal void PayStonesForGoods(int stones) => StoneStock -= stones;

    /// <summary>镇·二：收货入仓（货上行入镇的粮仓——按品种归仓）。</summary>
    internal void ReceiveGranary(Qi amount, string crop = MiscCrop)
        => _granary[crop] = (_granary.TryGetValue(crop, out var v) ? v : 0) + amount.Strands;

    /// <summary>村长的身家（坊市库存——计入村长持有；DESIGN.md 2.2 坊市本质是修士）。</summary>
    public long Holdings => StoneStock;

    /// <summary>
    /// 镇·炼制【丹房 · 三味合炼】：三味各扣一料，合成一粒筑基丹——
    /// 丹蕴灵＝三味之和（**加工守恒不增一缕**：丹是包装，附加值在形态不在灵气——
    /// 生药吃下只转化一半，丹吃下全额可得）。缺一味则不成丹（一味难成丹——
    /// 药村三味分流各地的意义就在这）。丹上成品架：市持有（坊市本质是修士）。
    /// </summary>
    public Pill? CraftPill(AlchemyRules? rules = null)
    {
        var r = rules ?? AlchemyRules.Standard;
        return CraftPill(r.PillName, rules);
    }

    /// <summary>
    /// 镇·炼制【丹房 · 丹谱按方】（2026-12-23 拍板「每一层有对应的丹药……丹师才有对应的工作」）：
    /// **药味数＝丹阶**——一味成小丹、二味成中丹、三味合大门丹：
    ///   • 凝元丹（一阶）：碧穗参一味——**练气中期对口**（灵稻养不动中期）；
    ///   • 固元丹（二阶）：碧穗参＋垂柳芝二味——**练气后期对口**；
    ///   • 筑基丹（三阶·门丹）：三味齐——闯门钥匙（越级不折：药高于人全额）。
    /// 合炼守恒：丹蕴灵＝各味之和，加工不增一缕；缺味不成丹。丹上成品架。
    /// </summary>
    public Pill? CraftPill(string pillName, AlchemyRules? rules = null)
    {
        var r = rules ?? AlchemyRules.Standard;
        if (pillName == r.Tier1PillName) return CraftByRecipe(r, [r.FirstCrop], r.Tier1PillName, 1);
        if (pillName == r.Tier2PillName) return CraftByRecipe(r, [r.FirstCrop, r.SecondCrop], r.Tier2PillName, 2);
        if (pillName == r.PillName) return CraftByRecipe(r, [r.FirstCrop, r.SecondCrop, r.ThirdCrop], r.PillName, 3);
        return null; // 无此丹方
    }

    private Pill? CraftByRecipe(AlchemyRules r, string[] crops, string name, int grade)
    {
        foreach (var crop in crops)
            if (GranaryOf(crop).Strands < r.EachCropStrands) return null; // 缺味——不成丹
        foreach (var crop in crops) _granary[crop] -= r.EachCropStrands;
        var pill = new Pill(name, Qi.Of(r.EachCropStrands * crops.Length), grade);
        _pillShelf.Add(pill);
        PillsCraftedTotal++;
        return pill;
    }

    /// <summary>
    /// 买丹：灵石对价——丹蕴灵平价折石 × (1＋溢价)，整枚抹零（枚数账；价目待拍可调）。
    /// 丹易主归修士随身（丹架下架 → 修士丹格）。架上无此丹或石不足则整笔不成。
    /// </summary>
    public Pill? BuyPill(Cultivator buyer, string pillName, AlchemyRules? rules = null)
    {
        var r = rules ?? AlchemyRules.Standard;
        var index = _pillShelf.FindIndex(p => p.Name == pillName);
        if (index < 0) return null;
        var pill = _pillShelf[index];
        var price = (int)(pill.Qi.Strands * (100 + r.PillMarkupPercent) / (100L * r.StoneSealedQi));
        if (price <= 0 || buyer.Stones < price) return null;
        buyer.SpendStones(price);
        StoneStock += price;
        _pillShelf.RemoveAt(index);
        buyer.ReceivePill(pill); // 丹易主——修士随身携带
        return pill;
    }
}

/// <summary>
/// 镇·炼制【丹房 · 丹谱三品】规则参数（DESIGN 修士章「筑基灵药三味」，数值待拍可调）：
///   • 三味：碧穗参（青禾）·垂柳芝（柳溪）·寒泉莲（清泉）——**药味数＝丹阶**：
///     一味成小丹（凝元丹·一阶·中期对口）、二味成中丹（固元丹·二阶·后期对口）、
///     三味合大门丹（筑基丹·三阶·闯门钥匙）——丹师的产品梯度＝配料的复杂度；
///   • 合炼守恒：丹蕴灵＝各味蕴灵之和（加工不增一缕——丹是包装，附加值在形态不在灵气）；
///   • 丹价：蕴灵平价折石 × (1＋<see cref="PillMarkupPercent"/>)——高附加值（溢价默认 50%）。
/// </summary>
public sealed record AlchemyRules(
    string FirstCrop = "碧穗参",
    string SecondCrop = "垂柳芝",
    string ThirdCrop = "寒泉莲",
    long EachCropStrands = 100,
    string PillName = "筑基丹",
    string Tier1PillName = "凝元丹",
    string Tier2PillName = "固元丹",
    int PillMarkupPercent = 50,
    int StoneSealedQi = 100)
{
    public static AlchemyRules Standard => new();
}

/// <summary>
/// 镇·二【上行交易 · 镇长的市】规则参数（2026-12-23 拍板「镇长市同理」）：
///   • 镇长的市从村长的市**收货**（灵气缕——粮仓对粮仓），对价灵石下行（枚——库存对库存）；
///   • 收货价 <see cref="BuyPriceStonesPerStrand"/>：镇一缕出 2 石（村长的市收村民是 1 缕 1 石
///     ——镇加价收货，转手才有利差，上行链的运费与风险钱在这 1 石差价里）；
///   • 每轮收货至多 <see cref="TradeCapacityStrands"/> 缕（一船之量——镇的钱袋与车马有限）；
///   • 镇长的市的书架同政·五（功法权随位子——镇里也有功法可售）。
/// </summary>
public sealed record TownMarketRules(
    int BuyPriceStonesPerStrand = 2,
    int TradeCapacityStrands = 300)
{
    public static TownMarketRules Standard => new();
}

/// <summary>
/// 修【修炼与破境】规则参数（DESIGN 修士章，数值待拍可调）：
///   • 天梯：炼气 9 层 base160 / 筑基 3 层 base1900 / 金丹 3 层 base7600
///     （`Codex.QiRefining/Foundation/GoldenCore`——阶梯七用全梯，金丹圆满即人间至境）；
///   • 灵根＝消化收率（定标：挂**炼化需求**——需求÷倍率，不生不灭）：资质决定消化速度，
///     机会决定上限——伪根爬得慢，混沌爬得快，谁都不产灵气；
///   • 小层稳步：成数 92/85/75（掷败灵气不动，原地再试）；
///   • 大境界之门：吃丹硬前置（→筑基吃筑基丹、→金丹吃九转金丹——金丹丹方待炼制扩产拍板）
///     ＋黄金窗口（前 ×0.1 · 窗内 ×1.0 · 窗后 exp(−(age−w1)/τ)）＋一生限次（5/3）＋门后冷却
///     （3/5 年）＋败散六成（攒份的六成归还天地，四成留体——重试重攒）；
///   • 破境延寿：寿元抬至新境上限（筑基 200 年 / 金丹 300 年——DESIGN 修士章境界表）；
///   • 寿尽坐化：全额归还天地（修·四）。
/// </summary>
public sealed record CultivationRules(
    int TicksPerYear = 12,
    int GateDissipatePercent = 60,
    string FoundationGatePill = "筑基丹",
    string CoreGatePill = "九转金丹",
    long FoundationLifespanTicks = 2400, // 筑基寿元上限 200 年
    long CoreLifespanTicks = 3600,       // 金丹寿元上限 300 年
    double FoundationTauTicks = 300,     // →筑基窗后衰减 τ＝25 岁
    double CoreTauTicks = 480,           // →金丹窗后衰减 τ＝40 岁
    long PillDigestTicks = 12,           // 丹炼化期：一年（服丹闭关——突破的时间瓶颈）
    long RawHerbDigestTicks = 24,        // 生药炼化期：两年（原料难化——慢且半损）
    long BeastLootDigestTicks = 24,      // 兽躯炼化期：两年（杀兽即吞——妖兽是行走的熟粮，全额但也要化）
    int TierDiscountPercent = 50)        // 层段折扣：境界每高一段对低阶药打对折（灵稻只在初期顶用）
{
    public static CultivationRules Standard => new();
}

/// <summary>修·一 小层修炼的结果（同境之内稳步：掷败灵气不动，可再来）。</summary>
public enum CultivateResult
{
    /// <summary>炼化成、层进一。</summary>
    Advanced,
    /// <summary>攒的还不够本层需求（先去劳动）。</summary>
    NotFull,
    /// <summary>诀不在手（无诀不炼——攒满也不掷，灵气原地不动：散气不入脉）。</summary>
    NoManual,
    /// <summary>末层已破满——再往上是门，走 Breakthrough。</summary>
    AtLastLayer,
    /// <summary>天梯之巅（金丹圆满即人间至境——再无层可破）。</summary>
    Capped,
    /// <summary>小层成数没掷中（92/85/75）——灵气分毫不动，原地再试。</summary>
    LayerChanceMissed,
}

/// <summary>修·二 大境界之门的结果（墙的拒绝各有各的狠）。</summary>
public enum BreakthroughResult
{
    /// <summary>破门：境界晋升、寿元抬至新境上限。</summary>
    Success,
    /// <summary>门内掷败：攒份六成溃散归天、冷却开始、限次记一。</summary>
    Fail,
    /// <summary>还没到末层（同境之内还有层可爬）。</summary>
    NotAtLastLayer,
    /// <summary>末层需求没攒满（丹是钥匙不是电梯——攒不攒得满是经济的事）。</summary>
    NotFull,
    /// <summary>没吃对应的丹（硬前置——不吃丹，灵气攒得再满也进不了门）。</summary>
    NoPill,
    /// <summary>一生限次已用尽（此生再无门）。</summary>
    OutOfAttempts,
    /// <summary>门后冷却未过（败者疗伤）。</summary>
    Cooldown,
    /// <summary>服丹闭关中（药力蕴藏未化——化毕再掷门；本息不掷、丹不退）。</summary>
    Retreating,
    /// <summary>金丹之上无境（人间至境——坐化是唯一出口）。</summary>
    Capped,
}

/// <summary>
/// 镇·一/镇·二：镇长与镇长的市——与村长/村长的市同构（ChiefMarket 复用：
/// 首领坊市不分村镇，只有名分种类与收货价不同），镇长另开上行交易口：
/// 镇长的市向村长的市收货（货上行、石下行，两笔对价皆平——政·三跨级形态，
/// 没有征收环节，双方自愿）。
/// 账：收货是「村长的市粮仓 → 镇长的市粮仓」的易主（缕）＋「镇长的市库存 → 村长的市库存」
/// 的对价（枚）——两笔同刻，账各归各；恒等式加一处：镇的粮仓计入镇持有（坊市本质是修士）。
/// </summary>
public static class TownTrade
{
    /// <summary>
    /// 镇长的市从村长的市收一船货：货按收货价折石、受镇库存与村市该品种仓双钳。
    /// <paramref name="crop"/> 指定这一船收的是什么（杂粮走默认仓，三味药各开一船——合炼按味到货）。
    /// 返回（实收缕、实付石）——两笔对价同刻成立；任一为零则不成交易。
    /// </summary>
    public static (Qi Goods, int Stones) BuyFromVillage(ChiefMarket townMarket, ChiefMarket villageMarket,
        TownMarketRules rules, string crop = ChiefMarket.MiscCrop)
    {
        var price = rules.BuyPriceStonesPerStrand;
        var wanted = Math.Min((long)rules.TradeCapacityStrands, villageMarket.GranaryOf(crop).Strands); // 村市的货钳（按品种仓）
        var affordable = Math.Min(wanted, townMarket.StoneStock / (long)price);                         // 镇的石钳
        if (affordable <= 0) return (Qi.Zero, 0);
        var goods = villageMarket.PullGranary(Qi.Of(affordable), crop);                                 // 货出村市
        var stones = (int)(affordable * price);
        townMarket.PayStonesForGoods(stones);                                                           // 石出镇市
        villageMarket.ReceiveStonesForTest(stones);                                                     // 石入村市（对价下行）
        townMarket.ReceiveGranary(goods, crop);                                                         // 货入镇市（按品种归仓）
        return (goods, stones);
    }
}
