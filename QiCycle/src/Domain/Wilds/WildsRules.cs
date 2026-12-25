using QiCycle.Content;
using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Rules;

namespace QiCycle.Domain.Wilds;

/// <summary>
/// 阶梯七「荒野垦殖」（DESIGN.md，2026-12-22 拍板：从零重立，逐条设定）总规则：
/// 撤掉预设区划与每息自动吐纳——天地只是一潭沉睡的灵气（唯一钱包），
/// 一切显性产出都是劳动的结果。
///
/// 荒·一【野草自生】：散生灵草慢自生（一息两缕）、限株封顶——野采是活路，不是主路。
/// 荒·二【饿兽上门 · 游兽噬人】：冷启动第一息必至一头饿兽（自走棋野怪波）；之后灵兽
/// 游荡而来、主动袭人——威胁催生修炼的需求。
/// 田·四【事实首领】（2026-12-23 拍板「没有村长——占多少灵田」）：兽波额外一头直冲
/// **该地田最多者**（冲的是田账上涌现的出头鸟不是实力）——枪打出头鸟，天地给
/// 土地兼并上自然反压；胜负仍只看实力。
/// 田·二【夺田】：同田可以力夺——实力高者胜、夺产不夺命、连株带苗带佃约、同田冷却。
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

    /// <summary>
    /// 温世（2026-12-23 拍板「调一下兽祸强度，让人能活久点」）：
    /// 兽祸三闸一起松——**来稀**（节律 40→120 息，三年一头）、**来弱**（蕴灵 20~40 缕，
    /// 凡体血气 5＋几缕野气即可拒之）、**咬得少**（冷却 30→90 息，饱食期拉长）。
    /// 威胁仍在（饿兽首波照旧、冲头鸟兽不减）——需求引擎不熄火，只是人口磨盘放慢：
    /// 人均寿 5 岁 → 目标 20 岁上下，攒得动中期的饭。
    /// </summary>
    public static WildsRules Mild => new()
    {
        BeastArriveEveryTicks = 120,     // 三年一头（原 40 息）
        WanderingBeastQiMin = 20,
        WanderingBeastQiMax = 40,        // 弱兽（原上限 120——20~120 的骰子一半是绝杀）
        BeastAttackCooldownTicks = 90,   // 饱食三个月（原 30 息）
    };
}

/// <summary>
/// 地点禀赋（2026-12-23 世界局「几个带禀赋的地点」）：
/// 每个地点自带自己的野草容量/生发、游兽压力、田亩肥力、矿脉丰度、人口承载力与聚落互保。
/// **一地一禀赋不是锁**——禀赋只是天地给的底子；人能做什么仍由规则与劳动决定。
/// 未注册任何地点时，世界走旧版单一「旷野」口径（WildsRules 全局参数）——向后兼容。
/// </summary>
public sealed record WildsSiteRules(
    string Name,
    string Endowment = "荒地",
    int MaxWildHerbs = 3,
    int HerbSproutEveryTicks = 24,
    long WildHerbIntakePerTick = 2,
    int MaxWildBeasts = 2,
    int BeastArriveEveryTicks = 40,
    long WanderingBeastQiMin = 20,
    long WanderingBeastQiMax = 120,
    int BeastAttackCooldownTicks = 30,
    long OpeningBeastQi = 0,
    int FarmYieldPercent = 100,
    int MineYieldPercent = 100,
    int MineDepletionPerHarvestPercent = 0,
    int MortalCapacity = 8,
    int SettlementAidPercent = 0)
{
    /// <summary>地点的一行禀赋摘要（报告用）。</summary>
    public string Describe() =>
        $"{Name}（{Endowment}：野草{MaxWildHerbs}株·{HerbSproutEveryTicks}息生·每株每息吸灵气{WildHerbIntakePerTick}"
        + $" · 游兽{MaxWildBeasts}头·每{BeastArriveEveryTicks}息来·含灵气{WanderingBeastQiMin}~{WanderingBeastQiMax}"
        + (OpeningBeastQi > 0 ? $" · 开野饿兽含灵气{OpeningBeastQi}" : "")
        + (FarmYieldPercent != 100 ? $" · 田肥{FarmYieldPercent}%" : "")
        + (MineYieldPercent != 100 ? $" · 矿丰{MineYieldPercent}%" : "")
        + (MineDepletionPerHarvestPercent > 0 ? $" · 矿脉每采衰{MineDepletionPerHarvestPercent}%" : "")
        + (SettlementAidPercent > 0 ? $" · 聚落互保{SettlementAidPercent}%" : "")
        + $" · 人口承载{MortalCapacity}）";
}

/// <summary>
/// 荒野载体（一株野草 / 一头游兽）——蕴灵容器，上限按三品总表。
/// 草慢吸灵（荒·一）；兽不吐纳，只是荒野里的蕴灵行走者（荒·二）。
/// 死则袋律：兽把储物袋舔走——袋挂兽身不计时（毙兽者连袋尽得）。
/// </summary>
public sealed class WildsCarrier
{
    private long _carryMicro;

    public bool IsHerb { get; }
    public int Grade { get; }

    /// <summary>所在地点（地点禀赋：野草/游兽各归其地；null＝旧版不分区旷野）。</summary>
    public string? Location { get; }

    public Qi Stored { get; private set; }
    public Qi Cap => Qi.Of(GradeRules.CarrierCap(Grade));

    /// <summary>袭击冷却（息）——兽专用，草恒 0。</summary>
    internal int AttackCooldown { get; set; }

    /// <summary>冲出头鸟的兽记着要冲的人（田·四——冲的是田账；目标亡则退回袭最弱）。</summary>
    internal CultivatorId? HuntTarget { get; set; }

    /// <summary>兽舔走的储物袋（死则袋律——挂兽身不计时；毙兽者连袋尽得）。</summary>
    internal DeathBag? CarriedBag { get; set; }

    internal WildsCarrier(bool isHerb, int grade, string? location = null)
    {
        IsHerb = isHerb;
        Grade = GradeRules.Clamp(grade);
        Location = location;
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
/// 涌·一诀名目录——**自内容包读（content/manuals.yaml，2026-12-25 二批并入）**：
/// 机制键（id）绑定涌现机制（谁疼谁悟/一技一悟——逻辑在代码），诀名与叙事是皮进包；
/// 换皮一处改（名字是皮）。四诀（九拍撤丹方诀、十拍撤吐纳诀——修行之门改引气丹）：
/// 聚灵阵/护山阵/炼器诀/鬼修诀。
/// </summary>
public static class EmergenceCatalog
{
    // 2026-12-25 十一拍「诀谱清空」＋十二拍「没有可传授的知识——一切技能都靠失败积累」：
    // 聚灵/护山阵归手艺（做好成品直接用·组装靠烧）、炼器诀撤（配方+剑就行——战力加成同撤）、
    // 鬼修改两步手艺（造幡 mastery 5＋用幡 3 败「积累过后才入」）。世上再无「诀」——
    // 涌·一目录空、传授/孤本/求购全线休眠（类保留：未来知识随拍板回册再接线）。
}

/// <summary>
/// 万魂幡 · 摄魂炼魂（2026-12-24 五拍「炼器里面加一个 万魂幡，然后劫修使用」）：
///   • 万魂幡（法器·杆·2400 含灵气·四阶）是摄魂载体：幡主杀生（决斗胜出/猎杀妖兽/劫杀得手）时，
///     从亡者/妖兽的残灵中截取一魂；每魂自带 <see cref="CarrierQiPerSoul"/> 含灵气（自死者灵气划入，
///     不增一缕——只在「人/兽 → 幡」之间易主）；
///   • 幡由器坊合造（百工谱八方之一：妖丹×1＋火狐皮×2＋兽骨×4＋妖筋×4＋铁矿石×2＝2400 缕），
///     劫修自市上买入后装幡持用；幡之灵气计入持有恒等式（SoulBannerQi，人亡随 TakeAll 归天或归胜者）；
///   • 只有习得【鬼修诀】的幡主才能炼魂：<see cref="WildsWorld.RefineSoul"/> 化去一魂，残灵全额入体；
///   • 无幡不摄、未入鬼修不炼；幡主坐化/被噬/伏诛，幡中残灵与幡之灵气随 TakeAll 一并归天或归胜者，账仍平。
/// </summary>
public static class SoulRules
{
    /// <summary>一魂所携残灵（含灵气）：摄魂时自死者/妖兽灵气中划入幡中，炼魂时全额归幡主。</summary>
    public const long CarrierQiPerSoul = 50;

    /// <summary>万魂幡名（GoodCatalog 已登记：法器·杆·2400·四阶）。</summary>
    public const string BannerName = "万魂幡";

    /// <summary>用幡手艺（2026-12-25 十一拍·鬼修第二步）：摄魂失败次数门槛——入不了幡直到烧满此数
    /// （「先买万魂幡，一开始是入不了幡，然后积累过后才入」——造幡 mastery 5 是第一步、用幡此数是第二步）。</summary>
    public const int UseMasteryFails = 3;
}

/// <summary>
/// 社·附庸（2026-12-24 自主拍板「直接全部干完」）：
///   • 投靠自愿——同地修士可投一主：一人一主（主可多附庸）、链各连各（非传递）、不互投；
///   • 岁贡一成（义务·负向）——每年岁首附庸向主贡身家一成（<see cref="PoorTributeExemptStones"/>
///     石以下免贡：穷附庸不掏）；点对点移石，枚数账；
///   • 人祸互保（正向）——拦路劫结算时苦主一侧计入同地主/附庸 <see cref="GuardAidPercent"/> 成实力
///     （天灾兽袭走聚落互保，不叠不混；决斗/夺田是私约名分之争，附庸不插手——弱者翻盘的路不能堵）；
///   • 去留自由（请辞零残留）；主亡自散（附庸之约随主灭——名分随人灭）。
/// </summary>
public static class VassalRules
{
    /// <summary>岁贡比例（%——身家一成）。</summary>
    public const int TributePercent = 10;

    /// <summary>免贡线（石）——身家不足此数不贡：穷附庸不掏。</summary>
    public const int PoorTributeExemptStones = 10;

    /// <summary>人祸互保出力比例（%）——同地主/附庸各以三成实力入苦主一侧。</summary>
    public const int GuardAidPercent = 30;
}

/// <summary>
/// 挂卖单（喊价——「我有货，这个价卖」）：**纯意向，不锁货不锁金**（知识不是灵气、
/// 意向不入任何账）；货还在挂单人身上，成交那一刻才点对点易主（撮合见 WildsWorld——
/// 来人对扫，按先挂方价格结算）。挂单人殁则意向作废单消（货随死亡结算走，零残留）。
/// </summary>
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
/// **按品种分仓**：青芜、灵米与各味药各自成仓，炼制按味取料）。
/// 坊市是修士（DESIGN 天地法则 5）：库存与粮仓计**市自己**名下，同等入账对账。
/// 账：买功法是「人灵石 → 坊市库存」（枚数账换手，灵气账不动一缕）；
/// 卖货是「坊市库存 → 人」＋「货 → 粮仓」对价两笔皆平；没有征收环节——全是自愿交易。
/// </summary>
public sealed class ChiefMarket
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

    /// <summary>青芜品种名（货品目录在册·坊市默认品种）。</summary>
    public const string QingWuCrop = "青芜";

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

    /// <summary>丹房产出按丹名计数（report / 校验用）。</summary>
    public IReadOnlyDictionary<string, long> PillsCraftedByName => _pillsCraftedByName;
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
    public (long Units, int PaidStones) SellGoodsInUnits(Cultivator seller, long units, string crop = QingWuCrop,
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
        string crop = QingWuCrop, double? stonesPerUnit = null)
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
        string crop = QingWuCrop)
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
        double stonesPerStrand, string crop = QingWuCrop)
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

    /// <summary>
    /// 市**卖货**（市 → 人——灵石换货）：收货是「人 → 市」（供养回流），卖货是回程——
    /// **矿工铸石买粮修炼、粮石对流，聚落经济才成环**。钳三方：粮仓（有货才卖）、
    /// 买家石（买得起多少卖多少）、求购量；品种出对应仓。返回实得灵气（入买家体内）与实付灵石。
    /// </summary>
    public (Qi Sold, int PaidStones) BuyGoods(Cultivator buyer, Qi want, double stonesPerStrand,
        string crop = QingWuCrop)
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
    public (long Units, int PaidStones) BuyGoodsInUnits(Cultivator buyer, long wantUnits, string crop = QingWuCrop,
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
    internal void DonateGoodsForTest(Qi goods, string crop = QingWuCrop)
        => _granary[crop] = (_granary.TryGetValue(crop, out var v) ? v : 0) + goods.Strands;

    /// <summary>测试读数——从粮仓按品种出货（实取 = min(cap, 该品种持有)）。</summary>
    internal Qi PullGranary(Qi cap, string crop = QingWuCrop)
    {
        if (!_granary.TryGetValue(crop, out var hold) || hold <= 0) return Qi.Zero;
        var give = Math.Min(cap.Strands, hold);
        _granary[crop] = hold - give;
        return Qi.Of(give);
    }

    /// <summary>坊市的身家（坊市库存——计入持有；DESIGN 天地法则 5 坊市本质是修士）。</summary>
    public long Holdings => StoneStock;

    /// <summary>某丹方的材料是否齐备（按品种单位计，不扣料）。</summary>
    public bool HasIngredientsFor(string pillName, AlchemyRules? rules = null)
    {
        var r = rules ?? AlchemyRules.Standard;
        var recipe = r.IngredientsOf(pillName);
        return recipe.Count > 0 && recipe.All(i => GranaryUnitsOf(i.Crop) >= i.Units);
    }

    /// <summary>某一品工方（灵符/仙剑/法器）的材料是否齐备（按品种单位计，不扣料）。</summary>
    public bool HasCraftIngredientsFor(string productName)
    {
        var recipe = CraftCatalog.Of(productName);
        return recipe != null && recipe.Ingredients.Count > 0
            && recipe.Ingredients.All(i => GranaryUnitsOf(i.Crop) >= i.Units);
    }

    /// <summary>
    /// 炼制【丹房 · 丹谱】（2026-12-24 二拍入册层段丹线；三拍九转金丹；四拍筑基期培元丹）：
    ///   • 辟谷丹（凡品·0 阶）＝灵米 1 束（100）＋灵鱼肉 1 份（100）＝200 缕守恒——公开方（口粮丹不设门）；
    ///   • 凝元丹（一阶）＝碧穗参 1 株（100）——**需凝元丹方在手**（无方不炼），练气 4-6 层层进之丹；
    ///   • 固元丹（二阶）＝垂柳芝 1 朵（150）＋碧穗参 1 株（100）＝250——公开方，练气 7-9 层层进之丹；
    ///   • 筑基丹（三阶·门丹）＝寒泉莲 1 朵（200）＋垂柳芝 1 朵（150）＋碧穗参 1 株（100）＝450——公开方，冲筑基门；
    ///   • 培元丹（三阶·筑基期丹）＝寒泉莲 1 朵（200）＋赤阳果 1 枚（300）＋垂柳芝 1 朵（150）＝650——公开方，筑基期小层层进之丹；
    ///   • 九转金丹（四阶·门丹）＝赤阳果 1 枚（300）＋紫髓芝 1 株（450）＋玉髓莲 1 朵（600）＝1350——**需九转金丹方在手**（无方不炼），冲金丹门。
    /// 合炼守恒：丹蕴灵＝各味之和（按各品种单位含灵气计），加工不增一分；缺味不成丹。丹上成品架。
    /// </summary>
    public Pill? CraftPill(Cultivator? crafter, string pillName, AlchemyRules? rules = null)
    {
        var r = rules ?? AlchemyRules.Standard;
        // 配方表在内容包（content/recipes.yaml·pills）——**配方全公开（九拍：凝元丹方/九转金丹方
        // 「无方不炼」废止，涌·一撤下两条丹方诀——七诀变五诀）；掌握靠单人烧料试错**（手艺门在 CraftByRecipe）。
        var recipe = r.IngredientsOf(pillName);
        if (recipe.Count == 0) return null; // 包无此方——不炼
        return CraftByRecipe(r, crafter, pillName, GoodCatalog.Of(pillName).Grade);
    }

    /// <summary>向后兼容：无丹师口径的合炼（测试造丹用——口粮丹为公开方，无需诀）。</summary>
    public Pill? CraftPill(string pillName, AlchemyRules? rules = null)
        => CraftPill(null, pillName, rules);

    private Pill? CraftByRecipe(AlchemyRules r, Cultivator? crafter, string name, int grade)
    {
        // 按各丹方的品种单位取料（各材料有自己的单位与单位含灵气）。
        var recipe = r.IngredientsOf(name);
        if (recipe.Count == 0) return null;
        foreach (var ing in recipe)
            if (GranaryUnitsOf(ing.Crop) < ing.Units) return null; // 缺味——不成丹
        // 手艺门（2026-12-25 九拍「配方所有人都有，只不过要失败多少次才能最终成功；知识的涌现
        // 靠失败积累、单人的」）：未掌握必败——料入炉全废（挂市废料池、聚合根归天＝学费），记一败；
        // 失败满 mastery 次即掌握，此后每炉必成（才能炼丹赚钱）。单人账不可传；crafter==null（无丹师口径）免检。
        var mastery = ContentPack.MasteryOf(name);
        if (crafter is not null && !crafter.IsCraftMastered(name, mastery))
        {
            foreach (var ing in recipe)
            {
                var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
                ConsumeConsignments(ing.Crop, qi);
                _granary[ing.Crop] -= qi;
                _craftWaste += qi; // 废料挂账——DrainCraftWaste 归天（学费散佚）
            }
            PayDues();
            crafter.RegisterCraftFail(name);
            return null; // 废丹——手艺未成（学习过程的第 N 败）
        }
        long totalQi = 0;
        foreach (var ing in recipe)
        {
            var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
            ConsumeConsignments(ing.Crop, qi); // 寄售药材被耗用 → 记应付
            _granary[ing.Crop] -= qi;
            totalQi += qi;
        }
        PayDues();
        var pill = new Pill(name, Qi.Of(totalQi), grade);
        _pillShelf.Add(pill);
        PillsCraftedTotal++;
        _pillsCraftedByName[name] = _pillsCraftedByName.GetValueOrDefault(name) + 1;
        // 丹师工费：加工的附加值（丹价 − 原料平价）归炼丹师——市收原料、卖成丹、
        // 把溢价付给手艺人（灵石枚数在市与丹师之间易主，不添一枚；市无现石则欠着不付）。
        if (crafter != null)
        {
            var price = PillPrice(r, pill);
            var rawCost = (int)(pill.Qi.Strands / r.StoneSealedQi);
            var fee = Math.Max(0, price - rawCost);
            if (fee > 0 && StoneStock >= fee)
            {
                StoneStock -= fee;
                crafter.ReceiveStones(fee);
            }
        }
        return pill;
    }

    /// <summary>
    /// 百工合造【工坊 · 器谱】（2026-12-24）：仙剑/法器/符笔按方取料——矿石、符材、兽材经此成器。
    /// 合炼守恒同丹：器蕴灵＝各料「单位数×单位含灵气」之和；缺料不成器；工费＝成品价－原料平价，自市钱袋付匠人（无石欠着不付）。
    /// 成品上成品架（Pill 载体——名、蕴灵、品阶）。**灵符不走此路**——符是储能消耗品，
    /// 由 <see cref="DrawTalisman"/>（绘符引灵）造，不归合炼守恒管。
    /// </summary>
    public Pill? CraftGood(Cultivator? crafter, string productName)
    {
        var recipe = CraftCatalog.Of(productName);
        if (recipe == null || recipe.Ingredients.Count == 0 || CraftCatalog.IsTalisman(productName)) return null;
        foreach (var ing in recipe.Ingredients)
            if (GranaryUnitsOf(ing.Crop) < ing.Units) return null; // 缺料——不成器
        // 手艺门（九拍·丹/器/阵方同律「炼器也是这样」）：未掌握必败——料全废挂池（学费）、记一败；满数必成。
        var mastery = ContentPack.MasteryOf(productName);
        if (crafter is not null && !crafter.IsCraftMastered(productName, mastery))
        {
            foreach (var ing in recipe.Ingredients)
            {
                var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
                ConsumeConsignments(ing.Crop, qi);
                _granary[ing.Crop] -= qi;
                _craftWaste += qi;
            }
            PayDues();
            crafter.RegisterCraftFail(productName);
            return null; // 废器——手艺未成（器/阵组装同丹律）
        }
        long totalQi = 0;
        foreach (var ing in recipe.Ingredients)
        {
            var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
            ConsumeConsignments(ing.Crop, qi);
            _granary[ing.Crop] -= qi;
            totalQi += qi;
        }
        PayDues();
        var good = new Pill(productName, Qi.Of(totalQi), recipe.Grade);
        _pillShelf.Add(good);
        PillsCraftedTotal++;
        GoodsCraftedTotal++;
        if (crafter != null)
        {
            var price = CraftCatalog.PriceOf(recipe, totalQi);
            var rawCost = (int)(totalQi / 1); // 1 石＝1 灵气：原料平价即含灵气缕数
            var fee = Math.Max(0, price - rawCost);
            if (fee > 0 && StoneStock >= fee)
            {
                StoneStock -= fee;
                crafter.ReceiveStones(fee);
            }
        }
        return good;
    }

    /// <summary>阵法师合阵的材料是否齐备（阵旗/阵盘为器坊成品，挂在成品架上按件取用；不扣料）。</summary>
    public bool HasArrayMaterialsFor(string arrayName)
    {
        var recipe = CraftCatalog.Of(arrayName);
        if (recipe == null || !ArrayRules.IsArray(arrayName) || recipe.Ingredients.Count == 0) return false;
        return recipe.Ingredients.GroupBy(i => i.Crop)
            .All(g => _pillShelf.Count(p => p.Name == g.Key) >= g.Sum(i => i.Units));
    }

    /// <summary>
    /// 阵法师合阵【阵坊 · 阵谱】（2026-12-25 拍板修正「阵法你理解成跟炼器一样呗」）：
    /// 与 <see cref="CraftGood"/> 同律——阵旗/阵盘自成品架按件取用（器坊成品料），
    /// 未掌握此阵（每人每阵各自失败账，满 mastery 次方成）必败：料废挂池归天（学费）、记一败；
    /// 满数必成：阵成上成品架（名、蕴灵、品阶），工费＝成品价−阵材平价自市钱袋付阵法师
    /// （市无现石则欠着不付——同器坊口径）。缺料不成阵、不记败。
    /// </summary>
    public Pill? CraftArray(Cultivator? crafter, string productName)
    {
        var recipe = CraftCatalog.Of(productName);
        if (recipe == null || !ArrayRules.IsArray(productName) || recipe.Ingredients.Count == 0) return null;
        if (!HasArrayMaterialsFor(productName)) return null; // 缺阵材——不成阵
        var materials = new List<Pill>();
        foreach (var group in recipe.Ingredients.GroupBy(i => i.Crop))
        {
            var need = (int)group.Sum(i => i.Units);
            materials.AddRange(_pillShelf.Where(p => p.Name == group.Key).Take(need));
        }
        var mastery = ContentPack.MasteryOf(productName);
        if (crafter is not null && !crafter.IsCraftMastered(productName, mastery))
        {
            long wasted = 0;
            foreach (var material in materials)
            {
                _pillShelf.Remove(material);
                wasted += material.Qi.Strands;
            }
            if (wasted > 0) _craftWaste += wasted; // 料废挂池——DrainCraftWaste 归天（学费散佚）
            PayDues();
            crafter.RegisterCraftFail(productName);
            return null; // 废阵——手艺未成（阵/器同律）
        }
        long totalQi = 0;
        foreach (var material in materials)
        {
            _pillShelf.Remove(material);
            totalQi += material.Qi.Strands;
        }
        PayDues();
        var array = new Pill(productName, Qi.Of(totalQi), recipe.Grade);
        _pillShelf.Add(array);
        PillsCraftedTotal++;
        GoodsCraftedTotal++;
        if (crafter != null)
        {
            var price = CraftCatalog.PriceOf(recipe, totalQi);
            var rawCost = (int)totalQi; // 1 石＝1 灵气：阵材平价即阵材蕴灵缕数
            var fee = Math.Max(0, price - rawCost);
            if (fee > 0 && StoneStock >= fee)
            {
                StoneStock -= fee;
                crafter.ReceiveStones(fee);
            }
        }
        return array;
    }

    /// <summary>
    /// 绘符上架【绘符 · 引灵封存】（2026-12-24 拍板「灵符是储能装置、消耗品」；2026-12-25 改为
    /// 从绘符人自身随身灵气引灵）：**符不是合成物，是充了灵气的容器**——
    ///   • 符身（纸/皮一单位）自粮仓取料，载体自带灵气并入符；
    ///   • 差额（符含灵气−符身）为**引灵**，由 WildsWorld 自绘符人自身随身灵气引出（自己引灵——2026-12-25 拍板）；
    ///   • 符含灵气＝符身＋引灵（两源相加，一缕不多）；缺符身/引灵数额不恰则不成；
    ///   • 绘符对价＝符价−符身料平价（火球符净方即符价 1445 石）：自身引灵平价 850 由市偿还
    ///     ＋附加值 595（＝符价−总蕴灵）归绘符人，自市钱袋付。
    /// 绘符的代价（锁灵；符笔一支终身可用，不磨）与失败扣料在 WildsWorld.CraftTalisman 结算，市这边只管料与货。
    /// </summary>
    public Pill? DrawTalisman(Cultivator? drawer, string product, Qi drawnQi)
    {
        var recipe = CraftCatalog.Of(product);
        if (recipe == null || !CraftCatalog.IsTalisman(product)) return null;
        var total = GoodCatalog.QiFor(product, 1);
        var carrierQi = recipe.Ingredients.Sum(i => GoodCatalog.QiFor(i.Crop, i.Units));
        if (drawnQi.Strands != total - carrierQi) return null; // 引灵数额须恰补差额（封存守恒）
        foreach (var ing in recipe.Ingredients)
            if (GranaryUnitsOf(ing.Crop) < ing.Units) return null; // 缺符身——不成符
        foreach (var ing in recipe.Ingredients)
        {
            var qi = GoodCatalog.QiFor(ing.Crop, ing.Units);
            ConsumeConsignments(ing.Crop, qi); // 寄售符身被耗用 → 记应付
            _granary[ing.Crop] -= qi;
        }
        PayDues();
        var good = new Pill(product, Qi.Of(total), recipe.Grade);
        _pillShelf.Add(good);
        PillsCraftedTotal++;
        if (drawer != null)
        {
            var price = CraftCatalog.PriceOf(recipe, total);
            // 对价＝符价−符身料平价（自身引灵是绘符人自带的料，按平价偿还＋附加值 595）
            var due = (int)Math.Max(0, price - carrierQi);
            if (due > 0 && StoneStock >= due)
            {
                StoneStock -= due;
                drawer.ReceiveStones(due);
            }
        }
        return good;
    }

    /// <summary>成品价：丹药按丹价（统一 50% 溢价），百工成品按阶差溢价（70/90/120/160%——高阶器符越贵）。</summary>
    public static int PriceOfPill(AlchemyRules r, Pill pill)
        => CraftCatalog.Of(pill.Name) is { } recipe
            ? CraftCatalog.PriceOf(recipe, pill.Qi.Strands)
            : PillPrice(r, pill);

    /// <summary>丹价：蕴灵平价折石 ×(1＋溢价)，四舍六入五成双（1 石＝1 灵气：100→150 石、250→375、450→675、1350→2025）。</summary>
    public static int PillPrice(AlchemyRules r, Pill pill)
        => (int)Math.Round((double)pill.Qi.Strands * (100 + r.PillMarkupPercent)
            / (100.0 * r.StoneSealedQi), MidpointRounding.ToEven);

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
        var price = PriceOfPill(r, pill);
        if (price <= 0 || buyer.Stones < price) return null;
        buyer.SpendStones(price);
        StoneStock += price;
        PayDues();                       // 丹款入市先结寄售料款
        _pillShelf.RemoveAt(index);
        buyer.ReceivePill(pill); // 丹易主——修士随身携带
        buyer.MarkTrade();
        return pill;
    }
}

/// <summary>丹方的一味料：品种 + 几单位（按该品种自己的单位计：束/份/枚）。</summary>
public sealed record PillIngredient(string Crop, long Units);

/// <summary>
/// 炼制【丹房 · 丹谱】规则参数——**配方数据自内容包读（content/recipes.yaml·pills，2026-12-25 架构拍板）**：
/// 加一方＝recipes.yaml 加一条＋跑测试；拍板流水见 YAML 头注。
/// 本 record 只持**角色绑定**（哪个层段角色是哪味丹——规则侧配置，值须与包内 product 名一致，
/// 由 StageWikiSyncTests 一致性测试校验）与定价参数。丹房九方：辟谷丹（口粮）＋凝元/固元（层段）
/// ＋筑基/九转金丹（门丹）＋培元丹（筑基期）＋引气丹（开脉）＋玄元丹（金丹期）＋补气丹（补气配符）。
/// 合炼守恒：丹蕴灵＝各味「单位数×单位含灵气」之和（加工不增不减——丹是包装，附加值在形态不在灵气）；
/// 丹价：蕴灵平价折石 × (1＋<see cref="PillMarkupPercent"/>)——高附加值（溢价默认 50%）。
/// </summary>
public sealed record AlchemyRules(
    string IgnitionPillName = "引气丹",  // 开脉丹（十拍：吐纳诀废止——修行之门；吃下即开脉）
    string RationPillName = "辟谷丹",
    string Tier1PillName = "凝元丹",
    string Tier2PillName = "固元丹",
    string FoundationPillName = "筑基丹",
    string FoundationLayerPillName = "培元丹",
    string CorePillName = "九转金丹",
    string QiReplenishPillName = "补气丹",  // 补气丹（绘符再拍：一符引灵 850＝一丹补气 850；全额补气不受层段折扣）
    int PillMarkupPercent = 50,
    int StoneSealedQi = 1)
{
    public static AlchemyRules Standard => new();

    /// <summary>丹方用料（按品种单位，自 content/recipes.yaml·pills 按 product 名查）；无此丹方返回空表。</summary>
    public IReadOnlyList<PillIngredient> IngredientsOf(string pillName)
        => ContentPack.Recipes.Pills
            .FirstOrDefault(p => p.Product == pillName)?.Ingredients
            .Select(i => new PillIngredient(i.Crop, i.Units)).ToArray()
           ?? Array.Empty<PillIngredient>();
}

/// <summary>
/// 修【修炼与破境】规则参数——**境界绑定自内容包读（content/realms.yaml，2026-12-25 二批并入）**：
/// 丹名（门丹/层丹对口）、寿元上限、门参数（窗口/限次/冷却/τ）、层段对口全在包里（换皮一处改
/// ——武道版境界/食药/资质全换）；本 record 只持**机制参数**（年息/消化期/层段折扣/门内败散）。
/// 天梯与对口见包：炼气 9 层（入二/三层口粮、入四~六层凝元丹、入七~九层固元丹）→ 筑基门（筑基丹）；
/// 筑基 3 层（入中/后期培元丹）→ 金丹门（九转金丹）；金丹 3 层封顶（小层不设段、圆满即人间至境）。
/// 灵根＝消化收率（定标挂炼化需求——需求÷倍率，不生不灭）；小层稳步成数在包 realms[].breakChance；
/// 破境延寿：寿元抬至新境上限（LifespanTicksFor）；寿尽坐化：全额归还天地（修·四）。
/// </summary>
public sealed record CultivationRules(
    int TicksPerYear = 12,
    long PillDigestTicks = 12,           // 丹炼化期：一年（服丹闭关——突破的时间瓶颈）
    long RawHerbDigestTicks = 24,        // 生药炼化期：两年（原料难化——慢且半损）
    long BeastLootDigestTicks = 24,      // 兽躯炼化期：两年（杀兽即吞——妖兽是行走的熟粮，全额但也要化）
    int TierDiscountPercent = 50)        // 层段折扣：境界每高一段对低阶药打对折
{
    public static CultivationRules Standard => new();

    /// <summary>realmIndex 对应的包境界（越界抛——金丹封顶境在包内，无门无段）。</summary>
    private static PackRealm RealmAt(int realmIndex)
        => realmIndex >= 0 && realmIndex < ContentPack.Realms.Realms.Count
            ? ContentPack.Realms.Realms[realmIndex]
            : throw new ArgumentOutOfRangeException(nameof(realmIndex), $"无此境位 {realmIndex}");

    /// <summary>本境末层门丹（炼气→筑基丹、筑基→九转金丹；金丹封顶无门返回 null）。</summary>
    public string? GatePillFor(int realmIndex) => RealmAt(realmIndex).Gate?.Pill;

    /// <summary>本境寿元上限（息＝包 lifespanYears × TicksPerYear）。</summary>
    public long LifespanTicksFor(int realmIndex) => RealmAt(realmIndex).LifespanYears * TicksPerYear;

    /// <summary>未来放出境界寿元预置（息）——元婴 1000 年（未入局）。</summary>
    public long FutureRealmLifespanTicks(int index)
        => ContentPack.Realms.FutureRealms[index].LifespanYears * TicksPerYear;

    /// <summary>本境门后衰减 τ（息——窗口外软沿：越窗每岁衰减，GateChanceOf 用）。</summary>
    public double GateTauTicksFor(int realmIndex)
        => (RealmAt(realmIndex).Gate?.TauYears ?? 0) * TicksPerYear;

    /// <summary>
    /// 层进对口来源（content/realms.yaml·stages——进入的层号 fromEnter~toEnter 匹配）：
    ///   • 练气入二/三层＝灵米/灵鱼肉/妖兽肉/辟谷丹（口粮：生食半损·入体半数；辟谷丹全额）；
    ///   • 入四~六层＝凝元丹；入七~九层＝固元丹；筑基入中/后期＝培元丹；
    ///   • 末层走门（门丹）、金丹小层不设段——返回 null＝不做层段对口气限制。
    /// 对口气按来源名记（Cultivator._pillQi），吃别的（青芜、错层丹等）不算。
    /// </summary>
    public IReadOnlyList<string>? LayerSourcesFor(int realmIndex, int layer)
    {
        var enter = layer + 2; // 进入的层号（1 起）：当前层索引 layer，目标层号＝layer+2
        var stage = RealmAt(realmIndex).Stages.FirstOrDefault(s => enter >= s.FromEnter && enter <= s.ToEnter);
        return stage is null ? null : stage.Sources;
    }

    /// <summary>
    /// 层进所需单一对口丹（stages 单源段即层丹——凝元/固元/培元）；口粮多源段与无段
    /// （末层走门、金丹小层）为 null。旧调用方/测试兼容保留。
    /// </summary>
    public string? LayerPillFor(int realmIndex, int layer)
    {
        var sources = LayerSourcesFor(realmIndex, layer);
        return sources is { Count: 1 } ? sources[0] : null;
    }
}

/// <summary>修·一 小层修炼的结果（同境之内稳步：掷败灵气不动，可再来）。</summary>
public enum CultivateResult
{
    /// <summary>炼化成、层进一。</summary>
    Advanced,
    /// <summary>攒的还不够本层需求（先去劳动）。</summary>
    NotFull,
    /// <summary>诀不在手（无诀不炼——攒满也不掷，灵气原地不动：散气不入脉）。</summary>
    NoIgnition, // 修行未启（十拍：未服引气丹——开脉靠药不靠诀，攒满也压不动层）
    /// <summary>末层已破满——再往上是门，走 Breakthrough。</summary>
    AtLastLayer,
    /// <summary>天梯之巅（金丹圆满即人间至境——再无层可破）。</summary>
    Capped,
    /// <summary>小层成数没掷中（92/85/75）——灵气分毫不动，原地再试。</summary>
    LayerChanceMissed,
    /// <summary>层进需对口来源（练气 1~3 层灵米/灵鱼肉/妖兽肉/辟谷丹；4-6 层凝元丹；7-9 层固元丹；筑基期培元丹）——对口气不足整层需求（每一缕皆须对口），攒满也不掷。</summary>
    NeedPill,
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
    /// <summary>对口门丹气不足（硬前置——门之需求每一缕皆须来自对应门丹；吃别的、普通灵气攒得再满也进不了门）。</summary>
    NoPill,
    /// <summary>一生限次已用尽（此生再无门）。</summary>
    OutOfAttempts,
    /// <summary>门后冷却未过（败者疗伤）。</summary>
    Cooldown,
    /// <summary>药力蕴藏未化（闭关中——含门丹在内任何蕴藏未化为可用灵气前不掷门；本息不掷、丹不退）。</summary>
    Retreating,
    /// <summary>金丹之上无境（人间至境——坐化是唯一出口）。</summary>
    Capped,
}
