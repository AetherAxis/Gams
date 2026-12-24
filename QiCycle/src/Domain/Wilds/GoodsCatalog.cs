namespace QiCycle.Domain.Wilds;

/// <summary>货品两大部类：原始材料（种/采/挖/猎出来的）与加工成品（炼/画/铸/制出来的）。</summary>
public enum GoodKind
{
    Raw,
    Processed,
}

/// <summary>
/// 货品品种单位：每个品种有**自己的单位**，并标明一个单位含多少灵气、品阶、部类与族。
/// 交易只按品种单位谈量（几株/几朵/几枚/几块/几张/几瓶/几粒/几柄/几面/几份），不再用灵气当货品数量单位。
/// </summary>
public sealed record GoodUnit(
    string Crop, string Unit, long QiPerUnit, int Grade = 0,
    GoodKind Kind = GoodKind.Raw, string Family = "药材")
{
    /// <summary>按域内平价（一枚灵石含灵气 1）折：一单位值多少灵石（单位含灵气即灵石数）。</summary>
    public double ParityStonesPerUnit => QiPerUnit;

    public override string ToString() => $"{Crop}（{Family}·{Grade}阶·1{Unit}含灵气{QiPerUnit}）";
}

/// <summary>
/// 世界局货品单位表（2026-12-24 拍板「每个品种有自己单位、单位含灵气不同；不同等级用不同丹、不同材料」
/// 及「品种除了原始材料，还有加工后的，比如丹药、灵符、仙剑」「挖矿除了灵石还有铁矿等炼器材料；
/// 灵符除了符纸还有兽皮；妖兽材料可炼法器；多加一些法器」）：
///   • 原料部类（Raw）：
///       - 药材（六品）：碧穗参 1 株 100 → 垂柳芝 1 朵 150 → 寒泉莲 1 朵 200 →
///         赤阳果 1 枚 300 → 紫髓芝 1 株 450 → 玉髓莲 1 朵 600；杂货 1 份 100；
///       - 矿石（矿脉副产）：铁矿石 块 60／灵铁矿 块 120／赤铜矿 块 180／玄银矿 块 300／星陨铁 块 600；
///       - 符材：符纸 张 50／灵竹 节 100／朱砂 份 120／灵墨 锭 150；
///       - 兽材（猎兽所得）：妖兽皮 张 150／兽骨 根 120／妖兽血 瓶 100／妖筋 条 180／
///         火狐皮 张 240／蛟龙皮 张 480／妖丹 枚 600。
///   • 成品部类（Processed）：
///       - 丹药（按粒）：凝元丹 100／固元丹 250／筑基丹 450／九转金丹 1350（回气丹与凝元丹重叠且无人用，已剃除）；
///       - 灵符（按张）：聚灵符 900／护身符 1200／破煞符 1800／天雷符 2400——**储能消耗品**
///         （2026-12-24 重拍：符含灵气＝符身＋绘符引灵[天地直取]，用符做功归天、不是被吸收的）；
///       - 符笔（按支·550·一阶）：绘符之器，耐 24 画磨废归天（百工方造——灵墨/朱砂/妖筋/妖兽血各一）；
///       - 仙剑（按柄）：青锋剑 600／流光剑 1200／太虚仙剑 2400／诛仙剑 4800；
///       - 法器（各样单位）：护心镜 面 600／缚妖索 条 900／镇魂铃 枚 1200／玄光镜 面 1500／
///         混元伞 把 1800／乾坤鼎 尊 3000／万魂幡 杆 2400（鬼修本命法器——杀人摄魂，见 SoulRules）。
/// 所有买卖、挂单、寄售、合炼取料都先折成单位，再按单位含灵气入灵气账；原料与成品同用一套单位交易口径。
/// </summary>
public static class GoodCatalog
{
    // ── 原料·药材（六品，单位各不相同：株/朵/枚，单位含灵气随品阶递增）──
    public static readonly GoodUnit BiSuiShen = new("碧穗参", "株", 100, 1, GoodKind.Raw, "药材");
    public static readonly GoodUnit ChuiLiuZhi = new("垂柳芝", "朵", 150, 2, GoodKind.Raw, "药材");
    public static readonly GoodUnit HanQuanLian = new("寒泉莲", "朵", 200, 3, GoodKind.Raw, "药材");
    public static readonly GoodUnit ChiYangGuo = new("赤阳果", "枚", 300, 4, GoodKind.Raw, "药材");
    public static readonly GoodUnit ZiSuiZhi = new("紫髓芝", "株", 450, 5, GoodKind.Raw, "药材");
    public static readonly GoodUnit YuSuiLian = new("玉髓莲", "朵", 600, 6, GoodKind.Raw, "药材");
    public static readonly GoodUnit Misc = new(ChiefMarket.MiscCrop, "份", 100, 0, GoodKind.Raw, "杂货");

    // ── 原料·矿石（挖矿所得，炼器/铸仙剑/制法器之料；灵石另作货币不入货品表）──
    public static readonly GoodUnit IronOre = new("铁矿石", "块", 60, 0, GoodKind.Raw, "矿石");
    public static readonly GoodUnit SpiritIronOre = new("灵铁矿", "块", 120, 1, GoodKind.Raw, "矿石");
    public static readonly GoodUnit RedCopperOre = new("赤铜矿", "块", 180, 2, GoodKind.Raw, "矿石");
    public static readonly GoodUnit MysticSilverOre = new("玄银矿", "块", 300, 3, GoodKind.Raw, "矿石");
    public static readonly GoodUnit StarIron = new("星陨铁", "块", 600, 5, GoodKind.Raw, "矿石");

    // ── 原料·符材（画灵符之料：纸符路线用符纸/灵竹/朱砂/灵墨；兽皮符路线用妖兽皮/兽血）──
    public static readonly GoodUnit TalismanPaper = new("符纸", "张", 50, 0, GoodKind.Raw, "符材");
    public static readonly GoodUnit SpiritBamboo = new("灵竹", "节", 100, 1, GoodKind.Raw, "符材");
    public static readonly GoodUnit Cinnabar = new("朱砂", "份", 120, 2, GoodKind.Raw, "符材");
    public static readonly GoodUnit SpiritInk = new("灵墨", "锭", 150, 2, GoodKind.Raw, "符材");

    // ── 原料·兽材（猎兽所得：兽皮画符、兽骨/妖筋/妖丹炼法器）──
    public static readonly GoodUnit BeastHide = new("妖兽皮", "张", 150, 1, GoodKind.Raw, "兽材");
    public static readonly GoodUnit BeastBone = new("兽骨", "根", 120, 1, GoodKind.Raw, "兽材");
    public static readonly GoodUnit BeastBlood = new("妖兽血", "瓶", 100, 1, GoodKind.Raw, "兽材");
    public static readonly GoodUnit BeastSinew = new("妖筋", "条", 180, 2, GoodKind.Raw, "兽材");
    public static readonly GoodUnit FoxHide = new("火狐皮", "张", 240, 3, GoodKind.Raw, "兽材");
    public static readonly GoodUnit FloodDragonHide = new("蛟龙皮", "张", 480, 4, GoodKind.Raw, "兽材");
    public static readonly GoodUnit DemonCore = new("妖丹", "枚", 600, 5, GoodKind.Raw, "兽材");

    // ── 成品·丹药（按粒，炼出来的；回气丹无人用，已剃除）──
    public static readonly GoodUnit NingYuanPill = new("凝元丹", "粒", 100, 1, GoodKind.Processed, "丹药");
    public static readonly GoodUnit GuYuanPill = new("固元丹", "粒", 250, 2, GoodKind.Processed, "丹药");
    public static readonly GoodUnit ZhuJiPill = new("筑基丹", "粒", 450, 3, GoodKind.Processed, "丹药");
    public static readonly GoodUnit JiuZhuanPill = new("九转金丹", "粒", 1350, 4, GoodKind.Processed, "丹药");

    // ── 成品·灵符（按张，画出来的：纸符/兽皮符皆归此族）——储能消耗品，不是被吸收的：
    //    符含灵气＝符身（纸/皮自带）＋绘符引灵（天地钱包直取），用符做功归天、符身报废（见 TalismanRules）──
    public static readonly GoodUnit JuLingTalisman = new("聚灵符", "张", 900, 1, GoodKind.Processed, "灵符");
    public static readonly GoodUnit HuShenTalisman = new("护身符", "张", 1200, 2, GoodKind.Processed, "灵符");
    public static readonly GoodUnit PoShaTalisman = new("破煞符", "张", 1800, 3, GoodKind.Processed, "灵符");
    public static readonly GoodUnit TianLeiTalisman = new("天雷符", "张", 2400, 4, GoodKind.Processed, "灵符");

    // ── 成品·符笔（按支，百工方造的绘符之器：耐 24 画，磨废灵气归天）──
    public static readonly GoodUnit SpiritBrush = new("符笔", "支", 550, 1, GoodKind.Processed, "符材");

    // ── 成品·仙剑（按柄，铸出来的）──
    public static readonly GoodUnit QingFengSword = new("青锋剑", "柄", 600, 1, GoodKind.Processed, "仙剑");
    public static readonly GoodUnit LiuGuangSword = new("流光剑", "柄", 1200, 2, GoodKind.Processed, "仙剑");
    public static readonly GoodUnit TaiXuSword = new("太虚仙剑", "柄", 2400, 3, GoodKind.Processed, "仙剑");
    public static readonly GoodUnit ZhuXianSword = new("诛仙剑", "柄", 4800, 4, GoodKind.Processed, "仙剑");

    // ── 成品·法器（护身/困敌/镇魂/照妖/防身/炼丹，各有单位）──
    public static readonly GoodUnit HeartMirror = new("护心镜", "面", 600, 1, GoodKind.Processed, "法器");
    public static readonly GoodUnit DemonRope = new("缚妖索", "条", 900, 2, GoodKind.Processed, "法器");
    public static readonly GoodUnit SoulBell = new("镇魂铃", "枚", 1200, 2, GoodKind.Processed, "法器");
    public static readonly GoodUnit MysticLightMirror = new("玄光镜", "面", 1500, 3, GoodKind.Processed, "法器");
    public static readonly GoodUnit ChaosUmbrella = new("混元伞", "把", 1800, 3, GoodKind.Processed, "法器");
    public static readonly GoodUnit QianKunCauldron = new("乾坤鼎", "尊", 3000, 4, GoodKind.Processed, "法器");
    public static readonly GoodUnit SoulBanner = new("万魂幡", "杆", 2400, 4, GoodKind.Processed, "法器");

    /// <summary>六味药材按品阶排列（不含杂货）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Herbs = new[]
    {
        BiSuiShen, ChuiLiuZhi, HanQuanLian, ChiYangGuo, ZiSuiZhi, YuSuiLian,
    };

    /// <summary>矿石（挖矿副产，炼器/铸剑/制法器之料）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Ores = new[]
    {
        IronOre, SpiritIronOre, RedCopperOre, MysticSilverOre, StarIron,
    };

    /// <summary>符材（画灵符之料）。</summary>
    public static readonly IReadOnlyList<GoodUnit> TalismanMaterials = new[]
    {
        TalismanPaper, SpiritBamboo, Cinnabar, SpiritInk,
    };

    /// <summary>兽材（猎兽所得，画符/炼法器之料）。</summary>
    public static readonly IReadOnlyList<GoodUnit> BeastMaterials = new[]
    {
        BeastHide, BeastBone, BeastBlood, BeastSinew, FoxHide, FloodDragonHide, DemonCore,
    };

    /// <summary>丹药成品（按粒）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Pills = new[]
    {
        NingYuanPill, GuYuanPill, ZhuJiPill, JiuZhuanPill,
    };

    /// <summary>灵符成品（按张——储能消耗品）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Talismans = new[]
    {
        JuLingTalisman, HuShenTalisman, PoShaTalisman, TianLeiTalisman,
    };

    /// <summary>仙剑成品（按柄）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Swords = new[]
    {
        QingFengSword, LiuGuangSword, TaiXuSword, ZhuXianSword,
    };

    /// <summary>法器成品（护身/困敌/镇魂/照妖/防身/炼丹/摄魂）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Artifacts = new[]
    {
        HeartMirror, DemonRope, SoulBell, MysticLightMirror, ChaosUmbrella, QianKunCauldron, SoulBanner,
    };

    /// <summary>生食/市仓原料（六味药材＋杂货）——仓与生食只看这一部，不把矿石、符材、兽材、成品当生药吃。</summary>
    public static readonly IReadOnlyList<GoodUnit> Edible = new[]
    {
        BiSuiShen, ChuiLiuZhi, HanQuanLian, ChiYangGuo, ZiSuiZhi, YuSuiLian, Misc,
    };

    /// <summary>原料部类（药材＋杂货＋矿石＋符材＋兽材）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Raw = Herbs.Concat(new[] { Misc })
        .Concat(Ores).Concat(TalismanMaterials).Concat(BeastMaterials).ToArray();

    /// <summary>成品部类（丹药＋灵符＋仙剑＋法器＋符笔）。</summary>
    public static readonly IReadOnlyList<GoodUnit> Processed = Pills.Concat(Talismans)
        .Concat(new[] { SpiritBrush }).Concat(Swords).Concat(Artifacts).ToArray();

    /// <summary>全部品种（原料＋成品）——遍历单位表、按品种分簿用。</summary>
    public static readonly IReadOnlyList<GoodUnit> All = Raw.Concat(Processed).ToArray();

    private static readonly Dictionary<string, GoodUnit> ByCrop = All.ToDictionary(u => u.Crop);

    /// <summary>按品种取单位；未登记品种按「份、每份含灵气 100、原料杂项」兜底（兼容测试品种）。</summary>
    public static GoodUnit Of(string crop)
        => ByCrop.TryGetValue(crop, out var spec) ? spec : new GoodUnit(crop, "份", 100, 0, GoodKind.Raw, "杂项");

    /// <summary>若干单位折合含灵气（内部记账口径）。</summary>
    public static long QiFor(string crop, long units)
        => checked(units * Of(crop).QiPerUnit);

    /// <summary>含灵气折合单位（仅整单位交易；余数留在卖家/仓里不参与成交）。</summary>
    public static long UnitsIn(string crop, long qi)
        => qi / Of(crop).QiPerUnit;

    /// <summary>单位含灵气折域内平价灵石（1 石＝100 灵气）。</summary>
    public static double ParityStonesPerUnit(string crop)
        => Of(crop).ParityStonesPerUnit;
}
