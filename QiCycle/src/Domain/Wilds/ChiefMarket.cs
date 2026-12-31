namespace QiCycle.Domain.Wilds;

using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;


/// <summary>坊市功法书（孤本——一人一本，卖出即易主）。知识不入灵气账——只有灵晶枚数账在动；
/// 价随书走由上架者自带。Stocker：上架者——挂上了就挂上了（2026-12-23 拍板「书不随人灭」）：
/// 在世成交对价**点对点归他**（市不经手）；人殁则书**留架**（对价权随人灭——Stocker 置空），
/// 此后成交对价**归死亡那条线＝回收**（归天地，不归任何活人、不入市库）。
/// 知识永不灭：书在架上，谁攒够对价谁学。</summary>
public sealed record ChiefManual(string Name, int StonePrice, Cultivator? Stocker = null)
{
    /// <summary>吐纳诀已废止（2026-12-25 十拍「吐纳诀去掉，改成引气丹」）——修行之门改丹药开脉；
    /// 本类只余孤本书架的通用形态。</summary>
}

/// <summary>功法求购单（喊价——「我要诀，出这个价」）：纯意向不锁金（灵晶在挂买人身上，
/// 成交那一刻才付）；一人一诀一单（重挂即换价）。悟出者一上架，来单对扫——
/// 没悟出来前，世上一直有人求购（2026-12-23 拍板）。</summary>
public sealed class ManualBuyOrder
{
    public required Cultivator Buyer { get; init; }
    public required int BidStones { get; set; }   // 喊价（枚——孤本按本计，一本一价）
}

/// <summary>
public sealed class SellOrder
{
    public required Cultivator Seller { get; init; }
    public required string Crop { get; init; }
    public long Units { get; set; }              // 喊卖量（按品种单位：株/份；成交递减）
    public required double PricePerUnit { get; init; } // 每单位灵晶价（单位含灵气见 GoodCatalog）
    public double PricePerStrand => PricePerUnit / GoodCatalog.Of(Crop).QiPerUnit; // 兼容读数
}

/// <summary>挂买单（喊价——「我要货，这个价收」）：纯意向同上；灵晶在挂买人身上，
/// 成交那一刻才付（灵晶不够这笔就跳过——口头喊价、成交时验货付钱）。</summary>
public sealed class BuyOrder
{
    public required Cultivator Buyer { get; init; }
    public required string Crop { get; init; }
    public long Units { get; set; }              // 喊收量（按品种单位；成交递减）
    public required double PricePerUnit { get; init; } // 每单位灵晶价
    public double PricePerStrand => PricePerUnit / GoodCatalog.Of(Crop).QiPerUnit; // 兼容读数
}

/// <summary>
/// 坊市（2026-12-23 拍板「没有村长」——**市是常设设施，不属于任何人，市常开**；
/// 2026-12-27 用户拍板「工费就是该赚的钱……坊市啥都不该有吧，它只是一个交易的东西」）：
/// **纯交易场所**——市不持有自有钱袋、不垫付、不挣差价：买家付的钱一枚不留，全按挂价
/// 分给卖家（原料寄售人应收先结、工费/货款归上架匠人；无主部分归天地钱包）。
/// 卖功法（**空架开张**：功法不白给，悟出者经 <see cref="StockManual"/> 上架售诀）、
/// 人卖货＝寄售上架（货入粮仓代卖，成交才收钱）、卖货（粮灵晶对流——经济成环）、
/// 炼制（三味合炼——按味取料，无方不炼）。
/// 两格库房：粮仓（按品种分仓，寄售代管的活气）与成品架（丹/器/符/阵——代售）。
/// 托管货计入审计持有侧（货还在天地间）；灵晶库存恒为 0（<see cref="StoneStock"/>）。
/// </summary>
public sealed partial class ChiefMarket
{
    // 手艺学费池（九拍）：炼制失败的废料挂账于此——聚合根息末/审计前 DrainCraftWaste 归天（散佚）
    private long _craftWaste;
    // 绘符失败废符残气格（2026-12-25 绘符再拍「失败不是归天啊」）：失败的材料＋自身引灵封存于此，
    // 永不回天地钱包、也不可再用——只作耗损载体占盘（审计恒等式计入持有，不回钱包）。
    private long _talismanWaste;

    /// <summary>绘符失败封存的废符残气（缕——材料＋自身引灵；占盘耗损，永不回天地钱包）。</summary>
    public long TalismanWasteStrands => _talismanWaste;

    /// <summary>取走并清零废料池（聚合根归天用——学费散佚归还天地钱包；不含绘符废符残气）。</summary>
    public Qi DrainCraftWaste()
    {
        var waste = Qi.Of(_craftWaste);
        _craftWaste = 0;
        return waste;
    }

    /// <summary>绘符失败：符身料按方扣仓、封存废符残气格（耗损不回天地钱包）——纸身不入账，无符身方（如火球符）返还 0。
    /// 料主应收由绘符人承担（记欠账，日后绘符收入偿还）。</summary>
    public long WasteTalismanMaterials(Cultivator? drawer, string product)
    {
        var recipe = CraftCatalog.Of(product);
        if (recipe == null || !CraftCatalog.IsTalisman(product) || recipe.Ingredients.Count == 0) return 0;
        long wasted = 0;
        var claims = new List<DueClaim>();
        foreach (var ing in recipe.Ingredients)
        {
            var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
            claims.AddRange(TakeConsignmentClaims(ing.Crop, qi));
            _granary[ing.Crop] -= qi;
            _talismanWaste += qi; // 料废封存废符残气格——耗损、不回天地钱包
            wasted += qi;
        }
        if (drawer != null) ChargeFailureDebts(drawer, claims);
        return wasted;
    }

    /// <summary>绘符失败：自身引灵封存废符残气格（耗损，不回天地钱包——不是归天）。</summary>
    public void RecordTalismanWaste(Qi qi)
    {
        if (qi.IsPositive) _talismanWaste += qi.Strands;
    }

    /// <summary>野粟品种名（货品目录在册·坊市默认品种）。</summary>
    public const string YeSuCrop = "野粟";

    /// <summary>每品种仓容上限（按所含灵气计）——市「只收装得下的」：仓满即不再收货，免得无销路货物把活气全锁进粮仓。</summary>
    public const long GranaryCapPerCrop = 1500;

    /// <summary>寄售在库上限（全品种合计，按所含灵气计）——纯交易场所的托售仓帽，防死库存锁死活气。
    /// 2026-12-28 势能接线（用户拍板「把每个物品、节点的势能算清楚然后直接接线」）：
    /// 总帽 = 原料品种数 × 每品种仓帽——保证分仓帽先于总帽生效（总帽不再堵死稀世野药）。
    /// 26 味原料 × 1500 = 39000；加原料时总帽自动跟随，不写死。
    /// 历史：4000→12000（百工扩市）→14000（金丹通路试）→30000（仍不足）→自算（本版）。</summary>
    public static long ConsignCapStrands => GoodCatalog.Raw.Count * GranaryCapPerCrop;

    private readonly List<ChiefManual> _shelf;
    private readonly IRng? _rng; // 炉制成丹率掷骰源（null＝无炉制掷骰——yield 视作满成）
    private readonly Dictionary<string, long> _granary = new(); // 品种 → 含灵气（分仓托售）
    private readonly List<ShelfListing> _pillShelf = new();     // 成品架（丹/器/符/阵——寄售在架，成交才结算）
    private readonly Dictionary<string, List<SellOrder>> _sellBook = new(); // 品种 → 卖单（喊价意向）
    private readonly Dictionary<string, List<BuyOrder>> _buyBook = new();  // 品种 → 买单（喊价意向）
    private readonly Dictionary<string, List<ManualBuyOrder>> _manualBuyBook = new(); // 诀名 → 求购单（求购在先——没悟出来前就一直有人求购）
    private readonly Dictionary<string, List<ConsignmentLot>> _consignments = new(); // 品种 → 寄售批次（成交时直接结付卖家）
    // 学艺失败欠账（匠人 → 料主，从日后成交收入里优先扣还——学费自担，不摊给市）
    private readonly Dictionary<Cultivator, List<DueClaim>> _craftDebts = new();
    // 符师垫笔欠账（serial → 应付清单·后续绘符收入优先偿还给笔的货主/料主）
    private readonly Dictionary<long, List<DueClaim>> _brushDebts = new();

    /// <summary>寄售批次：货入粮仓代卖、卖家记一笔应收，买主付款那一刻直接结清。</summary>
    private sealed class ConsignmentLot
    {
        public Cultivator? Seller { get; set; }
        public long Strands { get; set; }
        public required double PricePerStrand { get; init; }
    }

    /// <summary>一笔货款去向（卖家/料主/匠人工费）；Seller 为空＝无主（人殁/捐入）——对价归天地钱包。</summary>
    private sealed class DueClaim
    {
        public Cultivator? Seller { get; set; }
        public int Stones { get; set; }
    }

    /// <summary>成品架上一件寄售品：挂价（含原料与工费）与货款分配表——买家付一枚，全表照付。</summary>
    private sealed class ShelfListing
    {
        public required Pill Good { get; init; }
        public Cultivator? Seller { get; set; }
        public List<DueClaim> Claims { get; init; } = new();
        public int AskPrice => Good.AskPrice;

        public List<DueClaim> CopyClaims()
            => Claims.Where(c => c.Stones > 0)
                .Select(c => new DueClaim { Seller = c.Seller, Stones = c.Stones })
                .ToList();
    }

    /// <summary>无主对价归天（灵晶→天地钱包，封灵回钱包）——由 WildsWorld 开市时接线。</summary>
    internal Action<int>? RecycleStones { get; set; }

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
        if (order.Units <= 0) return;
        if (!_sellBook.TryGetValue(crop, out var list)) _sellBook[crop] = list = new();
        list.Add(order);
    }

    /// <summary>挂买单上簿（意向——不锁金：灵晶还在买家身上，成交才付）。</summary>
    internal void PlaceBuyOrder(BuyOrder order, string crop)
    {
        if (order.Units <= 0) return;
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

    /// <summary>清掉某人的全部挂单（意向作废——人殁时市随人清；货与灵晶都没动过，零残留）；
    /// 同时**孤本归天**：人殁上架者的对价权随人灭、寄售货的应收权随人灭、
    /// 成品架上属于他的货款分配项也改归无主（成交对价归天）。</summary>
    internal void RemoveOrdersOf(Cultivator mortal)
    {
        foreach (var list in _sellBook.Values) list.RemoveAll(o => o.Seller == mortal);
        foreach (var list in _buyBook.Values) list.RemoveAll(o => o.Buyer == mortal);
        foreach (var list in _manualBuyBook.Values) list.RemoveAll(o => o.Buyer == mortal);
        // 寄售人殁：应收权随人灭，已入仓的货留市（同孤本人殁书留架之例——账不欠死人）；
        // 批次仍留在簿上（Seller 置空）继续占寄售仓容——免得一死就腾帽、仓里死货无界堆高
        foreach (var list in _consignments.Values)
            foreach (var lot in list.Where(l => l.Seller == mortal)) lot.Seller = null;
        // 成品架：上架人殁，挂价码中属于他的款项改归无主（成交后归天），货仍留架
        foreach (var listing in _pillShelf)
        {
            if (listing.Seller == mortal) listing.Seller = null;
            foreach (var claim in listing.Claims)
                if (claim.Seller == mortal) claim.Seller = null;
        }
        // 欠账：人殁债清（账不欠死人）；他欠别人的免了，别人欠他的随人灭
        _craftDebts.Remove(mortal);
        foreach (var debts in _craftDebts.Values)
            foreach (var debt in debts.Where(d => d.Seller == mortal)) debt.Seller = null;
        _brushDebts.Remove(mortal.Id.Serial);
        foreach (var debts in _brushDebts.Values)
            foreach (var debt in debts.Where(d => d.Seller == mortal)) debt.Seller = null;
        for (var i = _shelf.Count - 1; i >= 0; i--) // 挂上了就挂上了——人殁书留架（2026-12-23 拍板）
            if (ReferenceEquals(_shelf[i].Stocker, mortal))
                _shelf[i] = _shelf[i] with { Stocker = null }; // 对价权随人灭——此后成交对价归天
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

    /// <summary>市·六：明撤卖单（挂单人本人整侧清簿——撤单零残留：挂单本就不锁货，
    /// 意向作废即零；改价＝撤了重挂）。非本人挂单一根不动。返回撤掉单位量。</summary>
    internal long CancelSellOrdersOf(Cultivator seller, string crop)
    {
        if (!_sellBook.TryGetValue(crop, out var list)) return 0;
        var units = list.Where(o => o.Seller == seller).Sum(o => o.Units);
        list.RemoveAll(o => o.Seller == seller);
        return units;
    }

    /// <summary>市·六：明撤买单（同撤卖单口径——本人整侧清簿，零残留）。返回撤掉单位量。</summary>
    internal long CancelBuyOrdersOf(Cultivator buyer, string crop)
    {
        if (!_buyBook.TryGetValue(crop, out var list)) return 0;
        var units = list.Where(o => o.Buyer == buyer).Sum(o => o.Units);
        list.RemoveAll(o => o.Buyer == buyer);
        return units;
    }

    public string Location { get; }
    /// <summary>坊市不持灵晶——纯交易场所，买卖款当笔结清；此读数恒为 0（留作报表/审计形状）。</summary>
    public int StoneStock => 0;
    public IReadOnlyList<ChiefManual> Shelf => _shelf;
    public long ManualsSoldTotal { get; private set; }
    public long PillsCraftedTotal { get; private set; }

    private readonly Dictionary<string, long> _pillsCraftedByName = new();
    private readonly Dictionary<string, long> _goodsCraftedByName = new(); // 器/阵/材成品按名（品种覆盖表用）

    /// <summary>丹房产出按丹名计数（report / 校验用）。</summary>
    public IReadOnlyDictionary<string, long> PillsCraftedByName => _pillsCraftedByName;

    /// <summary>器/阵/材成品按名计数（品种覆盖表用）。</summary>
    public IReadOnlyDictionary<string, long> GoodsCraftedByName => _goodsCraftedByName;
    public long GoodsCraftedTotal { get; private set; }

    /// <summary>粮仓合计（各品种仓之和——读数向后兼容；分仓见 <see cref="GranaryOf"/>）。</summary>
    public Qi Granary => Qi.Of(_granary.Values.Sum());

    /// <summary>某品种仓的持有（炼制按味取料：地脉参/墨鳞芝/月魄莲各自成仓）。</summary>
    public Qi GranaryOf(string crop) => Qi.Of(_granary.TryGetValue(crop, out var v) ? v : 0);

    /// <summary>某品种仓按品种单位计的数量（整单位；仓里余数不足一单位不计）。</summary>
    public long GranaryUnitsOf(string crop) => GoodCatalog.UnitsIn(crop, _granary.TryGetValue(crop, out var v) ? v : 0);

    /// <summary>可食粮仓合计（缕）——人口水位与市立市前判定用（Edible 组逐仓求和）。</summary>
    public long GoodCatalogEdibleGranary() => GoodCatalog.Edible.Sum(u => GranaryOf(u.Crop).Strands);

    /// <summary>某品种仓容按品种单位计（每品种含灵气上限 1500 → 合地脉参 15 株）。</summary>
    public long GranaryCapUnitsOf(string crop) => GoodCatalog.UnitsIn(crop, GranaryCapPerCrop);

    /// <summary>丹架/成品架（寄售成品——蕴灵计入托管持有，成交时货款全归卖家/料主）。</summary>
    public IReadOnlyList<Pill> PillShelf => _pillShelf.Select(l => l.Good).ToList();

    public ChiefMarket(string location, IRng? rng = null)
    {
        Location = location;
        _rng = rng;                        // 炉制掷骰源（成丹率——2026-12-28 拍板·OpenMarket 注入世界共享 RNG）
        _shelf = new List<ChiefManual>(); // 空架开张——功法不白给（涌现者上架售诀）
    }

    /// <summary>
    /// 功法上架（**涌现的落点**）：悟出者把诀摆上书架售，价随书走。买诀（BuyManual）照旧
    /// ——灵晶枚数换手、习得记买家名册。一书一位：同名不再重复上架。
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
    /// 功法买卖——**孤本制**（2026-12-23 拍板「学会了就可以卖掉。一个人只能卖一份」）：
    /// 书是孤本，一人一本——卖出即易主（当场过户），**架上再无此书**（没有第二份）；
    /// **习得永在**（学会不会忘——名册不随书走）。买者日后可转手再上架（孤本流转——
    /// 一次一手，线性扩散）。**对价点对点归在世上架者**（市六口径——市不碰钱不经手书）；
    /// 人殁书留架（挂上了就挂上了——知识永远不会灭），此后成交对价**归死亡那条线＝回收**
    /// （归天地钱包，不归任何活人、不入市库）；知识不入任何灵气账，习得记入买家功法名册。
    /// 无此书或灵晶不足则整笔不成。
    /// </summary>
    public bool BuyManual(Cultivator buyer, string manualName)
    {
        var book = _shelf.FirstOrDefault(b => b.Name == manualName);
        return book != null && SellShelfManual(buyer, manualName, book.StonePrice); // 一口价直取——按架上书价
    }

    /// <summary>架上孤本成交原语（撮合双方共用）：按成交价结算——**点对点归在世上架者**；
    /// 上架者已殁（书留架、Stocker 空）则对价**归死亡那条线＝回收**（归天地钱包，不归任何活人）。
    /// 孤本卖出即易主（架上再无此书）、习得永在（名册不随书走）。付不起整笔不成。</summary>
    internal bool SellShelfManual(Cultivator buyer, string manualName, int stones)
    {
        var book = _shelf.FirstOrDefault(b => b.Name == manualName);
        if (book == null || buyer.LiquidStones < stones) return false;
        buyer.SpendStones(stones);
        if (book.Stocker != null) book.Stocker.ReceiveStones(stones); // 点对点——悟者得利（市不经手）
        else Recycle(stones);                                         // 人殁书留架——对价归天（死亡那条线）
        ManualsSoldTotal++;
        buyer.MarkTrade();
        if (book.Stocker != null) book.Stocker.MarkTrade();
        _shelf.Remove(book);          // 孤本卖出即易主——架上再无此书（一人一本，卖了就没）
        buyer.LearnManual(book.Name); // 习得永在（名册不随书走——学会不会忘）
        return true;
    }

    /// <summary>
    /// 按品种单位卖货（寄售上架——货入仓代卖，买家付钱那一刻全款归卖家）。返回实收单位与现结灵晶（恒 0）。
    /// </summary>
    public (long Units, int PaidStones) SellGoodsInUnits(Cultivator seller, long units, string crop = YeSuCrop,
        double? stonesPerUnit = null)
    {
        var u = GoodCatalog.Of(crop);
        var price = stonesPerUnit ?? GoodCatalog.ParityStonesPerUnit(crop);
        if (units <= 0 || price <= 0) return (0, 0);
        var (received, paid) = SellGoods(seller, Qi.Of(GoodCatalog.QiFor(crop, units)), price / u.QiPerUnit, crop);
        return (GoodCatalog.UnitsIn(crop, received.Strands), paid);
    }

    /// <summary>按品种单位寄售上架（等价 <see cref="SellGoodsInUnits"/>——市不垫款，统一收寄售）。</summary>
    public (long Units, int PaidStones) SellGoodsOrConsignInUnits(Cultivator seller, long units,
        string crop = YeSuCrop, double? stonesPerUnit = null)
        => SellGoodsInUnits(seller, units, crop, stonesPerUnit);

    /// <summary>
    /// 人向市卖货（【纯交易场所】市不自己出灵晶买货）：货进粮仓**寄售上架**、记卖家应得价，
    /// 待买主用劳动所得的灵晶买走，货款一枚不留全归卖家。仓容/寄售帽封顶，
    /// 装不下的余货留卖家身上下次再卖。返回实收灵气（入粮仓）与现结灵晶（恒 0）。
    /// </summary>
    public (Qi Received, int PaidStones) SellGoods(Cultivator seller, Qi goods, double stonesPerStrand,
        string crop = YeSuCrop)
        => SellGoodsOrConsign(seller, goods, stonesPerStrand, crop);

    /// <summary>
    /// 卖货或寄售（纯交易场所口径）：一律寄售上架——货移入粮仓、记卖家应得价；
    /// 寄售有上限（仓帽/品种帽），余货退回卖家自持，免得无销路库存把天地活气全锁进粮仓。
    /// 买家成交时货款**按批次直接进卖家兜里**（市不经手、不截留）。
    /// </summary>
    public (Qi Received, int PaidStones) SellGoodsOrConsign(Cultivator seller, Qi goods,
        double stonesPerStrand, string crop = YeSuCrop)
    {
        if (!goods.IsPositive || stonesPerStrand <= 0) return (Qi.Zero, 0);
        var consigned = _consignments.Values.Sum(l => l.Sum(x => x.Strands));
        var heldNow = _granary.TryGetValue(crop, out var h) ? h : 0;
        var room = Math.Min(Math.Max(0, ConsignCapStrands - consigned),
            Math.Max(0, GranaryCapPerCrop - heldNow));
        var accept = Math.Min(goods.Strands, room);
        if (accept <= 0) return (Qi.Zero, 0);
        seller.Spend(Qi.Of(accept));   // 货：卖家 → 市粮仓（寄售代管）
        _granary[crop] = heldNow + accept;
        if (!_consignments.TryGetValue(crop, out var lots)) _consignments[crop] = lots = new();
        lots.Add(new ConsignmentLot { Seller = seller, Strands = accept, PricePerStrand = stonesPerStrand });
        seller.MarkTrade();
        return (Qi.Of(accept), 0);
    }

    /// <summary>寄售货离开粮仓（被买走或被丹师炼制耗用）时，按批次 FIFO 归集应付清单（不立即付款）。</summary>
    private List<DueClaim> TakeConsignmentClaims(string crop, long strands)
        => TakeConsignmentSplit(crop, strands, strands); // 全额照结（无炉损）

    /// <summary>寄售货两分离仓（炉制·2026-12-28）：整炉 strands 缕离仓，keptStrands 缕的应收照常
    /// 归集（入丹份额——料款照结），其余 (strands−keptStrands) 缕为**炉内损耗**——批次 FIFO 同步
    /// 出账但不建应付（料主自担炉损·天灾非手艺；先寄先烧）。</summary>
    private List<DueClaim> TakeConsignmentSplit(string crop, long strands, long keptStrands)
    {
        var claims = new List<DueClaim>();
        if (!_consignments.TryGetValue(crop, out var lots)) return claims;
        var remaining = strands;
        var keptRemaining = Math.Min(Math.Max(0, keptStrands), strands);
        while (remaining > 0 && lots.Count > 0)
        {
            var lot = lots[0];
            var take = Math.Min(remaining, lot.Strands);
            lot.Strands -= take;
            remaining -= take;
            var keptTake = Math.Min(take, keptRemaining);
            keptRemaining -= keptTake;
            if (keptTake > 0)
            {
                var due = (int)Math.Round(keptTake * lot.PricePerStrand);
                if (due > 0) claims.Add(new DueClaim { Seller = lot.Seller, Stones = due });
            }
            if (lot.Strands <= 0) lots.RemoveAt(0);
        }
        return claims;
    }

    /// <summary>等势热度年衰减（岁首调——同业拥挤按年遗忘一半：市场记忆不跨代）。</summary>
    public void CoolCraftHeat()
    {
        var keys = _craftHeatByCategory.Keys.ToList();
        foreach (var k in keys)
            _craftHeatByCategory[k] = _craftHeatByCategory[k] / 2;
        var names = _craftHeatByName.Keys.ToList();
        foreach (var k in names)
            _craftHeatByName[k] = _craftHeatByName[k] / 2;
    }

    /// <summary>
    /// 市**卖货**（粮仓 → 买主——灵晶换货）：卖的是寄售仓里的货，买家付的灵晶按批次
    /// **点对点全归寄售卖家**（无主货/人殁批次对价归天）。钳三方：粮仓（有货才卖）、
    /// 买家灵晶（买得起多少卖多少）、求购量。返回实得灵气与实付灵晶。
    /// </summary>
    public (Qi Sold, int PaidStones) BuyGoods(Cultivator buyer, Qi want, double stonesPerStrand,
        string crop = YeSuCrop)
    {
        if (!want.IsPositive || stonesPerStrand <= 0) return (Qi.Zero, 0);
        var stock = _granary.TryGetValue(crop, out var v) ? v : 0;
        if (stock <= 0) return (Qi.Zero, 0); // 粮仓空——无货可卖
        var affordable = Math.Min(Math.Min(want.Strands, stock),
            (long)(buyer.LiquidStones / stonesPerStrand));
        if (affordable <= 0) return (Qi.Zero, 0); // 买家的灵晶不够——整笔不成
        var sold = Qi.Of(affordable);
        _granary[crop] = stock - affordable; // 出粮仓
        buyer.Receive(sold);                 // 货易主归买家（入体灵气——买粮为修炼）
        var paid = (int)(affordable * stonesPerStrand);
        buyer.SpendStones(paid);
        var claims = TakeConsignmentClaims(crop, affordable); // 此货是寄售——结算清单归集
        var remaining = paid;
        foreach (var claim in claims)
        {
            if (remaining <= 0) break;
            var pay = Math.Min(claim.Stones, remaining);
            remaining -= pay;
            Pay(claim.Seller, pay);
        }
        if (remaining > 0) Recycle(remaining); // 无主货（捐入/人殁批次）对价归天——市不留一枚
        buyer.MarkTrade();
        return (sold, paid);
    }

    /// <summary>
    /// 按品种单位向市买货：要 <paramref name="wantUnits"/> 个单位，按每单位灵晶价结算；
    /// 钱不足按买得起的整单位收量。返回实得单位与实付灵晶。
    /// </summary>
    public (long Units, int PaidStones) BuyGoodsInUnits(Cultivator buyer, long wantUnits, string crop = YeSuCrop,
        double? stonesPerUnit = null)
    {
        var u = GoodCatalog.Of(crop);
        var price = stonesPerUnit ?? GoodCatalog.ParityStonesPerUnit(crop);
        if (wantUnits <= 0 || price <= 0) return (0, 0);
        var (sold, paid) = BuyGoods(buyer, Qi.Of(GoodCatalog.QiFor(crop, wantUnits)), price / u.QiPerUnit, crop);
        return (GoodCatalog.UnitsIn(crop, sold.Strands), paid);
    }

    /// <summary>测试造局——货白送入仓（绕开卖方对价，只造库存；成交时该部分对价归天）。</summary>
    internal void DonateGoodsForTest(Qi goods, string crop = YeSuCrop)
        => _granary[crop] = (_granary.TryGetValue(crop, out var v) ? v : 0) + goods.Strands;

    /// <summary>测试读数——从粮仓按品种出货（实取 = min(cap, 该品种持有)）。</summary>
    internal Qi PullGranary(Qi cap, string crop = YeSuCrop)
    {
        if (!_granary.TryGetValue(crop, out var hold) || hold <= 0) return Qi.Zero;
        var give = Math.Min(cap.Strands, hold);
        _granary[crop] = hold - give;
        return Qi.Of(give);
    }

    /// <summary>坊市的身家（不持灵晶——恒为 0；托管货在 <see cref="Granary"/> / <see cref="PillShelf"/>）。</summary>
    public long Holdings => StoneStock;

    // ── 结算原语（纯交易场所口径：买家付款当笔全部分给卖家/料主/匠人；无主归天） ──

    /// <summary>无主对价归天：灵晶 → 天地钱包（封灵回钱包，恒等式不动）。</summary>
    private void Recycle(int stones)
    {
        if (stones <= 0) return;
        RecycleStones?.Invoke(stones);
    }

    /// <summary>付款给某人：先扣还其欠料主/料主的学艺欠账，余款入其囊；null＝无主归天。</summary>
    private void Pay(Cultivator? payee, int stones)
    {
        if (stones <= 0) return;
        if (payee == null) { Recycle(stones); return; }
        if (_craftDebts.TryGetValue(payee, out var debts) && debts.Count > 0)
        {
            var left = stones;
            while (left > 0 && debts.Count > 0)
            {
                var debt = debts[0];
                var pay = Math.Min(debt.Stones, left);
                debt.Stones -= pay;
                left -= pay;
                PayRaw(debt.Seller, pay);
                if (debt.Stones <= 0) debts.RemoveAt(0);
            }
            if (debts.Count == 0) _craftDebts.Remove(payee);
            stones = left;
        }
        if (stones > 0) PayRaw(payee, stones);
    }

    private void PayRaw(Cultivator? payee, int stones)
    {
        if (stones <= 0) return;
        if (payee != null) payee.ReceiveStones(stones);
        else Recycle(stones);
    }

    /// <summary>学艺失败：料主应收由匠人承担（记欠账，先尽其身上现灵晶，余欠从日后成交收入里扣还）。</summary>
    private void ChargeFailureDebts(Cultivator crafter, IEnumerable<DueClaim> claims)
    {
        if (!_craftDebts.TryGetValue(crafter, out var debts)) _craftDebts[crafter] = debts = new();
        foreach (var claim in claims)
        {
            if (claim.Stones <= 0 || claim.Seller == null) continue; // 无主/人殁料主：无人可偿
            debts.Add(new DueClaim { Seller = claim.Seller, Stones = claim.Stones });
        }
        CollectDebtsFromStones(crafter);
    }

    private void CollectDebtsFromStones(Cultivator debtor)
    {
        if (!_craftDebts.TryGetValue(debtor, out var debts) || debts.Count == 0) return;
        while (debtor.LiquidStones > 0 && debts.Count > 0) // 破石随时可为付——灵石折入支付力还账
        {
            var debt = debts[0];
            var pay = (int)Math.Min(debt.Stones, debtor.LiquidStones);
            debtor.SpendStones(pay);
            debt.Stones -= pay;
            PayRaw(debt.Seller, pay);
            if (debt.Stones <= 0) debts.RemoveAt(0);
        }
        if (debts.Count == 0) _craftDebts.Remove(debtor);
    }

    /// <summary>某匠人尚未清偿的学艺欠账（料款——灵晶数）。</summary>
    public long CraftDebtOf(Cultivator debtor)
        => _craftDebts.TryGetValue(debtor, out var debts) ? debts.Sum(d => (long)d.Stones) : 0;

    /// <summary>某人某品种在途寄售（缕——只读读数·表现层用，不参与撮合：批次 FIFO·买家成交时付款）。
    /// 2026-12-31 v12 玩家侧卖：坊市面板「寄售在途」显示同款口径。</summary>
    public long ConsignedStrandsOf(Cultivator seller, string crop)
        => _consignments.TryGetValue(crop, out var lots)
            ? lots.Where(l => l.Seller == seller).Sum(l => l.Strands)
            : 0;

    /// <summary>成品成交结算：买家付的挂价按货款分配表逐项付清（料主/无主归天/匠人工费），一枚不留。</summary>
    private void SettleListing(ShelfListing listing)
    {
        foreach (var claim in listing.Claims)
            Pay(claim.Seller, claim.Stones);
    }

}
