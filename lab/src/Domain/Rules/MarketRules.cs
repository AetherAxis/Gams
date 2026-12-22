namespace QiCycle.Domain.Rules;

/// <summary>
/// 坊市规则（阶梯五——DESIGN.md 2.7/数值总表：开张「村中另有 2 名修士」· 商运 30 息一枚
/// · 坊市软线 300 枚 · 存药回流单次至多 200 · 平价收药按封灵 100 折算）。
///
/// 坊市是<b>修士</b>（DESIGN.md 2.2/2.7）：只持有、从不吸收，专职做中转站（库房）——
/// 灵石库存与粮仓都计入③修士持有。开张不是系统给的：演化开局货架空空，
/// 库存全靠商队从矿上一枚枚运来。禁用即无市可赶。
/// </summary>
public sealed record MarketRules(
    int OpenThreshold,          // 演化开张：村中修士数到此即成集市（另有 2 名修士）
    double HaulEvery,           // 商队运石节律（息/枚期望）
    double HaulJitter,          // 商队运石抖动（×[1−j, 1+j]）
    int StockSoftLine,          // 坊市库存软线（枚：低于才来抢运）
    long ReliefCapStrands,      // 存药回流单次上限（缕——田荒时村民领粮）
    double TradeEvery,          // 游方修士赶集节律（息/次期望）
    double TradeJitter,         // 赶集节律抖动（×[1−j, 1+j]）
    int SellBatchMax,           // 一趟至多整株售予（株）
    long GrainSoftLine = 300)   // 粮仓出货软线（缕——v18 纯消费者层级：软线之上才是可上市余粮，口粮留镇）
{
    /// <summary>坊市在局（false = 无市可赶——阶梯一~四）。</summary>
    public bool Enabled => OpenThreshold < int.MaxValue;

    /// <summary>无市之局。</summary>
    public static MarketRules Disabled => new(int.MaxValue, 30.0, 0.3, 300, 200, 50.0, 0.3, 5);
}
