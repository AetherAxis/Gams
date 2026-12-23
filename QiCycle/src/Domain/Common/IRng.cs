namespace QiCycle.Domain.Common;

/// <summary>
/// 天机骰——领域对随机的唯一抽象（统一语言：掷寿限、抖生发节律）。
///
/// 具体实现由外部注入（Application 层的确定性种子实现）。
/// 领域不关心种子与流，只管掷——同一局共用同一条流，
/// <b>调用次序就是账的次序</b>（与旧 EconLab 同一条纪律）。
/// </summary>
public interface IRng
{
    /// <summary>掷一个 [0,1) 均匀实数。</summary>
    double NextDouble();

    /// <summary>掷一个 [min,max) 均匀实数。</summary>
    double NextRange(double min, double max);

    /// <summary>掷一个 [min,max] 闭区间整数。</summary>
    long NextLong(long min, long max);
}
