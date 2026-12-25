using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;

namespace QiCycle.Application.Sim;

/// <summary>
/// 荒野垦殖 · 稳态长局（实验编排，非世界规则——代理行为策略不入 DESIGN）。
/// 三组对照（骨架同 game/tests/steady_sim.gd，搬到新世界 WildsWorld）：
///   A 纯自然（无人）——预期「死水态」：草满自停、兽满驻留、钱包沉底（回零的温和版）；
///   B 一世扰动（开局降生 8 人、无补充）——人死全额归天，扰动后预期回死水；
///   C 人口再生产（人口低于 8 每 12 息降生一人）——循环是否自持：振荡还是死绝。
/// 代理行为极简（见株就采 → 采回即吃生药 50% → 每息试炼一层）——只编排已落地规则，不发明新机制。
/// </summary>
public static partial class WildsSteadySim
{
    private const long Pool = 600_000;      // 立账之盘（缕）：82 口扩镇 + 在册 12 万石（封灵 12 万缕）后仍留足活气周转——
                                            // 严律后三味灵药成主料、层进需 3~6 粒对口丹，活气池 30 万缕会被在册石与修为锁死致钱包归零、田增益枯竭；
                                            // 60 万缕留出农业/药田周转（零初值·全组账平不变）
    private const int TargetPop = 8;        // C 组目标人口（实验参数）
    private const int FarmPop = 4;          // D 组目标人口（草 3 株位的承载力——小村）
    private const long HerbMatureStrands = 300; // D 组养草线：蓄到 300 缕才采（幼草留着长——浅采留青）
    private const int WindowTicks = 1_200;  // 一窗 = 1200 息 = 100 年
    private const double ParityPerStrand = 1.0;  // 平价：1 石=1 缕灵气（2026-12-24 改币值——整枚结算更细）
    private const long MoneySupplyTarget = 120_000; // 世界局货币供给目标（枚）：1 石=1 灵气，82 人口人均约 1460 石
    private const double RobberyChancePerTick = 0.005; // 每名在册劫修每息对买卖人下手的概率（仅当本息有成交可劫）
    private const int RawIngestPercent = 50; // 生食转化率（灵谷/灵草直接服用半损——形态损耗非税；
                                             // 丹药全额——转化率差＝炼丹师行业存在的理由，2026-12-23 拍板）

    public static int Run(ulong seed, long ticks, bool fromZero = false)
    {
        Console.WriteLine("════════ 荒野垦殖 · 稳态长局 ════════");
        Console.WriteLine($"天地灵气总量 {Qi.Of(Pool)} · {ticks} 息（{ticks / 12} 年）· 窗 {WindowTicks} 息（100 年）");
        var ok = true;
        ok &= RunGroup('A', "纯自然（无人）", seed, ticks, initialPop: 0, reproduce: false);
        ok &= RunGroup('B', "一世扰动（8 人 · 无补充）", seed ^ 0x9E37, ticks, initialPop: TargetPop, reproduce: false);
        ok &= RunGroup('C', "人口再生产（<8 每 12 息降生）", seed ^ 0x6F2A, ticks, initialPop: TargetPop, reproduce: true);
        ok &= RunFarmGroup(seed ^ 0x4B5D, ticks, fromZero);
        Console.WriteLine(ok ? "════════ 全组账平 · 实验通过 ════════" : "════════ FAIL：账漂或判据不达 ════════");
        return ok ? 0 : 1;
    }

    /// <summary>
    /// D 组 · 农耕文明（占有制口径，2026-12-23 拍板「没有村长」）：
    /// 实验假设（均待拍板成规则，先记档跑数）：
    ///   ① **灵石无初值**（2026-12-23 拍板）——石头只从矿里劳动铸出（徒手起挖：百缕灵气为工本）；
    ///   ② 价目——卖货 1 石/缕（同政三测试口径）；**田契已废——下种即占**（田·一）；
    ///   ③ 无拾遗规则——坐化走死则袋律（袋落 12 息倒计时，无人捡则消散归还钱包）。
    /// 代理策略：**养草**（蓄到 300 缕才采——浅采留青，幼草留着长）→ 采回不生吃、全额攒体内
    /// （防身实力＋开田资本）→ 粮有余（150 缕）卖 20 缕换 20 石（市钱袋的石头源头＝矿）→
    /// 下种 100 → 年满收 200（入体吃半——收成是生灵粮）；矿工徒手起挖铸石、石 ≥40 复投（留契本）；
    /// 每息试炼一层。
    /// 审计为扩展口径（含田种苗/矿工石/全部灵石封灵/地面袋——world.Audit 只核荒野侧）。
    /// </summary>
    private static bool RunFarmGroup(ulong seed, long ticks, bool fromZero = false)
    {
        // ============ D · 一地聚居（2026-12-24 世界局对齐 wiki：无九地、无固定地名） ============
        // 口径对齐 wiki 地理环境「一地聚居」：全部产业与人群同处一域（聚居地）——
        // 沃土灵田、矿岭矿洞、灵牛棚与鱼泽、野草猎林同在一片聚居地；不设地点与禀赋。
        // 灵稻按域一作（域肥 110%）；矿脉矿丰 150%、每采衰 1%；人口承载即总承载 82。
        // 促进环：丹道（辟谷丹＋丹师工费）、炼器、护山阵、聚灵阵、聚落互保；
        // 抑制环：野草限株、游兽上限、人口承载（不增人）、矿脉越采越薄。
        const string home = "聚居地";
        var world = new WildsWorld(WildsRules.Mild, Qi.Of(Pool), new SeededRng(seed));
        var robberyRng = new SeededRng(seed ^ 0x52_4F_42_42_59UL); // 劫修事件骰（与天机骰分开，可复现）
        var sites = new[]
        {
            new WildsSiteRules(home, "一地聚居·沃土/矿岭/猎林/水泽",
                MaxWildHerbs: 29, HerbSproutEveryTicks: 3, WildHerbIntakePerTick: 2,
                MaxWildBeasts: 13, BeastArriveEveryTicks: 20, WanderingBeastQiMin: 15, WanderingBeastQiMax: 40,
                BeastAttackCooldownTicks: 90, OpeningBeastQi: 3, FarmYieldPercent: 110,
                MineYieldPercent: 150, MineDepletionPerHarvestPercent: 1,
                MortalCapacity: 82, SettlementAidPercent: 45),
        };
        foreach (var site in sites) world.RegisterSite(site);
        Console.WriteLine(fromZero
            ? "\n── D · 一地聚居生态（沃土·矿岭·猎林·水泽同处一域 · 从零起步：0 人开野 → 逐年补员）──"
            : "\n── D · 一地聚居生态（沃土·矿岭·猎林·水泽同处一域 · 稳态长局）──");
        Console.WriteLine("  原料品种：" + string.Join(" ｜ ", GoodCatalog.Raw.GroupBy(u => u.Family)
            .Select(g => $"{g.Key}：" + string.Join("、", g.Select(u => u.ToString())))));
        Console.WriteLine("  成品品种：" + string.Join(" ｜ ", GoodCatalog.Processed.GroupBy(u => u.Family)
            .Select(g => $"{g.Key}：" + string.Join("、", g.Select(u => u.ToString()))))
            + "（买卖按各品种单位计价）");
        foreach (var site in sites) Console.WriteLine("  " + site.Describe());

        var market = world.OpenMarket(home); // 市常开、空钱袋开张——灵石无初值：第一枚石从矿工劳动铸出，市无石时寄售代卖
        var plotList = new List<FarmPlot>();
        for (var i = 1; i <= 10; i++) plotList.Add(world.OpenFarm($"灵稻田{i}", home, "灵米"));
        // 药田（一田一味·2026-12-24 二拍；三拍严律供料重配）：三层以后每一缕层进灵气都须来自对口丹，
        // 三味灵药从辅料变主料——碧穗参为三丹共料（凝元/固元/筑基），须主田；垂柳芝次之，寒泉莲只供门丹。
        // 2026-12-24 三拍「九转金丹 那你入册呀」：高阶三味灵药（赤阳果/紫髓芝/玉髓莲）入册，
        // 药田再添三门高阶药材；29 席配比：灵稻 10（口粮与辟谷丹底粮）＋碧穗参 11＋垂柳芝 4＋寒泉莲 1
        // ＋赤阳果 1＋紫髓芝 1＋玉髓莲 1（九转金丹须三味各一，三田各一足供门丹；低阶药田仍为主力）。
        // 四拍「整个筑基期也需要，筑基期专门的丹药」：培元丹（寒泉莲＋赤阳果＋垂柳芝＝650）——
        // 复用既有三味药田，不新增药材；赤阳果/寒泉莲 兼供筑基丹与九转金丹，田配比不变。
        var herbSeq = 0;
        foreach (var (herb, n) in new[] { ("碧穗参", 11), ("垂柳芝", 4), ("寒泉莲", 1), ("赤阳果", 1), ("紫髓芝", 1), ("玉髓莲", 1) })
            for (var k = 0; k < n; k++) plotList.Add(world.OpenFarm($"药田{++herbSeq}", home, herb));
        var plots = plotList.ToArray();
        var mines = Enumerable.Range(1, 6)
            .Select(i => world.OpenMine($"矿洞{i}", home)).ToArray();
        var pen = world.OpenBeastPen("灵牛棚", home, BeastPenRules.OxPastoral); // 灵牛棚（九拍两轨）：栏容一头——上山寻牛、捕而不杀；吐纳 2 缕/息过手转灵粪改土（不蓄于身）；坐骑之用游戏侧待接线
        var pond = world.OpenFishPond("鱼泽", home); // 鱼泽（九拍两轨）：野钓鱼捕而不杀入泽自繁——季末 ≥200 繁殖翻倍至 16 尾；秋收捞大留小宰取（灵鱼肉＋鱼骨＝兽骨）卖市

        var slots = new List<RoleSlot>();
        foreach (var mi in mines) slots.Add(new RoleSlot(home, Endeavor.Miner, mine: mi));
        for (var i = 0; i < 4; i++) slots.Add(new RoleSlot(home, Endeavor.Hunter));
        for (var i = 0; i < 4; i++) slots.Add(new RoleSlot(home, Endeavor.Alchemist));
        for (var i = 0; i < 3; i++) slots.Add(new RoleSlot(home, Endeavor.Artisan)); // 器师三席（绘符拆出专席）
        slots.Add(new RoleSlot(home, Endeavor.TalismanMaster)); // 符师：专司绘符一席（2026-12-25 拍板「符也需要专门的符师……目前符少，未来会增多的」）
        slots.Add(new RoleSlot(home, Endeavor.ArrayMaster)); // 阵法师：合阵上成品架（每阵各自 4 败手艺账——2026-12-25 拍板 · 一席）
        for (var i = 0; i < 2; i++) slots.Add(new RoleSlot(home, Endeavor.Robber)); // 劫修：买卖场上拦路劫袋
        foreach (var p in plots)
            slots.Add(new RoleSlot(home, Endeavor.Farmer, plot: p));
        // 散修营生分工（农/渔/矿/猎/百工——不是地点，是同域内的不同活路；器师四席拆三席＋符师一席，总席 82 不变）
        foreach (var (kind, n) in new[] { ("农", 19), ("渔", 7), ("矿", 3), ("猎", 2), ("百工", 1) })
            for (var i = 0; i < n; i++)
                slots.Add(new RoleSlot(home, Endeavor.Forager, forageKind: kind));

        var birthSeq = 0;
        if (!fromZero)
        {
            foreach (var slot in slots.Where(x => x.Role != Endeavor.Forager))
            {
                var born = world.BirthMortal($"{home}·{RoleName(slot.Role)}{++birthSeq}", home);
                slot.Holder = born;
            }
        }
        // 从零起步（--from-zero）：0 人开野，82 席全空——逐年补员（核心席一年至多 9 人、散修席每 5 年一批）。
        // 万魂幡不预置：唯一来路是器坊合炼上架（五料守恒 2400 缕）→ 劫修攒石买下装幡。

        long errMax = 0, layerTotal = 0, gateBroken = 0;
        long orderMatches = 0, firstOrderYear = 0;
        long popMin = long.MaxValue, popMax = 0;
        var peakLayer = 0;
        var rawSold = new Dictionary<string, long>();     // 原料产出计数（谷米/鱼鲜/兽材/矿石）
        var craftedGoods = new Dictionary<string, long>(); // 百工成品产出计数（仙剑/阵法/符笔）
        var talismansDrawn = new Dictionary<string, long>(); // 绘符产出计数（自身灵气引灵封存）
        var talismanService = new TalismanCraftStats(); // 符师绘符计数（成符/失败/料废）
        var arrayService = new ArrayCraftStats(); // 阵法师合阵计数（成阵上架/失败/工费/料废）
        var qingWuSales = new QingWuSaleStats(); // 青芜卖钱（只计野采长成整株直卖——余气不折青芜计数）
        var factions = new List<Faction>
        {
            new("青禾农社", "农桑互助·义仓周转", "农社"),
            new("百工行会", "矿丹器匠·百工同利", "百工"),
            new("猎妖队", "猎妖除患·悬赏共分", "猎队", minMembers: 4),
        };
        var huntKills = new Dictionary<Cultivator, long>(); // 本年各猎户毙兽数（猎妖队悬赏清算用）
        long talismanBought = 0, talismanUsed = 0;
        long robberyTotal = 0, robberyWon = 0, robbersSlain = 0, robberyStones = 0, robberyPills = 0, robberyWarded = 0;
        long soulsCaptured = 0, soulsRefined = 0, soulQiRefined = 0;
        long hunterKillsCredited = 0;
        long landSeized = 0;
        long vassalsSworn = 0, vassalTributeStones = 0;
        long oxPenned = 0;

        for (var t = 1L; t <= ticks; t++)
        {
            world.EvolveOneTick();

            // 死则袋律：袋落原地，同地到达者先到先得整袋拾取（wiki·生死——不设最穷优先）
            foreach (var bag in world.GroundBags.ToList())
            {
                var picker = slots.Select(x => x.Holder)
                    .FirstOrDefault(x => x != null && world.Cultivators.Contains(x)
                        && world.LocationOf(x) == bag.Location);
                if (picker != null) world.TakeBag(bag, picker);
            }

            foreach (var slot in slots)
                if (slot.Holder != null && !world.Cultivators.Contains(slot.Holder)) slot.Holder = null;

            // 田·六 岁首夺田：每年岁首，力强者（同地散修，实力高旧主两成）可夺弱主之田——
            // 名分与席位对调（强者入农席得田、连株带苗随田走；旧主转散修仍可采集谋生），不动灵气账
            if (t % 12 == 0) landSeized += TrySeizePlots(world, slots);

            // 社·附庸（岁首）：寒门散修自愿投同地最强产业主（一人一主——岁贡一成换人祸互保）；
            // 岁贡随即收（身家一成点对点移石，不足 10 石免贡）
            if (t % 12 == 0)
            {
                vassalsSworn += TrySwearVassals(world, slots);
                vassalTributeStones += world.CollectVassalTributes();
            }

            // 灵牛棚·岁施改土（三章·兽栏·九拍两轨）：灵牛过手灵粪入肥池，年年施入头一块未至上品的
            // 药田（固定序——先开的田先得肥，中/上品梯度逐世纪铺开）；肥是转移不是产出，恒等式不动
            if (t % 12 == 0 && world.Pen != null)
            {
                foreach (var plot in plots)
                    if (world.ImproveSoilWithPen(plot)) break;
            }

            // 势力：三社各自成社——条件成熟即涌现；此后每年行「义仓」：富余者纳会费、寒门者得周济（点对点移石、不设账外库）
            ProcessFactions(factions, slots, world, t, huntKills);

            // 轮序起早（九拍·冷启动公平）：每息起旱序轮转一格——野采先到先得不再按固定槽序
            // 垫底（旧序矿→猎→丹→器→劫→农：灵农 22 年采不到一株草、29 田荒到 25 年才开种）；
            // 一格一轮，无人永居首、亦无人永垫底
            var offset = (int)(t % slots.Count);
            var leadArtisan = slots.Where(s => s.Role == Endeavor.Artisan && s.Holder != null
                    && world.Cultivators.Contains(s.Holder!))
                .OrderBy(s => s.Holder!.Id.Serial).Select(s => s.Holder).FirstOrDefault();
            foreach (var slot in slots.Skip(offset).Concat(slots.Take(offset)).ToList())
            {
                var m = slot.Holder;
                if (m == null || !world.Cultivators.Contains(m)) continue;

                switch (slot.Role)
                {
                    case Endeavor.Farmer: ActFarmer(world, market, m, slot, rawSold); break;
                    case Endeavor.Miner: ActMiner(world, market, m, slot, t, rawSold); break;
                    case Endeavor.Hunter: ActHunter(world, market, m, slot, t, rawSold); break;
                    case Endeavor.Alchemist: ActAlchemist(world, market, m, slot); break;
                    case Endeavor.Artisan: ActArtisan(world, market, m, slot, t, craftedGoods, m == leadArtisan); break;
                    case Endeavor.TalismanMaster: ActTalismanMaster(world, market, m, slot, t, talismansDrawn, talismanService); break;
                    case Endeavor.ArrayMaster: ActArrayMaster(world, market, m, slot, t, arrayService); break;
                    case Endeavor.Robber: ActRobber(world, market, m, slot, t, rawSold); break;
                    default: ActForager(world, market, m, slot, t, rawSold, qingWuSales); break;
                }
                if (!world.Cultivators.Contains(m)) continue;

                world.Cultivate(m);
                TryGate(world, market, m);
                if (!world.Cultivators.Contains(m)) continue;
                ConsumePills(world, market, m, ref talismanBought, slot.Role, talismanService);
                if (!world.Cultivators.Contains(m)) continue;
                peakLayer = Math.Max(peakLayer, m.RealmIndex * 100 + m.Layer);
            }

            // 劫修拦路：本息有买卖成交者即有机会被劫修盯上——劫修挑最弱的买卖人下手，
            // 但偶有贪心挑最肥者（易踢铁板伏诛）；胜负与拾袋由领域 Ambush 结算
            RunRobberies(world, slots, robberyRng);

            // 人口再生产：核心栏位（田/矿/猎/丹）年内补缺（一年至多补 9 席）；散修栏位每 5 年
            // 补一拨（至多 9 席，开荒即生——九拍撤 20 年压后）——由聚居地承载封顶（多了不生，这是人口侧抑制）。
            if (t % 12 == 0)
            {
                for (var k = 0; k < 9; k++)
                {
                    var pick = slots.FirstOrDefault(x => x.Site == home
                        && x.Role != Endeavor.Forager && x.Holder == null);
                    if (pick == null) break;
                    var newborn = world.BirthMortal($"{home}·{RoleName(pick.Role)}{++birthSeq}", home);
                    pick.Holder = newborn;
                }
                if (t % 60 == 0)
                {
                    // 九拍冷启动：散修开荒即生（不再压后 20 年）——每 5 年一拨至多 9 席，
                    // 渔路/散猎同日起势（旧版散修 20 年后才降生，渔路前 20 年空白）
                    for (var k = 0; k < 9; k++)
                    {
                        var pick = slots.FirstOrDefault(x => x.Site == home
                            && x.Role == Endeavor.Forager && x.Holder == null);
                        if (pick == null) break;
                        var newborn = world.BirthMortal($"{home}·{RoleName(pick.Role)}{++birthSeq}", home);
                        pick.Holder = newborn;
                    }
                }
            }

            for (var guard = 0; guard < 500; guard++)
            {
                var batch = world.DequeueEvents();
                if (batch.Count == 0) break;
                foreach (var e in batch)
                {
                if (e is RealmLayerCultivated) layerTotal++;
                else if (e is RealmGateBroken) gateBroken++;
                else if (e is OrderMatched om)
                {
                    orderMatches++;
                    if (firstOrderYear == 0) firstOrderYear = om.Tick / 12;
                    // 挂单撮合成交也是原料真实入市（只计 Farm 挂单的作物——现世仅农户挂卖单）
                    if (GoodCatalog.Of(om.Crop).Kind == GoodKind.Raw) Increment(rawSold, om.Crop, om.Units);
                }
                else if (e is RobberyResolved rr)
                {
                    robberyTotal++;
                    if (rr.Warded) robberyWarded++;
                    else if (rr.RobberWon) { robberyWon++; robberyStones += rr.StonesLooted; robberyPills += rr.PillsLooted; }
                    else robbersSlain++;
                }
                else if (e is TalismanUsed) talismanUsed++;
                else if (e is SoulCaptured) soulsCaptured++;
                else if (e is SoulRefined sr) { soulsRefined++; soulQiRefined += sr.ReleasedQi.Strands; }
                else if (e is BeastCapturedToPen) oxPenned++;
                else if (e is WildsBeastSlain bs)
                {
                    // 除妖记功：不论猎户主动搏杀还是守土自卫毙兽，凡猎户席位斩杀皆记本年猎获
                    var hunter = slots.FirstOrDefault(s => s.Role == Endeavor.Hunter
                        && s.Holder != null && s.Holder.Id == bs.VictorId)?.Holder;
                    if (hunter != null && world.Cultivators.Contains(hunter))
                    {
                        huntKills[hunter] = huntKills.GetValueOrDefault(hunter) + 1;
                        hunterKillsCredited++;
                    }
                }
                }
            }

            var fullError = world.Audit().IdentityError;
            errMax = Math.Max(errMax, Math.Abs(fullError));
            var pop = world.Cultivators.Count;
            popMin = Math.Min(popMin, pop);
            popMax = Math.Max(popMax, pop);

            if (t % WindowTicks == 0)
            {
                var w = (int)(t / WindowTicks);
                var stonesLive = StonesLive(world, market);
                var realm1 = world.Cultivators.Count(m => m.RealmIndex >= 1);
                var realm2 = world.Cultivators.Count(m => m.RealmIndex >= 2);
                Console.WriteLine($"  窗{w}: 人口 {pop} · 钱包 {world.WalletBalance.Strands}"
                    + $" · 市钱袋 {market.StoneStock} 石 · 粮仓含灵气 {market.Granary.Strands} · 石在册 {stonesLive} 枚 · 丹 {market.PillsCraftedTotal} 粒");
                var shelfCounts = string.Join("/", market.PillShelf.GroupBy(p => p.Name).Select(g => $"{g.Key}{g.Count()}"));
                Console.WriteLine($"        层进 {layerTotal} · 破门 {gateBroken} · 在境 筑基及以上{realm1}/金丹及以上{realm2}"
                    + $" · 人均寿 {PopStat(world)} · 噬人 {world.DevouredTotal} · 坐化 {world.PassedAwayTotal} · 恒等误差 {fullError}");
                Console.WriteLine($"        成品架[{shelfCounts}] · 粮仓 "
                    + string.Join("/", GoodCatalog.Edible.Select(u => FormatStack(market, u.Crop))));
            }
        }

        {
            var herbc = world.HerbsAt(home);
            var beastc = world.BeastsAt(home);
            Console.WriteLine($"  聚居地：人{world.Cultivators.Count} · 田 {plots.Count(p => p.Holder != null)}/{plots.Length}（株{plots.Sum(p => p.Crops.Count)}·肥{plots[0].YieldPercent}%）"
                + $" · 矿 {mines.Sum(mi => mi.Shaft.Count)}工石·丰{string.Join("/", mines.Select(mi => mi.YieldPercent + "%"))}"
                + $" · 野草 {herbc.Count}株（含灵气 {herbc.Sum(h => h.Stored.Strands)}） · 兽 {beastc.Count}头（含灵气 {beastc.Sum(b => b.Stored.Strands)}）");
        }
        var breathingAlive = world.Cultivators.Any(m => m.HasStartedCultivation)   // 十拍：文明火种＝开脉者在世
            || market.PillShelf.Any(p => p.Name == "引气丹");                        // 或丹架有引气丹（火种未绝）
        var finalRealm = world.Cultivators.Count == 0 ? "文明熄灭（无人）"
            : gateBroken > 0
                ? $"文明跃迁完成（破门 {gateBroken} 人 · 层进 {layerTotal}）"
                : breathingAlive
                    ? $"文明延续（层进 {layerTotal} · 峰值 {peakLayer / 100} 境 {peakLayer % 100} 层）"
                    : $"知识前夜（层进 {layerTotal}）";
        if (orderMatches > 0) Console.WriteLine($"  坊市挂单：粮单撮合 {orderMatches} 笔（最早 {firstOrderYear} 年，矿工买粮/农户卖粮点对点）");
        Console.WriteLine($"  终态：{finalRealm} · 人口 {popMin}~{popMax} · 毙兽 {world.BeastsSlainTotal} · 误差峰值 {errMax}");
        Console.WriteLine($"  终局修士：{world.Cultivators.Count} 人 · 修为分布：{RealmBreakdown(world)}");
        var roleStones = string.Join(" ｜ ", slots
            .Where(x => x.Holder != null && world.Cultivators.Contains(x.Holder))
            .GroupBy(x => x.Role)
            .Select(g => $"{RoleLabel(g.Key)} {g.Sum(x => (long)x.Holder!.Stones)} 石/{g.Select(x => x.Holder).Distinct().Count()} 人"));
        var maxHolder = world.Cultivators.OrderByDescending(m => m.Stones).FirstOrDefault();
        var liveStones = StonesLive(world, market);
        Console.WriteLine($"  灵石分布：{roleStones} ｜ 市钱袋 {market.StoneStock} 石 · 在册 {liveStones} 枚"
            + $" · 最多一人 {(maxHolder?.Stones ?? 0)} 石（{(liveStones > 0 ? (maxHolder?.Stones ?? 0) * 100.0 / liveStones : 0):0.0}%）");
        var roleRealms = string.Join(" ｜ ", slots
            .Where(x => x.Holder != null && world.Cultivators.Contains(x.Holder))
            .GroupBy(x => x.Role)
            .Select(g =>
            {
                var people = g.Select(x => x.Holder!).Distinct().ToList();
                var low = people.Count(m => m.RealmIndex == 0 && m.Layer <= 2);
                var mid = people.Count(m => m.RealmIndex == 0 && m.Layer >= 3);
                var high = people.Count(m => m.RealmIndex >= 1);
                return $"{RoleLabel(g.Key)} {people.Count} 人（低层 {low} · 炼气中上 {mid} · 筑基+ {high}）";
            }));
        Console.WriteLine($"  各业修为：{roleRealms}");
        Console.WriteLine($"  成品去向：聚灵阵布田 {plots.Count(p => p.HasSpiritGatherArray)} 座 · 护山阵守地 {world.GuardArraySites.Count} 处 · 青锋剑持有 {world.Cultivators.Sum(m => m.Pills.Count(p => p.Name == "青锋剑"))} 柄 · 持符备劫 {talismanBought} 张 · 用符做功归天 {talismanUsed} 次 · 在册目标 {MoneySupplyTarget} 枚 · 三社义仓周转 {factions.Sum(f => f.AidOut)} 石 · 夺田易主 {landSeized} 次 · 附庸投靠 {vassalsSworn} 人次/岁贡 {vassalTributeStones} 石");
        Console.WriteLine($"  阵法师：合阵上架 {arrayService.Crafted} 座（聚灵阵 {arrayService.CraftedByName.GetValueOrDefault(ArrayRules.SpiritGatherArrayName)} · 护山阵 {arrayService.CraftedByName.GetValueOrDefault(ArrayRules.GuardArrayName)}）"
            + $" · 合阵失败 {arrayService.Failed} 次（聚灵阵 {arrayService.FailedByName.GetValueOrDefault(ArrayRules.SpiritGatherArrayName)} 败 · 护山阵 {arrayService.FailedByName.GetValueOrDefault(ArrayRules.GuardArrayName)} 败）"
            + $" · 成阵工费累计 {arrayService.FeesEarned} 石 · 失败料废归天 {arrayService.FailedByName.Sum(kv => kv.Value * GoodCatalog.QiFor(kv.Key, 1))} 缕");
        Console.WriteLine($"  劫修劫案：共 {robberyTotal} 起 · 劫修得手 {robberyWon} 起（夺袋 {robberyStones} 石/{robberyPills} 丹）· 劫修伏诛 {robbersSlain} 人 · 灵符挡劫 {robberyWarded} 起");
        var bannerHolders = world.Cultivators.Count(m => m.HasSoulBanner);
        Console.WriteLine($"  万魂幡：炼成 {(craftedGoods.TryGetValue(SoulRules.BannerName, out var bannerCrafted) ? bannerCrafted : 0)} 面 · 持幡劫修 {bannerHolders} 人 · 擒魂 {soulsCaptured} 魂 · 炼魂 {soulsRefined} 次（化气 {soulQiRefined} 缕）");
        Console.WriteLine($"  猎户记功：毙兽记功 {hunterKillsCredited} 头（守土自卫同记）");
        Console.WriteLine($"  灵牛棚：寻牛入棚 {oxPenned} 头 · 栏中 {world.Pen?.Beasts.Count ?? 0} 头（坐骑之用·游戏侧待接线）· 改土 {plots.Count(p => p.SoilGrade > 0)} 块（中品 {plots.Count(p => p.SoilGrade == 1)} · 上品 {plots.Count(p => p.SoilGrade == 2)}）· 灵粪沉淀入土 {world.Pen?.AppliedToSoil.Strands ?? 0} 缕 · 天地钱包余 {world.WalletBalance.Strands} 缕");
        Console.WriteLine($"  鱼泽：{pond.FishCount} 尾（群蕴灵 {pond.FishStored.Strands} 缕）· 累计繁殖 {pond.BredTotal} 尾 · 宰取 {pond.SlaughteredTotal} 尾（灵鱼肉/兽骨入坊市——家养之宰）");
        foreach (var f in factions)
        {
            var state = f.FoundedYear == 0 ? "未立" : $"第 {f.FoundedYear} 年立社";
            var bounty = f.BountyOut > 0 ? $" · 除妖悬赏累计 {f.BountyOut} 石/{f.BountyCount} 头" : "";
            Console.WriteLine($"  势力：{f.Name}（{state} · {f.Creed} · 现有成员 {f.LiveMembers}）"
                + $" · 义仓岁入累计 {f.DuesIn} 石 · 周济累计 {f.AidOut} 石/{f.AidCount} 人次{bounty}");
        }
        Console.WriteLine("  百工产出：" + string.Join(" · ", CraftCatalog.All
            .Where(r => !CraftCatalog.IsTalisman(r.Product) && !ArrayRules.IsArray(r.Product))
            .Select(r => $"{r.Product}{(craftedGoods.TryGetValue(r.Product, out var c) ? c : 0)}")));
        Console.WriteLine("  绘符产出：" + string.Join(" · ", GoodCatalog.Talismans.Select(u =>
            $"{u.Crop}{(talismansDrawn.TryGetValue(u.Crop, out var c) ? c : 0)}"))
            + $" · 绘符失败 {talismanService.Failed} 次 · 失败耗损 {talismanService.WastedQi} 缕（封存废符·不回天地钱包）"
            + $" · 补气丹配符 {talismanService.PillsUsed} 粒（一丹 850 补一画 850）"
            + $" · 自身灵气引灵封存（先吸足自身灵气才可画 · 一符一画锁灵 {TalismanRules.LockTicks} 息 · 符笔一支终身可用）");
        Console.WriteLine("  原料产出：" + string.Join(" · ", GoodCatalog.Raw
            .Where(u => u.Family is "药材" or "谷米" or "鱼鲜" or "兽肉" or "兽材" or "矿石" or "野草")
            .Select(u => $"{u.Crop}{(rawSold.TryGetValue(u.Crop, out var c) ? c : 0)}")));
        Console.WriteLine($"  青芜卖钱：野采青芜 {world.HerbGatheredTotal} 株（含灵气 {world.HerbGatheredStrandsTotal} 缕）"
            + $" · 青芜入市 {qingWuSales.GrassSoldUnits} 份（只计长成整株采得卖市·现结 {qingWuSales.GrassPaidStones} 石）"
            + $" · 粮仓余 {FormatStack(market, ChiefMarket.QingWuCrop)}");
        Console.WriteLine("  丹药产出：" + string.Join(" · ", GoodCatalog.Pills
            .Select(u => $"{u.Crop}{(market.PillsCraftedByName.TryGetValue(u.Crop, out var pc) ? pc : 0)}"))
            + $" · 架上余[{string.Join("/", market.PillShelf.GroupBy(p => p.Name).Select(g => $"{g.Key}{g.Count()}"))}]"
            + " · 药仓 " + string.Join("/", GoodCatalog.Herbs.Select(u => FormatStack(market, u.Crop))));
        Console.WriteLine("  生态自检：封闭账平（零输入/零泄漏）· 生产者（灵田/野草/矿脉/鱼泽/灵牛棚/兽材）→ 消费者（修士/丹师/猎户/器师/阵法师）→ 分解者（坐化/溃散/袋消散归钱包）"
            + $" · 抑制：限株/兽上限/人口承载/矿衰/灵石在册目标{MoneySupplyTarget}"
            + " · 促进：辟谷丹/凝元丹/固元丹/筑基丹/培元丹/九转金丹/聚灵阵/护山阵/聚落互保/三社义仓/灵牛灵粪改土/鱼泽繁殖 · 劫修劫袋/万魂幡摄魂炼魂");
        var ok = errMax == 0;
        if (!ok) Console.WriteLine("  FAIL: 扩展账漂移");
        return ok;
    }

    private enum Endeavor { Farmer, Miner, Hunter, Alchemist, Artisan, TalismanMaster, ArrayMaster, Robber, Forager }

    private sealed class ArrayCraftStats
    {
        public long Crafted { get; set; }
        public long Failed { get; set; }
        public long FeesEarned { get; set; }
        public Dictionary<string, long> CraftedByName { get; } = new();
        public Dictionary<string, long> FailedByName { get; } = new();
    }

    private sealed class TalismanCraftStats
    {
        public long Failed { get; set; }
        public long WastedQi { get; set; }
        public long PillsUsed { get; set; }
    }

    /// <summary>青芜卖钱计数：只计野采长成整株采得、满百缕折一份入市的真实成交（份数与现付灵石）。
    /// 未长成的草、以及人体余气都不折青芜——无货即 0。</summary>
    private sealed class QingWuSaleStats
    {
        public long GrassSoldUnits { get; set; }
        public long GrassPaidStones { get; set; }
    }

    private sealed class Faction
    {
        public string Name { get; }
        public string Creed { get; }
        public string Key { get; }
        public int FoundedYear { get; set; }
        public int LiveMembers { get; set; }
        public long DuesIn { get; set; }
        public long AidOut { get; set; }
        public long AidCount { get; set; }
        public long BountyOut { get; set; }
        public long BountyCount { get; set; }
        public int MinMembers { get; }
        public Faction(string name, string creed, string key, int minMembers = 6)
        { Name = name; Creed = creed; Key = key; MinMembers = minMembers; }
    }

    /// <summary>田·六 岁首夺田（岁首行一次）：同地散修若比田主强两成，可夺其田——
    /// 强者入农席、旧主转散修（席位对调，人口与产业不空）；连株带苗随田走，同田冷却由 LandRules 管。
    /// 两成门槛与夺成判定走领域 <see cref="WildsWorld.SeizeLandIfOutmatches"/>（一条一测）。</summary>
    private static long TrySeizePlots(WildsWorld world, List<RoleSlot> slots)
    {
        long seized = 0;
        foreach (var farmerSlot in slots.Where(s => s.Role == Endeavor.Farmer && s.Plot != null))
        {
            var plot = farmerSlot.Plot!;
            var holder = farmerSlot.Holder;
            if (holder == null || !world.Cultivators.Contains(holder)) continue;
            var challengerSlot = slots
                .Where(s => s.Role == Endeavor.Forager && s.Site == plot.Location
                    && s.Holder != null && world.Cultivators.Contains(s.Holder)
                    && s.Holder!.Id != plot.Holder)
                .OrderByDescending(s => world.StrengthOf(s.Holder!))
                .ThenBy(s => s.Holder!.Id.Serial)
                .FirstOrDefault();
            if (challengerSlot == null) continue;
            var challenger = challengerSlot.Holder!;
            if (!world.SeizeLandIfOutmatches(plot, challenger, marginPercent: 20)) continue;
            farmerSlot.Holder = challenger;   // 强者入农席得田
            challengerSlot.Holder = holder;   // 旧主转散修
            seized++;
        }
        return seized;
    }

    /// <summary>社·附庸（岁首）：寒门散修（&lt;300 石、未投靠）自愿投同地最强产业主
    /// （农/矿/猎/丹/器——劫修是邪途不可投）；一人一主，主可多附庸。投靠零对价。</summary>
    private static long TrySwearVassals(WildsWorld world, List<RoleSlot> slots)
    {
        long sworn = 0;
        foreach (var foragerSlot in slots.Where(s => s.Role == Endeavor.Forager && s.Holder != null))
        {
            var forager = foragerSlot.Holder!;
            if (!world.Cultivators.Contains(forager)) continue;
            if (forager.Stones >= 300) continue;          // 寒门才投靠（有钱的散修自立）
            if (world.LiegeOf(forager) != null) continue; // 一人一主
            var liege = slots
                .Where(s => s.Site == foragerSlot.Site
                    && s.Role is not (Endeavor.Robber or Endeavor.Forager)
                    && s.Holder != null && world.Cultivators.Contains(s.Holder!)
                    && s.Holder!.Id != forager.Id)
                .Select(s => s.Holder!)
                .Distinct()
                .OrderByDescending(h => world.StrengthOf(h))
                .FirstOrDefault();
            if (liege == null) continue;
            if (world.SwearVassal(forager, liege)) sworn++;
        }
        return sworn;
    }

    private static bool BelongsTo(string key, RoleSlot slot)
        => key == "农社"
            ? slot.Role == Endeavor.Farmer || (slot.Role == Endeavor.Forager && slot.ForageKind is "农" or "渔")
            : key == "猎队"
                ? slot.Role == Endeavor.Hunter || (slot.Role == Endeavor.Forager && slot.ForageKind == "猎")
                : slot.Role is Endeavor.Miner or Endeavor.Alchemist or Endeavor.Artisan
                        or Endeavor.TalismanMaster or Endeavor.ArrayMaster
                    || (slot.Role == Endeavor.Forager && slot.ForageKind is "矿" or "百工");

    /// <summary>
    /// 势力自治：三大生产群落（青禾农社＝灵农＋农地散修；百工行会＝矿/丹/器＋工坊散修；
    /// 猎妖队＝猎户＋猎林散修）条件成熟即立社；每年义仓周转——殷实者按身家纳会费
    /// （农社/百工：≥3000 石纳 100＋(身家−3000)/5 封顶 1000、留 3000 石底；猎队赏金行会口径：
    /// ≥200 石纳 20＋(身家−200)/5 封顶 200、留 200 石底）；
    /// 猎妖队先兑除妖悬赏（每毙一头 100 石、每人每年至多 3 头、未兑跨年累计）；
    /// 余石按贫富次序以 100 石一手逐石周济（点对点移石，无账外库、不增不减）。
    /// </summary>
    private static void ProcessFactions(List<Faction> factions, List<RoleSlot> slots, WildsWorld world,
        long tick, Dictionary<Cultivator, long> huntKills)
    {
        foreach (var f in factions)
        {
            var memberSlots = slots.Where(s => BelongsTo(f.Key, s)).ToList();
            var members = memberSlots.Select(s => s.Holder)
                .Where(h => h != null && world.Cultivators.Contains(h!))
                .Cast<Cultivator>().Distinct().ToList();
            f.LiveMembers = members.Count;
            if (f.FoundedYear == 0)
            {
                if (members.Count >= f.MinMembers
                    && members.Sum(m => m.Stones) >= 800)
                {
                    f.FoundedYear = (int)(tick / 12);
                    Console.WriteLine($"  势力涌现：{f.Name}（第 {f.FoundedYear} 年 · {f.Creed} · 成员 {members.Count}）");
                }
                continue;
            }
            if (tick % 12 != 0 || members.Count == 0) continue;

            // 会费：农社/百工只向殷实者（≥3000 石）征收 100＋(身家−3000)/5，封顶 1000，留 3000 石底子——
            // 既不让人囤石成山，也不夺寒门活命本钱与高阶修士攒门丹的指望。
            // 猎妖队是赏金行会：成员薄有积蓄（≥200 石）即纳 20＋(身家−200)/5，封顶 200，留 200 石底——
            // 会费先兑除妖悬赏、余者周济（取之于猎户、用之于猎户）
            long pot = 0;
            var dueFloor = f.Key == "猎队" ? 200 : 3000;
            var dueBase = f.Key == "猎队" ? 20 : 100;
            var dueCap = f.Key == "猎队" ? 200 : 1000;
            foreach (var m in members)
            {
                if (m.Stones < dueFloor) continue;
                var due = (int)Math.Min(dueCap, dueBase + (m.Stones - dueFloor) / 5);
                due = Math.Min(due, m.Stones - dueFloor);
                if (due <= 0) continue;
                m.SpendStones(due);
                pot += due;
                f.DuesIn += due;
            }
            if (pot <= 0) continue;

            // 猎妖除患悬赏（先于周济发——猎户拿命换的赏钱不能被人头周济挤没）：
            // 本年每毙一头妖 100 石（多杀多得、每人每年至多 3 头，出自会费；点对点，无账外库）
            if (f.Key == "猎队" && pot > 0)
            {
                foreach (var hunter in members.OrderByDescending(x => huntKills.GetValueOrDefault(x))
                    .ThenBy(x => x.Id.Serial))
                {
                    if (pot <= 0) break;
                    var kills = huntKills.GetValueOrDefault(hunter);
                    if (kills <= 0) continue;
                    var heads = (int)Math.Min(Math.Min(pot / 100, kills), 3);
                    var bounty = heads * 100;
                    if (bounty <= 0) continue;
                    hunter.ReceiveStones(bounty);
                    pot -= bounty;
                    f.BountyOut += bounty;
                    f.BountyCount += heads;
                    huntKills[hunter] = kills - heads; // 余功留待来年（欠账不清零——赏钱总会发到）
                }
            }

            // 周济：会费余石以 100 石为一手给最寒者（按最贫次序轮济——钱必须流起来）
            var guard = 0;
            while (pot > 0 && members.Count > 0 && guard++ < 2000)
            {
                var recipient = members
                    .OrderBy(x => x.Stones).ThenBy(x => x.Id.Serial)
                    .First();
                var give = (int)Math.Min(100, pot);
                recipient.ReceiveStones(give);
                pot -= give;
                f.AidOut += give;
                f.AidCount++;
            }
            if (pot > 0) // 极端兜底：仍守恒（全额给最贫者）
            {
                var recipient = members.OrderBy(x => x.Stones).First();
                recipient.ReceiveStones((int)pot);
                f.AidOut += pot;
                f.AidCount++;
            }
        }
        if (tick % 12 == 0)
        {
            // 猎户殁后旧账清掉；在册猎户的未兑猎功跨年累计（今年无会费，来年一并兑）
            foreach (var dead in huntKills.Keys.Where(k => !world.Cultivators.Contains(k)).ToList())
                huntKills.Remove(dead);
        }
}
}
