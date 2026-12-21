namespace QiCycle.Domain.Common;

/// <summary>
/// 灵气（缕）——此界唯一通证（DESIGN.md 〇）。
///
/// 值对象：不可变、按值相等。账面以整数缕计——**分毫不差**：
/// 吐纳速率里的小数由灵药各自的余数累加器承接（见 SpiritHerb），
/// 账本里永远只有整数。守恒恒等式的核验因此是精确的 <c>== 0</c>，
/// 不是浮点噪声级的「约等于零」。
///
/// 约定：余额（钱包、蕴灵、修为）不得为负；负值只出现在误差与差值的中间计算里，
/// 那些地方直接用 <see langword="long"/>，不装进本类型。
/// </summary>
public readonly record struct Qi(long Strands)
{
    /// <summary>每缕的百万分之一（定点小数的分度）。</summary>
    public const long MicroPerStrand = 1_000_000;

    public static readonly Qi Zero = new(0);

    public static Qi Of(long strands) => new(strands);

    public bool IsZero => Strands == 0;
    public bool IsPositive => Strands > 0;

    public static Qi operator +(Qi a, Qi b) => new(a.Strands + b.Strands);
    public static Qi operator -(Qi a, Qi b) => new(a.Strands - b.Strands);

    public static bool operator <(Qi a, Qi b) => a.Strands < b.Strands;
    public static bool operator >(Qi a, Qi b) => a.Strands > b.Strands;
    public static bool operator <=(Qi a, Qi b) => a.Strands <= b.Strands;
    public static bool operator >=(Qi a, Qi b) => a.Strands >= b.Strands;

    /// <summary>取两者中较小者（封顶、限额用）。</summary>
    public static Qi Min(Qi a, Qi b) => a.Strands <= b.Strands ? a : b;

    /// <summary>按中文习惯缩写（万/亿），仅供报表。</summary>
    public override string ToString()
    {
        if (Strands < 10_000) return Strands.ToString();
        if (Strands < 100_000_000)
        {
            var v = Strands / 10_000.0;
            return v < 10.0 ? $"{v:F2}万" : $"{v:F1}万";
        }
        return $"{Strands / 100_000_000.0:F2}亿";
    }
}
