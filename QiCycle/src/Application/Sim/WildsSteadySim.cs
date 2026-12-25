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
public static class WildsSteadySim
{
    private const long Pool = 600_000;      // 立账之盘（缕）：82 口扩镇 + 在册 12 万石（封灵 12 万缕）后仍留足活气周转——
                                            // 严律后三味灵药成主料、层进需 3~6 粒对口丹，活气池 30 万缕会被在册石与修为锁死致钱包归零、田增益枯竭；
                                            // 60 万缕留出农业/药田周转（零初值·全组账平不变）
    private const int TargetPop = 8;        // C 组目标人口（实验参数）
    private const int FarmPop = 4;          // D 组目标人口（草 3 株位的承载力——小村）
    private const long HerbMatureStrands = 300; // D 组养草线：蓄到 300 缕才采（幼草留着长——浅采留青）
    private const int WindowTicks = 1_200;  // 一窗 = 1200 息 = 100 年
    private const double ParityPerStrand = 1.0;  // 平价：1 石=1 缕灵气（2026-12-24 改币值——整枚结算更细）
    private const int ManualAskStones = 1000;    // 孤本上价（新币值：1000 石＝旧 10 石；按年入约 100~300 石可负担）
    private const int TuitionStones = 500;       // 传授学费＝锚价之半（书市买不起时的受业来路；学生留 300 石活命本）
    private const long MoneySupplyTarget = 120_000; // 世界局货币供给目标（枚）：1 石=1 灵气，82 人口人均约 1460 石
    private const double RobberyChancePerTick = 0.005; // 每名在册劫修每息对买卖人下手的概率（仅当本息有成交可劫）
    private const int RawIngestPercent = 50; // 生食转化率（灵谷/灵草直接服用半损——形态损耗非税；
                                             // 丹药全额——转化率差＝炼丹师行业存在的理由，2026-12-23 拍板）

    public static int Run(ulong seed, long ticks)
    {
        Console.WriteLine("════════ 荒野垦殖 · 稳态长局 ════════");
        Console.WriteLine($"天地灵气总量 {Qi.Of(Pool)} · {ticks} 息（{ticks / 12} 年）· 窗 {WindowTicks} 息（100 年）");
        var ok = true;
        ok &= RunGroup('A', "纯自然（无人）", seed, ticks, initialPop: 0, reproduce: false);
        ok &= RunGroup('B', "一世扰动（8 人 · 无补充）", seed ^ 0x9E37, ticks, initialPop: TargetPop, reproduce: false);
        ok &= RunGroup('C', "人口再生产（<8 每 12 息降生）", seed ^ 0x6F2A, ticks, initialPop: TargetPop, reproduce: true);
        ok &= RunFarmGroup(seed ^ 0x4B5D, ticks);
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
    private static bool RunFarmGroup(ulong seed, long ticks)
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
        Console.WriteLine("\n── D · 一地聚居生态（沃土·矿岭·猎林·水泽同处一域 · 稳态长局）──");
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
        for (var i = 0; i < 4; i++) slots.Add(new RoleSlot(home, Endeavor.Artisan));
        for (var i = 0; i < 2; i++) slots.Add(new RoleSlot(home, Endeavor.Robber)); // 劫修：买卖场上拦路劫袋
        foreach (var p in plots)
            slots.Add(new RoleSlot(home, Endeavor.Farmer, plot: p));
        // 散修营生分工（农/渔/矿/猎/百工——不是地点，是同域内的不同活路）
        foreach (var (kind, n) in new[] { ("农", 19), ("渔", 7), ("矿", 3), ("猎", 2), ("百工", 2) })
            for (var i = 0; i < n; i++)
                slots.Add(new RoleSlot(home, Endeavor.Forager, forageKind: kind));

        var birthSeq = 0;
        foreach (var slot in slots.Where(x => x.Role != Endeavor.Forager))
        {
            var born = world.BirthMortal($"{home}·{RoleName(slot.Role)}{++birthSeq}", home);
            slot.Holder = born;
        }
        // 世界局初置：聚居地劫修一脉旧藏万魂幡一杆（自天地立账之盘划出 2400 缕，计入幡格——账恒平）
        var firstRobber = slots.First(s => s.Role == Endeavor.Robber && s.Holder != null).Holder!;
        world.SeedSoulBanner(firstRobber, GoodCatalog.SoulBanner.QiPerUnit, "劫修一脉旧藏万魂幡");

        long errMax = 0, layerTotal = 0, gateBroken = 0;
        long orderMatches = 0, firstOrderYear = 0;
        var emerged = new List<string>();
        var trades = new List<string>();
        long popMin = long.MaxValue, popMax = 0;
        var peakLayer = 0;
        var rawSold = new Dictionary<string, long>();     // 原料产出计数（谷米/鱼鲜/兽材/矿石）
        var craftedGoods = new Dictionary<string, long>(); // 百工成品产出计数（仙剑/阵法/符笔）
        var talismansDrawn = new Dictionary<string, long>(); // 绘符产出计数（引灵封存）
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
        long vassalsSworn = 0, vassalTributeStones = 0, tuitionTaught = 0;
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

            // 在架者看盘降价（求购在先的卖家面）：有人出得起的最高价低于挂价就撤架重挂
            foreach (var book in market.Shelf.ToList())
            {
                // 人殁书留架（Stocker 置空）也要随行就市降价——否则无主孤本卡在千石锚价，
                // 寒门丹师买不起，凝元丹方失传→全城卡练气三层（seed 6/12 实证）。
                if (book.Stocker != null && !world.Cultivators.Contains(book.Stocker)) continue;
                var best = BestAffordableBid(market, world, book.Name);
                if (best != null && best.Value < book.StonePrice)
                {
                    market.WithdrawManual(book.Stocker, book.Name);
                    world.ListManualForSale(market, book.Stocker, book.Name, best.Value);
                }
            }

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

            // 市·六 传授（受业）：首诀（吐纳诀）先开受业——书市买得起的先走书市（求购在先照旧），
            // 书市无望（无书/买不起）而同地有自悟老师在世，学费＝锚价之半（留 300 石活命本才收徒）；
            // 余诀暂只走书市——扩散速度留观察（逐项放开的涌现口径）
            tuitionTaught += TryTeachManuals(world, market);

            // 势力：三社各自成社——条件成熟即涌现；此后每年行「义仓」：富余者纳会费、寒门者得周济（点对点移石、不设账外库）
            ProcessFactions(factions, slots, world, t, huntKills);

            // 轮序起早（九拍·冷启动公平）：每息起旱序轮转一格——野采先到先得不再按固定槽序
            // 垫底（旧序矿→猎→丹→器→劫→农：灵农 22 年采不到一株草、29 田荒到 25 年才开种）；
            // 一格一轮，无人永居首、亦无人永垫底
            var offset = (int)(t % slots.Count);
            foreach (var slot in slots.Skip(offset).Concat(slots.Take(offset)).ToList())
            {
                var m = slot.Holder;
                if (m == null || !world.Cultivators.Contains(m)) continue;

                PlaceManualOrders(world, market, m, slot.Role);
                switch (slot.Role)
                {
                    case Endeavor.Farmer: ActFarmer(world, market, m, slot, rawSold); break;
                    case Endeavor.Miner: ActMiner(world, market, m, slot, t, rawSold); break;
                    case Endeavor.Hunter: ActHunter(world, market, m, slot, t, rawSold); break;
                    case Endeavor.Alchemist: ActAlchemist(world, market, m, slot); break;
                    case Endeavor.Artisan: ActArtisan(world, market, m, slot, t, craftedGoods, talismansDrawn); break;
                    case Endeavor.Robber: ActRobber(world, market, m, slot, t, rawSold); break;
                    default: ActForager(world, market, m, slot, t, rawSold); break;
                }
                if (!world.Cultivators.Contains(m)) continue;

                // 出手得石之后当场再看一遍要诀：本息挣到的头一份石先买方（架上有书就一口价成交），
                // 免得「挣一石→当息买生药吃了」永远攒不到买诀钱（种田人不能一辈子无诀空攒气）
                PlaceManualOrders(world, market, m, slot.Role);
                world.Cultivate(m);
                TryGate(world, market, m);
                if (!world.Cultivators.Contains(m)) continue;
                var savingForManual = SavingForManual(world, market, m, slot.Role);
                ConsumePills(world, market, m, savingForManual, ref talismanBought, slot.Role);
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
                    // 劫修一脉承幡：在册劫修俱已无幡（旧主身故/旧幡归盘）时，新劫修自天地立账之盘继取旧幡一杆
                    if (pick.Role == Endeavor.Robber && !world.Cultivators.Any(x => x.HasSoulBanner))
                        world.SeedSoulBanner(newborn, GoodCatalog.SoulBanner.QiPerUnit, "劫修一脉承幡");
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
                else if (e is KnowledgeEmerged k)
                {
                    emerged.Add($"{k.ManualName}（{k.Tick / 12}年·{k.Pain}）");
                    var stocker = world.Cultivators.FirstOrDefault(x => x.Id == k.Id);
                    if (stocker != null)
                        world.ListManualForSale(market, stocker, k.ManualName,
                            BestAffordableBid(market, world, k.ManualName) ?? ManualAskStones);
                    else if (!market.Shelf.Any(b => b.Name == k.ManualName))
                        // 悟者涌现同息身死（兽杀多死同刻）——孤本归架上无主书：知识永不灭
                        market.StockManual(new ChiefManual(k.ManualName, ManualAskStones));
                }
                else if (e is OrderMatched om)
                {
                    orderMatches++;
                    if (firstOrderYear == 0) firstOrderYear = om.Tick / 12;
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
                else if (e is ManualTraded mt)
                {
                    trades.Add($"{mt.Tick / 12}年·{mt.ManualName} {mt.Stones} 石{(mt.Seller == null ? "·回收" : "")}");
                    var holder = world.Cultivators.FirstOrDefault(x => x.Id == mt.Buyer);
                    if (!market.Shelf.Any(b => b.Name == mt.ManualName))
                    {
                        if (holder != null)
                            world.ListManualForSale(market, holder, mt.ManualName,
                                BestAffordableBid(market, world, mt.ManualName) ?? ManualAskStones);
                        else // 买主同息殁于劫/兽：孤本不随人灭——归架上无主书（价按原成交价，知识永不灭）
                            market.StockManual(new ChiefManual(mt.ManualName,
                                Math.Min(ManualAskStones, Math.Max(1, mt.Stones))));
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
                Console.WriteLine($"        层进 {layerTotal} · 破门 {gateBroken} · 在境 筑基{realm1}/金丹{realm2}"
                    + $" · 人均寿 {PopStat(world)} · 噬人 {world.DevouredTotal} · 坐化 {world.PassedAwayTotal} · 恒等误差 {fullError}");
                var manuals = string.Join("/", new[] { ChiefManual.BreathingName, EmergenceCatalog.SpiritGatherArrayManual, EmergenceCatalog.MineGuardArray, EmergenceCatalog.SmithingManual, EmergenceCatalog.Tier1PillRecipe, EmergenceCatalog.CorePillRecipe, EmergenceCatalog.GhostManualName }
                    .Select(n => $"{n[..2]}{world.Cultivators.Count(m => m.Manuals.Contains(n))}"));
                Console.WriteLine($"        诀 {manuals} · 成品架[{shelfCounts}] · 粮仓 "
                    + string.Join("/", GoodCatalog.Edible.Select(u => FormatStack(market, u.Crop))));
            }
        }

        Console.WriteLine($"  技艺涌现：{(emerged.Count == 0 ? "无——知识前夜" : string.Join(" · ", emerged))}");
        Console.WriteLine($"  孤本换手：{(trades.Count == 0 ? "无" : $"{trades.Count} 笔——{string.Join(" · ", trades.Take(8))}{(trades.Count > 8 ? " …" : "")}")}");
        {
            var herbc = world.HerbsAt(home);
            var beastc = world.BeastsAt(home);
            Console.WriteLine($"  聚居地：人{world.Cultivators.Count} · 田 {plots.Count(p => p.Holder != null)}/{plots.Length}（株{plots.Sum(p => p.Crops.Count)}·肥{plots[0].YieldPercent}%）"
                + $" · 矿 {mines.Sum(mi => mi.Shaft.Count)}工石·丰{string.Join("/", mines.Select(mi => mi.YieldPercent + "%"))}"
                + $" · 野草 {herbc.Count}株（含灵气 {herbc.Sum(h => h.Stored.Strands)}） · 兽 {beastc.Count}头（含灵气 {beastc.Sum(b => b.Stored.Strands)}）");
        }
        var breathingAlive = world.Cultivators.Any(m => m.Manuals.Contains(ChiefManual.BreathingName))
            || market.Shelf.Any(b => b.Name == ChiefManual.BreathingName);
        var finalRealm = world.Cultivators.Count == 0 ? "文明熄灭（无人）"
            : gateBroken > 0
                ? $"文明跃迁完成（破门 {gateBroken} 人 · 层进 {layerTotal} · 孤本传 {market.ManualsSoldTotal} 手）"
                : breathingAlive
                    ? $"文明延续（层进 {layerTotal} · 峰值 {peakLayer / 100} 境 {peakLayer % 100} 层 · 孤本传 {market.ManualsSoldTotal} 手）"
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
        Console.WriteLine($"  成品去向：聚灵阵布田 {plots.Count(p => p.HasSpiritGatherArray)} 座 · 护山阵守地 {world.GuardArraySites.Count} 处 · 青锋剑持有 {world.Cultivators.Sum(m => m.Pills.Count(p => p.Name == "青锋剑"))} 柄 · 持符备劫 {talismanBought} 张 · 用符做功归天 {talismanUsed} 次 · 在册上限 {MoneySupplyTarget} 枚 · 三社义仓周转 {factions.Sum(f => f.AidOut)} 石 · 夺田易主 {landSeized} 次 · 传授受业 {tuitionTaught} 人次 · 附庸投靠 {vassalsSworn} 人次/岁贡 {vassalTributeStones} 石");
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
            .Where(r => !CraftCatalog.IsTalisman(r.Product))
            .Select(r => $"{r.Product}{(craftedGoods.TryGetValue(r.Product, out var c) ? c : 0)}")));
        Console.WriteLine("  绘符产出：" + string.Join(" · ", GoodCatalog.Talismans.Select(u =>
            $"{u.Crop}{(talismansDrawn.TryGetValue(u.Crop, out var c) ? c : 0)}"))
            + $" · 引灵封存（一符一画锁灵 {TalismanRules.LockTicks} 息）");
        Console.WriteLine("  原料产出：" + string.Join(" · ", GoodCatalog.Raw
            .Where(u => u.Family is "药材" or "谷米" or "鱼鲜" or "兽肉" or "兽材" or "矿石")
            .Select(u => $"{u.Crop}{(rawSold.TryGetValue(u.Crop, out var c) ? c : 0)}")));
        Console.WriteLine("  丹药产出：" + string.Join(" · ", GoodCatalog.Pills
            .Select(u => $"{u.Crop}{(market.PillsCraftedByName.TryGetValue(u.Crop, out var pc) ? pc : 0)}"))
            + $" · 架上余[{string.Join("/", market.PillShelf.GroupBy(p => p.Name).Select(g => $"{g.Key}{g.Count()}"))}]"
            + " · 药仓 " + string.Join("/", GoodCatalog.Herbs.Select(u => FormatStack(market, u.Crop))));
        Console.WriteLine("  生态自检：封闭账平（零输入/零泄漏）· 生产者（灵田/野草/矿脉/鱼泽/灵牛棚/兽材）→ 消费者（修士/丹师/猎户/器师）→ 分解者（坐化/溃散/袋消散归钱包）"
            + $" · 抑制：限株/兽上限/人口承载/矿衰/灵石在册上限{MoneySupplyTarget}"
            + " · 促进：辟谷丹/凝元丹/固元丹/筑基丹/培元丹/九转金丹/聚灵阵/护山阵/炼器诀/聚落互保/三社义仓/灵牛灵粪改土/鱼泽繁殖 · 劫修劫袋/万魂幡摄魂炼魂");
        var ok = errMax == 0;
        if (!ok) Console.WriteLine("  FAIL: 扩展账漂移");
        return ok;
    }

    private enum Endeavor { Farmer, Miner, Hunter, Alchemist, Artisan, Robber, Forager }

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

    /// <summary>市·六 传授（受业）：首诀（吐纳诀）——书市买得起的先走书市（求购在先照旧）；
    /// 书市无望（无书/买不起）而同地有自悟老师在世，学费＝锚价之半（学生留 300 石活命本才收徒）。
    /// 受业者不可再教（教权只在自悟名册）；老师殁则此路断——学费通道随老师生灭。</summary>
    private static long TryTeachManuals(WildsWorld world, ChiefMarket market)
    {
        long taught = 0;
        var name = ChiefManual.BreathingName;
        var book = market.Shelf.FirstOrDefault(b => b.Name == name);
        foreach (var student in world.Cultivators
                     .Where(m => !m.Manuals.Contains(name) && m.Stones >= TuitionStones + 300)
                     .ToList())
        {
            if (book != null && book.StonePrice <= student.Stones) continue; // 书市买得起——先走书市
            var teacher = world.Cultivators
                .Where(t => t != student && t.AuthoredManuals.Contains(name)
                    && world.LocationOf(t) == world.LocationOf(student))
                .FirstOrDefault();
            if (teacher == null) continue;
            if (world.TeachManual(teacher, student, name, TuitionStones)) taught++;
        }
        return taught;
    }

    private static bool BelongsTo(string key, RoleSlot slot)
        => key == "农社"
            ? slot.Role == Endeavor.Farmer || (slot.Role == Endeavor.Forager && slot.ForageKind is "农" or "渔")
            : key == "猎队"
                ? slot.Role == Endeavor.Hunter || (slot.Role == Endeavor.Forager && slot.ForageKind == "猎")
                : slot.Role is Endeavor.Miner or Endeavor.Alchemist or Endeavor.Artisan
                    || (slot.Role == Endeavor.Forager && slot.ForageKind is "矿" or "百工");

    /// <summary>
    /// 势力自治：三大生产群落（青禾农社＝灵农＋农地散修；百工行会＝矿/丹/器＋工坊散修；
    /// 猎妖队＝猎户＋猎林散修）条件成熟即立社；每年义仓周转——殷实者按身家纳会费
    /// （农社/百工：≥3000 石纳 100＋(身家−3000)/5 封顶 1000、留 3000 石底；猎队赏金行会口径：
    /// ≥200 石纳 20＋(身家−200)/5 封顶 200、留 200 石底），先补寒门买诀（差多少补多少、每人至多 300 石）；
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
                    && members.Any(m => m.Manuals.Count > 0)
                    && members.Sum(m => m.Stones) >= 800)
                {
                    f.FoundedYear = (int)(tick / 12);
                    Console.WriteLine($"  势力涌现：{f.Name}（第 {f.FoundedYear} 年 · {f.Creed} · 成员 {members.Count}）");
                }
                continue;
            }
            if (tick % 12 != 0 || members.Count == 0) continue;

            // 会费：农社/百工只向殷实者（≥3000 石）征收 100＋(身家−3000)/5，封顶 1000，留 3000 石底子——
            // 既不让人囤石成山，也不夺寒门买诀本钱与高阶修士攒门丹的指望。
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

            // 周济一：先补买诀缺口（世上已有此诀而自己还缺、石不足 1000——差多少补多少，每人至多 300 石）
            var roleOf = new Dictionary<Cultivator, Endeavor>();
            foreach (var s in memberSlots)
                if (s.Holder != null && world.Cultivators.Contains(s.Holder)) roleOf[s.Holder] = s.Role;
            foreach (var m in members.OrderBy(x => x.Stones).ThenBy(x => x.Id.Serial))
            {
                if (pot <= 0) break;
                if (m.Stones >= ManualAskStones) continue;
                var role = roleOf.GetValueOrDefault(m, Endeavor.Forager);
                var lacks = NeededManuals(role).Any(n => !m.Manuals.Contains(n)
                    && world.Cultivators.Any(x => x.Manuals.Contains(n)));
                if (!lacks) continue;
                var give = (int)Math.Min(Math.Min(pot, ManualAskStones - m.Stones), 300);
                if (give <= 0) continue;
                m.ReceiveStones(give);
                pot -= give;
                f.AidOut += give;
                f.AidCount++;
            }

            // 周济二：余石以 100 石为一手给最寒者（先补到 1000 石；都过线后仍按最贫次序轮济——钱必须流起来）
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
        Endeavor.Robber => "劫",
        _ => "散",
    };

    /// <summary>野草（杂料）兜售抑制：仓里杂料已积压（≥3000 缕）且自己买诀本钱已够（≥1000 石）就停止抛售——
    /// 野草留在体内/地里仍是活气，不再把坊市有限灵石抽干换成卖不掉的死库存。</summary>
    private static bool ShouldSellWildMisc(WildsWorld world, ChiefMarket market, Cultivator m)
        => market.GranaryUnitsOf(ChiefMarket.MiscCrop) < 30 || m.Stones < ManualAskStones; // 30 份×含灵气100＝3000

    /// <summary>按品种单位显示仓货：「灵米 3 束（含灵气 300）」（单位含灵气查 GoodCatalog）。</summary>
    private static string FormatStack(ChiefMarket market, string crop)
    {
        var u = GoodCatalog.Of(crop);
        return $"{crop} {market.GranaryUnitsOf(crop)} {u.Unit}（含灵气 {market.GranaryOf(crop).Strands}）";
    }

    private static void PlaceManualOrders(WildsWorld world, ChiefMarket market, Cultivator m, Endeavor role)
    {
        if (m.Stones <= 0) return;
        var bid = Math.Min(ManualAskStones, m.Stones);
        if (!m.Manuals.Contains(ChiefManual.BreathingName))
            world.PlaceManualBuyOrder(market, m, ChiefManual.BreathingName, bid);
        switch (role)
        {
            case Endeavor.Farmer:
                if (!m.Manuals.Contains(EmergenceCatalog.SpiritGatherArrayManual))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.SpiritGatherArrayManual, Math.Min(ManualAskStones, m.Stones));
                break;
            case Endeavor.Miner:
                if (!m.Manuals.Contains(EmergenceCatalog.MineGuardArray))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.MineGuardArray, Math.Min(ManualAskStones, m.Stones));
                break;
            case Endeavor.Hunter:
                if (!m.Manuals.Contains(EmergenceCatalog.MineGuardArray))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.MineGuardArray, Math.Min(ManualAskStones, m.Stones));
                if (!m.Manuals.Contains(EmergenceCatalog.SmithingManual))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.SmithingManual, Math.Min(ManualAskStones, m.Stones));
                break;
            case Endeavor.Alchemist:
                if (!m.Manuals.Contains(EmergenceCatalog.Tier1PillRecipe))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.Tier1PillRecipe, Math.Min(ManualAskStones, m.Stones));
                if (!m.Manuals.Contains(EmergenceCatalog.CorePillRecipe))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.CorePillRecipe, Math.Min(ManualAskStones, m.Stones));
                break;
            case Endeavor.Artisan:
                if (!m.Manuals.Contains(EmergenceCatalog.SmithingManual))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.SmithingManual, Math.Min(ManualAskStones, m.Stones));
                break;
            case Endeavor.Robber:
                if (!m.Manuals.Contains(EmergenceCatalog.GhostManualName))
                    world.PlaceManualBuyOrder(market, m, EmergenceCatalog.GhostManualName, Math.Min(ManualAskStones, m.Stones));
                break;
        }
    }

    private static void GatherIfMature(WildsWorld world, Cultivator m, string site, long minStrands)
    {
        var herb = world.HerbsAt(site).FirstOrDefault(h => h.Stored.Strands >= minStrands);
        if (herb != null) world.GatherHerb(herb, m);
    }

    private static long StonesLive(WildsWorld world, ChiefMarket market)
        => market.StoneStock
           + world.Cultivators.Sum(m => (long)m.Stones)
           + world.GroundBags.Sum(b => (long)b.Stones)
           + world.Beasts.Sum(b => (long)(b.CarriedBag?.Stones ?? 0));

    private static long BeastPowerOf(Cultivator m)
    {
        var p = m.Qi.Strands + m.Invested.Strands + 5;
        if (m.Manuals.Contains(EmergenceCatalog.SmithingManual)) p += Math.Max(30, p * 25 / 100);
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
        if (SpendableQi(world, m) < unitQi) GatherIfMature(world, m, slot.Site, 80); // 高阶药种本贵——攒够本钱再下种
        if ((plot.Holder == null || plot.Holder == m.Id) && SpendableQi(world, m) >= unitQi)
        {
            for (var i = 0; i < 3 && plot.Crops.Count < 3 && SpendableQi(world, m) >= unitQi; i++)
                if (plot.Plant(m, Qi.Of(unitQi)).Strands <= 0) break;
        }
        plot.HarvestAll(m);
        TryPlaceSpiritGatherArray(world, market, m, plot);
        // 农夫留足下季种本（三株），余粮全卖——生药在丹师手里才有全效；
        // 中期以后靠卖药换石买对口丹（不再把生药烂在仓里半损自食）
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
                if (restUnits > 0) market.SellGoodsOrConsignInUnits(m, restUnits, plot.Crop);
                Increment(rawSold, plot.Crop, directUnits + restUnits);
            }
        }
    }

    private static void ActMiner(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 180) GatherIfMature(world, m, slot.Site, 80);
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
        // 护山阵：悟得布阵之法者买阵布于矿地（守地兽威 ×75%——任何地方可布）
        if (tick % 12 == 0) TryPlaceGuardArray(world, market, m, slot.Site);
        // 矿脉副产：矿石（矿工劳动自钱包抽灵，按品种单位入市——供器师铸剑炼器；五矿轮出，钱包不足则取出得起的）
        // 九拍冷启动：矿不自凝——当年本洞有投工/采出才有副产（无人挖掘，矿一缕不出）；
        // 首笔工本走野采攒百缕（旧版第 1 年白给 1140 缕、吐纳诀 1 年涌现的旁路已堵）
        if (tick % 12 == 0 && (harvested > 0 || invested > 0))
            ProduceRawAnnual(world, market, m, GoodCatalog.Ores, tick, rawSold, "矿脉副产");
    }

    private static void ActHunter(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 300) GatherIfMature(world, m, slot.Site, 80);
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
        // 护山阵：持诀者买阵守村（猎林互保低——阵补兽威三成）
        if (tick % 12 == 0) TryPlaceGuardArray(world, market, m, slot.Site);
        // 猎获兽材：毙兽后剥皮取骨（皮/骨/血/筋/狐皮/蛟皮/妖丹轮出——供器师画符炼器；自钱包抽灵入市）
        if (killed && tick % 12 == 0)
            ProduceRawAnnual(world, market, m, GoodCatalog.BeastMaterials, tick, rawSold, "猎获兽材");
        // 余气仍折杂货卖市换石（买诀、买丹、买护具——兽骨已归鱼泽宰取，猎户不产骨）
        var reserve = 200 + ProtectedPillQi(world, m);
        if (m.Qi.Strands > reserve && ShouldSellWildMisc(world, market, m))
        {
            var sellUnits = (m.Qi.Strands - reserve) / 100;
            if (sellUnits > 0)
                market.SellGoodsOrConsignInUnits(m, sellUnits, ChiefMarket.MiscCrop);
        }
    }

    private static void ActAlchemist(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, 80);
        // 丹师也赶集：把野草卖市换石（起步资本与买丹方的钱）
        var spendable = SpendableQi(world, m);
        if (spendable > 200 && ShouldSellWildMisc(world, market, m))
        {
            var sellUnits = (spendable - 100) / 100;
            if (sellUnits > 0) market.SellGoodsOrConsignInUnits(m, sellUnits, ChiefMarket.MiscCrop);
        }
        // 合炼按丹谱次序（2026-12-24 二拍入册；三拍九转金丹入册；四拍筑基期培元丹入册；
        // 2026-12-25 七拍玄元丹入册——金丹期层丹）：
        //   九转金丹（四阶门丹·需九转金丹方·备 1 粒）→ 筑基丹（三阶门丹·公开方·备 1 粒）
        //   → 培元丹（三阶筑基期层丹·公开方·备 4 粒——筑基初→中需 3 粒、中→后需 4 粒）
        //   → 玄元丹（四阶金丹期层丹·公开方·备 3 粒——金丹小层层进批量吃）
        //   → 固元丹（二阶·公开方·备 3 粒）→ 凝元丹（一阶·需凝元丹方在身·备 4 粒）
        //   → 辟谷丹（口粮丹·公开方·备 2 粒）。
        // 九转金丹方须先由筑基三层卡住者悟出并经书市传至丹师。
        if (m.Manuals.Contains(EmergenceCatalog.CorePillRecipe) && TryCraftPill(market, m, "九转金丹", 1)) return;
        if (TryCraftPill(market, m, "筑基丹", 1)) return;
        if (TryCraftPill(market, m, "培元丹", 4)) return;
        if (TryCraftPill(market, m, "玄元丹", 3)) return;
        if (TryCraftPill(market, m, "固元丹", 3)) return;
        if (m.Manuals.Contains(EmergenceCatalog.Tier1PillRecipe) && TryCraftPill(market, m, "凝元丹", 4)) return;
        TryCraftPill(market, m, "辟谷丹", 2);
    }

    private static bool TryCraftPill(ChiefMarket market, Cultivator m, string pillName, int stockCap)
    {
        if (market.PillShelf.Count(p => p.Name == pillName) >= stockCap) return false;
        if (!market.HasIngredientsFor(pillName)) return false;
        return market.CraftPill(m, pillName) != null;
    }

    private static void ActArtisan(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> crafted, Dictionary<string, long> drawn)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, 80);
        if (tick % 12 != 0) return;
        // 绘符（2026-12-24 新律）：无笔先买笔（架上有 符笔、留底买得起）→ 持笔/未锁/有诀则画一张
        // （符身自市仓取、差额引天地灵气封存；锁灵一年——战力伤员口径、不闯门）
        if (m.BrushDurability <= 0) TryBuyBrush(world, market, m);
        if (m.BrushDurability > 0 && m.QiLockedUntil <= world.Tick)
        {
            foreach (var talisman in GoodCatalog.Talismans)
            {
                if (market.PillShelf.Count(p => p.Name == talisman.Crop) >= 1) continue; // 一符一售
                var made = world.CraftTalisman(market, m, talisman.Crop);
                if (made != null) { Increment(drawn, talisman.Crop, 1); return; } // 画一张即本年之功（锁灵）
            }
        }
        // 无笔且架上亦无笔：先造一支（百工方——净方妖筋一条＝180 缕）
        if (m.BrushDurability <= 0 && market.PillShelf.All(p => p.Name != TalismanRules.BrushName)
            && market.HasCraftIngredientsFor(TalismanRules.BrushName))
        {
            var brush = market.CraftGood(m, TalismanRules.BrushName);
            if (brush != null) { Increment(crafted, TalismanRules.BrushName, 1); return; }
        }
        // 器坊造器与阵材（合炼守恒——灵符已改走绘符、护山/聚灵两阵由布阵者买料组装，不经 CraftGood 造）
        var recipes = CraftCatalog.All;
        var start = (int)((tick / 12 + (long)m.Id.Serial) % recipes.Count);
        for (var k = 0; k < recipes.Count; k++)
        {
            var recipe = recipes[(start + k) % recipes.Count];
            if (CraftCatalog.IsTalisman(recipe.Product) || recipe.Product == TalismanRules.BrushName
                || recipe.Product == "护山阵" || recipe.Product == "聚灵阵") continue; // 组装阵——布阵者买料装
            var stockCap = recipe.Product is "阵旗" or "阵盘" ? 2 : 1; // 阵材备两件——护山阵组装需两杆旗
            if (market.PillShelf.Count(p => p.Name == recipe.Product) >= stockCap) continue;
            if (!market.HasCraftIngredientsFor(recipe.Product)) continue;
            var made = market.CraftGood(m, recipe.Product);
            if (made != null) { Increment(crafted, recipe.Product, 1); break; }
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
    /// 劫修日常：明面上在聚居地落脚——采草、余气折杂货卖市，
    /// 一面攒钱买吐纳诀与丹药提升修为；买卖成交后按概率拦路劫袋才是本业横财。
    /// 2026-12-24 五拍「炼器里面加一个 万魂幡，然后劫修使用」：劫修攒石买器坊炼的万魂幡装幡持用，
    /// 幡中有魂即炼魂化气；持幡劫杀得手摄亡者一魂入幡（首例摄魂自悟鬼修诀）。
    /// </summary>
    private static void ActRobber(WildsWorld world, ChiefMarket market, Cultivator m, RoleSlot slot,
        long tick, Dictionary<string, long> rawSold)
    {
        if (m.Qi.Strands < 200) GatherIfMature(world, m, slot.Site, 80);
        if (m.HasSoulBanner && m.Souls > 0) world.RefineSoul(m);
        if (!m.HasSoulBanner) TryBuySoulBanner(world, market, m);
        if (tick % 12 == 0)
        {
            var list = ForagerGoods(slot);
            if (list != null) ProduceRawAnnual(world, market, m, list, tick, rawSold, "劫修采办");
        }
        // 留 150 缕自用，余气折杂货卖市（买诀买丹、提升修为后再干）
        var reserve = 150 + ProtectedPillQi(world, m);
        if (m.Qi.Strands > reserve)
        {
            var sellUnits = (m.Qi.Strands - reserve) / 100;
            if (sellUnits > 0) market.SellGoodsOrConsignInUnits(m, sellUnits, ChiefMarket.MiscCrop);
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
        long tick, Dictionary<string, long> rawSold)
    {
        GatherIfMature(world, m, slot.Site, 80);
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
        // 余气折杂货卖市（留 150 缕自用）
        var reserve = 150 + ProtectedPillQi(world, m);
        if (m.Qi.Strands > reserve)
        {
            var sellUnits = (m.Qi.Strands - reserve) / 100;
            if (sellUnits > 0) market.SellGoodsOrConsignInUnits(m, sellUnits, ChiefMarket.MiscCrop);
        }
    }

    private static IReadOnlyList<GoodUnit>? ForagerGoods(RoleSlot slot) => slot.ForageKind switch
    {
        // 矿材/兽材采集：按地所产、轮年而出（自钱包抽灵入市；一处林地养一方材料）
        "矿" => GoodCatalog.Ores,
        "猎" => GoodCatalog.BeastMaterials,
        _ => null, // 农/百工散修只采野草折杂货（渔走鱼泽两轨线——见 ActForager）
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
            // 原料现结不寄售：市有石才收（免得矿石/兽材占满寄售仓帽，把农户药草的寄售路堵死）
            var (sold, _) = market.SellGoodsInUnits(m, 1, unit.Crop);
            if (sold > 0) Increment(rawSold, unit.Crop, sold);
            return;
        }
    }

    private static void Increment(Dictionary<string, long> counter, string key, long by = 1)
        => counter[key] = counter.GetValueOrDefault(key) + by;

    /// <summary>角色要诀：吐纳诀人人要（无诀不炼），再各有本业诀（农夫灵农、矿工护山、猎户炼器、丹师丹方）。</summary>
    private static string[] NeededManuals(Endeavor role)
    {
        var list = new List<string> { ChiefManual.BreathingName };
        switch (role)
        {
            case Endeavor.Farmer: list.Add(EmergenceCatalog.SpiritGatherArrayManual); break;
            case Endeavor.Miner: list.Add(EmergenceCatalog.MineGuardArray); break;
            case Endeavor.Hunter: list.Add(EmergenceCatalog.SmithingManual); break;
            case Endeavor.Alchemist:
                list.Add(EmergenceCatalog.Tier1PillRecipe);
                list.Add(EmergenceCatalog.CorePillRecipe);
                break;
            case Endeavor.Artisan:
                list.Add(EmergenceCatalog.SmithingManual);
                break;
            case Endeavor.Robber:
                list.Add(EmergenceCatalog.GhostManualName);
                break;
        }
        return list.ToArray();
    }

    /// <summary>世上已有、自己还缺的要诀——先攒石买方（孤本在架/有人会即算已有），暂不拿石买散丹。</summary>
    private static bool SavingForManual(WildsWorld world, ChiefMarket market, Cultivator m, Endeavor role)
    {
        // 只为首诀（吐纳诀）攒石：无诀不能层进。本业副诀（聚灵阵/护山阵/炼器诀/丹方）是增效，
        // 不该拦住买对口丹修身——卡在练气三层却为千石副诀空攒，层进永远上不去。
        var name = ChiefManual.BreathingName;
        if (m.Manuals.Contains(name)) return false;
        var book = market.Shelf.FirstOrDefault(b => b.Name == name);
        if (book == null && !world.Cultivators.Any(x => x.Manuals.Contains(name))) return false;
        var target = book?.StonePrice ?? ManualAskStones;
        return m.Stones < target;
    }

    private static void ConsumePills(WildsWorld world, ChiefMarket market, Cultivator m, bool savingForManual,
        ref long talismanBought, Endeavor role)
    {
        if (savingForManual) return; // 攒石买诀优先（无诀不炼——一诀在手胜过几枚散丹）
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
                // 灵石不够辟谷丹：买灵米/灵鱼肉/妖兽肉生食（半损活路——只认对口三味，不买杂货野草）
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
            // 寒门（攒不够 2 倍丹价）才生食半损活路；有石者攒着买丹/买诀——生药留给丹师炼成全效丹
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

    /// <summary>练气 1~3 层凑对口气：买灵米/灵鱼肉/妖兽肉生食（半损——只认这三味对口，不买杂货野草；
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

    /// <summary>灵农悟得聚灵阵布阵之法后，买阵旗×1＋阵盘×1 组装布于自家灵田（另嵌灵石×2 为眼——做功归天；
    /// 布阵者组装——阵是布出来的，不是器坊合出来的）。</summary>
    private static bool TryPlaceSpiritGatherArray(WildsWorld world, ChiefMarket market, Cultivator m, FarmPlot plot)
    {
        if (plot.HasSpiritGatherArray || !m.Manuals.Contains(EmergenceCatalog.SpiritGatherArrayManual)) return false;
        var flag = market.PillShelf.FirstOrDefault(p => p.Name == "阵旗");
        var plate = market.PillShelf.FirstOrDefault(p => p.Name == "阵盘");
        if (flag == null || plate == null) return false; // 器坊无阵材可买——阵装不成
        var cost = ChiefMarket.PriceOfPill(AlchemyRules.Standard, flag)
                   + ChiefMarket.PriceOfPill(AlchemyRules.Standard, plate);
        if (cost <= 0 || m.Stones < cost + 2) return false;
        if (market.BuyPill(m, "阵旗") == null || market.BuyPill(m, "阵盘") == null) return false;
        plot.PlaceSpiritGatherArray();
        world.BurnArrayEyeStones(m, 2, "聚灵阵");
        return true;
    }

    /// <summary>持护山阵诀者买阵旗×2＋阵盘×1 组装布于自家所在地（另嵌灵石×3 为眼——做功归天；
    /// 守地兽威 ×75%，任何地方可布：矿地守矿、猎林守村）。</summary>
    private static bool TryPlaceGuardArray(WildsWorld world, ChiefMarket market, Cultivator m, string site)
    {
        if (world.HasGuardArrayAt(site) || !m.Manuals.Contains(EmergenceCatalog.MineGuardArray)) return false;
        var flag = market.PillShelf.FirstOrDefault(p => p.Name == "阵旗");
        var plate = market.PillShelf.FirstOrDefault(p => p.Name == "阵盘");
        if (flag == null || plate == null || market.PillShelf.Count(p => p.Name == "阵旗") < 2) return false; // 旗要两杆
        var cost = ChiefMarket.PriceOfPill(AlchemyRules.Standard, flag) * 2
                   + ChiefMarket.PriceOfPill(AlchemyRules.Standard, plate);
        if (cost <= 0 || m.Stones < cost + 3) return false;
        if (market.BuyPill(m, "阵旗") == null || market.BuyPill(m, "阵旗") == null
            || market.BuyPill(m, "阵盘") == null) return false;
        world.PlaceGuardArray(site);
        world.BurnArrayEyeStones(m, 3, "护山阵");
        return true;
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

    private static bool RunGroup(char tag, string label, ulong seed, long ticks, int initialPop, bool reproduce)
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(Pool), new SeededRng(seed));
        var birthSeq = 0;
        for (var i = 0; i < initialPop; i++)
            world.BirthMortal($"初代{i + 1}");

        Console.WriteLine($"\n── {tag} · {label} ──");
        var errMax = 0L;
        long g0 = 0, s0 = 0, d0 = 0, p0 = 0;         // 组内窗口计数基线（采/杀/噬人/坐化）
        long layerTotal = 0, gateBroken = 0;           // 累计层进/破门（事件流统计）
        long popMin = long.MaxValue, popMax = 0;
        var windows = (int)(ticks / WindowTicks);

        for (var t = 1L; t <= ticks; t++)
        {
            world.EvolveOneTick();

            // 代理行为（快照遍历——兽袭/寿尽会在世界心跳里移人）。
            foreach (var m in world.Cultivators.ToList())
            {
                if (world.Herbs.Count > 0)
                {
                    var gained = world.GatherHerb(world.Herbs[0], m);
                    if (gained.IsPositive)
                        world.EatRawHerb(m, gained, RawIngestPercent);
                }
                world.Cultivate(m);
            }
            if (reproduce && world.Cultivators.Count < TargetPop && t % 12 == 0)
                world.BirthMortal($"第{++birthSeq}生");

            var err = world.Audit().IdentityError;
            errMax = Math.Max(errMax, Math.Abs(err));
            var pop = world.Cultivators.Count;
            popMin = Math.Min(popMin, pop);
            popMax = Math.Max(popMax, pop);

            if (t % WindowTicks == 0)
            {
                var w = (int)(t / WindowTicks);
                foreach (var e in world.DequeueEvents())
                {
                    if (e is RealmLayerCultivated) layerTotal++;
                    else if (e is RealmGateBroken) gateBroken++;
                }
                Console.WriteLine($"  窗{w}: 人口 {pop} · 钱包 {world.WalletBalance.Strands}"
                    + $" · 草 {world.Herbs.Count} 株（含灵气 {HerbQi(world)}） · 兽 {world.Beasts.Count} 头（含灵气 {BeastQi(world)}）"
                    + $" · 窗计 采 {world.HerbGatheredTotal - g0} · 杀 {world.BeastsSlainTotal - s0}"
                    + $" · 噬人 {world.DevouredTotal - d0} · 坐化 {world.PassedAwayTotal - p0}");
                Console.WriteLine($"        累计层进 {layerTotal} · 破门 {gateBroken} · 恒等误差 {err}");
                g0 = world.HerbGatheredTotal; s0 = world.BeastsSlainTotal;
                d0 = world.DevouredTotal; p0 = world.PassedAwayTotal;
            }
        }

        // 终判：账平是硬门槛；各组形态分类（生态学口径）
        var lastPop = world.Cultivators.Count;
        var flowing = world.HerbGatheredTotal - g0 + world.BeastsSlainTotal - s0
                    + world.DevouredTotal - d0 + world.PassedAwayTotal - p0 > 0;
        var form = tag switch
        {
            'A' when !flowing => "死水态（草满自停 · 兽满驻留 · 钱包沉底）",
            'B' when lastPop == 0 => "一世终局（归天完毕 · 回死水）",
            'C' when lastPop > 0 && flowing => $"活循环（人口 {popMin}~{popMax} 振荡）",
            _ => "未分类（见末窗数据）",
        };
        Console.WriteLine($"  终态：{form} · 末窗人口 {lastPop} · 误差峰值 {errMax}");
        var ok = errMax == 0;
        if (!ok) Console.WriteLine("  FAIL: 账本漂移");
        return ok;
    }

    /// <summary>终局修为分布：按天梯逐境逐层计数（含零人层，便于看头尾）。</summary>
    private static string RealmBreakdown(WildsWorld world)
    {
        var ladder = world.Ladder;
        var parts = new List<string>();
        for (var r = 0; r < ladder.Realms.Count; r++)
        {
            var layers = ladder.LayerCount(r);
            var cells = new List<string>();
            for (var l = 0; l < layers; l++)
            {
                var n = world.Cultivators.Count(m => m.RealmIndex == r && m.Layer == l);
                cells.Add($"{ladder.Realms[r].LayerNames[l]} {n}");
            }
            var realmTotal = world.Cultivators.Count(m => m.RealmIndex == r);
            parts.Add($"{ladder.Realms[r].Name} {realmTotal} 人（{string.Join(" · ", cells)}）");
        }
        var outside = world.Cultivators.Count(m => m.RealmIndex < 0 || m.RealmIndex >= ladder.Realms.Count);
        if (outside > 0) parts.Add($"天梯外 {outside} 人");
        return string.Join(" ｜ ", parts);
    }

    private static long HerbQi(WildsWorld world)
    {
        long sum = 0;
        foreach (var h in world.Herbs) sum += h.Stored.Strands;
        return sum;
    }

    /// <summary>盘口最好价：最高「付得起」的求购价（喊价随身家——身家不够的喊价不算盘口）；
    /// 无人付得起返回 null（挂锚价等富客）。</summary>
    private static int? BestAffordableBid(ChiefMarket market, WildsWorld world, string manualName)
    {
        var best = market.ManualBuyOrdersOf(manualName)
            .Where(o => world.Cultivators.Contains(o.Buyer) && o.Buyer.Stones >= o.BidStones)
            .Select(o => (int?)o.BidStones).DefaultIfEmpty(null).Max();
        return best;
    }

    private static long BeastQi(WildsWorld world)
    {
        long sum = 0;
        foreach (var b in world.Beasts) sum += b.Stored.Strands;
        return sum;
    }
}
