using System.Text;
using QiCycle.Application.Rng;
using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Farming;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;
using QiCycle.Domain.Wilds;

namespace QiCycle.Application.Sim;

public static partial class WildsSteadySim
{
    /// <summary>
    /// 世界局会话（批十·SimDriver 提取·2026-12-30）：原 <see cref="RunFarmGroup"/>（D 组世界局）
    /// 的建世界/逐息编排/终局报告三段平移成**可单步会话**——实验室 CLI 与 game-cs 共用同一驱动
    /// （漂移纪律的终态：两边同源同账，不立两套）。代码原位平移：局部变量→同名字段、
    /// Console→<see cref="_out"/>（缺省 Console.Out——实验室 A/B 逐位不变；游戏侧传收集器）。
    /// 玩家侧用法（docs/design/game-side/00-player-world-binding.md）：在场暂停＝不调
    /// <see cref="StepTicks"/>；宿营＝StepTicks(12)；玩家动作走领域公共 API（不经本类）。
    /// </summary>
    internal sealed class WildsSimSession
    {
        private readonly TextWriter _out;

        // ══════════ 建世界（原 setup 局部→同名字段） ══════════
        private const string home = "聚居地";
        internal readonly WildsWorld world;
        private readonly SeededRng robberyRng;               // 劫修事件骰（与天机骰分开，可复现）
        internal ChiefMarket? market;                        // 可空可变：立市前无市（调用一律短路）
        internal readonly List<Cultivator> founders = new(); // 立市者名录（东家——名分不是职位）
        internal readonly FarmPlot[] plots;
        private readonly StoneMine[] mines;
        internal readonly FishPond pond;
        private readonly List<RoleSlot> slots = new();
        private int birthSeq;
        private int newPlotSeq;  // 软承载开荒新田序号（2026-12-27 撤硬席位帽）
        private int newMineSeq;  // 新矿洞序号（铸币产能随人口长——防通缩）

        // ══════════ 跟踪状态（原循环局部→同名字段） ══════════
        private long errMax = 0, layerTotal = 0, gateBroken = 0, subGateBroken = 0, subGateFailed = 0;
        private long orderMatches = 0, firstOrderYear = 0;
        private long popMin = long.MaxValue, popMax = 0;
        private long peakLayer;
        internal readonly Dictionary<string, long> rawSold = new(); // 原料产出计数（谷米/鱼鲜/兽材/矿石）
        // 领域事件只读出口（2026-12-30 游戏侧 v8：表现层传闻 ticker）——StepTicks 排水时顺带录一份，
        // 不参与任何统计/决策（世界账 A/B 不受影响）；由 game-cs WorldHost.DrainRumors 取走清空。
        internal readonly List<IDomainEvent> tickerEvents = new();
        private readonly Dictionary<string, long> lineIncome = new(); // 线实得记账（按行动者所在线·批九信号修正——岁首由换线律清零）
        private long lineSwitches;                          // 换线累计人次（决策器一步）
        private string? bestLine;                           // 当前最优采集线（新拓开线参考）
        private readonly IReadOnlyList<PathPotentials.PathPotential> linePotentials
            = PathPotentials.Compute(AlchemyRules.Standard); // 势表（换业律·门槛与势·catalog 现算一次）
        private long craftSwitches;                         // 换业累计人次（决策器二步）
        private readonly Dictionary<string, long> craftSwitchLines = new(); // 各艺换业计数
        private readonly Dictionary<string, long> craftedGoods = new(); // 百工成品产出计数（仙剑/阵法/符笔）
        private readonly Dictionary<string, long> talismansDrawn = new(); // 绘符产出计数（自身灵气引灵封存）
        private readonly TalismanCraftStats talismanService = new(); // 符师绘符计数（成符/失败/料废）
        private readonly ArrayCraftStats arrayService = new(); // 阵法师合阵计数（成阵上架/失败/工费/料废）
        private readonly YeSuSaleStats qingWuSales = new(); // 野粟卖钱（只计野采长成整株直卖——余气不折野粟计数）
        private readonly List<Faction> factions = new()
        {
            new("青禾农社", "农桑互助·义仓周转", "农社"),
            new("百工行会", "矿丹器匠·百工同利", "百工"),
            new("猎妖队", "猎妖除患·悬赏共分", "猎队", minMembers: 4),
        };
        private readonly Dictionary<Cultivator, long> huntKills = new(); // 本年各猎户毙兽数（猎妖队悬赏清算用）
        private long talismanBought = 0, talismanUsed = 0;
        private long robberyTotal = 0, robberyWon = 0, robbersSlain = 0, robberyStones = 0, robberyPills = 0, robberyWarded = 0;
        private long soulsCaptured = 0, soulsRefined = 0, soulQiRefined = 0;
        private long hunterKillsCredited = 0;
        // 死亡年龄统计（2026-12-27 用户拍板「只统计最终存活的年纪·初始被妖兽搞挂的不算」）：
        // 只收「坐化」（寿尽之数）与「劫杀/决斗」（成年修士的横死）——噬人（初代被兽搞挂）不入均寿。
        // **流式合计**（2026-12-29 拍「内存泄漏修一下」）：万分年长局只留 (总数,总龄) 两个 long。
        private long deathAgeCount = 0, deathAgeSum = 0;
        private long devouredYoung;                         // 被兽噬人数（不入均寿——残酷修仙界的牺牲）
        // **阶段死亡率表**（2026-12-27 拍板）：每境每层死亡人数分桶——对照在境人数即得各阶段存活率。
        private readonly Dictionary<string, long> deathByStage = new(); // "炼气三层" → 死亡人数
        private readonly Dictionary<(int Realm, int Layer), long> deathByStageKeyed = new(); // 同上·键为序偶便于排序
        // **层况总账**（2026-12-28 拍板）：everByStage＝历史曾到达该层的人数（一人一层只记一次）。
        private readonly Dictionary<(int Realm, int Layer), long> everByStage = new();
        private readonly HashSet<(int Serial, int Realm, int Layer)> everSeen = new();
        private long landSeized = 0;
        private long vassalsSworn = 0, vassalTributeStones = 0, vassalsLeft = 0;
        private long oxPenned = 0;
        private long strongholdPeak;   // 据点峰值：历年同地炼气3层+修士最高数（据点主人数）
        private long highTierGathered; // 筑基采药：筑基+修士采集高阶野药（九叶凝神芝/龙纹血参）总数
        private long _tick;            // 已推息数（StepTicks 续推——会话可分步驱动）
        private long _currentTick;     // 息内回合拆分（批十一·2026-12-30）：BeginTick/EndTick 之间的当息

        /// <summary>当前世界息（游戏侧读表/布景用）。</summary>
        internal long Tick => _tick;

        private WildsSimSession(ulong seed, bool fromZero, TextWriter output)
        {
            _out = output;
            world = new WildsWorld(WildsRules.Mild with { JitterCadence = true, BeastTierQiScaling = true }, Qi.Of(Pool), new SeededRng(seed));
            robberyRng = new SeededRng(seed ^ 0x52_4F_42_42_59UL);
            var sites = new[]
            {
                new WildsSiteRules(home, "一地聚居·沃土/矿岭/猎林/水泽",
                    MaxWildHerbs: 42, HerbSproutEveryTicks: 2, WildHerbIntakePerTick: 2,
                    MaxWildBeasts: 13, BeastArriveEveryTicks: 20, WanderingBeastQiMin: 15, WanderingBeastQiMax: 40,
                    BeastAttackCooldownTicks: 90, OpeningBeastQi: 3,
                    MineYieldPercent: 150, MineDepletionPerHarvestPercent: 1,
                    MortalCapacity: 84, SettlementAidPercent: 60,
                    BeastTidePerPop: 10, BeastTideWaveSize: 3, FarmYieldPercent: 80),
            };
            foreach (var site in sites) world.RegisterSite(site);
            _out.WriteLine(fromZero
                ? "\n── D · 一地聚居生态（沃土·矿岭·猎林·水泽同处一域 · 从零起步：0 人开野 → 逐年补员）──"
                : "\n── D · 一地聚居生态（沃土·矿岭·猎林·水泽同处一域 · 稳态长局）──");
            _out.WriteLine("  原料品种：" + string.Join(" ｜ ", GoodCatalog.Raw.GroupBy(u => u.Family)
                .Select(g => $"{g.Key}：" + string.Join("、", g.Select(u => u.ToString())))));
            _out.WriteLine("  成品品种：" + string.Join(" ｜ ", GoodCatalog.Processed.GroupBy(u => u.Family)
                .Select(g => $"{g.Key}：" + string.Join("、", g.Select(u => u.ToString()))))
                + "（买卖按各品种单位计价）");
            foreach (var site in sites) _out.WriteLine("  " + site.Describe());

            // 坊市【强者立市·2026-12-27 用户拍板】：市不是开局白给——由首批「立市者」验资开张
            // （每岁首当年有钱者〔≥10 灵晶〕合验资 30 灵晶即立市·纯交易场所不收股金）；凑不满再等一年。
            // 立市者名录即「东家」：名分不是职位（田·四同型），人殁名录随灭——市照开。立市前调用一律短路。
            // 灵田配比全自 ecology.yaml·crops 读——加一味作物＝goods+ecology 两处，实验室自动开田。
            var plotList = new List<FarmPlot>();
            var riceSeq = 0;
            var herbSeq = 0;
            foreach (var crop in ContentPack.Ecology.Crops.Where(c => c.Plots > 0))
            {
                // 田作物名对齐货品目录（灵稻之实＝灵米——goods.yaml 里只有灵米一味；种的是稻、收的是米）
                var cropName = crop.Name == "灵稻" ? GoodCatalog.Rice.Crop : crop.Name;
                var isRice = cropName == GoodCatalog.Rice.Crop;
                for (var k = 0; k < crop.Plots; k++)
                    plotList.Add(world.OpenFarm(isRice ? $"灵稻田{++riceSeq}" : $"药田{++herbSeq}", home, cropName));
            }
            plots = plotList.ToArray();
            mines = Enumerable.Range(1, 6)
                .Select(i => world.OpenMine($"矿洞{i}", home)).ToArray();
            world.OpenBeastPen("灵牛棚", home, BeastPenRules.OxPastoral); // 灵牛棚（九拍两轨）：栏容一头——上山寻牛、捕而不杀；坐骑之用游戏侧待接线
            pond = world.OpenFishPond("鱼泽", home); // 鱼泽（九拍两轨）：野钓鱼捕而不杀入泽自繁——季末 ≥200 繁殖翻倍；秋收捞大留小宰取

            foreach (var mi in mines) slots.Add(new RoleSlot(home, Endeavor.Miner, mine: mi));
            for (var i = 0; i < 4; i++) slots.Add(new RoleSlot(home, Endeavor.Hunter));
            for (var i = 0; i < 4; i++) slots.Add(new RoleSlot(home, Endeavor.Alchemist));
            for (var i = 0; i < 3; i++) slots.Add(new RoleSlot(home, Endeavor.Artisan)); // 器师三席（绘符拆出专席）
            slots.Add(new RoleSlot(home, Endeavor.TalismanMaster)); // 符师：专司绘符一席（2026-12-25 拍板）
            slots.Add(new RoleSlot(home, Endeavor.ArrayMaster)); // 阵法师：合阵上成品架（一席）
            for (var i = 0; i < 2; i++) slots.Add(new RoleSlot(home, Endeavor.Robber)); // 劫修：买卖场上拦路劫袋
            foreach (var p in plots)
                slots.Add(new RoleSlot(home, Endeavor.Farmer, plot: p));
            // 散修营生分工（农/渔/矿/猎/药/百工——不是地点，是同域内的不同活路；总席 82 不变）。
            // 药 2 席（野药采集·小步重做）：门丹主药九叶凝神芝/龙纹血参的采集位——旷野妖兽守护，
            // Tier≥1 才引守护兽（新人无修为不引兽防团灭）。
            foreach (var (kind, n) in new[] { ("农", 18), ("渔", 7), ("矿", 3), ("猎", 2), ("药", 2), ("百工", 1) })
                for (var i = 0; i < n; i++)
                    slots.Add(new RoleSlot(home, Endeavor.Forager, forageKind: kind));

            if (!fromZero)
            {
                foreach (var slot in slots.Where(x => x.Role != Endeavor.Forager))
                {
                    var born = world.BirthMortal($"{home}·{RoleName(slot.Role)}{++birthSeq}", home);
                    slot.Holder = born;
                    // 药田安家种本（2026-12-27 瓶颈调优）：种苗对0气农夫太贵——天地以野生载体过手等额种本；
                    // 玉髓莲(600)种本三倍会抽干钱包——改一倍补贴(600)让结金丹材料稳供不绝。
                    if (slot.Plot != null && slot.Plot.Crop != GoodCatalog.Rice.Crop)
                    {
                        var cropQi = GoodCatalog.Of(slot.Plot.Crop).QiPerUnit;
                        if (cropQi < 500)
                            GrantHomestead(world, born, cropQi * 3, "药田安家种本");
                        else if (cropQi < 700)
                            GrantHomestead(world, born, cropQi, "药田安家种本"); // 高阶药田一倍补贴（不抽干钱包）
                    }
                }
            }
            // 从零起步（--from-zero）：0 人开野，82 席全空——逐年补员（核心席一年至多 9 人、散修席每 5 年一批）。
            // 万魂幡不预置：唯一来路是器坊合炼上架（五料守恒 2400 缕）→ 劫修攒灵晶买下装幡。
            if (fromZero)
            {
                // 原生草甸（2026-12-31 拍板「冷启动野外空无一物·旷野本来就长满草」）：
                // 从零开局一地初始即满株成株（禀赋上限 ×100 缕·经 SpawnWildResource 自钱包过手——守恒不破）。
                // 人来了逐年剥薄、破土节律回填——「旷野承载极限」的丰饶→稀疏落差从此起步；
                // 一岁一采节律（荒·一·采）保证没人一口气竭泽而渔。稳态局（fromZero=false）不铺——
                // 均衡由破土节律自定，铺了也会在数息内被散修剥平。
                for (var i = 0; i < sites[0].MaxWildHerbs; i++)
                    world.SpawnWildResource(100, home, "原生草甸");
                _out.WriteLine($"  原生草甸：{sites[0].MaxWildHerbs} 株成株立于旷野（各含灵 100 缕——冷启动的公共底仓）");
            }
        }

        /// <summary>建会话（建世界＋初始人口＋头部打印）。</summary>
        internal static WildsSimSession Create(ulong seed, bool fromZero = false, TextWriter? output = null)
            => new(seed, fromZero, output ?? Console.Out);

        /// <summary>
        /// 推进 ticks 息（可分步续推——宿营一次推 12，实验室一次推满）。
        /// 每息：世界演化 → 死则袋/席位清账 → 岁首全家桶（夺田/附庸/换线换业/水位补员/立市夺市）→
        /// 代理逐席行动 → 劫修拦路 → 事件排水 → 逐息审计 → 窗打印（每 WindowTicks 息）。
        /// </summary>
        internal void StepTicks(long ticks)
        {
            for (var k = 0; k < ticks; k++)
            {
                BeginTick();
                EndTick();
            }
        }

        /// <summary>
        /// 息之内·上半——世界演化（草长、兽来、蕴藏到账）。**玩家回合插在 BeginTick 与 EndTick
        /// 之间**（切片二·2026-12-30「赶路一息」）：进猎林＝耗一息——玩家先手本息新长成的草、
        /// 新来窥地的兽（「兽至一息窥地·次息方动」的机制本就是给猎人的窗口）；暂停世界里
        /// 息间残渣全被众修剥净（熟草/在场兽在息内即被采集/猎杀——玩家行动须入息内才有活路）。
        /// 实验室 StepTicks 两段连调——顺序与行为与旧单循环逐位一致（A/B 不变）。
        /// </summary>
        internal void BeginTick()
        {
            _currentTick = _tick + 1;
            var t = _currentTick;
            world.EvolveOneTick();

            // 层况总账：每息记录在世修士曾达之层（一人一层只计一次——历史到达数）
            foreach (var m in world.Cultivators)
                if (everSeen.Add(((int)m.Id.Serial, m.RealmIndex, m.Layer)))
                    everByStage[(m.RealmIndex, m.Layer)] = everByStage.GetValueOrDefault((m.RealmIndex, m.Layer)) + 1;
            if (t % 12 == 0)
            {
                // 亡者清账（2026-12-29 拍「内存泄漏修一下」）：everSeen 只需盯活人——亡者的到达数
                // 在世时已计入 everByStage，serial 死后永不复现，其元组留在集合里是无界积压。
                var living = new HashSet<int>(world.Cultivators.Select(c => (int)c.Id.Serial));
                everSeen.RemoveWhere(tu => !living.Contains(tu.Serial));
            }
        }

        /// <summary>息之内·下半——众修行动（岁首全家桶→逐席代理→劫修→事件→审计→窗）。</summary>
        internal void EndTick()
        {
            var t = _currentTick;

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

                // 社·附庸（岁首）：先请辞后投靠再收贡——R7 请辞律（弱主/异地主先散：去留自由的另一半）；
                // 寒门散修自愿投同地最强产业主（一人一主——岁贡一成换人祸互保）；
                // 岁贡随即收（身家一成点对点移灵晶，不足 10 灵晶免贡）
                if (t % 12 == 0)
                {
                    vassalsLeft += TryLeaveBadLieges(world);
                    vassalsSworn += TrySwearVassals(world, slots);
                    vassalTributeStones += world.CollectVassalTributes();
                    world.CoolAllCraftHeat(); // 等势热度岁首半衰（市场记忆不跨代）
                    // 据点统计：同地炼气3层+修士数（据点主——庇护炼气1层·底层上贡岁贡一成）
                    var masters = world.Cultivators.Count(m => m.RealmIndex == 0 && m.Layer >= 2);
                    strongholdPeak = Math.Max(strongholdPeak, masters);
                }

                // 金字塔供养律·定向采药（2026-12-27 用户拍板「金丹材料需筑基的人来采集」）：
                // 筑基+修士每年深入旷野采两味高阶野药（龙纹血参＋九叶凝神芝各一株）——筑基修士的副业·
                // 塔尖材料的稳供来路。冷启动：练气6层+修士可采九叶凝神芝（500缕档）。
                if (t % 12 == 0 && market != null)
                    highTierGathered += GatherHighTierHerbs(world, market, rawSold);

                // 灵牛棚·岁施改土（三章·兽栏·九拍两轨）：灵牛过手灵粪入肥池，年年施入头一块未至上品的
                // 药田（固定序——先开的田先得肥，中/上品梯度逐世纪铺开）；肥是转移不是产出，恒等式不动
                if (t % 12 == 0 && world.Pen != null)
                {
                    foreach (var plot in plots)
                        if (world.ImproveSoilWithPen(plot)) break;
                }

                // 势力：三社各自成社——条件成熟即涌现；此后每年行「义仓」：富余者纳会费、寒门者得周济
                ProcessFactions(factions, slots, world, t, huntKills);

                // 轮序起早（九拍·冷启动公平）：每息起旱序轮转一格——野采先到先得不再按固定槽序
                // 垫底（旧序矿→猎→丹→器→劫→农：灵农 22 年采不到一株草）；一格一轮，无人永居首
                var offset = (int)(t % slots.Count);
                var leadArtisan = slots.Where(s => s.Role == Endeavor.Artisan && s.Holder != null
                        && world.Cultivators.Contains(s.Holder!))
                    .OrderBy(s => s.Holder!.Id.Serial).Select(s => s.Holder).FirstOrDefault();
                foreach (var slot in slots.Skip(offset).Concat(slots.Take(offset)).ToList())
                {
                    var m = slot.Holder;
                    if (m == null || !world.Cultivators.Contains(m)) continue;
                    if (market == null)
                    {
                        // 无市时代（立市前）：无交易无挂单——各自野采自食、各安其业；
                        // 矿工照常投工采灵晶（第一枚灵晶与立市股都从劳动里来），立市时账上才有灵晶可凑。
                        ActSubsistence(world, m, slot);
                        world.Cultivate(m);
                        continue;
                    }

                    switch (slot.Role)
                    {
                        case Endeavor.Farmer: ActFarmer(world, market, m, slot, rawSold); break;
                        case Endeavor.Miner: ActMiner(world, market, m, slot, t, rawSold); break;
                        case Endeavor.Hunter: ActHunter(world, market, m, slot, t, rawSold); break;
                        case Endeavor.Alchemist: ActAlchemist(world, market, m, slot); break;
                        case Endeavor.Artisan: ActArtisan(world, market, m, slot, t, craftedGoods, m == leadArtisan); break;
                        case Endeavor.TalismanMaster: ActTalismanMaster(world, market, m, slot, t, talismansDrawn, talismanService, qingWuSales); break;
                        case Endeavor.ArrayMaster: ActArrayMaster(world, market, m, slot, t, arrayService); break;
                        case Endeavor.Robber: ActRobber(world, market, m, slot, t, rawSold); break;
                        default: ActForager(world, market, m, slot, t, rawSold, lineIncome, qingWuSales); break;
                    }
                    if (!world.Cultivators.Contains(m)) continue;

                    world.Cultivate(m);
                    TrySubGate(world, market, m);
                    TryGate(world, market, m);
                    if (!world.Cultivators.Contains(m)) continue;
                    ConsumePills(world, market, m, ref talismanBought, slot.Role, talismanService);
                    if (!world.Cultivators.Contains(m)) continue;
                    TryBuyArmor(market, m, t); // 防具置办（2026-12-28 拍板·器-防具位）——岁首看架一次
                    peakLayer = Math.Max(peakLayer, m.RealmIndex * 100 + m.Layer);
                }

                // 劫修拦路：本息有买卖成交者即有机会被劫修盯上——劫修挑最弱的买卖人下手，
                // 但偶有贪心挑最肥者（易踢铁板伏诛）；胜负与拾袋由领域 Ambush 结算
                RunRobberies(world, slots, robberyRng);

                // 人口再生产（2026-12-27 拍板「不要机械的限制人数上限」）：撤硬席位帽——软承载随供养浮动；
                // 坊市【强者立市】＋**市可被夺**（2026-12-27 追拍「坊市也可以被抢——都是涌现的」）。
                if (market == null && t % 12 == 0)
                {
                    var potFounders = world.Cultivators.Where(c => c.LiquidStones >= 10)
                        .OrderByDescending(c => c.LiquidStones).ThenBy(c => c.Id.Serial).ToList();
                    // 先点人凑股：凑不满 30 灵晶就一个子儿都不收（不白白没收散修积蓄）
                    var picked = new List<Cultivator>();
                    var pooled = 0;
                    foreach (var f in potFounders)
                    {
                        picked.Add(f);
                        pooled += Math.Min(10, f.LiquidStones);
                        if (pooled >= 30) break;
                    }
                    if (pooled >= 30)
                    {
                        // 验资即可——坊市是纯交易场所（不持灵晶、不持股金）：立市者的灵晶仍在自己兜里，
                        // 「凑股 30 灵晶」只是开市门槛（强者立市的名分与实力凭据）。
                        founders.Clear();
                        founders.AddRange(picked);
                        market = world.OpenMarket(home);
                        _out.WriteLine($"  势力涌现：坊市（第 {t / 12} 年 · 立市者 {founders.Count} 人验资 {pooled} 灵晶——强者立市）");
                    }
                }
                // 夺市：岁首检——挑战者实力 > 东家全体实力和 ×1.2 → 东家名录换人（市产易主·不夺命）。
                if (market != null && founders.Count > 0 && t % 12 == 0)
                {
                    var founderPower = founders.Where(world.Cultivators.Contains).Sum(world.StrengthOf);
                    var usurper = world.Cultivators
                        .Where(c => !founders.Contains(c) && world.StrengthOf(c) > founderPower * 6 / 5)
                        .OrderByDescending(c => world.StrengthOf(c)).FirstOrDefault();
                    if (usurper != null)
                    {
                        _out.WriteLine($"  夺市：{usurper.LedgerName}（实力 {world.StrengthOf(usurper)}）压过东家（实力和 {founderPower}）——东家易主（第 {t / 12} 年）");
                        founders.Clear();
                        founders.Add(usurper);
                    }
                }
                if (t % 12 == 0)
                {
                    // 决策器一步·散修换线（DESIGN 卷六「修士自主行为」首机制）：按各线人均年实得择优——
                    // 先换线后补员（新丁与空席直接面对流动后的线分布）
                    var (switches, best, perCapitaLine) = RebalanceForageLines(slots, lineIncome);
                    lineSwitches += switches;
                    bestLine = best;

                    // 决策器二步·换业律（门槛可达性）：空手艺席向付得起学费的散修开放——挪席换业、
                    // 老采集席留空待补员（先于补员——手艺席不再由新生儿按席位序独占）
                    if (SwitchForagerToCraft(slots, linePotentials, perCapitaLine) is { } craftLine)
                    {
                        craftSwitches++;
                        craftSwitchLines[craftLine] = craftSwitchLines.GetValueOrDefault(craftLine) + 1;
                    }

                    // **水位律**——粮仓可食存量 ≥2000 缕（10 人·年缓冲）即允许增长；
                    // 缓冲见底（<2000）即停增——粮荒自动少生（水满则溢的容量半边）。
                    // **放开闸**（2026-12-28 拍板「放开席位闸和水位闸」）：人数只由粮仓水位与钱包深浅自约束。
                    var granaryFood = market?.GoodCatalogEdibleGranary() ?? 0;
                    var canGrow = granaryFood >= 2000;

                    for (var k = 0; k < 9; k++)
                    {
                        // **软承载先行**：人口未达水位且无空席——直接**新拓一田设农席**（旷野挖盖开荒口径）；
                        // 空席补员（替换生育）不受水位限——席空人不补＝田撂荒丹断供（2026-12-28 教训）。
                        var pick = slots.FirstOrDefault(x => x.Site == home
                            && x.Role != Endeavor.Forager && x.Holder == null);
                        if (pick == null)
                        {
                            if (!canGrow) break;
                            // **新拓轮换**（旷野挖盖口径·供给随人口同步长）：偶数年拓田（粮食）·
                            // 奇数年开新矿洞设矿工席（灵晶铸币产能——否则人口涨而币不涨·通缩）。
                            if (newPlotSeq % 2 == 0)
                            {
                                var newPlot = world.OpenFarm($"新田{++newPlotSeq}", home, GoodCatalog.Rice.Crop);
                                var newSlot = new RoleSlot(home, Endeavor.Farmer, plot: newPlot);
                                slots.Add(newSlot);
                                pick = newSlot;
                            }
                            else
                            {
                                var newMine = world.OpenMine($"新矿洞{++newMineSeq}", home);
                                var newSlot = new RoleSlot(home, Endeavor.Miner, mine: newMine);
                                slots.Add(newSlot);
                                pick = newSlot;
                            }
                        }
                        var newborn = world.BirthMortal($"{home}·{RoleName(pick.Role)}{++birthSeq}", home);
                        pick.Holder = newborn;
                        // 安家种本（2026-12-26 拍板「螺旋上升」）：农夫降生 Qi=0 种不起田——
                        // 天地以野生载体过手等额种本（R1·2026-12-29 经载体·三株×单位灵气·同息易主）。
                        if (pick.Plot != null)
                            GrantHomestead(world, newborn, GoodCatalog.Of(pick.Plot.Crop).QiPerUnit * 3, "安家种本");
                    }
                    if (t % 60 == 0)
                    {
                        // 九拍冷启动：散修开荒即生——每 5 年一拨至多 9 席；
                        // 席位满而软承载未满：新增散修席（旷野新活路·不占田）
                        var newForagers = 0;
                        for (var k = 0; k < 9; k++)
                        {
                            var pick = slots.FirstOrDefault(x => x.Site == home
                                && x.Role == Endeavor.Forager && x.Holder == null);
                            if (pick == null)
                            {
                                if (!canGrow) break; // 水位见底——粮荒少生
                                // 决策器一步：新散修席首选开当前最优线（仅首位·其余照轮换——防一线瞬时灌满）；
                                // 无实测（冷启动）则轮换口径不变
                                var kinds = new[] { "农", "渔", "矿", "猎" };
                                var kind = newForagers == 0 && bestLine != null
                                    ? bestLine
                                    : kinds[newForagers % kinds.Length];
                                var newSlot = new RoleSlot(home, Endeavor.Forager, forageKind: kind);
                                slots.Add(newSlot);
                                pick = newSlot;
                                newForagers++;
                            }
                            var nb = world.BirthMortal($"{home}·{RoleName(pick.Role)}{++birthSeq}", home);
                            pick.Holder = nb;
                        }
                    }
                }

                for (var guard = 0; guard < 500; guard++)
                {
                    var batch = world.DequeueEvents();
                    if (batch.Count == 0) break;
                    foreach (var e in batch)
                    {
                        tickerEvents.Add(e);
                        if (tickerEvents.Count > 400) tickerEvents.RemoveRange(0, tickerEvents.Count - 400);
                        if (e is RealmLayerCultivated) layerTotal++;
                        else if (e is RealmGateBroken) gateBroken++;
                        else if (e is SubGateBroken) subGateBroken++;
                        else if (e is SubGateFailed) subGateFailed++;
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
                        else if (e is WildsMortalPassedAway pa)
                        {
                            // 死亡年龄入账（只统计「最终存活到的年纪」）：坐化＝寿尽正数；劫杀/决斗＝成年横死
                            // 也算（搏命者的享年）；被兽噬（WildsCultivatorDevoured·初始牺牲）不入均寿。
                            if (pa.DeathBy == "坐化" || pa.DeathBy == "劫杀" || pa.DeathBy == "决斗")
                            { deathAgeCount++; deathAgeSum += pa.AgeAtDeath; }
                            CountDeath(pa.DeathRealm, pa.DeathLayer);
                        }
                        else if (e is WildsCultivatorDevoured dv)
                        {
                            devouredYoung++;
                            CountDeath(dv.VictimRealm, dv.VictimLayer); // 兽噬牺牲也入阶段死亡率（残酷修仙界）
                        }
                        else if (e is WildsBeastSlain bs)
                        {
                            // 除妖记功（猎妖队副业·散修收入线）：猎户席位＋散修席位（Forager）斩杀皆记本年猎获
                            var hunter = slots.FirstOrDefault(s => (s.Role == Endeavor.Hunter || s.Role == Endeavor.Forager)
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
                if (fullError != 0)
                    _out.WriteLine($"  [审计泄漏] tick={t} (年{t / 12}) 误差={fullError}");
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
                    var mktStones = market?.StoneStock ?? 0;
                    var granaryStrands = market?.Granary.Strands ?? 0;
                    var pillsTotal = market?.PillsCraftedTotal ?? 0;
                    _out.WriteLine($"  窗{w}: 人口 {pop} · 钱包 {world.WalletBalance.Strands}"
                        + $" · 市钱袋 {mktStones} 灵晶 · 粮仓含灵气 {granaryStrands} · 灵晶在册 {stonesLive} 枚 · 丹 {pillsTotal} 粒"
                        + $" · 野草 {world.HerbsAt(home).Count}株（{world.HerbsAt(home).Sum(h => h.Stored.Strands)}缕） · 兽 {world.BeastsAt(home).Count}头（{world.BeastsAt(home).Sum(b => b.Stored.Strands)}缕）");
                    var shelfCounts = market == null ? "（无市）" : string.Join("/", market.PillShelf.GroupBy(p => p.Name).Select(g => $"{g.Key}{g.Count()}"));
                    _out.WriteLine($"        层进 {layerTotal} · 破门 {gateBroken} · 子门 {subGateBroken}破/{subGateFailed}败 · 在境 筑基及以上{realm1}/金丹及以上{realm2}"
                        + $" · 享年均 {DeathAgeStat(deathAgeCount, deathAgeSum)}（寿尽/横死者均龄·不含兽噬牺牲） · 噬人 {world.DevouredTotal} · 坐化 {world.PassedAwayTotal} · 恒等误差 {fullError}");
                    // 阶段死亡率（每境每层死亡人数——对照在境人数得各阶段闯过比例·卡点一眼可见）
                    _out.WriteLine("        阶段死亡：" + string.Join(" · ",
                        deathByStage.OrderBy(kv => kv.Key.Length).ThenBy(kv => kv.Key)
                            .Select(kv => $"{kv.Key} {kv.Value}")) + $"（兽噬 {devouredYoung} 含内）");
                    _out.WriteLine($"        成品架[{shelfCounts}] · 粮仓 "
                        + string.Join("/", GoodCatalog.Edible.Select(u => FormatStack(market, u.Crop))));
                }
            _tick = _currentTick;
        }

        /// <summary>终局报告与判据（原 RunFarmGroup 报告段平移）。返回账平与否（errMax==0）。</summary>
        internal bool WriteReport(bool printRoster = false)
        {
            {
                var herbc = world.HerbsAt(home);
                var beastc = world.BeastsAt(home);
                _out.WriteLine($"  聚居地：人{world.Cultivators.Count} · 田 {plots.Count(p => p.Holder != null)}/{plots.Length}（株{plots.Sum(p => p.Crops.Count)}·肥{plots[0].YieldPercent}%）"
                    + $" · 矿 {mines.Sum(mi => mi.Shaft.Count)}工灵晶·丰{string.Join("/", mines.Select(mi => mi.YieldPercent + "%"))}"
                    + $" · 野草 {herbc.Count}株（含灵气 {herbc.Sum(h => h.Stored.Strands)}） · 兽 {beastc.Count}头（含灵气 {beastc.Sum(b => b.Stored.Strands)}）");
            }
            var breathingAlive = world.Cultivators.Any(m => m.HasStartedCultivation)   // 十拍：文明火种＝开脉者在世
                || (market?.PillShelf.Any(p => p.Name == AlchemyRules.Standard.IgnitionPillName) ?? false);  // 或丹架有引气丹（火种未绝）
            var finalRealm = world.Cultivators.Count == 0 ? "文明熄灭（无人）"
                : gateBroken > 0
                    ? $"文明跃迁完成（破门 {gateBroken} 人 · 子门 {subGateBroken}破/{subGateFailed}败 · 层进 {layerTotal}）"
                    : breathingAlive
                        ? $"文明延续（层进 {layerTotal} · 子门 {subGateBroken}破/{subGateFailed}败 · 峰值 {peakLayer / 100} 境 {peakLayer % 100} 层）"
                        : $"知识前夜（层进 {layerTotal}）";
            if (orderMatches > 0) _out.WriteLine($"  坊市挂单：粮单撮合 {orderMatches} 笔（最早 {firstOrderYear} 年，矿工买粮/农户卖粮点对点）");
            _out.WriteLine($"  终态：{finalRealm} · 人口 {popMin}~{popMax} · 毙兽 {world.BeastsSlainTotal} · 兽潮来兽 {world.BeastTideTotal} · 误差峰值 {errMax}");
            _out.WriteLine($"  终局修士：{world.Cultivators.Count} 人 · 修为分布：{RealmBreakdown(world)}");

            var roleStones = string.Join(" ｜ ", slots
                .Where(x => x.Holder != null && world.Cultivators.Contains(x.Holder))
                .GroupBy(x => x.Role)
                .Select(g => $"{RoleLabel(g.Key)} {g.Sum(x => (long)x.Holder!.Stones)} 灵晶＋{g.Sum(x => x.Holder!.LingShi)} 灵石/{g.Select(x => x.Holder).Distinct().Count()} 人"));
            var maxHolder = world.Cultivators.OrderByDescending(m => m.LiquidStones).FirstOrDefault();
            var liveStones = StonesLive(world, market);
            _out.WriteLine($"  灵晶分布（1 灵石＝100 灵晶）：{roleStones} ｜ 市钱袋 {(market?.StoneStock ?? 0)} 灵晶 · 在册 {liveStones} 枚（≈{liveStones / 100.0:0.#} 灵石）"
                + $" · 最多一人 {(maxHolder?.Stones ?? 0)} 灵晶（≈{(maxHolder?.Stones ?? 0) / 100.0:0.#} 灵石 · {(liveStones > 0 ? (maxHolder?.Stones ?? 0) * 100.0 / liveStones : 0):0.0}%）");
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
            _out.WriteLine($"  各业修为：{roleRealms}");
            var foragerCensus = string.Join("·", ForageLines.Select(l =>
                $"{l}{slots.Count(s => s.Role == Endeavor.Forager && s.Holder != null && s.ForageKind == l)}"));
            var craftsForagers = slots.Count(s => s.Role == Endeavor.Forager && s.Holder != null && s.ForageKind == "百工");
            var craftSwitchTally = string.Join("·", craftSwitchLines.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}{kv.Value}"));
            _out.WriteLine($"  散修线分布：{foragerCensus} · 百工 {craftsForagers}（换线累计 {lineSwitches} 人次 · 换业累计 {craftSwitches} 人次〔{(craftSwitchTally.Length > 0 ? craftSwitchTally : "无")}〕· 当前最优线 {bestLine ?? "—"}——决策器两步：按人均年实得换线·按门槛可达性换业）");
            _out.WriteLine($"  成品去向：聚灵阵布田 {plots.Count(p => p.HasSpiritGatherArray)} 座 · 护山阵守地 {world.GuardArraySites.Count} 处 · 迷雾阵守地 {world.MistArraySites.Count} 处 · 困兽阵守地 {world.TrapArraySites.Count} 处 · 三才阵守地 {world.SanCaiArraySites.Count} 处 · 青锋剑持有 {world.Cultivators.Sum(m => m.Pills.Count(p => p.Name == CraftCatalog.SwordName))} 柄 · 持符备劫 {talismanBought} 张 · 用符做功归天 {talismanUsed} 次 · 在册目标 {MoneySupplyTarget} 枚 · 三社义仓周转 {factions.Sum(f => f.AidOut)} 灵晶 · 夺田易主 {landSeized} 次 · 附庸投靠 {vassalsSworn} 人次/请辞 {vassalsLeft} 人次/岁贡 {vassalTributeStones} 灵晶");
            var currentMasters = world.Cultivators.Count(m => m.RealmIndex == 0 && m.Layer >= 2);
            var protectedLow = world.Cultivators.Count(m => (!m.HasStartedCultivation || (m.RealmIndex == 0 && m.Layer == 0)) && world.LiegeOf(m) != null);
            _out.WriteLine($"  据点保护：据点主峰值 {strongholdPeak} 人（炼气3层+建据点·聚落互保 60%·人祸互保 30%）· 现有据点主 {currentMasters} 人 · 庇护炼气1层 {protectedLow} 人 · 在约附庸 {world.Cultivators.Count(m => world.LiegeOf(m) != null)} 人（底层上贡岁贡一成·强者护弱者·弱者供强者·R7 请辞流动）");
            _out.WriteLine($"  定向采药：筑基+及练气6层+修士采集高阶野药 {highTierGathered} 株（金字塔中间层经济角色·九叶凝神芝/龙纹血参的唯一稳供来路·练气6层+可采九叶凝神芝冷启动·龙纹血参需筑基+·筑基岁采两味——2026-12-28 五拍「塔尖太冷清」供料加量）");
            _out.WriteLine($"  阵法师：合阵上架 {arrayService.Crafted} 座（聚灵阵 {arrayService.CraftedByName.GetValueOrDefault(ArrayRules.SpiritGatherArrayName)} · 护山阵 {arrayService.CraftedByName.GetValueOrDefault(ArrayRules.GuardArrayName)} · 迷雾阵 {arrayService.CraftedByName.GetValueOrDefault(ArrayRules.MistArrayName)} · 困兽阵 {arrayService.CraftedByName.GetValueOrDefault(ArrayRules.TrapArrayName)} · 三才防御阵 {arrayService.CraftedByName.GetValueOrDefault(ArrayRules.SanCaiArrayName)}）"
                + $" · 合阵失败 {arrayService.Failed} 次（聚灵阵 {arrayService.FailedByName.GetValueOrDefault(ArrayRules.SpiritGatherArrayName)} 败 · 护山阵 {arrayService.FailedByName.GetValueOrDefault(ArrayRules.GuardArrayName)} 败 · 迷雾阵 {arrayService.FailedByName.GetValueOrDefault(ArrayRules.MistArrayName)} 败 · 困兽阵 {arrayService.FailedByName.GetValueOrDefault(ArrayRules.TrapArrayName)} 败 · 三才防御阵 {arrayService.FailedByName.GetValueOrDefault(ArrayRules.SanCaiArrayName)} 败）"
                + $" · 成阵工费累计 {arrayService.FeesEarned} 灵晶 · 失败料废归天 {arrayService.FailedByName.Sum(kv => kv.Value * GoodCatalog.QiFor(kv.Key, 1))} 缕");
            _out.WriteLine($"  劫修劫案：共 {robberyTotal} 起 · 劫修得手 {robberyWon} 起（夺袋 {robberyStones} 灵晶/{robberyPills} 丹）· 劫修伏诛 {robbersSlain} 人 · 灵符挡劫 {robberyWarded} 起");
            var bannerHolders = world.Cultivators.Count(m => m.HasSoulBanner);
            _out.WriteLine($"  万魂幡：炼成 {(craftedGoods.TryGetValue(SoulRules.BannerName, out var bannerCrafted) ? bannerCrafted : 0)} 面 · 持幡劫修 {bannerHolders} 人 · 擒魂 {soulsCaptured} 魂 · 炼魂 {soulsRefined} 次（化气 {soulQiRefined} 缕）");
            _out.WriteLine($"  猎户记功：毙兽记功 {hunterKillsCredited} 头（守土自卫同记）");
            _out.WriteLine($"  灵牛棚：寻牛入棚 {oxPenned} 头 · 栏中 {world.Pen?.Beasts.Count ?? 0} 头（坐骑之用·游戏侧待接线）· 改土 {plots.Count(p => p.SoilGrade > 0)} 块（中品 {plots.Count(p => p.SoilGrade == 1)} · 上品 {plots.Count(p => p.SoilGrade == 2)}）· 灵粪沉淀入土 {world.Pen?.AppliedToSoil.Strands ?? 0} 缕 · 天地钱包余 {world.WalletBalance.Strands} 缕");
            _out.WriteLine($"  鱼泽：{pond.FishCount} 尾（群蕴灵 {pond.FishStored.Strands} 缕）· 累计繁殖 {pond.BredTotal} 尾 · 宰取 {pond.SlaughteredTotal} 尾（灵鱼肉/兽骨入坊市——家养之宰）");
            foreach (var f in factions)
            {
                var state = f.FoundedYear == 0 ? "未立" : $"第 {f.FoundedYear} 年立社";
                var bounty = f.BountyOut > 0 ? $" · 除妖悬赏累计 {f.BountyOut} 灵晶/{f.BountyCount} 头" : "";
                _out.WriteLine($"  势力：{f.Name}（{state} · {f.Creed} · 现有成员 {f.LiveMembers}）"
                    + $" · 义仓岁入累计 {f.DuesIn} 灵晶 · 周济累计 {f.AidOut} 灵晶/{f.AidCount} 人次{bounty}");
            }
            _out.WriteLine("  百工产出：" + string.Join(" · ", CraftCatalog.All
                .Where(r => !CraftCatalog.IsTalisman(r.Product) && !ArrayRules.IsArray(r.Product))
                .Select(r => $"{r.Product}{(craftedGoods.TryGetValue(r.Product, out var c) ? c : 0)}")));
            _out.WriteLine("  绘符产出：" + string.Join(" · ", GoodCatalog.Talismans.Select(u =>
                $"{u.Crop}{(talismansDrawn.TryGetValue(u.Crop, out var c) ? c : 0)}"))
                + $" · 绘符失败 {talismanService.Failed} 次 · 失败耗损 {talismanService.WastedQi} 缕（封存废符·不回天地钱包）"
                + $" · 补气丹族配符 {talismanService.PillsUsed} 粒（补气丹 850 / 回灵丹 1500）"
                + $" · 自身灵气引灵封存（先吸足自身灵气才可画 · 一符一画锁灵 {TalismanRules.LockTicks} 息 · 符笔一支终身可用）");
            _out.WriteLine("  原料产出：" + string.Join(" · ", GoodCatalog.Raw
                .Where(u => u.Family is "药材" or "谷米" or "鱼鲜" or "兽肉" or "兽材" or "矿石" or "野草")
                .Select(u => $"{u.Crop}{(rawSold.TryGetValue(u.Crop, out var c) ? c : 0)}")));

            // 层况总表（2026-12-28 用户拍板「每一层多少个·历史多少个·死亡率·活着的最终资产——能输出的都输出」）：
            {
                var aliveByStage = world.Cultivators
                    .GroupBy(m => (m.RealmIndex, m.Layer))
                    .ToDictionary(g => g.Key, g => g.ToList());
                _out.WriteLine("  层况总表（历史到达 → 死亡率 → 现存 → 现存灵晶/随身灵气）：");
                var stageKeys = everByStage.Keys.Union(deathByStageKeyed.Keys)
                    .OrderBy(k => k.Realm).ThenBy(k => k.Layer);
                long everSum = 0, deathSum = 0;
                foreach (var key in stageKeys)
                {
                    var ever = everByStage.GetValueOrDefault(key);
                    var dead = deathByStageKeyed.GetValueOrDefault(key);
                    var aliveList = aliveByStage.GetValueOrDefault(key) ?? new List<Cultivator>();
                    var aliveStones = aliveList.Sum(m => (long)m.LiquidStones);
                    var aliveQi = aliveList.Sum(m => (long)m.Qi.Strands);
                    var rate = ever > 0 ? dead * 100.0 / ever : 0;
                    everSum += ever; deathSum += dead;
                    var label = StageLabel(key.Realm, key.Layer);
                    _out.WriteLine($"    {label,-8} 到达{ever,6} · 亡{dead,5}（{rate,5:F1}%） · 现存{aliveList.Count,4}"
                        + $" · 资产 {aliveStones,7} 灵晶/{aliveQi,8} 缕");
                }
                var overall = everSum > 0 ? deathSum * 100.0 / everSum : 0;
                _out.WriteLine($"    ── 合计：历史到达（人次·同人多行）{everSum} · 死亡 {deathSum}（{overall:F1}%）· 现存 {world.Cultivators.Count} 人");
            }
            _out.WriteLine($"  野粟卖钱：野采野粟 {world.HerbGatheredTotal} 株（含灵气 {world.HerbGatheredStrandsTotal} 缕）"
                + $" · 野粟入市 {qingWuSales.GrassSoldUnits} 份（只计长成整株采得卖市·寄售 {qingWuSales.GrassPaidStones} 灵晶）"
                + $" · 粮仓余 {FormatStack(market, ChiefMarket.YeSuCrop)}");
            var pillCounts = market == null
                ? GoodCatalog.Pills.ToDictionary(u => u.Crop, _ => 0L)
                : GoodCatalog.Pills.ToDictionary(u => u.Crop, u => market.PillsCraftedByName.TryGetValue(u.Crop, out var pc) ? pc : 0);
            var shelfRest = market == null ? "（无市）" : string.Join("/", market.PillShelf.GroupBy(p => p.Name).Select(g => $"{g.Key}{g.Count()}"));
            _out.WriteLine("  丹药产出：" + string.Join(" · ", GoodCatalog.Pills.Select(u => $"{u.Crop}{pillCounts.GetValueOrDefault(u.Crop)}"))
                + $" · 架上余[{shelfRest}]"
                + " · 药仓 " + string.Join("/", GoodCatalog.Herbs.Select(u => FormatStack(market, u.Crop))));

            // 品种覆盖总表（2026-12-27 用户拍板「所有节点的情况都展示一下·是否有产出是否使用」）：
            var coverage = new List<string>();
            foreach (var u in GoodCatalog.All)
            {
                var produced = market == null ? 0
                             : market.PillsCraftedByName.TryGetValue(u.Crop, out var pc) ? pc
                             : market.GoodsCraftedByName.TryGetValue(u.Crop, out var gc) ? gc
                             : talismansDrawn.TryGetValue(u.Crop, out var tc) ? tc
                             : rawSold.TryGetValue(u.Crop, out var rc) ? rc : 0;
                var onShelf = market?.PillShelf.Count(p => p.Name == u.Crop) ?? 0;
                var inGranary = market?.GranaryUnitsOf(u.Crop) ?? 0;
                var used = AlchemyRules.Standard.IngredientsOf(u.Crop).Count > 0
                         || ContentPack.Recipes.Crafts.Any(c => c.Ingredients.Any(i => i.Crop == u.Crop));
                var usedMark = produced > 0 && !used ? "（终品）" : used ? "" : "（无去化）";
                coverage.Add($"{u.Crop} 产{produced}/架{onShelf}/仓{inGranary}{usedMark}");
            }
            _out.WriteLine("  品种覆盖：\n    " + string.Join("\n    ", coverage));

            _out.WriteLine("  生态自检：封闭账平（零输入/零泄漏）· 生产者（灵田/野草/矿脉/鱼泽/灵牛棚/兽材）→ 消费者（修士/丹师/猎户/器师/阵法师）→ 分解者（坐化/溃散/袋消散归钱包）"
                + $" · 抑制：限株/兽上限/人口承载/矿衰/灵晶在册目标{MoneySupplyTarget}"
                + " · 促进：纳气丹/凝元丹/破障丹/固元丹/筑基丹/培元丹/九转金丹/聚灵阵/护山阵/迷雾阵/困兽阵/三才防御阵/聚落互保/三社义仓/灵牛灵粪改土/鱼泽繁殖 · 劫修劫袋/万魂幡摄魂炼魂");

            // 路径势表（等势观测·2026-12-27 用户提出）：势差是修士迁徙的驱动力；调参时看哪条路堵了。
            var potentials = PathPotentials.Compute(AlchemyRules.Standard);
            _out.WriteLine("  路径势表：" + string.Join(" ｜ ", potentials.Select(p => $"{p.Name} {p.Potential:F2}（门槛{p.GateStones}·轮产{p.QiPerCycle}/{p.TicksPerCycle}息）")) + " 缕/息");
            var talismanLadder = PathPotentials.TalismanLadder();
            if (talismanLadder.Count > 0)
            {
                _out.WriteLine("  符道势能阶梯：" + string.Join(" → ", talismanLadder.Select(p =>
                    $"{(p.Name.StartsWith("符·", StringComparison.Ordinal) ? p.Name["符·".Length..] : p.Name)} {p.Potential:F1}（净得{p.QiPerCycle}缕/张·门槛{p.GateStones}灵晶）"))
                    + " → " + PathPotentials.ComputeFoundationLine(AlchemyRules.Standard));
            }
            if (printRoster) PrintRoster(world, market, slots, plots, factions);
            var ok = errMax == 0;
            if (!ok) _out.WriteLine("  FAIL: 扩展账漂移");
            return ok;
        }

        private string StageLabel(int realm, int layer)
        {
            var realmName = realm < ContentPack.Realms.Realms.Count ? ContentPack.Realms.Realms[realm].Name : $"境{realm}";
            return $"{realmName}{layer + 1}层";
        }

        private void CountDeath(int realm, int layer)
        {
            deathByStageKeyed[(realm, layer)] = deathByStageKeyed.GetValueOrDefault((realm, layer)) + 1;
            var key = StageLabel(realm, layer);
            deathByStage[key] = deathByStage.GetValueOrDefault(key) + 1;
        }
    }
}
