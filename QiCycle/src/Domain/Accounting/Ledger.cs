using QiCycle.Domain.Common;

namespace QiCycle.Domain.Accounting;

/// <summary>账本流水：一笔灵气转移的落款（息 · 科目 · 来源 · 去向 · 数额）。</summary>
public readonly record struct JournalEntry(long Tick, string Op, string From, string To, Qi Amount)
{
    public override string ToString()
        => $"[{Tick,6}] {Op} {From} → {To} {Amount}";
}

/// <summary>
/// 账本（流水册）——三分类之间一切转移的落款处。
///
/// 钱包的收支（Draw/Deposit 双入口）自动记账；万物与修士之间的内部转账
/// 只记流水不动钱包余额。流水只留最近 <see cref="Window"/> 笔（滚动窗口，
/// 链上浏览器风格），但双入口的累计数从不清零——吞吐与归还的总账由此核。
/// 活科目四类：转账（RecordDraw）/归还（RecordDeposit）/碎灵晶（RecordCrush）/易主
/// （RecordTransfer）——旧阶梯世界的跨区四科目与阵亡/溃散/炼化科目已随
/// v18 上行交易废除与 2026-12-26 单世界裁定移除（R4 清理·2026-12-29）。
/// </summary>
public sealed class Ledger
{
    public const int Window = 256;

    private readonly List<JournalEntry> _entries = new();

    /// <summary>累计转账（钱包 → 万物/修士，Draw 双入口之出）。</summary>
    public long DrawnTotal { get; private set; }

    /// <summary>累计归还（万物/修士 → 钱包，Deposit 双入口之入：枯亡＋坐化＋溃散）。</summary>
    public long DepositedTotal { get; private set; }

    public IReadOnlyList<JournalEntry> Entries => _entries;

    /// <summary>钱包出账（科目「转账」）。</summary>
    internal void RecordDraw(long tick, string who, Qi amount)
    {
        DrawnTotal += amount.Strands;
        Push(new JournalEntry(tick, "转账", "钱包", who, amount));
    }

    /// <summary>钱包入账（科目「归还」——枯亡/坐化）。</summary>
    internal void RecordDeposit(long tick, string who, Qi amount)
    {
        DepositedTotal += amount.Strands;
        Push(new JournalEntry(tick, "归还", who, "钱包", amount));
    }

    /// <summary>修士账户内转移（科目「碎灵晶」——捏碎灵晶引出封灵：持灵晶 → 灵气，
    /// 不动钱包也不动持有总数——只有枚数账在动）。</summary>
    internal void RecordCrush(long tick, string who, Qi amount)
        => Push(new JournalEntry(tick, "碎灵晶", who + "灵晶", who, amount));

    /// <summary>内部转账（不动钱包，只记流水——万物/修士之间的易主）。</summary>
    internal void RecordTransfer(long tick, string from, string to, Qi amount)
        => Push(new JournalEntry(tick, "易主", from, to, amount));

    private void Push(JournalEntry entry)
    {
        _entries.Add(entry);
        if (_entries.Count > Window) _entries.RemoveAt(0);
    }

    internal void Reset()
    {
        _entries.Clear();
        DrawnTotal = 0;
        DepositedTotal = 0;
    }
}
