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
        public string? ForageKind { get; }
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
    private static string FormatStack(ChiefMarket market, string crop)
    {
        var u = GoodCatalog.Of(crop);
        return $"{crop} {market.GranaryUnitsOf(crop)} {u.Unit}（含灵气 {market.GranaryOf(crop).Strands}）";
    }

    private static Qi GatherIfMature(WildsWorld world, Cultivator m, string site, long minStrands)
    {
        var herb = world.HerbsAt(site).FirstOrDefault(h => h.Stored.Strands >= minStrands);
        return herb == null ? Qi.Zero : world.GatherHerb(herb, m);
    }

    /// <summary>青芜卖钱：野采一株长成的青芜（满 100 缕＝一份）整株易主，按含灵折石入市
    /// （有现石现结；市无现石寄售入仓记应收）——记账原料产出「青芜」与野采直卖份数/现石。
    /// 未长成的草不采、不折份；人体余气也不折青芜——青芜货品只从真长成的野草里来。</summary>
    private static void HarvestGrassAndSell(WildsWorld world, ChiefMarket market, Cultivator m, string site,
        Dictionary<string, long> rawSold, QingWuSaleStats stats)
    {
        var herb = world.HerbsAt(site).FirstOrDefault(h => h.Stored.Strands >= GoodCatalog.QingWu.QiPerUnit);
        if (herb == null) return;
        var (_, units, paid) = world.GatherHerbAndSell(market, herb, m);
        if (units <= 0) return;
        Increment(rawSold, ChiefMarket.QingWuCrop, units);
        stats.GrassSoldUnits += units;
        stats.GrassPaidStones += paid;
    }

    private static long StonesLive(WildsWorld world, ChiefMarket market)
        => market.StoneStock
           + world.Cultivators.Sum(m => (long)m.Stones)
           + world.GroundBags.Sum(b => (long)b.Stones)
           + world.Beasts.Sum(b => (long)(b.CarriedBag?.Stones ?? 0));

    private static long BeastPowerOf(Cultivator m)
    {
        var p = m.Qi.Strands + m.Invested.Strands + 5;
        // 兽斗只看实力
        return p;
    }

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
        var unitQi = GoodCatalog.Of(plot.Crop).QiPerUnit; // 一株种苗＝一品种单位（灵米 100/碧穗参 100/垂柳芝 150/寒泉莲 200/赤阳果 300/紫髓芝 450/玉髓莲 600）
        if (SpendableQi(world, m) < unitQi) GatherIfMature(world, m, slot.Site, GoodCatalog.QingWu.QiPerUnit); // 高阶药种本贵——攒够本钱再下种
        if ((plot.Holder == null || plot.Holder == m.Id) && SpendableQi(world, m) >= unitQi)
        {
            for (var i = 0; i < 3 && plot.Crops.Count < 3 && SpendableQi(world, m) >= unitQi; i++)
                if (plot.Plant(m, Qi.Of(unitQi)).Strands <= 0) break;
        }
        plot.HarvestAll(m);
        // 聚灵阵是成品：阵法师合阵上架，田主买下后自行布于自家灵田（另嵌阵眼石 2 枚）
        if (plot.Holder == m.Id) TryBuyAndPlaceArray(world, market, m, ArrayRules.SpiritGatherArrayName, plot: plot);
        // 农夫留足下季种本（三株），余粮全卖——生药在丹师手里才有全效；
        // 中期以后靠卖药换石买对口丹（不再把生药烂在仓里半损自食）。
        var reserve = unitQi * 3 + ProtectedPillQi(world, m);
        if (m.Qi.Strands > reserve)
        {
            var sellUnits = (m.Qi.Strands - reserve) / unitQi;
            if (sellUnits > 0)
            {
                // 早市挂单：农户先在挂单簿挂一口卖单（2 株），矿工等有石买粮者来对扫——
                // 粮石按品种单位点对点成交，不靠市库垫石；未撮合的余粮仍寄售入仓（供丹师炼药）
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
        if (m.Qi.Strands < 180) GatherIfMature(world, m, slot.Site, GoodCatalog.QingWu.QiPerUnit);
        var mine = slot.Mine!;
        // 年满采石：谁采归谁（本洞矿工）；在册石超上限仍收熟石（已熟的不能烂在洞），只是不再投新工
        var harvested = mine.HarvestAll(m);
        var invested = 0L;
        if (StonesLive(world, market) < MoneySupplyTarget && m.Stones < 2400 && mine.Shaft.Count < 2)
        {
            for (var i = 0; i < 2 && mine.Shaft.Count < 2; i++)
            {
                if (SpendableQi(world, m) >= 100) // 体内攒足百缕即可投工（wiki 徒手起挖口径——旧 140 缓冲撤）
                {
                    var labour = mine.InvestLabour(m);
                    if (labour <= 0) break;
                    invested += labour;
                }
                else if (m.Stones >= 200)
                {
                    var stone = mine.InvestStone(m);
                    if (stone <= 0) break;
                    invested += stone;
                }
                else break;
            }
        }
        // 护山阵是成品：阵法师合阵上架，矿工买下后自行布于所在矿地（另嵌阵眼石 3 枚）
        if (tick % 12 == 0) TryBuyAndPlaceArray(world, market, m, ArrayRules.GuardArrayName, site: slot.Site);
        // 矿脉副产：矿石（矿工劳动自钱包抽灵，按品种单位入市——供器师铸剑炼器；五矿轮出，钱包不足则取出得起的）
        // 九拍冷启动：矿不自凝——当年本洞有投工/采出才有副产（无人挖掘，矿一缕不出）；
        // 首笔工本走野采攒百缕（旧版第 1 年白给 1140 缕的旁路已堵）
        if (tick % 12 == 0 && (harvested > 0 || invested > 0))
            ProduceRawAnnual(world, market, m, GoodCatalog.Ores, tick, rawSold, "矿脉副产");
    }

    private static void ActHunter(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 300) GatherIfMature(world, m, slot.Site, GoodCatalog.QingWu.QiPerUnit);
        // 九拍两轨：游兽（荒狼/火狐/蛟龙/杂兽）是猎杀型——取材，逢兽皆杀、**不入兽栏**；
        // 兽栏只收捕捉型（灵牛/灵鱼）。上山寻牛：灵牛棚空则猎户年节上山寻一牛入栏
        //（栏容一头——满则不再上山；坐骑之用游戏侧待接线）
        if (tick % 12 == 0) world.SeekOxIntoPen(m);
        var power = BeastPowerOf(m);
        var target = world.BeastsAt(slot.Site)
            .Where(b => b.Stored.Strands <= power)
            .OrderByDescending(b => b.Stored.Strands).FirstOrDefault();
        var killed = target != null && world.HuntBeast(target, m);
        if (!world.Cultivators.Contains(m)) return;
        // 护山阵是成品：阵法师合阵上架，猎户买下后自行布于所在猎林（另嵌阵眼石 3 枚）
        if (tick % 12 == 0) TryBuyAndPlaceArray(world, market, m, ArrayRules.GuardArrayName, site: slot.Site);
        // 猎获兽材：毙兽后剥皮取骨（皮/骨/血/筋/狐皮/蛟皮/妖丹轮出——供器师画符炼器；自钱包抽灵入市）
        if (killed && tick % 12 == 0)
            ProduceRawAnnual(world, market, m, GoodCatalog.BeastMaterials, tick, rawSold, "猎获兽材");
    }

    private static void ActAlchemist(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, GoodCatalog.QingWu.QiPerUnit);
        // 合炼按丹谱次序（2026-12-24 二拍入册；三拍九转金丹入册；四拍筑基期培元丹入册；
        // 2026-12-25 七拍玄元丹入册——金丹期层丹）：
        //   九转金丹（四阶门丹·需九转金丹方·备 1 粒）→ 筑基丹（三阶门丹·公开方·备 1 粒）
        //   → 培元丹（三阶筑基期层丹·公开方·备 4 粒——筑基初→中需 3 粒、中→后需 4 粒）
        //   → 玄元丹（四阶金丹期层丹·公开方·备 3 粒——金丹小层层进批量吃）
        //   → 固元丹（二阶·公开方·备 3 粒）→ 凝元丹（一阶·需凝元丹方在身·备 4 粒）
        //   → 引气丹（开脉·备 6 粒）→ 补气丹（绘符配丹·一丹 850 补一画 850·备 2 粒）
        //   → 辟谷丹（口粮丹·公开方·备 2 粒）。
        // 配方全公开（九拍）——丹师按市况试烧；未掌握的方反复烧料学习（学费归天），满数必成
        if (TryCraftPill(market, m, "九转金丹", 1)) return;
        if (TryCraftPill(market, m, "筑基丹", 1)) return;
        if (TryCraftPill(market, m, "培元丹", 4)) return;
        if (TryCraftPill(market, m, "玄元丹", 3)) return;
        if (TryCraftPill(market, m, "固元丹", 3)) return;
        if (TryCraftPill(market, m, "凝元丹", 4)) return;
        TryCraftPill(market, m, "引气丹", 6);   // 文明火种优先（十拍：丹架常备引气丹——未开脉者见丹即买吃）
        TryCraftPill(market, m, AlchemyRules.Standard.QiReplenishPillName, 2); // 补气丹（绘符再拍：符师一画配一丹）
        TryCraftPill(market, m, "辟谷丹", 2);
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
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, GoodCatalog.QingWu.QiPerUnit);
        // 万魂幡：劫修持幡的唯一来路——器坊五料合炼上架（不预置、不凭空出现；劫修攒石买下装幡）。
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
    /// 专司绘符一席——先吸收灵气攒足自身随身灵气（野采灵草/服补气丹入体）、攒石买一支符笔
    /// （终身可用、不磨废）；持笔且未锁灵、自身灵气足额方画一张（自己引灵封存——不抽天地钱包；
    /// 锁灵一年）；画符配一丹——补气丹 850 缕全额补自身随身灵气，一画耗 850 正好一丹补 850；
    /// 失败账直接扣材料＋自己灵气（符身料按方扣仓、自身引灵封存废符耗损、不回天地钱包），
    /// 照常锁灵、记一败，满实际所需（基础 mastery−符门已掌握符方数，floor 0）方成符上架。</summary>
    private static void ActTalismanMaster(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> drawn, TalismanCraftStats stats)
    {
        var ownNeed = GoodCatalog.Talismans
            .Select(t => CraftCatalog.Of(t.Crop) is { } r ? CraftCatalog.DrawnStrandsOf(r) : 0)
            .DefaultIfEmpty(0).Max();
        if (m.Qi.Strands < ownNeed) GatherIfMature(world, m, slot.Site, GoodCatalog.QingWu.QiPerUnit); // 自己引灵先吸足灵气
        if (tick % 12 != 0) return;
        if (!m.HasBrush) TryBuyBrush(world, market, m);
        if (!m.HasBrush || m.QiLockedUntil > world.Tick) return;
        foreach (var talisman in GoodCatalog.Talismans)
        {
            if (market.PillShelf.Count(p => p.Name == talisman.Crop) >= 1) continue; // 一符一售
            var recipe = CraftCatalog.Of(talisman.Crop);
            var ownDrawn = recipe == null ? 0 : CraftCatalog.DrawnStrandsOf(recipe);
            if (ownDrawn <= 0 || m.Qi.Strands < ownDrawn) continue; // 自身灵气未吸足——先吃足灵气才能画
            var failsBefore = m.CraftFailsOf(talisman.Crop);
            var made = world.CraftTalisman(market, m, talisman.Crop);
            if (made != null) { Increment(drawn, talisman.Crop, 1); return; } // 画一张即本年之功（锁灵）
            if (m.CraftFailsOf(talisman.Crop) > failsBefore)
            {
                stats.Failed++;
                stats.WastedQi += GoodCatalog.QiFor(talisman.Crop, 1); // 失败耗损（符身＋自身引灵封存废符·不回天地钱包）
                return; // 失败亦锁灵一年
            }
        }
    }

    /// <summary>器师买笔装笔（架上有 符笔、留 100 石底买得起——笔之灵气并入笔格，占盘不变）。</summary>
    private static void TryBuyBrush(WildsWorld world, ChiefMarket market, Cultivator m)
    {
        var brush = market.PillShelf.FirstOrDefault(p => p.Name == TalismanRules.BrushName);
        if (brush == null) return;
        var price = ChiefMarket.PriceOfPill(AlchemyRules.Standard, brush);
        if (price <= 0 || m.Stones < price + 100) return;
        var bought = market.BuyPill(m, TalismanRules.BrushName);
        if (bought != null) world.EquipBrush(m, bought);
    }

    /// <summary>
    /// 劫修日常：明面上在聚居地落脚——采草自用、收购/倒卖材料，
    /// 一面攒钱买丹药提升修为；买卖成交后按概率拦路劫袋才是本业横财。
    /// 2026-12-24 五拍「炼器里面加一个 万魂幡，然后劫修使用」：劫修攒石买器坊炼的万魂幡装幡持用，
    /// 幡中有魂即炼魂化气；持幡劫杀得手且用幡手艺满数方可摄亡者一魂入幡（入鬼修一途）。
    /// </summary>
    private static void ActRobber(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, GoodCatalog.QingWu.QiPerUnit);
        if (m.HasSoulBanner && m.Souls > 0) world.RefineSoul(m);
        if (!m.HasSoulBanner) TryBuySoulBanner(world, market, m);
        if (tick % 12 == 0)
        {
            var list = ForagerGoods(slot);
            if (list != null) ProduceRawAnnual(world, market, m, list, tick, rawSold, "劫修采办");
        }
    }

    /// <summary>劫修买幡装幡（架上有器坊炼成的万魂幡、留 100 石底买得起——幡之灵气自丹格并入幡格）。</summary>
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
        long tick, Dictionary<string, long> rawSold, QingWuSaleStats qingWuSales)
    {
        // 青芜卖钱：野采整株青芜 → 满 100 缕成一份「青芜」入市（现石现结/无石寄售记应收）
        HarvestGrassAndSell(world, market, m, slot.Site, rawSold, qingWuSales);
        // 九拍两轨：渔户是鱼泽的看泽人——野钓鱼**捕而不杀**入泽自繁（潭满不钓、零蕴灵入潭），
        // 秋收**捞大留小**（家养之宰：灵鱼肉 1 份＋鱼骨＝兽骨 1 根＝220 缕）卖市换石；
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
                    var (fish, _) = market.SellGoodsOrConsignInUnits(m, 1, "灵鱼肉");
                    var (bone, _) = market.SellGoodsOrConsignInUnits(m, 1, "兽骨");
                    if (fish > 0) Increment(rawSold, "灵鱼肉", fish);
                    if (bone > 0) Increment(rawSold, "兽骨", bone);
                }
            }
            else
            {
                var list = ForagerGoods(slot);
                if (list != null) ProduceRawAnnual(world, market, m, list, tick, rawSold, "采集");
            }
        }
    }

    private static IReadOnlyList<GoodUnit>? ForagerGoods(RoleSlot slot) => slot.ForageKind switch
    {
        // 矿材/兽材采集：按地所产、轮年而出（自钱包抽灵入市；一处林地养一方材料）
        "矿" => GoodCatalog.Ores,
        "猎" => GoodCatalog.BeastMaterials,
        _ => null, // 农/百工散修只采野草折青芜（渔走鱼泽两轨线——见 ActForager）
    };

    /// <summary>每年轮产一单位原料（自钱包抽灵归劳动者，再按品种单位寄售入市；钱包付不起就轮取付得起的）。</summary>
    private static void ProduceRawAnnual(WildsWorld world, ChiefMarket market, Cultivator m,
        IReadOnlyList<GoodUnit> cycle, long tick, Dictionary<string, long> rawSold, string source)
    {
        if (cycle.Count == 0) return;
        var year = tick / 12;
        var start = (int)((year + (long)m.Id.Serial) % cycle.Count);
        for (var k = 0; k < cycle.Count; k++)
        {
            var unit = cycle[(start + k) % cycle.Count];
            // 只取钱包余量（留足 3000 缕给灵田抽穗/野草生长/矿脉增益，不把天地活气抽干换原料）
            if (world.WalletBalance.Strands < unit.QiPerUnit + 3000) continue;
            var drawn = world.DrawForWork(m, unit.QiPerUnit, source);
            if (drawn.Strands < unit.QiPerUnit) return; // 钱包不够（按实折也凑不出一单位）——留在体内
            // 原料可寄售（市无现石时寄售代卖——否则矿石/兽材生产被市钱袋饿死，器坊与阵法师无料可用）
            var (sold, _) = market.SellGoodsOrConsignInUnits(m, 1, unit.Crop);
            if (sold > 0) Increment(rawSold, unit.Crop, sold);
            return;
        }
    }

    private static void Increment(Dictionary<string, long> counter, string key, long by = 1)
        => counter[key] = counter.GetValueOrDefault(key) + by;

    private static void ConsumePills(WildsWorld world, ChiefMarket market, Cultivator m,
        ref long talismanBought, Endeavor role, TalismanCraftStats? talismanStats = null)
    {
        // 修行之门（十拍「吃了引气丹踏上修行路」）：未开脉者见丹架有引气丹即买吃——一服开脉
        if (!m.HasStartedCultivation
            && market.PillShelf.Any(p => p.Name == "引气丹"))
        {
            var ignition = market.BuyPill(m, "引气丹");
            if (ignition != null) { world.EatPill(m, ignition); return; }
        }
        // 符师配丹（2026-12-25 绘符再拍「画符配一个补气丹，就正好了」）：自身灵气不足引灵时，
        // 手头有补气丹即服；无则攒石买丹（一丹 850 正好补一画 850）；余石留作买丹/买笔，不买别的。
        if (role == Endeavor.TalismanMaster)
        {
            var ownNeed = GoodCatalog.Talismans
                .Select(t => CraftCatalog.Of(t.Crop) is { } r ? CraftCatalog.DrawnStrandsOf(r) : 0)
                .DefaultIfEmpty(0).Max();
            var replenish = AlchemyRules.Standard.QiReplenishPillName;
            if (ownNeed > 0 && m.Qi.Strands < ownNeed && m.Digesting.Strands == 0)
            {
                var held = m.Pills.FirstOrDefault(p => p.Name == replenish);
                if (held != null)
                {
                    world.EatPill(m, held);
                    if (talismanStats != null) talismanStats.PillsUsed++;
                    return;
                }
                if (market.PillShelf.Any(p => p.Name == replenish))
                {
                    var bought = market.BuyPill(m, replenish);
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
        // 层进需对口气（2026-12-24 拍板）：练气 1~3 层的对口"丹"＝灵米/灵鱼肉/妖兽肉/辟谷丹（可无丹——
        // 灵米、灵鱼肉、妖兽肉是口粮；辟谷丹同对口、丹食全额）；4-6 层凝元丹、7-9 层固元丹；
        // 筑基期小层（初→中→后）培元丹（2026-12-24 四拍「整个筑基期也需要，筑基期专门的丹药」）。
        // 先凑对口来源（一年蕴藏后成可用对口气）；对口气+蕴藏未满本层需求则继续求购/服食，
        // 不把石花在护身物上（吃别的不能顶层进）。
        var layerSources = world.Cultivation.LayerSourcesFor(m.RealmIndex, m.Layer);
        if (layerSources != null && layerSources.Contains("辟谷丹")) // 练气 1~3 层：灵米/灵鱼肉/妖兽肉/辟谷丹四味皆对口
        {
            var lowQi = m.PillQiStrandsOfAny(layerSources) + m.DigestingPillStrandsOfAny(layerSources);
            if (lowQi < need)
            {
                // 先服手头辟谷丹（丹食全额 200 缕/粒）
                var heldRation = m.Pills.FirstOrDefault(p => p.Name == "辟谷丹");
                if (heldRation != null) { world.EatPill(m, heldRation); return; }
                // 有石买辟谷丹（300 石/粒·全效）；先留 0 底——不吃饭进不了境
                if (m.Stones >= 300 && market.PillShelf.Any(p => p.Name == "辟谷丹"))
                {
                    var boughtRation = market.BuyPill(m, "辟谷丹");
                    if (boughtRation != null) { world.EatPill(m, boughtRation); return; }
                }
                // 灵石不够辟谷丹：买灵米/灵鱼肉/妖兽肉生食（半损活路——只认对口三味，不买青芜野草）
                EatLowTierFood(world, market, m);
                return; // 对口气未满：攒石/等粮，不买护身物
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
                return; // 丹气未满：攒石/等丹，不买护身物
            }
        }
        // 富而气满者：先买一张火球符持以挡劫（消耗品——遇险自动触发做功归天，不是被吸收的），
        // 有余石再买一柄青锋剑护身（攻击之器，持有不吞——器不作丹食）。
        // 留 800 石底子，按阶溢价买架上有货者（高阶器符价高——灵石回流器师与原料卖家）
        if (m.Qi.Strands + m.Digesting.Strands >= need)
        {
            // 劫修未持幡而架上有幡：攒石买幡优先于护身奢品（幡是吃饭家伙——6440 石）
            if (role == Endeavor.Robber && !m.HasSoulBanner && market.PillShelf.Any(p => p.Name == SoulRules.BannerName))
                return;
            if (TryBuyTalisman(market, m, minReserve: 800)) talismanBought++;
            TryBuySword(market, m, minReserve: 800);
            return;
        }
        // 本层气未足：按手头灵石吃口粮丹（量入为出；辟谷丹 200 缕＝300 石，留 2 倍丹价余石才当饭：300→600）。
        // 门丹（筑基丹/九转金丹）只由 TryGate 在末层气满时临门购买。
        if (m.Stones >= 600 && market.PillShelf.Any(p => p.Name == "辟谷丹"))
        {
            var p = market.BuyPill(m, "辟谷丹");
            if (p != null) world.EatPill(m, p);
        }
        else if (m.Stones >= 100 && (m.Stones < 600 || (role == Endeavor.Farmer && m.Qi.Strands < 100)))
        {
            // 寒门（攒不够 2 倍丹价）才生食半损活路；有石者攒着买丹——生药留给丹师炼成全效丹
            // 先看挂单簿：有农户挂卖单就直接对扫（粮石点对点易主，市库无石也能成交）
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
                // 荒年断炊（市无粮无丹）：灵石留着（不自动捏碎——旧口径年年碎石上万枚，货币供给永远起不来）
                return;
            }
            var (boughtUnits, _) = market.BuyGoodsInUnits(m, 1, crop);
            if (boughtUnits > 0)
                world.EatRawHerb(m, Qi.Of(GoodCatalog.QiFor(crop, boughtUnits)), RawIngestPercent, crop);
        }
    }

    /// <summary>练气 1~3 层凑对口气：买灵米/灵鱼肉/妖兽肉生食（半损——只认这三味对口，不买青芜野草；
    /// 优先对扫农户/渔户/猎户卖单，其次市仓）。入体半额按味记来源，化毕可顶 1~3 层层进。</summary>
    private static void EatLowTierFood(WildsWorld world, ChiefMarket market, Cultivator m)
    {
        var crops = new[] { "灵米", "灵鱼肉", "妖兽肉" };
        foreach (var crop in crops)
        {
            if (m.Stones < GoodCatalog.ParityStonesPerUnit(crop)) continue;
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
            if (m.Stones < GoodCatalog.ParityStonesPerUnit(crop)) continue;
            if (market.GranaryUnitsOf(crop) <= 0) continue;
            var (boughtUnits, _) = market.BuyGoodsInUnits(m, 1, crop);
            if (boughtUnits > 0)
            {
                world.EatRawHerb(m, Qi.Of(GoodCatalog.QiFor(crop, boughtUnits)), RawIngestPercent, crop);
                return;
            }
        }
    }

    /// <summary>买一柄青锋剑护身（仙剑首品·攻击之器——架上有货、付得起且留足底石；持有不吞、不作丹食）。</summary>
    private static bool TryBuySword(ChiefMarket market, Cultivator m, int minReserve)
    {
        if (m.Pills.Any(p => p.Name == "青锋剑")) return false;
        var sword = market.PillShelf.FirstOrDefault(p => p.Name == "青锋剑");
        if (sword == null) return false;
        var price = ChiefMarket.PriceOfPill(AlchemyRules.Standard, sword);
        if (price <= 0 || m.Stones < price + minReserve) return false;
        return market.BuyPill(m, "青锋剑") != null;
    }

    /// <summary>阵法师日常（2026-12-25 拍板修正「阵法你理解成跟炼器一样呗。买好阵法可以自己布。
    /// 但是阵法做出来是专门的阵法师的失败帐的」）：与器师同律——在成品架上按方合阵（阵旗/阵盘为
    /// 器坊成品料），每个阵各自记失败账（未满实际所需必败：基础 4 败−阵门已掌握阵数〔floor 0〕：料废归天、记一败；满数成阵上架、
    /// 成阵工费自市钱袋付阵法师）。成阵即成品，买家买下后自行布置。一年一炉；聚灵阵/护山阵按年轮先。</summary>
    private static void ActArrayMaster(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, ArrayCraftStats stats)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, GoodCatalog.QingWu.QiPerUnit);
        if (tick % 12 != 0) return;
        var year = tick / 12;
        var order = ((year + (long)m.Id.Serial) & 1) == 0
            ? new[] { ArrayRules.SpiritGatherArrayName, ArrayRules.GuardArrayName }
            : new[] { ArrayRules.GuardArrayName, ArrayRules.SpiritGatherArrayName };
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

    /// <summary>买成品阵并自布：架上现成阵（阵法师合阵上架）、石够阵价＋阵眼石；买下后由本人布于自家灵田/所在据点。
    /// 买下后布置失败则阵留袋中（不耗阵眼——下次再试）。</summary>
    private static bool TryBuyAndPlaceArray(WildsWorld world, ChiefMarket market, Cultivator m,
        string arrayName, FarmPlot? plot = null, string? site = null)
    {
        if (plot != null ? plot.HasSpiritGatherArray : world.HasGuardArrayAt(site)) return false;
        var sample = market.PillShelf.FirstOrDefault(p => p.Name == arrayName);
        if (sample == null) return false;
        var price = ChiefMarket.PriceOfPill(AlchemyRules.Standard, sample);
        var eyes = ArrayRules.EyeStonesOf(arrayName);
        if (price <= 0 || m.Stones < price + eyes) return false;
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
            .Where(x => x.price > 0 && m.Stones >= x.price + minReserve)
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
        if (m.AgeInTicks < RealmGate.Standard[m.RealmIndex].WindowMinTicks) return;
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

    private static string PopStat(WildsWorld world)
    {
        if (world.Cultivators.Count == 0) return "—";
        long sum = 0;
        foreach (var m in world.Cultivators) sum += m.AgeInTicks;
        return $"{sum / world.Cultivators.Count / 12} 岁";
}
}
