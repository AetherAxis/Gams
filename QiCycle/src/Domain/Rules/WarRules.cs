namespace QiCycle.Domain.Rules;

/// <summary>
/// 战争规则（阶梯五·五——兽潮与内战：灵气回流的强制泵）。
///
/// 循环的暗病有二：妖兽无人猎则冻在蕴灵上限成<b>死期存款</b>（DESIGN.md 六）、
/// 修为是修士身上的<b>锁仓大坑</b>（DESIGN.md 2.2）——灵气离开钱包，却迟迟回不了家。
/// 战争是天地自己的泄洪阀：林压淤满则<b>兽潮</b>下山，妖兽与修士以命相搏；
/// 饥馑淤积则修士<b>内战</b>，资源相争、汰弱存强。败者阵亡，精气<b>全额尸解归还
/// 创世钱包</b>（科目「阵亡」单列）——战争不是猎杀，胜者赢得的只是活着，
/// 没有战利品。禁用即无战争之局（阶梯一~五：随机流不动）。
/// </summary>
public sealed record WarRules(
    long TidePressureTicks,    // 兽潮压力阈值（饱和妖兽·息累计：林压淤满则潮起）
    long FaminePressureTicks)  // 内战压力阈值（荒田饥饿·人·息累计：饥馑淤满则内斗）
{
    /// <summary>战争在局（false = 无战争之局）。阈值即开关：任一机制推到
    /// <see cref="long.MaxValue"/> 即单独关停该机制（外科对照局常用——如只验内战不验兽潮）。</summary>
    public bool Enabled => TidePressureTicks < long.MaxValue || FaminePressureTicks < long.MaxValue;

    /// <summary>无战争之局（阶梯一~五）。</summary>
    public static WarRules Disabled => new(long.MaxValue, long.MaxValue);
}
