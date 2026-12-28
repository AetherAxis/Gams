using QiCycle.Domain.Common;

namespace QiCycle.Domain.Audit;

/// <summary>
/// 两条恒等式的核验结果（DESIGN.md 〇 / 2.4）：
///
/// <c>钱包恒等式：立账之盘 == 钱包余额 + Σ灵药蕴灵 + Σ妖兽蕴灵 + 矿藏封灵
///                              + Σ修士持有（灵气 + 修为 + 持灵晶封灵）</c>
/// <c>灵晶枚数账：凝 − 炼 == 矿藏 + 修士持灵晶（灵晶不灭，唯炼化可销——物数账，防凭空生灭）</c>
///
/// 两个误差都从实体状态独立重算（不走任何累计数），整数账下合法取值只有零。
/// 任何非零都是绕过账本入口的账洞。
/// </summary>
public sealed record AuditResult(
    long Tick,
    string RegionName,
    Qi Total,              // 立账之盘（永不变）
    Qi WalletBalance,      // ① 创世钱包余额
    Qi HerbHoldings,       // ② 灵药蕴灵合计
    int HerbCount,         // 在田株数
    int SaturatedHerbs,    // 熟株数（蕴灵已到上限）
    Qi MaxHerbStored,      // 单株蕴灵之最（不得超上限）
    Qi BeastHoldings,      // ② 妖兽蕴灵合计
    int BeastCount,        // 在林头数
    int MineStones,        // ② 矿藏灵晶（枚）
    int MortalStones,      // ③ 修士持灵晶（枚）
    int MarketStones,      // ③ 坊市灵晶库存（枚——库房修士的钱箱）
    Qi MarketGranary,      // ③ 坊市粮仓（收购的药材灵气）
    Qi MortalHoldings,     // ③ 修士持有（灵气 + 修为 + 持灵晶封灵）
    Qi MortalInvested,     // 其中的已炼修为（锁仓部分）
    int CultivatorCount,   // 在册村民修士数（不含游方修士）
    long Error,            // 钱包恒等式误差——必须为 0
    long StoneCountError,  // 灵晶枚数账误差——必须为 0
    bool WithinCaps,       // 各载体名额与上限皆不越
    long DrawnTotal,       // 累计转账（钱包出）
    long DepositedTotal)   // 累计归还（钱包入：枯亡 + 坐化 + 溃散）
{
    public bool Passed => Error == 0 && StoneCountError == 0 && WithinCaps;

    /// <summary>浓度（余额占盘比）——万物长势的负反馈输入。</summary>
    public double Concentration => Total.Strands > 0
        ? (double)WalletBalance.Strands / Total.Strands
        : 0.0;

    public override string ToString()
        => $"[{Tick,6}] 盘{Total} = 钱包{WalletBalance} + 灵田{HerbHoldings}（{HerbCount}株）"
           + $" + 妖兽{BeastHoldings}（{BeastCount}头） + 矿{MineStones}灵晶"
           + $" + 修士{MortalHoldings}（{CultivatorCount}人·修为{MortalInvested}·持灵晶{MortalStones}）"
           + $"  误差 {Error}/{StoneCountError}";
}
