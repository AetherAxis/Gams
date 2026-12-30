namespace QiCycle.Application.Sim;

using QiCycle.Application.Rng;

using QiCycle.Domain.Common;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;

/// <summary>
/// 荒野世界局 · 角色卷（partial）——九业代理（农/矿/猎/丹/器/符/阵/劫/野采）的逐息行为、
/// 席位 RoleSlot、吃食/买剑/买符/破门等决策原语。代理行为不入 DESIGN——换打法不改账。
/// </summary>
public static partial class WildsSteadySim
{

    private sealed class RoleSlot
    {
        public string Site { get; }
        public Endeavor Role { get; }
        public FarmPlot? Plot { get; }
        public StoneMine? Mine { get; }
        public string? ForageKind { get; set; }   // set：换线律（决策器一步）岁首可改线
        public Cultivator? Holder { get; set; }

        public RoleSlot(string site, Endeavor role, FarmPlot? plot = null, StoneMine? mine = null,
            string? forageKind = null)
        {
            Site = site;
            Role = role;
            Plot = plot;
            Mine = mine;
            ForageKind = forageKind;
        }
    }

    private static string RoleLabel(Endeavor role) => role switch
    {
        Endeavor.Farmer => "灵农",
        Endeavor.Miner => "矿工",
        Endeavor.Hunter => "猎户",
        Endeavor.Alchemist => "丹师",
        Endeavor.Artisan => "器师",
        Endeavor.TalismanMaster => "符师",
        Endeavor.ArrayMaster => "阵法师",
        Endeavor.Robber => "劫修",
        _ => "散修",
    };

    private static string RoleName(Endeavor role) => role switch
    {
        Endeavor.Farmer => "农",
        Endeavor.Miner => "矿",
        Endeavor.Hunter => "猎",
        Endeavor.Alchemist => "丹",
        Endeavor.Artisan => "器",
        Endeavor.TalismanMaster => "符",
        Endeavor.ArrayMaster => "阵",
        Endeavor.Robber => "劫",
        _ => "散",
    };

    /// <summary>按品种单位显示仓货：「灵米 3 束（含灵气 300）」（单位含灵气查 GoodCatalog）。</summary>
    private static string FormatStack(ChiefMarket? market, string crop)
    {
        var u = GoodCatalog.Of(crop);
        return $"{crop} {(market?.GranaryUnitsOf(crop) ?? 0)} {u.Unit}（含灵气 {(market?.GranaryOf(crop).Strands ?? 0)}）";
    }

    private static Qi GatherIfMature(WildsWorld world, Cultivator m, string site, long minStrands)
    {
        var herb = world.HerbsAt(site).FirstOrDefault(h => h.Stored.Strands >= minStrands);
        return herb == null ? Qi.Zero : world.GatherHerb(herb, m);
    }

    /// <summary>
    /// 无市时代（立市前）的生计：无交易、无挂单、无丹可买——修士各自野采自食、各安其业：
    /// 野草自采入体；农夫种收自家田；矿工照常投工采灵晶（第一枚灵晶与立市股都从劳动里来）；
    /// 猎户杀兽取材自用（不卖市）。立市后切回市场编排（Act*）——不涉任何 ChiefMarket 调用。
    /// </summary>
    private static void ActSubsistence(WildsWorld world, Cultivator m, RoleSlot slot)
    {
        // 野采留青：蓄到 100 缕（一束灵米当量）才采——幼草留着长；立市前无市可卖，
        // 采光了大家只剩碎缕凑不出开矿的百缕工本（荒年自产自销的活路）。
        const long MatureStrands = 100;
        if (m.Qi.Strands < 180) GatherIfMature(world, m, slot.Site, MatureStrands);

        switch (slot.Role)
        {
            case Endeavor.Farmer:
            {
                var plot = slot.Plot!;
                var unitQi = GoodCatalog.Of(plot.Crop).QiPerUnit;
                if (SpendableQi(world, m) < unitQi) GatherIfMature(world, m, slot.Site, MatureStrands);
                if ((plot.Holder == null || plot.Holder == m.Id) && SpendableQi(world, m) >= unitQi)
                {
                    for (var i = 0; i < 3 && plot.Crops.Count < 3 && SpendableQi(world, m) >= unitQi; i++)
                        if (plot.Plant(m, Qi.Of(unitQi)).Strands <= 0) break;
                }
                plot.HarvestAll(m);
                break;
            }
            case Endeavor.Miner:
            {
                var mine = slot.Mine!;
                mine.HarvestAll(m); // 年满采晶：谁采归谁（灵晶随身——立市凑股/日后买粮的本钱）
                // 挖矿分层（2026-12-28 拍板）：未开脉浅挖灵晶（工本 10 缕）·开脉深采灵石（工本 100 缕）
                var villagerSeed = MineRules.Standard.SeedQiOf(m.HasStartedCultivation);
                if (StonesLive(world, null) < MoneySupplyTarget && m.LiquidStones < 2400 && mine.Shaft.Count < 2)
                {
                    for (var i = 0; i < 2 && mine.Shaft.Count < 2; i++)
                    {
                        if (SpendableQi(world, m) >= villagerSeed)
                        {
                            if (mine.InvestLabour(m) <= 0) break;
                        }
                        else if (m.LiquidStones >= villagerSeed)
                        {
                            if (mine.InvestStone(m) <= 0) break;
                        }
                        else break;
                    }
                }
                break;
            }
            case Endeavor.Hunter:
            {
                var power = world.StrengthOf(m);
                var target = world.BeastsAt(slot.Site)
                    .Where(b => b.Stored.Strands <= power)
                    .OrderByDescending(b => b.Stored.Strands).FirstOrDefault();
                if (target != null) world.HuntBeast(target, m);
                break;
            }
        }
    }

    /// <summary>野粟卖钱：野采一株长成的野粟（满 100 缕＝一份）整株易主，按含灵折灵晶入市
    /// （纯交易场所寄售上架——买家成交时全款归卖家，不铸灵晶不垫付）——记账原料产出「野粟」与野采直卖份数。
    /// 未长成的草不采、不折份；人体余气也不折野粟——野粟货品只从真长成的野草里来。
    /// 返回本株售得灵气当量（缕）——换线律按**行动者所在线**记账（批九·修农线分子归属）。</summary>
    private static long HarvestGrassAndSell(WildsWorld world, ChiefMarket market, Cultivator m, string site,
        Dictionary<string, long> rawSold, YeSuSaleStats stats)
    {
        // 浅采留青（2026-12-28 拍「草 3000 年全枯」）：蓄到留青线才采——幼草留着长，
        // 逐息围猎曾让 42 株草全数掐苗（破土即薅·存灵永零·野粟线名存实亡）。
        var herb = world.HerbsAt(site).FirstOrDefault(h => h.Stored.Strands >= GrassLeaveGreenStrands);
        if (herb == null) return 0;
        var (_, units, paid) = world.GatherHerbAndSell(market, herb, m);
        if (units <= 0) return 0;
        Increment(rawSold, ChiefMarket.YeSuCrop, units);
        stats.GrassSoldUnits += units;
        stats.GrassPaidStones += paid;
        return units * GoodCatalog.YeSu.QiPerUnit;
    }

    /// <summary>在册钱币（灵晶当量枚数）：灵晶枚＋灵石×100（2026-12-28 灵石实物化——钱供给按支付力计）。</summary>
    private static long StonesLive(WildsWorld world, ChiefMarket? market)
        => (market?.StoneStock ?? 0)
           + world.Cultivators.Sum(m => (long)m.LiquidStones)
           + world.GroundBags.Sum(b => (long)(b.Stones + b.LingShi * Cultivator.LingShiSealedQi))
           + world.Beasts.Sum(b => (long)(b.CarriedBag is { } bag ? bag.Stones + bag.LingShi * Cultivator.LingShiSealedQi : 0));

    /// <summary>当前层/破门必须留住的对口气（同类来源不可折卖折花——每一缕必须吃对应的丹/口粮）。</summary>
    private static long ProtectedPillQi(WildsWorld world, Cultivator m)
    {
        var sources = world.Cultivation.LayerSourcesFor(m.RealmIndex, m.Layer);
        if (sources == null && world.Ladder.IsLastLayer(m.RealmIndex, m.Layer))
        {
            // 门丹一粒开门（2026-12-25 八拍）：末层修士只备一粒化毕丹气（不足一粒才当「对口」去买）；
            // 已有一粒在手——末层需求用普通气攒（口粮照吃，层进不认但气在身）
            var gate = world.Cultivation.GatePillFor(m.RealmIndex);
            if (gate is not null
                && m.PillQiStrandsOf(gate) + m.DigestingPillStrandsOf(gate) < GoodCatalog.Of(gate).QiPerUnit)
                sources = new[] { gate };
        }
        return sources == null ? 0 : m.PillQiStrandsOfAny(sources);
    }

    /// <summary>可自由折卖/投工的余气（扣除须留住的对口丹气）。</summary>
    private static long SpendableQi(WildsWorld world, Cultivator m)
        => Math.Max(0, m.Qi.Strands - ProtectedPillQi(world, m));

    private static void ActFarmer(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        Dictionary<string, long> rawSold)
    {
        var plot = slot.Plot!;
        var unitQi = GoodCatalog.Of(plot.Crop).QiPerUnit; // 一株种苗＝一品种单位（灵米 100/地脉参 100/墨鳞芝 150/月魄莲 200/赤阳果 300/紫髓芝 450/玉髓莲 600）
        if (SpendableQi(world, m) < unitQi) GatherIfMature(world, m, slot.Site, GrassLeaveGreenStrands); // 高阶药种本贵——攒够本钱再下种
        if ((plot.Holder == null || plot.Holder == m.Id) && SpendableQi(world, m) >= unitQi)
        {
            for (var i = 0; i < 3 && plot.Crops.Count < 3 && SpendableQi(world, m) >= unitQi; i++)
                if (plot.Plant(m, Qi.Of(unitQi)).Strands <= 0) break;
        }
        plot.HarvestAll(m);
        // 聚灵阵是成品：阵法师合阵上架，田主买下后自行布于自家灵田（另嵌阵眼灵晶 2 枚）
        if (plot.Holder == m.Id) TryBuyAndPlaceArray(world, market, m, ArrayRules.SpiritGatherArrayName, plot: plot);
        // 农夫留足下季种本＋对口丹气（ProtectedPillQi）——余粮卖市。
        // 【不放 selfNeed 进 reserve】：气是卖粮的原料，囤气＝囤货断粮（seed7 曾 327 束/千年断供
        // 全镇）；农夫的修为走正路——卖粮得灵晶→买对口丹吃（ConsumePills 对口路径·金字塔供养律）。
        var reserve = unitQi * 3 + ProtectedPillQi(world, m);
        if (m.Qi.Strands > reserve)
        {
            var sellUnits = (m.Qi.Strands - reserve) / unitQi;
            if (sellUnits > 0)
            {
                // 早市挂单：农户先在挂单簿挂一口卖单（2 株），矿工等有灵晶买粮者来对扫——
                // 粮灵晶按品种单位点对点成交，不靠市库垫灵晶；未撮合的余粮仍寄售入仓（供丹师炼药）
                var hasOrder = market.SellOrdersOf(plot.Crop).Any(o => o.Seller == m && o.Units > 0);
                var directUnits = hasOrder ? 0 : Math.Min(sellUnits, 2);
                if (directUnits > 0) world.PlaceSellOrderInUnits(market, m, directUnits, plot.Crop);
                var restUnits = sellUnits - directUnits;
                if (restUnits > 0)
                {
                    // 只计实收（现结＋寄售入仓）单位；挂单成交另在 OrderMatched 事件里计
                    var (sold, _) = market.SellGoodsOrConsignInUnits(m, restUnits, plot.Crop);
                    if (sold > 0) Increment(rawSold, plot.Crop, sold);
                }
            }
        }
    }

    private static void ActMiner(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 180) GatherIfMature(world, m, slot.Site, GrassLeaveGreenStrands);
        var mine = slot.Mine!;
        // 年满采晶：谁采归谁（本洞矿工）；在册晶超上限仍收熟晶（已熟的不能烂在洞），只是不再投新工。
        // 挖矿分层（2026-12-28 拍板「引气之前，挖的只能是灵晶……引气后才能挖矿，挖灵石」）：
        // 未开脉浅挖灵晶（工本 10 缕）·开脉深采灵石（工本 100 缕）——投工门槛按身份取工本。
        var seedQi = MineRules.Standard.SeedQiOf(m.HasStartedCultivation);
        var harvested = mine.HarvestAll(m);
        var invested = 0L;
        if (StonesLive(world, market) < MoneySupplyTarget && m.LiquidStones < 2400 && mine.Shaft.Count < 2)
        {
            for (var i = 0; i < 2 && mine.Shaft.Count < 2; i++)
            {
                if (SpendableQi(world, m) >= seedQi) // 体内攒足工本缕即可投工（wiki 徒手起挖口径——旧 140 缓冲撤）
                {
                    var labour = mine.InvestLabour(m);
                    if (labour <= 0) break;
                    invested += labour;
                }
                else if (m.LiquidStones >= seedQi)
                {
                    var stone = mine.InvestStone(m);
                    if (stone <= 0) break;
                    invested += stone;
                }
                else break;
            }
        }
        // 护山阵是成品：阵法师合阵上架，矿工买下后自行布于所在矿地（另嵌阵眼灵晶 3 枚）
        if (tick % 12 == 0) TryBuyAndPlaceArray(world, market, m, ArrayRules.GuardArrayName, site: slot.Site);
        // 迷雾阵（2026-12-28 拍板·练气中后期防御阵）：矿地也可布——兽袭 50% 迷失不袭
        if (tick % 12 == 0) TryBuyAndPlaceArray(world, market, m, ArrayRules.MistArrayName, site: slot.Site);
        // 困兽阵（2026-12-28 拍板·阵④·守转猎）：矿地也可布——游兽受困滞留不袭人，困久自破遁走
        if (tick % 12 == 0) TryBuyAndPlaceArray(world, market, m, ArrayRules.TrapArrayName, site: slot.Site);
        // 三才防御阵（2026-12-28 拍板·高阶守阵）：矿地也可布——守地兽威 ×50%（护山阵之上的顶阵）
        if (tick % 12 == 0) TryBuyAndPlaceArray(world, market, m, ArrayRules.SanCaiArrayName, site: slot.Site);
        // 矿脉副产：矿石（矿工劳动自钱包抽灵，按品种单位入市——供器师铸剑炼器；五矿轮出，钱包不足则取出得起的）
        // 九拍冷启动：矿不自凝——当年本洞有投工/采出才有副产（无人挖掘，矿一缕不出）；
        // 首笔工本走野采攒百缕（旧版第 1 年白给 1140 缕的旁路已堵）
        if (tick % 12 == 0 && (harvested > 0 || invested > 0))
            ProduceRawAnnual(world, market, m, GoodCatalog.Ores, tick, rawSold,
                new Dictionary<string, long>(), "矿脉副产");
    }

    private static void ActHunter(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 300) GatherIfMature(world, m, slot.Site, GrassLeaveGreenStrands);
        // 猎人置办武器（2026-12-28 拍板「器，似乎可以加一个铁剑，增加凡人打妖兽的能力」）：
        // 无剑猎人岁首看架——仙剑族买得起的最贵一柄即购（铁剑 90 灵晶＝猎人一猎的兽肉款·
        // C 路安全投资：持剑 +25% 战力——凡体血气 10＋随身 20 缕＝30 → 37，T1 40 缕段不再送命）；
        // 已有剑不重购（一柄终身）；富修剑线照旧走消费分支（TryBuySword 留 800 底买青锋+）。
        if (tick % 12 == 0) TryBuySword(market, m, minReserve: 20);
        // 九拍两轨：游兽（荒狼/火狐/蛟龙/杂兽）是猎杀型——取材，逢兽皆杀、**不入兽栏**；
        // 兽栏只收捕捉型（灵牛/灵鱼）。上山寻牛：灵牛棚空则猎户年节上山寻一牛入栏
        //（栏容一头——满则不再上山；坐骑之用游戏侧待接线）
        if (tick % 12 == 0) world.SeekOxIntoPen(m);
        var power = world.StrengthOf(m); // 武装加成统一走领域 PowerOf（持剑+30%·符+5%/张）
        var target = world.BeastsAt(slot.Site)
            .Where(b => b.Stored.Strands <= power)
            .OrderByDescending(b => b.Stored.Strands).FirstOrDefault();
        var killed = target != null && world.HuntBeast(target, m);
        if (!world.Cultivators.Contains(m)) return;
        // 护山阵是成品：阵法师合阵上架，猎户买下后自行布于所在猎林（另嵌阵眼灵晶 3 枚）
        if (tick % 12 == 0) TryBuyAndPlaceArray(world, market, m, ArrayRules.GuardArrayName, site: slot.Site);
        // 迷雾阵（2026-12-28 拍板）：猎林也可布——兽袭 50% 迷失不袭
        if (tick % 12 == 0) TryBuyAndPlaceArray(world, market, m, ArrayRules.MistArrayName, site: slot.Site);
        // 困兽阵（2026-12-28 拍板·阵④·守转猎）：猎林正配——游兽受困滞留阵中，猎户困而猎之
        if (tick % 12 == 0) TryBuyAndPlaceArray(world, market, m, ArrayRules.TrapArrayName, site: slot.Site);
        // 三才防御阵（2026-12-28 拍板·高阶守阵）：猎林也可布——守地兽威 ×50%（护山阵之上的顶阵）
        if (tick % 12 == 0) TryBuyAndPlaceArray(world, market, m, ArrayRules.SanCaiArrayName, site: slot.Site);
        // 猎获兽材（2026-12-26 并轨）：毙兽已按物种掉落表分解（血/肉/皮/筋/妖丹TN 入随身）——
        // 杀兽即卖市（SellLootToMarket）——旧式「只在年 tick 卖」把 11/12 的猎获（血/皮/妖丹）
        // 滞留在猎户体内永不入市（妖兽血 98 瓶/千年 vs 毙兽 1408）→ 炼体丹T2~T4/高阶符皮料断供；
        // 猎获当场入市，练气三段（中T2火狐·后T3铁背猪·筑基门T4蛟龙）的兽材线才真正流动。
        if (killed)
            SellLootToMarket(market, m, rawSold);
    }

    private static void ActAlchemist(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot)
    {
        var alchemy = AlchemyRules.Standard;
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, GrassLeaveGreenStrands);
        // 合炼按丹谱次序（2026-12-24 二拍入册；三拍九转金丹入册；四拍筑基期培元丹入册；
        // 2026-12-25 七拍玄元丹入册——金丹期层丹）：
        //   九转金丹（四阶门丹·需九转金丹方·备 1 粒）→ 筑基丹（三阶门丹·公开方·备 1 粒）
        //   → 培元丹（三阶筑基期层丹·公开方·备 4 粒——筑基初→中需 3 粒、中→后需 4 粒）
        //   → 玄元丹（四阶金丹期层丹·公开方·备 3 粒——金丹小层层进批量吃）
        //   → 固元丹（二阶·公开方·备 3 粒）→ 凝元丹（一阶·需凝元丹方在身·备 4 粒）
        //   → 引气丹（开脉·备 6 粒）→ 补气丹（绘符配丹·一丹 850 补一画 850·备 4 粒——符线的命脉：
        //     符师等补气丹出来才能真正出现·2026-12-26 拍板补一句「丹师囤料」：炼前首席先囤齐 7 束米）
        //   → 纳气丹（口粮丹·公开方·备 2 粒）。
        // 配方全公开（九拍）——丹师按市况试烧；未掌握的方反复烧料学习（学费归天），满数必成
        // 囤料律（2026-12-26 拍板· generalized「口粮丹与补气丹全味囤料」；2026-12-28 炉制批扩入
        // 血气丹——一炉 30 份野粟的料门槛起）纳气丹/补气丹/血气丹要各味料同仓才能开炉——料被
        // 低段修士零买光了就永远开不了炉；首席丹师每年按配方全味挂买单（P2P 点对点扫农户卖单·
        // 货款直接归卖家）买到手，再寄售入仓（料到仓·寄售挂价即买入所付——由后续卖丹款结清）。
        // 倒手一圈，料位在仓，饭碗与符线与凡人过渡线不断供。
        foreach (var pillName in new[] { AlchemyRules.Standard.RationPillName, alchemy.QiReplenishPillName, "血气丹" })
        {
            var recipe = alchemy.IngredientsOf(pillName);
            if (recipe.Count == 0) continue;
            if (market.HasIngredientsFor(pillName)) continue;   // 料已齐——不用囤
            foreach (var ing in recipe)
            {
                var have = market.GranaryUnitsOf(ing.Crop);
                if (have >= ing.Units) continue;
                // 囤不起就先算（明年来）——实付口径（单位 parity×缺口）。旧 ×100 是隐含灵米 parity
                //（100 缕/束）；对多单位低价料方失真——血气丹一炉 30 份野粟门槛 3000 灵晶·丹师永不开炉
                //（2026-12-28 炉制批修正）。
                var need = ing.Units - have;
                var parity = (long)Math.Ceiling(GoodCatalog.ParityStonesPerUnit(ing.Crop));
                if (m.LiquidStones < need * parity) break; // 支付力（灵石折算）——囤料实付口径
                // 先买仓货（BuyGoodsInUnits——寄售货按挂价分配表结算给料主）；仓空再挂买单扫农户
                var (boughtUnits, _) = market.BuyGoodsInUnits(m, ing.Units - have, ing.Crop);
                if (boughtUnits < ing.Units - have)
                {
                    var (fromBook, _) = world.PlaceBuyOrderInUnits(market, m, ing.Units - have - boughtUnits, ing.Crop);
                    boughtUnits += fromBook;
                }
                if (boughtUnits > 0) market.SellGoodsOrConsignInUnits(m, boughtUnits, ing.Crop);
            }
        }
        // 凡人过渡丹专炉线（2026-12-28 炉制批）：血气丹不占年轮作位——门丹/层丹/口粮丹常年在架
        // 缺货，每年一炉的轮作名额到不了队尾（引气丹年产约 1.3 炉·纳气丹是 150 人量级主粮——
        // seed3/7 血气丹产 0 的根因：轮作轮不到，不是料不到）。架存低于备线且料齐即开炉
        // （一炉 10 颗·成丹率 70%·每颗 2 缕 3 灵晶）；学习失败照旧烧料归天（学费 2 败×30 缕）。
        if (market.PillShelf.Count(p => p.Name == "血气丹") < 12
            && market.HasIngredientsFor("血气丹"))
        {
            var transition = market.CraftPill(m, "血气丹");
            if (transition != null) return; // 过渡丹开炉即收工——其余照旧轮作
        }
        // 层进主粮丹专炉线（2026-12-29 九拍「塔基拥堵，纳气丹的产能调一下，让人爬起来」）：
        // 纳气丹同律不占年轮作位——3000 年长局实证旧方卡灵鱼肉（鱼泽宰取 0.8 份/年 → 丹产 0.5/年
        // ·一层 777 人爬不动·灵米却满仓 1500 缕）；九拍方改灵米×2（200 缕守恒·旧鱼肉方退役——
        // 血气丹改野粟方同例）后产能随灵米田流；架存低于 12 且料齐即开炉（1 料 1 丹·丹食全额
        // 200 缕——生食半损的两倍效率：两束灵米炼服抵四束生吃，塔基爬速翻倍）。
        if (market.PillShelf.Count(p => p.Name == AlchemyRules.Standard.RationPillName) < 12
            && market.HasIngredientsFor(AlchemyRules.Standard.RationPillName))
        {
            var ration = market.CraftPill(m, AlchemyRules.Standard.RationPillName);
            if (ration != null) return; // 主粮开炉即收工——其余照旧轮作
        }
        // 2026-12-27 瓶颈调优·保留原始自上而下优先级（高阶丹快速跳过后·凝元丹先于引气丹尝试·
        // 丹师能在灵米被饭口吃光前抢到料）。原始顺序不变——结金丹先试（快速失败/成功不消耗地脉参）→筑基丹。
        if (TryCraftPill(market, m, alchemy.CoreGatePill, 2)) return;        // 结金丹（不消耗地脉参·料齐才做·料不齐秒跳过）
        if (TryCraftPill(market, m, alchemy.FoundationGatePill, 2)) return;  // 筑基丹（消耗地脉参·排结金丹后）
        if (TryCraftPill(market, m, alchemy.FoundationLayerPill, 4)) return; // 培元丹
        if (TryCraftPill(market, m, alchemy.CoreLayerPill, 3)) return;       // 玄元丹
        if (TryCraftPill(market, m, alchemy.Tier2Pill, 3)) return;           // 固元丹
        if (TryCraftPill(market, m, "破障丹", 2)) return;                    // 子门丹（练气中期→后期·2026-12-28 拍板·备 2 粒）
        if (TryCraftPill(market, m, alchemy.Tier1Pill, 4)) return;           // 凝元丹
        if (TryCraftPill(market, m, AlchemyRules.Standard.IgnitionPillName, 6)) return;   // 引气丹
        if (TryCraftPill(market, m, "回灵丹", 2)) return; // 四阶补气丹（顶符配丹·1500 缕·2026-12-28 拍板·备 2 粒）
        if (TryCraftPill(market, m, AlchemyRules.Standard.QiReplenishPillName, 4)) return; // 补气丹
        if (TryCraftPill(market, m, "聚气丹", 4)) return;  // 一阶补气丹（补气族入门档·300 缕·2026-12-28 拍板·小说聚气丹）
        if (TryCraftPill(market, m, AlchemyRules.Standard.RationPillName, 60)) return;    // 纳气丹（层进主粮·岁首 bulk 补位——日常补货走专炉线·九拍）
        // 凡人过渡丹血气丹已改专炉线（见轮作前——2026-12-28 拍板「引气丹前，可以加一个气血丹过渡……
        // 让血气丹过渡一下」重定位：引气丹无货/凡人攒不够门丹时的等待期淬体，Consumption 未开脉分支
        // 兜底买服；旧妖丹线引子位退役——不再与炼体丹抢妖兽血，血料竞争链只剩炼体丹 T1~T4）。
        // 妖丹线（2026-12-28 炼气三段丰富·高阶先试）：T2+ 妖丹稀缺（兽段骰 12/6/2% 且 20% 概率位）——
        // 高阶先试：料齐即用，料不齐秒跳过；低阶垫后（血气丹已于同日改野粟方上调为凡人过渡丹）。
        if (TryCraftPill(market, m, "炼体丹T4", 1)) return; // 血 4+妖丹T4 → 血气 45（蛟龙段·同构律收官）
        if (TryCraftPill(market, m, "炼体丹T3", 2)) return; // 血 3+妖丹T3 → 血气 35（铁背猪段）
        if (TryCraftPill(market, m, "炼体丹T2", 2)) return; // 血 2+妖丹T2 → 血气 25（火狐段）
        if (TryCraftPill(market, m, "炼体丹T1", 3)) return; // 血+妖丹T1 → 血气 15（荒狼段猎手底气）
    }

    private static bool TryCraftPill(ChiefMarket market, Cultivator m, string pillName, int stockCap)
    {
        if (market.PillShelf.Count(p => p.Name == pillName) >= stockCap) return false;
        if (!market.HasIngredientsFor(pillName)) return false;
        return market.CraftPill(m, pillName) != null;
    }

    private static void ActArtisan(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> crafted, bool isLeadArtisan)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, GrassLeaveGreenStrands);
        // 万魂幡：劫修持幡的唯一来路——器坊五料合炼上架（不预置、不凭空出现；劫修攒灵晶买下装幡）。
        // 造幡免败（mastery 0，料齐即成一炉；炼成即掌握器门一种、同门后续器方少败一次）。
        // 四阶法器由器坊首席一人专攻（避免三名器师各烧各的妖丹——同一人炼成方能计作器门熟练）；
        // 料齐即炼（不压到年首——丹/皮本来就稀，攒齐一炉就开炉）。
        if (isLeadArtisan
            && market.PillShelf.All(p => p.Name != SoulRules.BannerName)
            && market.HasCraftIngredientsFor(SoulRules.BannerName))
        {
            var banner = market.CraftGood(m, SoulRules.BannerName);
            if (banner != null) { Increment(crafted, SoulRules.BannerName, 1); return; }
        }
        if (tick % 12 != 0) return;
        // 器坊供应符笔（百工方——净方妖筋一条＝180 缕）：符笔一支终身可用——只在无人持笔
        // 且架上无笔时造一支（符师身故笔灭后补新笔，平时不重复造）
        if (!world.Cultivators.Any(c => c.HasBrush)
            && market.PillShelf.All(p => p.Name != TalismanRules.BrushName)
            && market.HasCraftIngredientsFor(TalismanRules.BrushName))
        {
            var brush = market.CraftGood(m, TalismanRules.BrushName);
            if (brush != null) { Increment(crafted, TalismanRules.BrushName, 1); return; }
        }
        // 器坊造器与阵材（合炼守恒——灵符由符师专司绘符；护山/聚灵两阵由阵法师合阵上架，器坊只出阵旗/阵盘）
        // 阵材优先：阵旗/阵盘是阵法师的料——架存低于备料线先造（其余器谱按年轮转）
        var priorityMaterials = ((tick / 12 + (long)m.Id.Serial) & 1) == 0
            ? new[] { ArrayRules.FlagName, ArrayRules.PlateName }
            : new[] { ArrayRules.PlateName, ArrayRules.FlagName };
        foreach (var product in priorityMaterials)
        {
            var cap = product == ArrayRules.FlagName ? 4 : 3; // 阵旗备四杆（护山阵要两杆）·阵盘备三面
            if (market.PillShelf.Count(p => p.Name == product) >= cap) continue;
            if (!market.HasCraftIngredientsFor(product)) continue;
            var made = market.CraftGood(m, product);
            if (made != null) { Increment(crafted, product, 1); return; }
        }
        var recipes = CraftCatalog.All;
        var start = (int)((tick / 12 + (long)m.Id.Serial) % recipes.Count);
        for (var k = 0; k < recipes.Count; k++)
        {
            var recipe = recipes[(start + k) % recipes.Count];
            if (CraftCatalog.IsTalisman(recipe.Product) || recipe.Product == TalismanRules.BrushName
                || ArrayRules.IsArray(recipe.Product)
                || recipe.Product is ArrayRules.FlagName or ArrayRules.PlateName) continue; // 符/阵/阵材各有专司或已在上优先试过
            if (market.PillShelf.Count(p => p.Name == recipe.Product) >= 1) continue;
            if (!market.HasCraftIngredientsFor(recipe.Product)) continue;
            var made = market.CraftGood(m, recipe.Product);
            if (made != null) { Increment(crafted, recipe.Product, 1); break; }
        }
    }

    /// <summary>符师日常（2026-12-25 拍板「符也需要专门的符师。当然，也可以一人多种技能，但是不划算。
    /// 目前符少，未来会增多的」＋同日拍板「符的失败帐，直接扣材料上，一个符师只需要一个笔啊」
    /// ＋同日拍板「改成从自己引灵才能画符，这样失败了材料+自己灵气就都没有了，当有足够吸收灵气的东西」）：
    /// 专司绘符一席——先吸收灵气攒足自身随身灵气（野采灵草/服补气丹入体）、攒灵晶买一支符笔
    /// （终身可用、不磨废）；持笔且未锁灵、自身灵气足额方画一张（自己引灵封存——不抽天地钱包；
    /// 锁灵一年）；画符配一丹——补气丹 850 缕全额补自身随身灵气，一画耗 850 正好一丹补 850；
    /// 失败账直接扣材料＋自己灵气（符身料按方扣仓、自身引灵封存废符耗损、不回天地钱包），
    /// 照常锁灵、记一败，满实际所需（基础 mastery−符门已掌握符方数，floor 0）方成符上架。</summary>
    private static void ActTalismanMaster(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> drawn, TalismanCraftStats stats, YeSuSaleStats qingWuSales)
    {
        // 符师营生（引灵优先律·2026-12-28 调）：无画符收入前先靠**采妖筋卖市**攒笔钱（兽材·180 缕/条=180 灵晶，
        // 与矿/猎散修同构的原料产出线）；灵晶仍不足可**赊领架上符笔**（笔钱垫付律·TryBuyBrush 内）。
        // 有笔后画符收入未立（学习期年年锁灵无产出）时采办照走——灵晶攒到两粒补气丹方专攻引灵，
        // 否则学习期断粮（妖筋线随笔而断·引灵枯竭·符师饿死在学费期）。
        var replenishPrice = (long)(GoodCatalog.Of(AlchemyRules.Standard.QiReplenishPillName).QiPerUnit * 1.5);
        if (tick % 12 == 0 && (!m.HasBrush || m.LiquidStones < replenishPrice * 2))
            ProduceRawAnnual(world, market, m, GoodCatalog.BeastMaterials.Where(b => b.Crop == "妖筋").ToList(),
                tick, new Dictionary<string, long>(), new Dictionary<string, long>(), "符师采办");
        market.RepayBrushDebt(m);
        var ownNeed = TalismanDrawNeed(market);
        if (m.Qi.Strands < ownNeed) GatherIfMature(world, m, slot.Site, GrassLeaveGreenStrands); // 自己引灵先吸足灵气
        if (tick % 12 != 0) return;
        if (!m.HasBrush) TryBuyBrush(world, market, m);
        if (!m.HasBrush || m.QiLockedUntil > world.Tick) return;
        // 按势选符（2026-12-28 拍板）：候选两层——**学习层（未掌握·净势升序）在前**：从入门符
        // 逐阶学起，学费递减（同门已掌握数抵败数），学成即上架；**量产层（已掌握·净势降序）**
        // 接力：全掌握后按势取顶量产（锐金/土罡/雷暴不再 0 出符）。旧口径按目录列序取首符，
        // 病灶同源；若量产层优先则学习被饿死（架上常空·年年重画入门符）。画一张即本年之功（锁灵）。
        var candidates = GoodCatalog.Talismans
            .Select(t => (T: t, R: CraftCatalog.Of(t.Crop)))
            .Where(x => x.R != null && CraftCatalog.DrawnStrandsOf(x.R!) > 0)
            .Where(x => market.PillShelf.Count(p => p.Name == x.T.Crop) < 1) // 一符一售
            .ToList();
        long NetOf((GoodUnit T, CraftRecipe? R) x)
            => CraftCatalog.PriceOf(x.R!, GoodCatalog.QiFor(x.T.Crop, 1)) - GoodCatalog.QiFor(x.T.Crop, 1);
        bool Mastered((GoodUnit T, CraftRecipe? R) x)
            => m.IsCraftMastered(x.T.Crop, CraftMasteryRules.RequiredFailsFor(m, x.T.Crop));
        foreach (var talisman in candidates
            .OrderBy(x => Mastered(x) ? 1 : 0)      // 学习层在前（手艺渐进·学费递减）
            .ThenBy(x => Mastered(x) ? -NetOf(x) : NetOf(x))) // 学习层净势升序·量产层净势降序
        {
            var ownDrawn = CraftCatalog.DrawnStrandsOf(talisman.R!);
            if (m.Qi.Strands < ownDrawn) continue; // 自身灵气未吸足——先吃足灵气才能画
            var failsBefore = m.CraftFailsOf(talisman.T.Crop);
            var made = world.CraftTalisman(market, m, talisman.T.Crop);
            if (made != null) { Increment(drawn, talisman.T.Crop, 1); return; } // 画一张即本年之功（锁灵）
            if (m.CraftFailsOf(talisman.T.Crop) > failsBefore)
            {
                stats.Failed++;
                stats.WastedQi += GoodCatalog.QiFor(talisman.T.Crop, 1); // 失败耗损（符身＋自身引灵封存废符·不回天地钱包）
                return; // 失败亦锁灵一年
            }
        }
    }

    /// <summary>符师下一张待画之符的引灵需求（按势取顶——架无此符且料齐的候选中取**最高**引灵：
    /// 蓄势而画，丹粮与野采都朝顶符引灵供养；候选皆不备时守最低引灵兜底）。</summary>
    private static long TalismanDrawNeed(ChiefMarket market)
    {
        long maxReady = 0, minAll = long.MaxValue;
        foreach (var t in GoodCatalog.Talismans)
        {
            if (CraftCatalog.Of(t.Crop) is not { } r) continue;
            var drawn = CraftCatalog.DrawnStrandsOf(r);
            if (drawn <= 0) continue;
            if (drawn < minAll) minAll = drawn;
            if (market.PillShelf.Any(p => p.Name == t.Crop)) continue;
            if (r.Ingredients.Count > 0 && !market.HasCraftIngredientsFor(t.Crop)) continue;
            if (drawn > maxReady) maxReady = drawn;
        }
        return maxReady > 0 ? maxReady : minAll != long.MaxValue ? minAll : 0;
    }

    /// <summary>器师买笔装笔（架上有 符笔、留 100 灵晶底买得起——笔之灵气并入笔格，占盘不变）。</summary>
    private static void TryBuyBrush(WildsWorld world, ChiefMarket market, Cultivator m)
    {
        var brush = market.PillShelf.FirstOrDefault(p => p.Name == TalismanRules.BrushName);
        if (brush == null) return;
        var price = ChiefMarket.PriceOfPill(AlchemyRules.Standard, brush);
        if (price <= 0) return;
        // 符师买笔【笔钱垫付律·2026-12-27 等势调平】：笔是**产业基础设施**（如田之于农·市之于商），
        // 不是奢品——留底门槛曾让符师笔钱永攒不齐（符线断供）。灵晶足自购；灵晶不足**赊领寄售符笔**
        // （纯交易场所不垫灵晶：笔的挂价分配表记入 _brushDebts，后续绘符收入按表直接付给料主/器坊）。
        var bought = m.LiquidStones >= price
            ? market.BuyPill(m, TalismanRules.BrushName)
            : market.AdvanceBrush(m, price);
        if (bought != null) world.EquipBrush(m, bought);
    }

    /// <summary>防具置办（2026-12-28 拍板·器-防具位）：无甲无盾者岁首看架一次——黑精盾优先
    /// （兽袭人袋两全·挡三而碎），灵晶不足取银罡甲（破财免灾线·失袋保命）。买不起不掏空；
    /// 已持防具不再重复置办（甲常驻、盾挡三而碎后岁首再补）。</summary>
    private static void TryBuyArmor(ChiefMarket market, Cultivator m, long tick)
    {
        if (tick % 12 != 0) return; // 岁首看架一次
        if (m.Pills.Any(p => p.Name is CraftCatalog.ArmorName or CraftCatalog.ShieldName)) return;
        foreach (var name in new[] { CraftCatalog.ShieldName, CraftCatalog.ArmorName })
            if (market.PillShelf.Any(p => p.Name == name) && market.BuyPill(m, name) != null) return;
    }

    /// <summary>
    /// 劫修日常：明面上在聚居地落脚——采草自用、收购/倒卖材料，
    /// 一面攒钱买丹药提升修为；买卖成交后按概率拦路劫袋才是本业横财。
    /// 2026-12-24 五拍「炼器里面加一个 万魂幡，然后劫修使用」：劫修攒灵晶买器坊炼的万魂幡装幡持用，
    /// 幡中有魂即炼魂化气；持幡劫杀得手且用幡手艺满数方可摄亡者一魂入幡（入鬼修一途）。
    /// </summary>
    private static void ActRobber(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, GrassLeaveGreenStrands);
        if (m.HasSoulBanner && m.Souls > 0) world.RefineSoul(m);
        if (!m.HasSoulBanner) TryBuySoulBanner(world, market, m);
        if (tick % 12 == 0)
        {
            var list = ForagerGoods(slot);
            if (list != null) ProduceRawAnnual(world, market, m, list, tick, rawSold,
                new Dictionary<string, long>(), "劫修采办");
        }
    }

    /// <summary>劫修买幡装幡（架上有器坊炼成的万魂幡、留 100 灵晶底买得起——幡之灵气自丹格并入幡格）。</summary>
    private static void TryBuySoulBanner(WildsWorld world, ChiefMarket market, Cultivator m)
    {
        var banner = market.PillShelf.FirstOrDefault(p => p.Name == SoulRules.BannerName);
        if (banner == null) return;
        var price = ChiefMarket.PriceOfPill(AlchemyRules.Standard, banner);
        if (price <= 0 || m.Stones < price + 100) return;
        var bought = market.BuyPill(m, SoulRules.BannerName);
        if (bought != null) world.EquipSoulBanner(m, bought);
    }

    /// <summary>
    /// 买卖触发劫修：本息刚成交且身上有袋可劫的买卖人成为目标；每名在册劫修每息按
    /// <see cref="RobberyChancePerTick"/> 掷一次——挑吃得下的目标里袋最肥的那一个下手。
    /// 吃得下＝守方实力（随身＋附庸互保三成）不高于己身且不持灵符（不送死——伏诛则年补新劫修）。
    /// 实力高者胜（领域 Ambush），败者身死、胜者拾储物袋；劫修胜了继续修炼继续干。
    /// </summary>
    private static void RunRobberies(WildsWorld world, List<RoleSlot> slots, SeededRng rng)
    {
        var traders = slots.Where(s => s.Role != Endeavor.Robber && s.Holder != null
                && world.Cultivators.Contains(s.Holder)
                && s.Holder.LastTradeAge == s.Holder.AgeInTicks
                && s.Holder.Stones > 0)
            .Select(s => s.Holder!).ToList();
        if (traders.Count == 0) return;
        var robbers = slots.Where(s => s.Role == Endeavor.Robber && s.Holder != null
                && world.Cultivators.Contains(s.Holder))
            .Select(s => s.Holder!).Distinct().OrderBy(x => x.Id.Serial).ToList();
        foreach (var robber in robbers)
        {
            if (!world.Cultivators.Contains(robber)) continue;
            if (rng.NextDouble() >= RobberyChancePerTick) continue;
            var marked = traders.Where(t => world.Cultivators.Contains(t) && t.Stones > 0)
                .OrderBy(t => world.StrengthOf(t)).ThenBy(t => t.Id.Serial).ToList();
            if (marked.Count == 0) break;
            var myPower = world.StrengthOf(robber);
            // 挑吃得下的（计附庸互保三成实力、躲开持符硬茬）里袋最肥的那一个——劫财为主流
            var prey = marked.Where(t => world.RobberyDefenseOf(t) <= myPower
                    && !t.Pills.Any(p => CraftCatalog.IsTalisman(p.Name)))
                .OrderByDescending(t => t.Stones).ThenBy(t => t.Id.Serial).ToList();
            if (prey.Count == 0) continue; // 没有吃得下的目标——按兵不动
            world.Ambush(robber, prey[0]);
        }
    }

    private static void ActForager(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold, Dictionary<string, long> lineIncome,
        YeSuSaleStats qingWuSales)
    {
        // 野粟卖钱：野采整株野粟 → 满 100 缕成一份「野粟」寄售入市（买家成交时全款归卖家）
        // 线实得按行动者所在线记账（批九·2026-12-29 信号修正：野草是全体散修的副业，
        // 收入记入行动者自己的线——农线分子不再白拿别人的野草，人头越多摊越薄→自均衡）
        var grassIncome = HarvestGrassAndSell(world, market, m, slot.Site, rawSold, qingWuSales);
        if (grassIncome > 0)
            Increment(lineIncome, slot.ForageKind ?? "农", grassIncome);
        // 九拍两轨：渔户是鱼泽的看泽人——野钓鱼**捕而不杀**入泽自繁（潭满不钓、零蕴灵入潭），
        // 秋收**捞大留小**（家养之宰：灵鱼肉 1 份＋鱼骨＝兽骨 1 根＝220 缕）卖市换灵晶；
        // 旧「自钱包抽灵轮出鱼肉/兽骨」的旁路撤——渔路改走真鱼（wiki 家养分解口径）
        if (tick % 12 == 0 && world.Pond is { } livePond)
        {
            if (slot.ForageKind == "渔")
            {
                // 野钓一成半上钩（镜像 WildFishery 15% 成数——野钓是种子不是引擎，潭满不钓）；
                // 繁殖才是鱼泽引擎：季末 ≥200 翻倍至潭容，秋收捞大留小
                if ((tick / 12 + (long)m.Id.Serial) % 7 == 0) livePond.AddWildFish();
                var got = livePond.SlaughterOne(m); // 捞大留小：留种不断（至少一尾在泽续繁）
                if (got.Strands > 0)
                {
                    // 鱼泽所出两味自包读（groups.fish_pond——灵鱼肉＋鱼骨＝兽骨），改包即改出物
                    var pondGoods = GoodCatalog.FishPondGoods;
                    var (fish, _) = market.SellGoodsOrConsignInUnits(m, 1, pondGoods[0].Crop);
                    var (bone, _) = pondGoods.Count > 1
                        ? market.SellGoodsOrConsignInUnits(m, 1, pondGoods[1].Crop)
                        : (0, 0);
                    if (fish > 0) Increment(rawSold, pondGoods[0].Crop, fish);
                    if (bone > 0) Increment(rawSold, pondGoods[1].Crop, bone);
                    var pondIncome = fish * GoodCatalog.QiFor(pondGoods[0].Crop, 1)
                        + bone * (pondGoods.Count > 1 ? GoodCatalog.QiFor(pondGoods[1].Crop, 1) : 0);
                    if (pondIncome > 0) Increment(lineIncome, "渔", pondIncome);
                }
            }
            else
            {
                var list = ForagerGoods(slot);
                if (list != null)
                {
                    var isHerbForager = slot.ForageKind == "药";
                    var before = isHerbForager ? m.Qi.Strands : -1;
                    ProduceRawAnnual(world, market, m, list, tick, rawSold, lineIncome, "采集", slot.ForageKind!);
                    // 野药守护兽（Tier≥1 才引兽——新人无修为不引兽防团灭）：采到野生灵药召对应级守护兽
                    if (isHerbForager && m.Tier >= 1 && m.Qi.Strands > before)
                    {
                        var gained = GoodCatalog.WildHerbs
                            .Where(w => m.Qi.Strands >= w.QiPerUnit)
                            .OrderByDescending(w => w.QiPerUnit).FirstOrDefault();
                        if (gained != null) world.SummonWildHerbGuardian(m, gained.Tier);
                    }
                }
            }
        }
    }

    private static IReadOnlyList<GoodUnit>? ForagerGoods(RoleSlot slot) => slot.ForageKind switch
    {
        // 矿材/兽材/野药采集：按地所产、轮年而出（自钱包抽灵入市；一处林地养一方材料）
        "矿" => GoodCatalog.Ores,
        "猎" => GoodCatalog.BeastMaterials,
        "药" => GoodCatalog.WildHerbs, // 野药采集位（小步重做）：九叶凝神芝/龙纹血参轮出——旷野妖兽守护
        _ => null, // 农/百工散修只采野草折野粟（渔走鱼泽两轨线——见 ActForager）
    };

    /// <summary>散修五线（换线律候选——百工不入候选·照采野草不动）。
    /// 〔批九注：线实得不再按原料品种归属（旧法把全体散修的野粟都记农线——分子永不衰减），
    /// 改按行动者所在线在产地处直记（见 ActForager/ProduceRawAnnual）。〕</summary>
    private static readonly string[] ForageLines = { "农", "渔", "矿", "猎", "药" };

    /// <summary>
    /// 散修换线律（决策器一步·2026-12-29；批九·信号修正＋线份额阀）：岁首按「各线人均年实得」择优——
    /// 实得按**行动者所在线**记账（野草是全体散修的副业，收入记行动者的线——批九前野粟
    /// 全记农线名下致农线分子永不衰减，3000 年把五线吸成农线独存），除以本线在岗人数。
    /// **线份额阀**（批九b·2026-12-29）：单线至多占散修池四成——本世界价格平价固定，仓帽只挡
    /// 寄售不罚产出（卖不掉的料留在体内当灵气花），纯势比会单调收敛把劳动力吸成单线独存
    /// （批九信号修正后 3000 年实测：猎 294·其余全零）；份额满的线不再接收换线者（生态位覆盖——
    /// 与「同段多兽池」同一哲学）。**空线探路先验**（修灭绝陷阱）：空线无实测，按全体最优实测之半
    /// 作先验，从人均实得最低的在岗线（≥2 人·免抽空成新空线）抽一人试一岁——不设 1.5× 滞回门槛
    /// （空线永远无实测，若还要求势差 3 倍则永绝）；线活（仓容已释放）则次年实测转正聚人、
    /// 线死则探路人空手而归（探路一岁有成本）。滞回 1.5×＋岁至多 3 人次·确定性无掷骰。
    /// **势高自动有人走、势差即流动驱动力**（完整引擎归游戏侧）。
    /// 返回（本岁换线人次 · 当前最优未满线〔供新拓开线参考〕 · 各线人均年实得表〔供换业律比价〕）。
    /// </summary>
    private static (long Switches, string? BestLine, Dictionary<string, long> PerCapita) RebalanceForageLines(
        List<RoleSlot> slots, Dictionary<string, long> lineIncome)
    {
        var heads = slots.Where(s => s.Role == Endeavor.Forager && s.Holder != null && s.ForageKind != null)
            .GroupBy(s => s.ForageKind!).ToDictionary(g => g.Key, g => (long)g.Count());
        var totalHeads = ForageLines.Sum(l => heads.GetValueOrDefault(l));
        var shareCap = Math.Max(1, totalHeads * 40 / 100);          // 线份额阀：单线至多四成（小池保底 1 席）
        var perCapita = new Dictionary<string, long>();
        string? best = null;                                        // 最优**未满**线（可进）
        string? richest = null;                                     // 全体最优实测线（探路先验基准·满额也计入）
        foreach (var line in ForageLines)
        {
            var h = heads.GetValueOrDefault(line);
            if (h <= 0) continue;                                   // 空线走「探路先验」不入实测榜
            var p = lineIncome.GetValueOrDefault(line) / h;         // 行动者归属实得 ÷ 在岗人数
            perCapita[line] = p;
            if (richest == null || p > perCapita[richest]) richest = line;
            if (h >= shareCap) continue;                            // 份额满——不再是候选（只出不进）
            if (best == null || p > perCapita[best]) best = line;   // 最优**未满**线
        }
        lineIncome.Clear();                                         // 年度信号清零——来年重积

        // 空线探路先验：全体最优实测之半（最优线满额时仍不失基准——否则最优满额会锁死空线）；
        // 一岁至多派一探路人（线序定先——确定性），从人均实得最低且 ≥2 人的在岗线抽人。
        var probeLine = ForageLines.FirstOrDefault(l => heads.GetValueOrDefault(l) == 0);
        string? probeSource = null;
        if (probeLine != null && richest != null && perCapita[richest] > 0)
            probeSource = ForageLines
                .Where(l => heads.GetValueOrDefault(l) >= 2)
                .OrderBy(l => perCapita.GetValueOrDefault(l))
                .ThenBy(l => Array.IndexOf(ForageLines, l))
                .FirstOrDefault();

        // 换线：先实测榜（滞回 1.5×）再空线探路；岁至多 3 人次（席位序·确定性）
        long switches = 0;
        var liveHeads = new Dictionary<string, long>(heads);        // 同岁随换线更新——防同岁超额灌入
        foreach (var slot in slots.Where(s => s.Role == Endeavor.Forager && s.Holder != null))
        {
            if (switches >= 3) break;
            var current = slot.ForageKind;
            if (current == null || !ForageLines.Contains(current)) continue;
            var now = perCapita.GetValueOrDefault(current);
            string? target = null;
            if (probeLine != null && probeSource == current)
                target = probeLine;                                  // 空线探路：最差在岗线抽一人试一岁（优先于实测流）
            else if (best != null && current != best
                && liveHeads.GetValueOrDefault(best) < shareCap
                && perCapita[best] > now * 3 / 2 && perCapita[best] > 0)
                target = best;                                       // 滞回：最优未满线足本线 1.5 倍
            if (target == null) continue;
            liveHeads[current] = liveHeads.GetValueOrDefault(current) - 1;
            liveHeads[target] = liveHeads.GetValueOrDefault(target) + 1;
            slot.ForageKind = target;
            switches++;
            if (target == probeLine) probeLine = null;               // 探路名额一位——同线不连派
        }
        return (switches, best, perCapita);
    }

    /// <summary>
    /// 散修换业律（决策器二步·2026-12-29·**门槛可达性**）：岁首空手艺席（丹/器/符/阵）向
    /// 「付得起学费门槛的散修」开放——LiquidStones ≥ 线门槛（PathPotentials 现算·改包自动跟随）
    /// 且该线年势（势×12 缕/年）高于其现采集线人均年实得（**不降级换业**）。挪席换业
    /// （手艺从零学——学费照烧·mastery 从头积累）、老采集席留空待补员——手艺席不再由
    /// 新生儿按席位序独占，**有钱的散修自立转艺**。岁至多 1 人次（手艺是终身大事·慢变量·
    /// 确定性无掷骰）。返回换业的线名（null＝无换业）。
    /// </summary>
    private static string? SwitchForagerToCraft(List<RoleSlot> slots,
        IReadOnlyList<PathPotentials.PathPotential> potentials, Dictionary<string, long> perCapita)
    {
        var craftRoleLine = new (Endeavor Role, string Line)[]
        {
            (Endeavor.Alchemist, "丹"), (Endeavor.Artisan, "器"),
            (Endeavor.TalismanMaster, "符"), (Endeavor.ArrayMaster, "阵"),
        };
        var emptyCrafts = slots.Where(s => s.Holder == null && craftRoleLine.Any(c => c.Role == s.Role)).ToList();
        if (emptyCrafts.Count == 0) return null;
        foreach (var craft in emptyCrafts)
        {
            var line = craftRoleLine.First(c => c.Role == craft.Role).Line;
            var p = potentials.FirstOrDefault(x => x.Name == line);
            if (p == null || p.Potential <= 0) continue;
            var craftPotentialYear = (long)(p.Potential * 12);         // 缕/息 → 缕/年
            foreach (var forager in slots.Where(s => s.Role == Endeavor.Forager && s.Holder != null))
            {
                var m = forager.Holder!;
                if (m.LiquidStones < p.GateStones) continue;           // 门槛不可达——攒钱再来
                var current = forager.ForageKind;
                var nowYear = current != null ? perCapita.GetValueOrDefault(current) : 0;
                if (craftPotentialYear <= nowYear) continue;           // 不降级：现线挣得更多就不转
                craft.Holder = m;                                      // 挪席换业
                forager.Holder = null;                                 // 老采集席留空待补员
                return line;
            }
        }
        return null;
    }

    /// <summary>每年轮产一单位原料（自钱包抽灵归劳动者，再按品种单位寄售入市；钱包付不起就轮取付得起的）。
    /// 售得按行动者所在线记入 lineIncome（批九·换线律信号——实得÷在岗人均；<paramref name="kind"/>
    /// 为空则不记线（符师/劫修采办非五线收入））。</summary>
    private static void ProduceRawAnnual(WildsWorld world, ChiefMarket market, Cultivator m,
        IReadOnlyList<GoodUnit> cycle, long tick, Dictionary<string, long> rawSold,
        Dictionary<string, long> lineIncome, string source, string? kind = null)
    {
        if (cycle.Count == 0) return;
        var year = tick / 12;
        var start = (int)((year + (long)m.Id.Serial) % cycle.Count);
        for (var k = 0; k < cycle.Count; k++)
        {
            var unit = cycle[(start + k) % cycle.Count];
            // 只取钱包余量（留足 1000 缕给灵田抽穗/野草生长——2026-12-27 调优 3000→1000）
            if (world.WalletBalance.Strands < unit.QiPerUnit + 1000) continue;
            // 金字塔供养律（2026-12-27 用户拍板「金丹材料需筑基的人来采集」）：
            // ≥900缕（龙纹血参）需筑基+——练气打不过蛟龙级守护兽·金丹材料必须由筑基修士采；
            // ≥500缕（九叶凝神芝）需练气7层+或筑基+——冷启动：练气后期修士实力足以战守护兽
            if (unit.QiPerUnit >= 900 && m.RealmIndex < 1) continue;
            if (unit.QiPerUnit >= 500 && m.RealmIndex < 1 && m.Layer < 5) continue; // 练气6层+（五拍放宽）
            // R1·2026-12-29 劳动产出经载体：野矿/兽材/野药生成带蕴灵野载体→同息整株易主——钱包不直付人
            var herb = world.SpawnWildResource(unit.QiPerUnit, world.LocationOf(m), source);
            if (herb == null) return;
            var drawn = world.GatherHerb(herb, m, source, tally: false);
            if (drawn.Strands < unit.QiPerUnit) return; // 钱包不够（按实折也凑不出一单位）——留在体内
            // 原料寄售上架（纯交易场所只代卖不持灵晶——矿石/兽材生产靠买家成交变现，器坊与阵法师无料可用则断链）
            var (sold, _) = market.SellGoodsOrConsignInUnits(m, 1, unit.Crop);
            if (sold > 0)
            {
                Increment(rawSold, unit.Crop, sold);
                if (kind != null) Increment(lineIncome, kind, sold * unit.QiPerUnit);
            }
            return;
        }
    }

    /// <summary>金字塔供养律·定向采药（2026-12-27 用户拍板「金丹材料需筑基的人来采集·形成金字塔」；
    /// 2026-12-28 五拍「九叶凝神芝和龙纹血参的产出调一下，塔尖太冷清了」——供料加量＋门槛放宽）：
    /// 筑基+修士每年深入旷野采**两味**高阶野药（龙纹血参＋九叶凝神芝各一株·钱包两道闸独立过）
    /// ——练气修士打不过守护兽·这些材料是筑基丹/结金丹的主药·筑基修士的副业是塔尖材料的稳供来路。
    /// 冷启动：练气6层+修士实力足以战九叶凝神芝守护兽（500缕档）——可定向采九叶凝神芝
    /// （原练气7层+收紧到6层：扩采药人池·破障子门已把六层作常规段）；龙纹血参 900缕档仍需筑基+
    /// （蛟龙级守护兽练气打不过）。筑基+先采龙纹血参（金丹材料·只有筑基能采·不轮转浪费）→
    /// 再采九叶凝神芝（各自独立试采·钱包闸各过各的）。练气6层+只采九叶凝神芝（冷启动）。卖市供丹师。</summary>
    /// <summary>安家补给经载体（R1·2026-12-29「劳动产出亦经载体」）：天地生成等蕴灵野载体于新丁脚下、
    /// 同息整株易主——金额/时点与旧直付一致，铁律 2 无例外（钱包→修士直付通道已删）。</summary>
    private static void GrantHomestead(WildsWorld world, Cultivator born, long strands, string subject)
    {
        var gift = world.SpawnWildResource(strands, world.LocationOf(born), subject);
        if (gift != null) world.GatherHerb(gift, born, subject, tally: false);
    }

    private static long GatherHighTierHerbs(WildsWorld world, ChiefMarket market,
        Dictionary<string, long> rawSold)
    {
        long gathered = 0;
        // 高阶野药按灵气降序排列——筑基+优先采龙纹血参(900)再九叶凝神芝(500)
        var highTierAll = GoodCatalog.WildHerbs.Where(w => w.QiPerUnit >= 500)
            .OrderByDescending(w => w.QiPerUnit).ToList();
        var highTierMid = GoodCatalog.WildHerbs.Where(w => w.QiPerUnit >= 500 && w.QiPerUnit < 900)
            .OrderByDescending(w => w.QiPerUnit).ToList();
        foreach (var m in world.Cultivators.ToList())
        {
            var isJiZhu = m.RealmIndex >= 1;
            var isHighLianQi = m.RealmIndex == 0 && m.Layer >= 5; // 练气6层+（Layer 0-based: 5=六层·五拍放宽）
            if (!isJiZhu && !isHighLianQi) continue;
            var pool = isJiZhu ? highTierAll : highTierMid;
            if (pool.Count == 0) continue;
            // 按优先级试采（不再轮转——筑基+先试龙纹血参·再试九叶凝神芝：五拍「岁采两味」
            // 两味各自独立试、钱包闸各过各的——塔尖供料翻倍且成对增长；练气6层+只采九叶一味）
            foreach (var unit in pool)
            {
                if (world.WalletBalance.Strands < unit.QiPerUnit + 500)
                    continue;
                var label = isJiZhu ? "筑基采药" : "高阶采药";
                // R1·2026-12-29 劳动产出经载体：野药生成带蕴灵野载体→同息整株易主
                //（守护兽触发口径不变——m.Qi 位置与旧直付一致）
                var herb = world.SpawnWildResource(unit.QiPerUnit, world.LocationOf(m), label);
                if (herb == null) continue;
                var drawn = world.GatherHerb(herb, m, label, tally: false);
                if (drawn.Strands < unit.QiPerUnit)
                    continue;
                var (sold, _) = market.SellGoodsOrConsignInUnits(m, 1, unit.Crop);
                if (sold > 0) { Increment(rawSold, unit.Crop, sold); gathered++; }
            }
        }
        return gathered;
    }

    /// <summary>
    /// 猎获入市（2026-12-26 拍板·兽段对齐并轨）：毙兽分解所得——**名单自包派生**
    /// （<see cref="QiCycle.Domain.Wilds.GoodsCatalog.BeastMaterials"/>：source=wild 的兽材/兽肉族，
    /// 血/肉/筋/诸皮/妖丹T1~T4·加一味兽材＝改包即入此单）——把杀兽进项直接卖市，
    /// 不再走轮产骰（轮产是大盘均摊，分解是杀谁出谁的料）。随身灵气折卖：按品种单位逐味寄售，
    /// 货款记在挂价分配表上待买家成交时结付。妖丹线（血+妖丹TN → 炼体丹）由此有料。
    /// </summary>
    private static void SellLootToMarket(ChiefMarket market, Cultivator m, Dictionary<string, long> rawSold)
    {
        foreach (var unit in GoodCatalog.BeastMaterials)
        {
            if (m.Qi.Strands < unit.QiPerUnit) continue;
            var (sold, _) = market.SellGoodsOrConsignInUnits(m, 1, unit.Crop);
            if (sold > 0) Increment(rawSold, unit.Crop, sold);
        }
    }

    private static void Increment(Dictionary<string, long> counter, string key, long by = 1)
        => counter[key] = counter.GetValueOrDefault(key) + by;
}
