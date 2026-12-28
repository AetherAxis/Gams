namespace QiCycle.Domain.Wilds;

/// <summary>
/// 阵法律（2026-12-25 拍板修正「阵法你理解成跟炼器一样呗。买好阵法可以自己布。
/// 但是阵法做出来是专门的阵法师的失败帐的」）：
///   • 阵法与炼器同型——阵法师把阵旗/阵盘合炼成阵（阵旗/阵盘仍由器坊合炼，上成品架）；
///   • 每个阵各自记失败账（按人按阵名，同丹/器手艺律；实际所需＝基础 mastery−阵门已掌握阵数〔floor 0〕；
///     基础败数护山阵/聚灵阵各 4 败——方能成阵）；失败料废归天，成阵上成品架；
///   • 阵是成品：买家自成品架买下阵后可自行布置（另嵌阵眼灵晶做功归天）。
/// </summary>
public static class ArrayRules
{
    public const string SpiritGatherArrayName = "聚灵阵";
    public const string GuardArrayName = "护山阵";
    public const string MistArrayName = "迷雾阵";
    public const string TrapArrayName = "困兽阵";
    public const string SanCaiArrayName = "三才防御阵";
    public const string FlagName = "阵旗";
    public const string PlateName = "阵盘";

    public static bool IsArray(string arrayName)
        => arrayName is SpiritGatherArrayName or GuardArrayName or MistArrayName or TrapArrayName or SanCaiArrayName;

    /// <summary>阵眼灵晶（枚）——聚灵阵 2、护山阵 3、迷雾阵 2、困兽阵 2、三才防御阵 4（布阵时嵌眼，运阵做功归天）。</summary>
    public static int EyeStonesOf(string arrayName) => arrayName switch
    {
        SpiritGatherArrayName => 2,
        GuardArrayName => 3,
        MistArrayName => 2,
        TrapArrayName => 2,
        SanCaiArrayName => 4,
        _ => 0,
    };

    /// <summary>成阵工费（灵晶）＝成品价−阵材平价（同炼器工费口径：聚灵阵 714、护山阵 966）。</summary>
    public static int CraftFeeOf(string arrayName)
    {
        var recipe = CraftCatalog.Of(arrayName);
        if (recipe == null || !IsArray(arrayName)) return 0;
        var price = CraftCatalog.PriceOf(recipe, GoodCatalog.QiFor(arrayName, 1));
        var rawCost = (int)GoodCatalog.QiFor(arrayName, 1);
        return Math.Max(0, price - rawCost);
    }
}
