using QiCycle.Domain.Common;

namespace QiCycle.Domain.Audit;

/// <summary>
/// 钱包恒等式核验结果（DESIGN.md 〇）：
/// <c>立账之盘 == 钱包余额 + ②万物持有（灵药蕴灵） + ③修士持有（体内灵气）</c>。
///
/// <see cref="Error"/> 从实体状态独立重算（不走任何累计数），
/// 整数账下它的合法取值只有一个：<b>零</b>。任何非零都意味着有人绕过了
/// 账本双入口——不是误差，是账洞。
/// </summary>
public sealed record AuditResult(
    long Tick,
    string RegionName,
    Qi Total,              // 立账之盘（永不变）
    Qi WalletBalance,      // ① 创世钱包余额
    Qi HerbHoldings,       // ② 万物持有（灵药蕴灵合计）
    int HerbCount,         // 在田株数
    int SaturatedHerbs,    // 熟株数（蕴灵已到上限）
    Qi MaxHerbStored,      // 单株蕴灵之最（不得超上限）
    Qi MortalHoldings,     // ③ 修士持有（随身灵气 + 已炼修为）
    Qi MortalInvested,     // 其中的已炼修为（锁仓部分）
    int CultivatorCount,   // 在册修士数
    long Error,            // 恒等式误差——必须为 0
    bool WithinCaps,       // 株数≤名额、单株≤上限、修士≤人口上限
    long DrawnTotal,       // 累计转账（钱包出）
    long DepositedTotal)   // 累计归还（钱包入：枯亡 + 坐化 + 溃散）
{
    public bool Passed => Error == 0 && WithinCaps;

    /// <summary>浓度（余额占盘比）——万物长势的负反馈输入。</summary>
    public double Concentration => Total.Strands > 0
        ? (double)WalletBalance.Strands / Total.Strands
        : 0.0;

    public override string ToString()
        => $"[{Tick,6}] 盘{Total} = 钱包{WalletBalance} + 灵田{HerbHoldings}（{HerbCount}株·熟{SaturatedHerbs}）"
           + $" + 修士{MortalHoldings}（{CultivatorCount}人·修为{MortalInvested}）  误差 {Error}";
}
