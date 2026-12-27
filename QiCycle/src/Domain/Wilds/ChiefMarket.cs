namespace QiCycle.Domain.Wilds;

using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;


/// <summary>坊市功法书（孤本——一人一本，卖出即易主）。知识不入灵气账——只有灵石枚数账在动；
/// 价随书走由上架者自带。Stocker：上架者——挂上了就挂上了（2026-12-23 拍板「书不随人灭」）：
/// 在世成交对价**点对点归他**（市不经手）；人殁则书**留架**（对价权随人灭——Stocker 置空），
/// 此后成交对价**归死亡那条线＝回收**（入坊市库存，政·三口径——不归任何活人）。
/// 知识永不灭：书在架上，谁攒够对价谁学。</summary>
public sealed record ChiefManual(string Name, int StonePrice, Cultivator? Stocker = null)
{
    /// <summary>吐纳诀已废止（2026-12-25 十拍「吐纳诀去掉，改成引气丹」）——修行之门改丹药开脉；
    /// 本类只余孤本书架的通用形态。</summary>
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
public sealed class SellOrder
{
    public required Cultivator Seller { get; init; }
    public required string Crop { get; init; }
    public long Units { get; set; }              // 喊卖量（按品种单位：株/份；成交递减）
    public required double PricePerUnit { get; init; } // 每单位灵石价（单位含灵气见 GoodCatalog）
    public double PricePerStrand => PricePerUnit / GoodCatalog.Of(Crop).QiPerUnit; // 兼容读数
}

/// <summary>挂买单（喊价——「我要货，这个价收」）：纯意向同上；石在挂买人身上，
/// 成交那一刻才付（石不够这笔就跳过——口头喊价、成交时验货付钱）。</summary>
public sealed class BuyOrder
{
    public required Cultivator Buyer { get; init; }
    public required string Crop { get; init; }
    public long Units { get; set; }              // 喊收量（按品种单位；成交递减）
    public required double PricePerUnit { get; init; } // 每单位灵石价
    public double PricePerStrand => PricePerUnit / GoodCatalog.Of(Crop).QiPerUnit; // 兼容读数
}

/// <summary>
/// 坊市（2026-12-23 拍板「没有村长」——**市是常设设施，不属于任何人，市常开**）：
/// 卖功法（**空架开张**：功法不白给，悟出者经 <see cref="StockManual"/> 上架售诀）、
/// 收人的货（供养走交易——人卖收成，市以灵石付对价）、卖货（粮石对流——经济成环）、
/// 炼制（三味合炼——按味取料，无方不炼）。
/// 两格库房：灵石库存（枚——市攒下的「钱」）与粮仓（按品种分仓，记各品种所含灵气，
/// **按品种分仓**：野粟、灵米与各味药各自成仓，炼制按味取料）。
/// 坊市是修士（DESIGN 天地法则 5）：库存与粮仓计**市自己**名下，同等入账对账。
/// 账：买功法是「人灵石 → 坊市库存」（枚数账换手，灵气账不动一缕）；
/// 卖货是「坊市库存 → 人」＋「货 → 粮仓」对价两笔皆平；没有征收环节——全是自愿交易。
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

    /// <summary>绘符失败：符身料按方扣仓、封存废符残气格（耗损不回天地钱包）——纸身不入账，无符身方（如火球符）返还 0。</summary>
    public long WasteTalismanMaterials(string product)
    {
        var recipe = CraftCatalog.Of(product);
        if (recipe == null || !CraftCatalog.IsTalisman(product) || recipe.Ingredients.Count == 0) return 0;
        long wasted = 0;
        foreach (var ing in recipe.Ingredients)
        {
            var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
            ConsumeConsignments(ing.Crop, qi);
            _granary[ing.Crop] -= qi;
            _talismanWaste += qi; // 料废封存废符残气格——耗损、不回天地钱包
            wasted += qi;
        }
        PayDues();
        return wasted;
    }

    /// <summary>绘符失败：自身引灵封存废符残气格（耗损，不回天地钱包——不是归天）。</summary>
    public void RecordTalismanWaste(Qi qi)
    {
        if (qi.IsPositive) _talismanWaste += qi.Strands;
    }

    /// <summary>野粟品种名（货品目录在册·坊市默认品种）。</summary>
    public const string YeSuCrop = "野粟";

    /// <summary>寄售在库上限（全品种合计，按所含灵气计）——市无现石时赊账代卖的仓容封顶，防死库存锁死活气。
    /// 2026-12-24 百工扩市：原 4000 缕（40 石）被高阶药材堆满后堵死低阶药寄售路，扩至 12000 缕（120 石）。</summary>
    public const long ConsignCapStrands = 12000;

    /// <summary>每品种仓容上限（按所含灵气计）——市「只收装得下的」：仓满即不再收货，免得无销路货物把活气全锁进粮仓。</summary>
    public const long GranaryCapPerCrop = 1500;

    private readonly List<ChiefManual> _shelf;
    private readonly Dictionary<string, long> _granary = new(); // 品种 → 含灵气（分仓收货）
    private readonly List<Pill> _pillShelf = new();             // 丹架（炼制成品——市持有）
    private readonly Dictionary<string, List<SellOrder>> _sellBook = new(); // 品种 → 卖单（喊价意向）
    private readonly Dictionary<string, List<BuyOrder>> _buyBook = new();  // 品种 → 买单（喊价意向）
    private readonly Dictionary<string, List<ManualBuyOrder>> _manualBuyBook = new(); // 诀名 → 求购单（求购在先——没悟出来前就一直有人求购）
    private readonly Dictionary<string, List<ConsignmentLot>> _consignments = new(); // 品种 → 寄售批次（市无石可付时赊账代卖，售后结付）
    private readonly List<DueClaim> _dueClaims = new(); // 已耗用/已售出的寄售货对应付未付（等市有石再结）
    private readonly Dictionary<long, long> _brushDebts = new(); // 符师垫笔欠账（serial → 石·绘符收入优先偿还——笔钱垫付律）

    /// <summary>寄售批次（市无现石收货的过渡形态：货入粮仓、卖家记一笔应收，货卖出后由货款结付）。</summary>
    private sealed class ConsignmentLot
    {
        public Cultivator? Seller { get; set; }
        public long Strands { get; set; }
        public required double PricePerStrand { get; init; }
    }

    private sealed class DueClaim
    {
        public required Cultivator Seller { get; init; }
        public int Stones { get; set; }
    }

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

    /// <summary>挂买单上簿（意向——不锁金：石还在买家身上，成交才付）。</summary>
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

    /// <summary>清掉某人的全部挂单（意向作废——人殁时市随人清；货与石都没动过，零残留）；
    /// 同时**孤本归市**：人殁上架者的对价权随人灭（书留市上——对价改入坊市库存，政·三口径）。</summary>
    internal void RemoveOrdersOf(Cultivator mortal)
    {
        foreach (var list in _sellBook.Values) list.RemoveAll(o => o.Seller == mortal);
        foreach (var list in _buyBook.Values) list.RemoveAll(o => o.Buyer == mortal);
        foreach (var list in _manualBuyBook.Values) list.RemoveAll(o => o.Buyer == mortal);
        // 寄售人殁：应收权随人灭，已入仓的货留市（同孤本人殁书留架之例——账不欠死人）；
        // 批次仍留在簿上（Seller 置空）继续占寄售仓容——免得一死就腾帽、仓里死货无界堆高
        foreach (var list in _consignments.Values)
            foreach (var lot in list.Where(l => l.Seller == mortal)) lot.Seller = null;
        _dueClaims.RemoveAll(c => c.Seller == mortal);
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
    public int StoneStock { get; private set; }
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

    /// <summary>某品种仓的持有（炼制按味取料：碧穗参/垂柳芝/寒泉莲各自成仓）。</summary>
    public Qi GranaryOf(string crop) => Qi.Of(_granary.TryGetValue(crop, out var v) ? v : 0);

    /// <summary>某品种仓按品种单位计的数量（整单位；仓里余数不足一单位不计）。</summary>
    public long GranaryUnitsOf(string crop) => GoodCatalog.UnitsIn(crop, _granary.TryGetValue(crop, out var v) ? v : 0);

    /// <summary>某品种仓容按品种单位计（每品种含灵气上限 1500 → 合碧穗参 15 株）。</summary>
    public long GranaryCapUnitsOf(string crop) => GoodCatalog.UnitsIn(crop, GranaryCapPerCrop);

    /// <summary>丹架（成品丹待售——蕴灵计入市持有：坊市本质是修士）。</summary>
    public IReadOnlyList<Pill> PillShelf => _pillShelf;

    public ChiefMarket(string location)
    {
        Location = location;
        _shelf = new List<ChiefManual>(); // 空架开张——功法不白给（涌现者上架售诀）
    }

    /// <summary>
    /// 功法上架（**涌现的落点**）：悟出者把诀摆上书架售，价随书走。买诀（BuyManual）照旧
    /// ——灵石枚数换手、习得记买家名册。一书一位：同名不再重复上架。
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
    /// （入坊市库存，政·三口径）；知识不入任何灵气账，习得记入买家功法名册。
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
        buyer.MarkTrade();
        if (book.Stocker != null) book.Stocker.MarkTrade();
        _shelf.Remove(book);          // 孤本卖出即易主——架上再无此书（一人一本，卖了就没）
        buyer.LearnManual(book.Name); // 习得永在（名册不随书走——学会不会忘）
        return true;
    }

    /// <summary>
    /// 按品种单位卖货给市：<paramref name="units"/> 个单位（如 2 株碧穗参），每单位灵石价缺省按平价
    /// （1 石＝1 灵气；100 含灵气/株 → 100 石/株）。返回实收单位与实付灵石。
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

    /// <summary>按品种单位卖货或寄售（市无现石时余量寄售代卖）。返回实收单位与实付灵石。</summary>
    public (long Units, int PaidStones) SellGoodsOrConsignInUnits(Cultivator seller, long units,
        string crop = YeSuCrop, double? stonesPerUnit = null)
    {
        var u = GoodCatalog.Of(crop);
        var price = stonesPerUnit ?? GoodCatalog.ParityStonesPerUnit(crop);
        if (units <= 0 || price <= 0) return (0, 0);
        var (received, paid) = SellGoodsOrConsign(seller, Qi.Of(GoodCatalog.QiFor(crop, units)), price / u.QiPerUnit, crop);
        return (GoodCatalog.UnitsIn(crop, received.Strands), paid);
    }

    /// <summary>
    /// 人向市卖货（供养走交易——卖收成，市以灵石付对价）。
    /// <paramref name="crop"/> 品种入对应仓（三味药各自成仓——炼制按味取料）。
    /// 库存不足则只收装得下的部分（钱袋见底就少收，余货留卖家手里下次再卖）。
    /// 返回实收灵气（入粮仓）与实付灵石。
    /// </summary>
    public (Qi Received, int PaidStones) SellGoods(Cultivator seller, Qi goods, double stonesPerStrand,
        string crop = YeSuCrop)
    {
        if (!goods.IsPositive || stonesPerStrand <= 0) return (Qi.Zero, 0);
        var goodsStrands = goods.Strands;
        var held = _granary.TryGetValue(crop, out var heldNow) ? heldNow : 0;
        var room = Math.Max(0, GranaryCapPerCrop - held);
        var affordable = Math.Min(Math.Min(goodsStrands, room), (long)(StoneStock / stonesPerStrand));
        if (affordable <= 0) return (Qi.Zero, 0); // 市的钱袋见底或仓已装满——货留在卖家身上，下次再卖
        var taken = Qi.Of(affordable);
        seller.Spend(taken);           // 货从卖家身上易主（聚合根账本记易主）
        _granary[crop] = (_granary.TryGetValue(crop, out var v) ? v : 0) + affordable; // 入粮仓
        var paid = (int)(affordable * stonesPerStrand);
        StoneStock -= paid;
        seller.ReceiveStones(paid);    // 对价灵石归卖家——供养的回流形态
        seller.MarkTrade();
        return (taken, paid);
    }

    /// <summary>
    /// 卖货或寄售（世界局无初值口径）：市有现石先按 <see cref="SellGoods"/> 现结；
    /// 市无石可付的余货不退回卖家，而是**寄售入仓**（货移入粮仓、记卖家一笔应收），
    /// 待买主用劳动所得的石买走该货，再从货款里结给寄售人——**灵石一枚不预售、不铸底金**，
    /// 第一枚石仍从矿工劳动里出（「灵石无初值」拍板）。寄售是代卖，不增灵气账。
    /// </summary>
    public (Qi Received, int PaidStones) SellGoodsOrConsign(Cultivator seller, Qi goods,
        double stonesPerStrand, string crop = YeSuCrop)
    {
        if (!goods.IsPositive || stonesPerStrand <= 0) return (Qi.Zero, 0);
        var (received, paid) = SellGoods(seller, goods, stonesPerStrand, crop);
        var remain = goods.Strands - received.Strands;
        if (remain <= 0) return (received, paid);
        // 寄售有上限：市不无限吞货——仓里寄售未售罄（全品种合计 ≤ 4000 缕）后余货退回卖家自持，
        // 免得无销路的库存把天地活气全锁进粮仓（钱包枯竭→田荒→人弱，经济死局）
        var consigned = _consignments.Values.Sum(l => l.Sum(x => x.Strands));
        var heldNow = _granary.TryGetValue(crop, out var h) ? h : 0;
        var room = Math.Min(Math.Max(0, ConsignCapStrands - consigned),
            Math.Max(0, GranaryCapPerCrop - heldNow));
        var accept = Math.Min(remain, room);
        if (accept <= 0) return (received, paid);
        seller.Spend(Qi.Of(accept));   // 货：卖家 → 市粮仓（寄售）
        _granary[crop] = (_granary.TryGetValue(crop, out var v) ? v : 0) + accept;
        if (!_consignments.TryGetValue(crop, out var lots)) _consignments[crop] = lots = new();
        lots.Add(new ConsignmentLot { Seller = seller, Strands = accept, PricePerStrand = stonesPerStrand });
        seller.MarkTrade();
        return (Qi.Of(received.Strands + accept), paid);
    }

    /// <summary>寄售货离开粮仓（被买走或被丹师炼制耗用）时，按批次 FIFO 转成应付（不立即扣市石）。</summary>
    private void ConsumeConsignments(string crop, long strands)
    {
        if (!_consignments.TryGetValue(crop, out var lots)) return;
        var remaining = strands;
        while (remaining > 0 && lots.Count > 0)
        {
            var lot = lots[0];
            var take = Math.Min(remaining, lot.Strands);
            var due = (int)Math.Round(take * lot.PricePerStrand);
            lot.Strands -= take;
            remaining -= take;
            if (due > 0 && lot.Seller != null) _dueClaims.Add(new DueClaim { Seller = lot.Seller, Stones = due });
            if (lot.Strands <= 0) lots.RemoveAt(0);
        }
    }

    /// <summary>市有进账就按先来后到结付应付（寄售货款/加工耗料）——只移市石，不垫不铸。</summary>
    private void PayDues()
    {
        while (_dueClaims.Count > 0 && StoneStock > 0)
        {
            var claim = _dueClaims[0];
            var pay = Math.Min(claim.Stones, StoneStock);
            if (pay > 0)
            {
                StoneStock -= pay;
                claim.Seller.ReceiveStones(pay);
                claim.Stones -= pay;
            }
            if (claim.Stones <= 0) _dueClaims.RemoveAt(0);
            else break;
        }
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
    /// 市**卖货**（市 → 人——灵石换货）：收货是「人 → 市」（供养回流），卖货是回程——
    /// **矿工铸石买粮修炼、粮石对流，聚落经济才成环**。钳三方：粮仓（有货才卖）、
    /// 买家石（买得起多少卖多少）、求购量；品种出对应仓。返回实得灵气（入买家体内）与实付灵石。
    /// </summary>
    public (Qi Sold, int PaidStones) BuyGoods(Cultivator buyer, Qi want, double stonesPerStrand,
        string crop = YeSuCrop)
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
        StoneStock += paid;                  // 石入市的钱袋——收付两清
        ConsumeConsignments(crop, affordable); // 若此货是寄售代卖，转应付
        PayDues();                             // 买主刚付的石转付寄售人（不垫不铸）
        buyer.MarkTrade();
        return (sold, paid);
    }

    /// <summary>
    /// 按品种单位向市买货：要 <paramref name="wantUnits"/> 个单位，按每单位灵石价结算；
    /// 钱袋不足按买得起的整单位收量。返回实得单位与实付灵石。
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

    /// <summary>测试编排——市的凭空入石（枚数账体外守恒，不涉灵气账）。</summary>
    public void ReceiveStonesForTest(int count) => StoneStock += count;

    /// <summary>测试造局——货白送入仓（绕开卖方对价，只造库存；灵气账仍要来路正）。</summary>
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

    /// <summary>坊市的身家（坊市库存——计入持有；DESIGN 天地法则 5 坊市本质是修士）。</summary>
    public long Holdings => StoneStock;

}
