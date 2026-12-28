namespace QiCycle.Domain.Wilds;

using QiCycle.Content;

/// <summary>货品两大部类：原始材料（种/采/挖/猎出来的）与加工成品（炼/画/铸/组装出来的）。</summary>
public enum GoodKind
{
    Raw,
    Processed,
}

/// <summary>
/// 货品品种单位：每个品种有**自己的单位**，并标明一个单位含多少灵气、品阶、部类与族。
/// 交易只按品种单位谈量（几束/几份/几块/几瓶/几条/几粒/几张/几杆/几面/几座/几柄/几支），不再用灵气当货品数量单位。
/// </summary>
/// <summary>
/// 货品单位行：名/单位/单位含灵气/品阶（定价档）/**段位 Tier**（服务段下界——T0 凡人·T1 练气初·
/// T2 练气中·T3 练气后·T4 筑基·T5 金丹，2026-12-26 拍板·配方对齐律用）。
/// </summary>
public sealed record GoodUnit(
    string Crop, string Unit, long QiPerUnit, int Grade = 0,
    GoodKind Kind = GoodKind.Raw, string Family = "兽材", int Tier = 0)
{
    /// <summary>按域内平价（一枚灵晶含灵气 1）折：一单位值多少灵晶（单位含灵气即灵晶数）。</summary>
    public double ParityStonesPerUnit => QiPerUnit;

    public override string ToString() => $"{Crop}（{Family}·T{Tier}·1{Unit}含灵气{QiPerUnit}）";
}

/// <summary>
/// 世界局货品单位表——**内容包加载（content/goods.yaml＝唯一正本，2026-12-25 架构拍板）**：
/// 原三份手工镜像（DESIGN.md 附录A / 本表硬编码 / wiki goods.ts）并一份 YAML；
/// 加一味＝content/goods.yaml 加一条＋跑测试，拍板流水见 YAML 头注（只此一份）。
/// 字段按稳定英文 ID 从包加载（本类公共 API 与引用点不变）；分组集合：family/kind 派生
/// ＋显式规则组（edible＝生食/市仓扫描范围、fish_pond＝鱼泽所出）——组员在包 groups 段。
/// 所有买卖、挂单、寄售、合炼取料都先折成单位，再按单位含灵气入灵气账；原料与成品同用一套单位交易口径。
/// </summary>
public static class GoodCatalog
{
    // ── 原料·药材（药田·一田一味·人工培育——六味灵药）──
    public static readonly GoodUnit BiSuiShen = Pack("bi_sui_shen");
    public static readonly GoodUnit ChuiLiuZhi = Pack("chui_liu_zhi");
    public static readonly GoodUnit HanQuanLian = Pack("han_quan_lian");
    public static readonly GoodUnit ChiYangGuo = Pack("chi_yang_guo");
    public static readonly GoodUnit ZiSuiZhi = Pack("zi_sui_zhi");
    public static readonly GoodUnit YuSuiLian = Pack("yu_sui_lian");

    // ── 原料·谷米（灵田第一作物灵稻之实——秋收入仓即灵米）──
    public static readonly GoodUnit Rice = Pack("rice");

    // ── 原料·鱼鲜（兽栏侧鱼泽·家养灵鱼分解之肉——鱼骨＝兽骨不另立味；野鱼不分解）──
    public static readonly GoodUnit FishMeat = Pack("fish_meat");

    // ── 原料·兽肉（妖兽自动分解之肉——野生必出；生食半损，练气 1~3 层对口「丹」四味之一）──
    public static readonly GoodUnit BeastMeat = Pack("beast_meat");

    // ── 原料·兽材（妖兽自动分解——血/筋/皮/妖丹为野生诸味；兽骨为鱼泽人工味）──
    // 妖丹跟兽走（2026-12-26 拍板）：按兽段四味（荒狼T1/火狐T2/铁背猪T3/蛟龙T4），段随兽。
    public static readonly GoodUnit BeastBlood = Pack("beast_blood");
    public static readonly GoodUnit BeastSinew = Pack("beast_sinew");
    public static readonly GoodUnit FoxHide = Pack("fox_hide");
    public static readonly GoodUnit IronBoarHide = Pack("iron_boar_hide");
    public static readonly GoodUnit FloodDragonHide = Pack("flood_dragon_hide");
    public static readonly GoodUnit DemonCoreT1 = Pack("demon_core_t1");
    public static readonly GoodUnit DemonCoreT2 = Pack("demon_core_t2");
    public static readonly GoodUnit DemonCoreT3 = Pack("demon_core_t3");
    public static readonly GoodUnit DemonCoreT4 = Pack("demon_core_t4");
    public static readonly GoodUnit BeastBone = Pack("beast_bone");

    // ── 原料·矿石（挖矿所得，炼器/铸剑/制阵之料；灵晶另作货币不入货品表）──
    public static readonly GoodUnit IronOre = Pack("iron_ore");
    public static readonly GoodUnit SpiritIronOre = Pack("spirit_iron_ore");
    public static readonly GoodUnit RedCopperOre = Pack("red_copper_ore");
    public static readonly GoodUnit MysticSilverOre = Pack("mystic_silver_ore");

    // ── 原料·野草（野粟·旷野自生·冷启动活路整株易主折卖——货品目录在册）──
    public static readonly GoodUnit YeSu = Pack("ye_su");

    // ── 成品·丹药（按粒——口粮丹＋层段/门丹六方）──
    public static readonly GoodUnit RationPill = Pack("ration_pill");
    public static readonly GoodUnit NingYuanPill = Pack("ning_yuan_pill");
    public static readonly GoodUnit GuYuanPill = Pack("gu_yuan_pill");
    public static readonly GoodUnit PoZhangPill = Pack("po_zhang_pill");
    public static readonly GoodUnit ZhuJiPill = Pack("zhu_ji_pill");
    public static readonly GoodUnit PeiYuanPill = Pack("pei_yuan_pill");
    public static readonly GoodUnit JieJinPill = Pack("jie_jin_pill");

    // ── 成品·符笔（按支·绘符之器：净方妖筋一条；一支终身可用，不磨废——笔认主，主亡笔灭）──
    public static readonly GoodUnit SpiritBrush = Pack("spirit_brush");

    // ── 成品·仙剑（按柄——仙剑首品·攻击之器）──
    public static readonly GoodUnit QingFengSword = Pack("qing_feng_sword");

    // ── 成品·灵符（按张——储能消耗品：符含灵气＝引灵自绘符人自身灵气引出，见 TalismanRules）──
    public static readonly GoodUnit FireBallTalisman = Pack("fire_ball_talisman");

    // ── 成品·阵法（阵旗/阵盘为布阵之料，护山阵/聚灵阵为组装之阵——工艺在器坊、归属在布阵）──
    public static readonly GoodUnit FormationFlag = Pack("formation_flag");
    public static readonly GoodUnit FormationPlate = Pack("formation_plate");
    public static readonly GoodUnit MountainGuardArray = Pack("mountain_guard_array");
    public static readonly GoodUnit SpiritGatherArray = Pack("spirit_gather_array");
    public static readonly GoodUnit MistArray = Pack("mist_array");
    public static readonly GoodUnit TrapArray = Pack("trap_array");

    // ── 成品·法器（万魂幡——捕魂载体：劫修持幡摄魂炼魂）──
    public static readonly GoodUnit SoulBanner = Pack("soul_banner");

    // ═══ 集合（全部直接从内容包派生——2026-12-25 修：原由本类字段硬编码组合，
    //     新味（如玄元丹）无字段进不了表——「加一味＝YAML 加一条」须集合也走包序）═══

    private static GoodUnit ToUnit(PackGood g)
        => new(g.Name, g.Unit, g.Qi, g.Grade,
            g.Kind.Equals("processed", StringComparison.OrdinalIgnoreCase) ? GoodKind.Processed : GoodKind.Raw,
            g.Family, g.Tier);

    /// <summary>全部品种（包序——加一味＝YAML 加一条即入此表，无需字段）；遍历单位表、按品种分簿用。</summary>
    public static readonly IReadOnlyList<GoodUnit> All =
        ContentPack.Goods.Goods.Select(ToUnit).ToArray();

    /// <summary>原料部类（包内 kind＝raw——药材＋谷米＋鱼鲜＋兽肉＋兽材＋矿石＋野草）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Raw =
        All.Where(u => u.Kind == GoodKind.Raw).ToArray();

    /// <summary>成品部类（包内 kind＝processed——丹药＋符笔＋仙剑＋灵符＋阵法＋法器）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Processed =
        All.Where(u => u.Kind == GoodKind.Processed).ToArray();

    /// <summary>野生分解兽材（妖兽自动分解——包内 source wild 的兽材族＋兽肉族：血/肉/筋/诸皮/妖丹T1~T4，猎获轮出；兽骨归鱼泽人工线）。</summary>
    public static readonly IReadOnlyList<GoodUnit> BeastMaterials =
        ContentPack.Goods.Goods
            .Where(g => g.Source == "wild" && (g.Family == "兽材" || g.Family == "兽肉"))
            .Select(ToUnit).ToArray();

    /// <summary>鱼泽所出（兽栏侧鱼泽·家养灵鱼分解——灵鱼肉与鱼骨＝兽骨，人工两味；组员在包 groups.fish_pond）。</summary>
    public static readonly IReadOnlyList<GoodUnit> FishPondGoods =
        ContentPack.Group("fish_pond").Select(id => ToUnit(ContentPack.Good(id))).ToArray();

    /// <summary>矿石（挖矿副产，炼器/铸剑/制阵之料——包内 family 矿石）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Ores =
        All.Where(u => u.Family == "矿石").ToArray();

    /// <summary>药材（六味灵药·包内 family 药材·按品阶排列）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Herbs =
        All.Where(u => u.Family == "药材").ToArray();

    /// <summary>野生灵药（source=wild 的药材：九叶凝神芝/龙纹血参——旷野深处妖兽守护·野药采集位轮出；
    /// 加一味野生药＝goods.yaml 加条（source: wild）即入此单）。</summary>
    public static readonly IReadOnlyList<GoodUnit> WildHerbs =
        ContentPack.Goods.Goods
            .Where(g => g.Family == "药材" && g.Source == "wild")
            .Select(ToUnit).ToArray();

    /// <summary>丹药成品（按粒——包内 family 丹药：口粮/层丹/门丹，含玄元丹）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Pills =
        All.Where(u => u.Family == "丹药").ToArray();

    /// <summary>灵符成品（按张——储能消耗品·包内 family 灵符）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Talismans =
        All.Where(u => u.Family == "灵符").ToArray();

    /// <summary>仙剑成品（按柄——包内 family 仙剑）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Swords =
        All.Where(u => u.Family == "仙剑").ToArray();

    /// <summary>阵法成品（阵材＋组装之阵——布阵章陈列·包内 family 阵法）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Formations =
        All.Where(u => u.Family == "阵法").ToArray();

    /// <summary>法器成品（万魂幡——劫修持幡摄魂炼魂·包内 family 法器）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Artifacts =
        All.Where(u => u.Family == "法器").ToArray();

    /// <summary>生食/市仓原料（灵米＋灵鱼肉＋妖兽肉＋野粟〔野草〕）——仓与生食只看这一部，不把矿石、兽材、灵药、成品当生粮吃；组员在包 groups.edible。</summary>
    public static readonly IReadOnlyList<GoodUnit> Edible =
        ContentPack.Group("edible").Select(id => ToUnit(ContentPack.Good(id))).ToArray();

    /// <summary>
    /// 主粮作物（灵稻之实——灵田缺省作物/辟谷丹底粮·2026-12-26 拍板「丹名/作物统一配置」）：
    /// 自包派生＝goods.yaml 里 id=rice 的货品名（稳定英文 ID 定锚·改 name 一处全生效）。
    /// </summary>
    public static string StapleCrop => Rice.Crop;

    private static readonly Dictionary<string, GoodUnit> ByCrop = All.ToDictionary(u => u.Crop);

    /// <summary>按稳定 ID 从内容包装配一个货品单位（id→GoodUnit；缺味抛错）。</summary>
    private static GoodUnit Pack(string id) => ToUnit(ContentPack.Good(id));

    /// <summary>按品种取单位；未登记品种按「份、每份含灵气 100、未登记原料」兜底（兼容测试品种）。</summary>
    public static GoodUnit Of(string crop)
        => ByCrop.TryGetValue(crop, out var spec) ? spec : new GoodUnit(crop, "份", 100, 0, GoodKind.Raw, "未登记");

    /// <summary>若干单位折合含灵气（内部记账口径）。</summary>
    public static long QiFor(string crop, long units)
        => checked(units * Of(crop).QiPerUnit);

    /// <summary>含灵气折合单位（仅整单位交易；余数留在卖家/仓里不参与成交）。</summary>
    public static long UnitsIn(string crop, long qi)
        => qi / Of(crop).QiPerUnit;

    /// <summary>单位含灵气折域内平价灵晶（1 灵晶＝1 灵气）。</summary>
    public static double ParityStonesPerUnit(string crop)
        => Of(crop).ParityStonesPerUnit;
}
