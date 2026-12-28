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
/// 荒野世界 · 商工卷（partial）——坊市、挂单撮合、知识传授与涌现、绘符引灵、万魂幡摄魂炼魂。
/// </summary>
public sealed partial class WildsWorld
{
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
    ///   • 成品上成品架（挂价＝符身寄售料款＋无主料款＋工费，火球符净方 1445 灵晶）：纯交易场所不垫付——
    ///     买家成交时全款按挂价分配表结算，工费归绘符人、料款归料主、无主料款归天地钱包。
    ///     一丹补气丹 850 正好补一画之耗。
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
        var mastery = CraftMasteryRules.RequiredFailsFor(drawer, product);
        if (!drawer.IsCraftMastered(product, mastery))
        {
            market.WasteTalismanMaterials(drawer, product);            // 符身料按方扣仓（无符身则零）封存废符；料主应收记绘符人欠账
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
        drawer.RegisterCraftSuccess(product);                          // 绘成即掌握本符方——同门后续符少败一次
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

    /// <summary>万魂幡入手（架上市买——幡之灵气自丹格并入幡格：同人占盘不动，恒等式不动）。
    /// 万魂幡唯一来路是器坊五料合炼上架，不凭空生成。</summary>
    public bool EquipSoulBanner(Cultivator mortal, Pill banner)
    {
        if (!_mortals.Contains(mortal) || banner.Name != SoulRules.BannerName) return false;
        if (!mortal.TakePill(banner)) return false;
        mortal.EquipSoulBanner(banner.Qi);
        return true;
    }

    /// <summary>万魂幡 · 摄魂（2026-12-25 十一拍「先买万魂幡，一开始是入不了幡，然后积累过后才入」）：
    /// 鬼修两步手艺——造幡是一步（器坊 mastery 0＝免败）、**用幡又是一步**：持幡者摄魂先过手艺门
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
        // 土遁符不在挡符之列（2026-12-28 拍板「打不赢的局，不会死」）：它是败路的遁走保命符——
        // 打输了才自焚弃袋遁地（败路分支），不是遇险即烧的挡符——打得赢的仗不烧它、留着防败。
        var talisman = user.Pills.FirstOrDefault(p =>
            CraftCatalog.IsTalisman(p.Name) && p.Name != CraftCatalog.EscapeTalismanName);
        if (talisman == null) return null;
        user.TakePill(talisman);
        _wallet.Receive(talisman.Qi);
        _ledger.RecordDeposit(Tick, $"{user.LedgerName}（用{talisman.Name}·{warded}）", talisman.Qi);
        _events.Add(new TalismanUsed(Tick, user.Id, talisman.Name, talisman.Qi, warded));
        return talisman;
    }

    /// <summary>
    /// 常设坊市（市常开——不随人）：有此地则开市（测试/编排挂点；一级地点一级市）。
    /// **空钱袋开张**——灵晶无初值：不预铸底金、不给人初始灵晶；市无灵晶可付时由卖家寄售代卖
    /// （<see cref="ChiefMarket.SellGoodsOrConsign"/>），待买主用劳动所得的灵晶买走再结给卖家。
    /// </summary>
    public ChiefMarket OpenMarket(string location)
    {
        if (!_markets.TryGetValue(location, out var m))
        {
            m = new ChiefMarket(location, _rng);
            m.RecycleStones = RecycleMarketStones; // 无主对价归天：灵晶→天地钱包（封灵回钱包，账平）
            _markets[location] = m;
        }
        return m;
    }

    /// <summary>坊市纯交易场所：无主（人殁/捐入）货品的成交对价归天——灵晶离市入天地钱包，
    /// 每枚灵晶释放 1 缕封灵进钱包（审计恒等式不动）。</summary>
    private void RecycleMarketStones(int count)
    {
        if (count <= 0) return;
        var sealedQi = Qi.Of(count * StoneSealedQi);
        _wallet.Receive(sealedQi);
        _ledger.RecordDeposit(Tick, "坊市·无主回收", sealedQi);
    }

    /// <summary>某地坊市（市常开——开过就在；未开则 null）。</summary>
    public ChiefMarket? MarketOf(string location)
        => _markets.TryGetValue(location, out var m) ? m : null;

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

    /// <summary>等势热度岁首半衰（全市场——同业拥挤按年遗忘一半：市场记忆不跨代）。</summary>
    public void CoolAllCraftHeat()
    {
        foreach (var market in _markets.Values) market.CoolCraftHeat();
    }

    /// <summary>
    /// 市·六【挂单坊市 · 喊价撮合】——挂卖单：**挂单是纯意向**（不锁货不锁金）。
    /// 挂出时先**对扫买单簿**（喊价交叉则成交——按先挂方（买单）价格结算，价降序吃对卖家最优），
    /// 余量上卖单簿等客。成交：货与灵晶**点对点易主**；挂单人殁或拿不出对价——单消零残留。
    /// </summary>
    public (Qi Sold, int StonesEarned) PlaceSellOrder(ChiefMarket market, Cultivator seller, Qi goods,
        double pricePerStrand, string crop = ChiefMarket.YeSuCrop)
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
        long units, string crop = ChiefMarket.YeSuCrop, double? stonesPerUnit = null)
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
            var affordable = (long)(buyer.LiquidStones / order.PricePerUnit);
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
            buyer.SpendStones(stones);    // 灵晶：买家 → 卖家（枚数账体外）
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
        double pricePerStrand, string crop = ChiefMarket.YeSuCrop)
    {
        var u = GoodCatalog.Of(crop);
        var (unitsBought, spent) = PlaceBuyOrderInUnits(market, buyer,
            want.Strands / u.QiPerUnit, crop, pricePerStrand * u.QiPerUnit);
        return (Qi.Of(GoodCatalog.QiFor(crop, unitsBought)), spent);
    }

    /// <summary>
    /// 按品种单位挂买单（求购）：挂出时先对扫卖单簿，余量上买单簿等客
    /// （纯意向——喊买不核灵晶，成交那一刻才付）。
    /// </summary>
    public (long UnitsBought, int StonesSpent) PlaceBuyOrderInUnits(ChiefMarket market, Cultivator buyer,
        long units, string crop = ChiefMarket.YeSuCrop, double? stonesPerUnit = null)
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
            var affordable = (long)(buyer.LiquidStones / order.PricePerUnit);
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
            buyer.SpendStones(stones);    // 灵晶：买家 → 卖家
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
        if (remain > 0) // 余量上买单簿（喊价等客——纯意向，不锁灵晶）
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
            if (order.Buyer.LiquidStones < order.BidStones) continue; // 付不起——跳过（求购意向不灭，继续等）
            if (!market.SellShelfManual(order.Buyer, manualName, order.BidStones)) continue; // 按先挂方（求购单）价结算
            market.RemoveManualBuyOrder(order, manualName);    // 成交即消费求购单
            _events.Add(new ManualTraded(Tick, order.Buyer.Id, manualName, order.BidStones, stocker?.Id));
            return (true, order.BidStones); // 孤本一本——成交即止
        }
        return (false, 0); // 无人交叉——孤本在架上等客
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
        if (student.LiquidStones < stones) return false;                 // 付不起不传（破石随时可为付——灵石折入支付力）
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

    /// <summary>受业入册（修·一知识入口——功法记入个人名册，知识不入灵气账）。</summary>
    public void ReceiveManual(Cultivator mortal, string manualName) => mortal.LearnManual(manualName);

}
