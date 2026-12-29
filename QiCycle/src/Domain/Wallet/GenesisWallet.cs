using QiCycle.Domain.Common;

namespace QiCycle.Domain.Wallet;

/// <summary>
/// ① 创世钱包——天地自己的灵气账户（<b>一个账户、一个余额</b>——v12 曾按区立账，
/// 2026-12-26 单世界裁定后一世界一钱包，未再分账）。
///
/// 开局即全额（立账之盘），草木自它吸灵、枯亡向它归还；没有「锁着的/放出的」
/// 之分，无铸币、无销毁。余额的变更只有 <see cref="Withdraw"/>/<see cref="Receive"/>
/// 两个 internal 入口，且<b>只能由聚合根 Region 调用</b>——一切灵气转移由此被
/// 逼进账本双入口（DESIGN.md 2.3：转移规则总表里没有第三条路）。
///
/// 余额不为负是钱包的不变量； Withdraw 会被调用方（聚合根）按余额截断。
/// </summary>
public sealed class GenesisWallet
{
    public Qi Balance { get; private set; }

    internal GenesisWallet(Qi initial) => Balance = initial;

    /// <summary>钱包 → 万物/修士（由聚合根调用；调用方保证 amount ≤ Balance）。</summary>
    internal void Withdraw(Qi amount) => Balance -= amount;

    /// <summary>万物/修士 → 钱包（归还——灵气回家）。</summary>
    internal void Receive(Qi amount) => Balance += amount;
}
