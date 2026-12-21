namespace QiCycle.Domain.Rules;

/// <summary>
/// v13「灵气争夺」三品总表（DESIGN.md 2.11 第 6 条）的账上实义：
/// 品阶不是价格魔法，而是载体吸灵上限的倍数（下品 ×1 / 中品 ×2 / 上品 ×3）。
/// 灵石不设品阶（每枚恒封灵 100）；原料灵物在坊市按封灵量平价折算，只有加工成品才有附加值。
/// </summary>
public static class GradeRules
{
    public const int Low = 0;
    public const int Mid = 1;
    public const int High = 2;

    public static int Clamp(int grade) => Math.Clamp(grade, 0, 2);

    /// <summary>品阶倍数：1 / 2 / 3（矿脉凝速与矿容同乘此倍）。</summary>
    public static int Multiplier(int grade) => Clamp(grade) + 1;

    /// <summary>灵植 / 灵兽 / 妖兽蕴灵上限：下 1000 · 中 2000 · 上 3000。</summary>
    public static readonly long[] CarrierCaps = { 1_000, 2_000, 3_000 };

    /// <summary>灵稻蕴灵上限：下 800 · 中 1600 · 上 2400。</summary>
    public static readonly long[] RiceCaps = { 800, 1_600, 2_400 };

    /// <summary>灵鱼蕴灵上限：下 400 · 中 800 · 上 1200。</summary>
    public static readonly long[] FishCaps = { 400, 800, 1_200 };

    public static long CarrierCap(int grade) => CarrierCaps[Clamp(grade)];
    public static long RiceCap(int grade) => RiceCaps[Clamp(grade)];
    public static long FishCap(int grade) => FishCaps[Clamp(grade)];

    /// <summary>野外灵兽狩猎/捕兽陨落风险（百分比）：下品 10% · 中品 25% · 上品 50%。</summary>
    public static readonly int[] HuntDeathPercent = { 10, 25, 50 };
    public static int HuntDeathRiskPercent(int grade) => HuntDeathPercent[Clamp(grade)];
}
