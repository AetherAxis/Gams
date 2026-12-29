using QiCycle.Domain.Common;
using QiCycle.Domain.Wallet;

namespace QiCycle.Domain.Accounting;

/// <summary>
/// 载体/设施吸灵原语——「自创世钱包抽取」的唯一钳口（R2·2026-12-29：原五处逐息吸灵
/// 〔野草慢吸/来兽入账/栏中灵兽/鱼泽灵鱼/野钓野鱼〕＋田/矿收成抽取＋栏饲料，八处同型
/// 实现合一）。
///
/// 分配规则（DESIGN 卷二·环境竞争）：**先到先得＋底线保护区**——
/// 给额＝min(想要, 容量余位, 钱包余额−底线)；同一息内先抽者先得，栏/泽以底线
/// （WalletFloorForIntake·「兽先饿田后荒」）让出荒年优先权。同一 seed 逐位确定性复现。
/// 逐位行为与各原实现相同（R2 合一零变）。
/// </summary>
public static class QiIntake
{
    /// <summary>
    /// 钱包 → 储位：钳三闸后抽灵并落「转账」账。返回实抽额（<see cref="Qi.Zero"/>＝没抽：
    /// 闸住、钱包空或余额触底）。储位的增长由调用方施加（herb.Grow / FishStored += …
    /// ——各储位形状不同，钳口只管钱包侧）。
    /// </summary>
    /// <param name="want">本息想吸入的缕数。</param>
    /// <param name="room">储位容量余位（缕）；无容量约束传 <see cref="long.MaxValue"/>。</param>
    /// <param name="walletFloor">钱包底线（荒年保护区——余额低于此数不吸；缺省 0＝无底线）。</param>
    public static Qi DrawCapped(GenesisWallet wallet, Ledger ledger, long tick, string subject,
        long want, long room, long walletFloor = 0)
    {
        if (want <= 0 || room <= 0) return Qi.Zero;
        var avail = Math.Max(0, wallet.Balance.Strands - walletFloor);
        var give = Math.Min(Math.Min(want, room), avail);
        if (give <= 0) return Qi.Zero;
        wallet.Withdraw(Qi.Of(give));
        ledger.RecordDraw(tick, subject, Qi.Of(give));
        return Qi.Of(give);
    }
}
