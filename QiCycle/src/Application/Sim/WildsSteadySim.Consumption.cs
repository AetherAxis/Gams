namespace QiCycle.Application.Sim;

using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;

/// <summary>
/// 荒野世界局 · 消费卷（partial）——吃食（层丹/口粮生食）、买剑/买符/买笔/买幡、
/// 拦路劫掷骰（RunRobberies）、破门 TryGate——代理的消费与威胁应对原语。
/// </summary>
public static partial class WildsSteadySim
{

    internal static void ConsumePills(WildsWorld world, ChiefMarket market, Cultivator m,
        ref long talismanBought, Endeavor role, TalismanCraftStats? talismanStats = null)
    {
        // 修行之门（十拍「吃了引气丹踏上修行路」）：未开脉者见丹架有引气丹即买吃——一服开脉
        if (!m.HasStartedCultivation
            && market.PillShelf.Any(p => p.Name == AlchemyRules.Standard.IgnitionPillName))
        {
            var ignition = market.BuyPill(m, AlchemyRules.Standard.IgnitionPillName);
            if (ignition != null) { world.EatPill(m, ignition); return; }
        }
        // 凡人过渡丹（2026-12-28 拍板「引气丹前，可以加一个气血丹过渡……让血气丹过渡一下……引气丹更难……多积累点人数」）：
        // 门丹不在架（或门丹价攒不够）时，未开脉者买服血气丹淬第一分血气——等待引气丹的中间站
        //（血气 5→10·先活过兽袭·攒出下一笔本钱）；已有半档不白吃（炼体不叠）；血气丹方 2026-12-28
        // 自妖兽血 2 瓶（300 灵晶）改野粟 3 份（4 灵晶）——过渡便宜于门（4＜6），旧方经济倒挂退役。
        if (!m.HasStartedCultivation)
        {
            var bloodQi = AlchemyRules.LianTiFamily.Single(q => q.Name == AlchemyRules.BloodQiPillName);
            if (m.LianTiHalf < bloodQi.HalfTiers && market.PillShelf.Any(p => p.Name == bloodQi.Name))
            {
                var shelf = market.PillShelf.First(p => p.Name == bloodQi.Name);
                if (m.LiquidStones >= ChiefMarket.PriceOfPill(AlchemyRules.Standard, shelf))
                {
                    var bought = market.BuyPill(m, bloodQi.Name);
                    if (bought != null) { world.EatPill(m, bought); return; }
                }
            }
        }
        // 符师配丹（2026-12-25 绘符再拍「画符配一个补气丹，就正好了」；2026-12-28 扩为补气丹族）：
        // 自身灵气不足下一张待画之符的引灵时，手头有补气丹族（补气丹 850 / 回灵丹 1500）即服；
        // 无则攒灵晶买丹（够补缺口的最小丹优先）；余灵晶留作买丹/买笔，不买别的。
        if (role == Endeavor.TalismanMaster)
        {
            var ownNeed = TalismanDrawNeed(market);
            if (ownNeed > 0 && m.Qi.Strands < ownNeed && m.Digesting.Strands == 0)
            {
                var missing = ownNeed - m.Qi.Strands;
                var heldCandidates = AlchemyRules.ReplenishPills
                    .Select(u => (unit: u, pill: m.Pills.FirstOrDefault(p => p.Name == u.Crop)))
                    .Where(x => x.pill != null).ToList();
                var heldPick = heldCandidates.Where(x => x.unit.QiPerUnit >= missing)
                    .OrderBy(x => x.unit.QiPerUnit).FirstOrDefault();
                if (heldPick.pill == null && heldCandidates.Count > 0)
                    heldPick = heldCandidates.OrderByDescending(x => x.unit.QiPerUnit).First();
                if (heldPick.pill != null)
                {
                    world.EatPill(m, heldPick.pill);
                    if (talismanStats != null) talismanStats.PillsUsed++;
                    return;
                }
                var shelfCandidates = AlchemyRules.ReplenishPills
                    .Select(u => (unit: u, pill: market.PillShelf.FirstOrDefault(p => p.Name == u.Crop)))
                    .Where(x => x.pill != null)
                    .Select(x => (x.unit, price: ChiefMarket.PriceOfPill(AlchemyRules.Standard, x.pill!)))
                    .Where(x => x.price > 0 && m.LiquidStones >= x.price).ToList();
                var buyPick = shelfCandidates.Where(x => x.unit.QiPerUnit >= missing)
                    .OrderBy(x => x.unit.QiPerUnit).FirstOrDefault();
                if (buyPick.unit == null && shelfCandidates.Count > 0)
                    buyPick = shelfCandidates.OrderByDescending(x => x.unit.QiPerUnit).First();
                if (buyPick.unit != null)
                {
                    var bought = market.BuyPill(m, buyPick.unit.Crop);
                    if (bought != null)
                    {
                        world.EatPill(m, bought);
                        if (talismanStats != null) talismanStats.PillsUsed++;
                        return;
                    }
                }
            }
            // 攒不够补气丹时回落寻常口粮/修行消费（先活下来、慢慢吸灵）；
            // 补气丹一旦买得起优先整丹服用（一丹正好补一画 850）。
        }
        var need = world.RootNeedOf(m);
        // 层进需对口气（2026-12-24 拍板）：练气 1~3 层的对口"丹"＝灵米/灵鱼肉/妖兽肉/纳气丹（可无丹——
        // 灵米、灵鱼肉、妖兽肉是口粮；纳气丹同对口、丹食全额）；4-6 层凝元丹、7-9 层固元丹；
        // 筑基期小层（初→中→后）培元丹（2026-12-24 四拍「整个筑基期也需要，筑基期专门的丹药」）。
        // 先凑对口来源（一年蕴藏后成可用对口气）；对口气+蕴藏未满本层需求则继续求购/服食，
        // 不把灵晶花在护身物上（吃别的不能顶层进）。
        var layerSources = world.Cultivation.LayerSourcesFor(m.RealmIndex, m.Layer);
        if (layerSources != null && layerSources.Contains(AlchemyRules.Standard.RationPillName)) // 练气 1~3 层：灵米/灵鱼肉/妖兽肉/纳气丹四味皆对口
        {
            var lowQi = m.PillQiStrandsOfAny(layerSources) + m.DigestingPillStrandsOfAny(layerSources);
            if (lowQi < need)
            {
                // 先服手头纳气丹（丹食全额 200 缕/粒）
                var heldRation = m.Pills.FirstOrDefault(p => p.Name == AlchemyRules.Standard.RationPillName);
                if (heldRation != null) { world.EatPill(m, heldRation); return; }
                // 有灵晶买纳气丹（300 灵晶/粒·全效）；先留 0 底——不吃饭进不了境
                if (m.LiquidStones >= 300 && market.PillShelf.Any(p => p.Name == AlchemyRules.Standard.RationPillName))
                {
                    var boughtRation = market.BuyPill(m, AlchemyRules.Standard.RationPillName);
                    if (boughtRation != null) { world.EatPill(m, boughtRation); return; }
                }
                // 灵晶不够纳气丹：买灵米/灵鱼肉/妖兽肉生食（半损活路——只认对口三味，不买野粟野草）
                EatLowTierFood(world, market, m);
                return; // 对口气未满：攒灵晶/等粮，不买护身物
            }
        }
        var layerPill = world.Cultivation.LayerPillFor(m.RealmIndex, m.Layer);
        if (layerPill != null)
        {
            var held = m.Pills.FirstOrDefault(p => p.Name == layerPill);
            if (held != null)
            {
                world.EatPill(m, held);
                return;
            }
            var pillQi = m.PillQiStrandsOf(layerPill) + m.DigestingPillStrandsOf(layerPill);
            if (pillQi < need)
            {
                if (market.PillShelf.Any(p => p.Name == layerPill))
                {
                    var bought = market.BuyPill(m, layerPill);
                    if (bought != null) world.EatPill(m, bought);
                }
                return; // 丹气未满：攒灵晶/等丹，不买护身物
            }
        }
        // 富而气满者：先买一张火球符持以挡劫（消耗品——遇险自动触发做功归天，不是被吸收的），
        // 有余灵晶再买一柄青锋剑护身（攻击之器，持有不吞——器不作丹食）。
        // 留 800 灵晶底子，按阶溢价买架上有货者（高阶器符价高——灵晶回流器师与原料卖家）
        if (m.Qi.Strands + m.Digesting.Strands >= need)
        {
            // 劫修未持幡而架上有幡：攒灵晶买幡优先于护身奢品（幡是吃饭家伙——6440 灵晶）
            if (role == Endeavor.Robber && !m.HasSoulBanner && market.PillShelf.Any(p => p.Name == SoulRules.BannerName))
                return;
            // 妖丹线（2026-12-26 拍板）：气满而炼体档未满架上的最高炼体丹——买一粒服之升档
            //（血气＝凡体本钱，与境界无关——猎人/劫修的战力投资优先于器符奢品）
            // 符师跳过：引灵就是饭——把随身灵气花在炼体丹上，明天就画不成符（引灵优先律）。
            if (role != Endeavor.TalismanMaster && TryBuyLianTiPill(world, market, m)) return;
            if (TryBuyTalisman(market, m, minReserve: 800)) talismanBought++;
            TryBuySword(market, m, minReserve: 800);
            return;
        }
        // 本层气未足：按手头灵晶吃口粮丹（量入为出；纳气丹 200 缕＝300 灵晶，留 2 倍丹价余灵晶才当饭：300→600）。
        // 门丹（筑基丹/九转金丹）只由 TryGate 在末层气满时临门购买。
        if (m.LiquidStones >= 600 && market.PillShelf.Any(p => p.Name == AlchemyRules.Standard.RationPillName))
        {
            var p = market.BuyPill(m, AlchemyRules.Standard.RationPillName);
            if (p != null) world.EatPill(m, p);
        }
        else if (m.LiquidStones >= 100 && (m.LiquidStones < 600 || (role == Endeavor.Farmer && m.Qi.Strands < 100)))
        {
            // 寒门（攒不够 2 倍丹价）才生食半损活路；有灵晶者攒着买丹——生药留给丹师炼成全效丹
            // 先看挂单簿：有农户挂卖单就直接对扫（粮灵晶点对点易主，市库无灵晶也能成交）
            var bookCrop = GoodCatalog.Edible.Select(u => u.Crop)
                .FirstOrDefault(c => market.SellOrdersOf(c).Any(o => o.Units > 0
                    && o.PricePerUnit <= GoodCatalog.ParityStonesPerUnit(c) + 1e-9));
            if (bookCrop != null)
            {
                if (!market.BuyOrdersOf(bookCrop).Any(o => o.Buyer == m && o.Units > 0))
                {
                    var (fromBookUnits, _) = world.PlaceBuyOrderInUnits(market, m, 1, bookCrop); // 买 1 个单位
                    if (fromBookUnits > 0)
                        world.EatRawHerb(m, Qi.Of(GoodCatalog.QiFor(bookCrop, fromBookUnits)), RawIngestPercent, bookCrop);
                }
                return;
            }
            // 初期生食：从市里买 1 个品种单位（有啥买啥）——半损活路
            var crop = GoodCatalog.Edible.Select(u => u.Crop)
                .OrderByDescending(c => market.GranaryUnitsOf(c)).First();
            if (market.GranaryUnitsOf(crop) <= 0)
            {
                // 荒年断炊（市无粮无丹）：灵晶留着（不自动捏碎——旧口径年年碎灵晶上万枚，货币供给永远起不来）
                return;
            }
            var (boughtUnits, _) = market.BuyGoodsInUnits(m, 1, crop);
            if (boughtUnits > 0)
                world.EatRawHerb(m, Qi.Of(GoodCatalog.QiFor(crop, boughtUnits)), RawIngestPercent, crop);
        }
    }

    /// <summary>练气 1~3 层凑对口气：买口粮生食（半损——只认包对口段里的**生食味**，丹另走；不买野粟野草；
    /// 优先对扫农户/渔户/猎户卖单，其次市仓）。入体半额按味记来源，化毕可顶 1~3 层层进。
    /// 口粮三味不硬编码——自包对口段滤去丹药（GoodCatalog 在册加工品）即得，改包即改菜谱。</summary>
    private static void EatLowTierFood(WildsWorld world, ChiefMarket market, Cultivator m)
    {
        // 炼气第 2 层（index 1）对口段＝包里的口粮四味；滤去丹（纳气丹等 processed），余即生食菜谱
        var sources = CultivationRules.Standard.LayerSourcesFor(0, 1);
        var crops = (sources ?? Array.Empty<string>())
            .Where(c => GoodCatalog.Of(c).Kind == GoodKind.Raw).ToArray();
        if (crops.Length == 0)
            crops = GoodCatalog.Edible.Where(u => u.Kind == GoodKind.Raw && u.Tier <= 2)
                .Select(u => u.Crop).ToArray(); // 包无对口段时兜底：groups.edible 生食（改包即改菜谱）
        foreach (var crop in crops)
        {
            if (m.LiquidStones < GoodCatalog.ParityStonesPerUnit(crop)) continue;
            if (!market.SellOrdersOf(crop).Any(o => o.Units > 0 && o.Seller != m
                    && o.PricePerUnit <= GoodCatalog.ParityStonesPerUnit(crop) + 1e-9)) continue;
            var (fromBookUnits, _) = world.PlaceBuyOrderInUnits(market, m, 1, crop);
            if (fromBookUnits > 0)
            {
                world.EatRawHerb(m, Qi.Of(GoodCatalog.QiFor(crop, fromBookUnits)), RawIngestPercent, crop);
                return;
            }
        }
        foreach (var crop in crops)
        {
            if (m.LiquidStones < GoodCatalog.ParityStonesPerUnit(crop)) continue;
            if (market.GranaryUnitsOf(crop) <= 0) continue;
            var (boughtUnits, _) = market.BuyGoodsInUnits(m, 1, crop);
            if (boughtUnits > 0)
            {
                world.EatRawHerb(m, Qi.Of(GoodCatalog.QiFor(crop, boughtUnits)), RawIngestPercent, crop);
                return;
            }
        }
    }

    /// <summary>买一柄仙剑护身（攻击之器——架上有货、付得起且留足底灵晶；持有不吞、不作丹食）。
    /// 2026-12-27 泛化：从青锋剑单品扩展为仙剑族——买得起的最贵一柄（T1青锋→T2玄铁→T3灵纹），
    /// 已有剑不重复购买（一柄终身护身）。</summary>
    private static bool TryBuySword(ChiefMarket market, Cultivator m, int minReserve)
    {
        // 已有任何仙剑即不重复购买
        if (m.Pills.Any(p => GoodCatalog.Of(p.Name).Family == "仙剑")) return false;
        // 买得起的最贵一柄（高阶优先）
        var pick = market.PillShelf
            .Where(p => GoodCatalog.Of(p.Name).Family == "仙剑")
            .Select(p => (p, price: ChiefMarket.PriceOfPill(AlchemyRules.Standard, p)))
            .Where(x => x.price > 0 && m.LiquidStones >= x.price + minReserve)
            .OrderByDescending(x => x.price).FirstOrDefault();
        if (pick.p == null) return false;
        return market.BuyPill(m, pick.p.Name) != null;
    }

    /// <summary>
    /// 买一粒炼体族丹（妖丹线·2026-12-26 拍板）：架上炼体族丹按半档从高到低扫（血气丹垫底引子——
    /// 付得起且**能真升档**（炼体不叠——半档 ≤ 已有半档的丹不白吃）即买服一粒。
    /// 名单/半档全自包 pillRole=quench 派生（AlchemyRules.LianTiFamily——改包即跟随）。
    /// 返回是否成交（成交即锁本息后续消费——炼体一粒一档）。
    /// </summary>
    private static bool TryBuyLianTiPill(WildsWorld world, ChiefMarket market, Cultivator m)
    {
        foreach (var (name, halfTiers) in AlchemyRules.LianTiFamily)
        {
            var shelf = market.PillShelf.FirstOrDefault(p => p.Name == name);
            if (shelf == null) continue;                            // 架上无此味
            if (halfTiers <= m.LianTiHalf) continue;                // 已有同档/高档——不白吃
            var price = ChiefMarket.PriceOfPill(AlchemyRules.Standard, shelf);
            if (price <= 0 || m.LiquidStones < price + 300) continue; // 留 300 灵晶底
            var bought = market.BuyPill(m, name);
            if (bought != null)
            {
                world.EatPill(m, bought);
                return true;
            }
        }
        return false;
    }

    /// <summary>阵法师日常（2026-12-25 拍板修正「阵法你理解成跟炼器一样呗。买好阵法可以自己布。
    /// 但是阵法做出来是专门的阵法师的失败帐的」）：与器师同律——在成品架上按方合阵（阵旗/阵盘为
    /// 器坊成品料），每个阵各自记失败账（未满实际所需必败：基础 4 败−阵门已掌握阵数〔floor 0〕：料废归天、记一败；满数成阵上架
    /// ——挂价＝继承阵材挂价合计＋成阵工费；买家买下时全款结算，工费归阵法师）。成阵即成品，买家买下后自行布置。
    /// 一年一炉；按门选阵两层序——学习层（未掌握·谱序）逐门学精、量产层（已掌握）按年轮作（2026-12-28·同符师按势选符口径）。</summary>
    private static void ActArrayMaster(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, ArrayCraftStats stats)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, GoodCatalog.YeSu.QiPerUnit);
        if (tick % 12 != 0) return;
        var year = tick / 12;
        // 按门选阵（2026-12-28 拍板·阵④扩谱——同符师「按势选符」两层口径）：
        // 学习层（未掌握·谱序）逐门学精——学费递减（同门已掌握阵数抵败数），门门学扎实不再摊薄；
        // 量产层（已掌握）按年轮作五阵（聚灵(农)→护山(守)→迷雾(避)→困兽(猎)→三才(高防)）。
        var roster = new[]
        {
            ArrayRules.SpiritGatherArrayName, ArrayRules.GuardArrayName,
            ArrayRules.MistArrayName, ArrayRules.TrapArrayName, ArrayRules.SanCaiArrayName,
        };
        var slot0 = (int)((year + (long)m.Id.Serial) % roster.Length);
        var order = roster
            .Select((name, idx) => (name, idx, mastered: m.IsCraftMastered(name, CraftMasteryRules.RequiredFailsFor(m, name))))
            .OrderBy(x => x.mastered ? 1 : 0)                                        // 学习层先行
            .ThenBy(x => x.mastered ? (x.idx - slot0 + roster.Length) % roster.Length : x.idx) // 量产轮作·学习按谱序
            .Select(x => x.name);
        foreach (var arrayName in order)
        {
            if (market.PillShelf.Count(p => p.Name == arrayName) >= 1) continue; // 架上有阵待售不重复开炉
            if (!market.HasArrayMaterialsFor(arrayName)) continue; // 缺阵旗/阵盘——不记败
            var crafted = market.CraftArray(m, arrayName);
            if (crafted == null)
            {
                stats.Failed++;
                Increment(stats.FailedByName, arrayName);
            }
            else
            {
                stats.Crafted++;
                Increment(stats.CraftedByName, arrayName);
                stats.FeesEarned += ArrayRules.CraftFeeOf(arrayName);
            }
            return; // 一年一炉
        }
    }

    /// <summary>买成品阵并自布：架上现成阵（阵法师合阵上架）、灵晶够阵价＋阵眼灵晶；买下后由本人布于自家灵田/所在据点。
    /// 买下后布置失败则阵留袋中（不耗阵眼——下次再试）。</summary>
    private static bool TryBuyAndPlaceArray(WildsWorld world, ChiefMarket market, Cultivator m,
        string arrayName, FarmPlot? plot = null, string? site = null)
    {
        if (plot != null)
        {
            if (plot.HasSpiritGatherArray) return false;
        }
        else
        {
            if (arrayName == ArrayRules.GuardArrayName && world.HasGuardArrayAt(site)) return false;
            if (arrayName == ArrayRules.MistArrayName && world.HasMistArrayAt(site)) return false;
            if (arrayName == ArrayRules.TrapArrayName && world.HasTrapArrayAt(site)) return false;
            if (arrayName == ArrayRules.SanCaiArrayName && world.HasSanCaiArrayAt(site)) return false;
        }
        var sample = market.PillShelf.FirstOrDefault(p => p.Name == arrayName);
        if (sample == null) return false;
        var price = ChiefMarket.PriceOfPill(AlchemyRules.Standard, sample);
        var eyes = ArrayRules.EyeStonesOf(arrayName);
        if (price <= 0 || m.LiquidStones < price + eyes) return false;
        var bought = market.BuyPill(m, arrayName);
        if (bought == null) return false;
        return world.PlaceArrayFromBag(m, arrayName, plot: plot, site: site);
    }

    /// <summary>买火球符护身（消耗品——持有待险：兽袭/被劫自动触发做功归天；一张烧掉一张补，
    /// 富者可持数张连用——复购让钱持续回流绘符人）。挑买得起的里最贵的一张——高阶符先买。</summary>
    private static bool TryBuyTalisman(ChiefMarket market, Cultivator m, int minReserve)
    {
        const int maxHeld = 5; // 一人随身至多五张（储物袋有量——纸符不占盘但袋有形）
        var pick = market.PillShelf
            .Where(p => CraftCatalog.IsTalisman(p.Name))
            .Select(p => (p, price: ChiefMarket.PriceOfPill(AlchemyRules.Standard, p)))
            .Where(x => x.price > 0 && m.LiquidStones >= x.price + minReserve)
            .OrderByDescending(x => x.price).FirstOrDefault();
        if (pick.p == null) return false;
        if (m.Pills.Count(p => CraftCatalog.IsTalisman(p.Name)) >= maxHeld) return false;
        return market.BuyPill(m, pick.p.Name) != null; // 买入随身持有——不是被吸收的（用符走 BurnWardTalisman）
    }

    private static void TryGate(WildsWorld world, ChiefMarket market, Cultivator m)
    {
        if (m.IsCapped || world.Ladder.IsCap(m.RealmIndex)) return; // 至境无门（金丹圆满）
        if (!world.Ladder.IsLastLayer(m.RealmIndex, m.Layer)) return;
        // 未到黄金窗口不掷（门外早掷成数只有一成——白费门丹与一生限次，攒着等窗口才是正路）
        if (m.AgeInTicks < (RealmGate.GateOf(m.RealmIndex)?.WindowMinTicks ?? long.MaxValue)) return;
        var pillName = world.Cultivation.GatePillFor(m.RealmIndex); // 筑基门＝筑基丹；金丹门＝九转金丹（包 realms[].gate.pill）
        if (pillName == null) return;
        var result = world.Breakthrough(m);
        if (result == BreakthroughResult.NoPill)
        {
            // 门丹丹气未满：临门购一粒即服（一年蕴藏后成丹气；闭关中由 Retreating 守住）
            var bought = market.BuyPill(m, pillName);
            if (bought != null) world.EatPill(m, bought);
        }
    }

    /// <summary>子门尝试（2026-12-28 拍板·练气三段套娃·中后期之间加门丹）：
    /// 当 Cultivate 返回 AtSubGate（当前层是带 subGate 的 stage 末层）时，尝试破子门。
    /// 与 TryGate 同构——临门购丹、服丹闭关、掷骰破门。</summary>
    private static void TrySubGate(WildsWorld world, ChiefMarket market, Cultivator m)
    {
        if (m.IsCapped) return;
        var pillName = world.Cultivation.SubGatePillFor(m.RealmIndex, m.Layer);
        if (pillName == null) return; // 无子门
        var subGate = world.Cultivation.SubGateOf(m.RealmIndex, m.Layer);
        if (subGate == null) return;
        // 未到窗口不掷（同 TryGate 逻辑——早掷白费丹与限次）
        if (m.AgeInTicks < subGate.WindowMinTicks) return;
        var result = world.SubGateBreakthrough(m);
        if (result == BreakthroughResult.NoPill)
        {
            var bought = market.BuyPill(m, pillName);
            if (bought != null) world.EatPill(m, bought);
        }
    }

    /// <summary>亡者享年均龄（2026-12-27 拍板「只统计最终存活的年纪」——坐化/劫杀/决斗亡者的均龄；
    /// 被兽噬的初始牺牲不入均寿——残酷修仙界有牺牲，但牺牲不拉低生者的寿数账）。</summary>
    private static string DeathAgeStat(List<long> deathAges)
    {
        if (deathAges.Count == 0) return "—";
        long sum = 0;
        foreach (var a in deathAges) sum += a;
        return $"{sum / deathAges.Count} 岁/{deathAges.Count} 人";
    }

    private static string PopStat(WildsWorld world)
    {
        if (world.Cultivators.Count == 0) return "—";
        long sum = 0;
        foreach (var m in world.Cultivators) sum += m.AgeInTicks;
        return $"{sum / world.Cultivators.Count / 12} 岁";
}
}
