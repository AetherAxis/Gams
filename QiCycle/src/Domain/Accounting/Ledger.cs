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
/// </summary>
public sealed class Ledger
{
    public const int Window = 256;

    private readonly List<JournalEntry> _entries = new();

    /// <summary>累计转账（钱包 → 万物/修士，Draw 双入口之出）。</summary>
    public long DrawnTotal { get; private set; }

    /// <summary>累计归还（万物/修士 → 钱包，Deposit 双入口之入：枯亡＋坐化＋溃散）。</summary>
    public long DepositedTotal { get; private set; }

    /// <summary>累计炼化（修士账户内：灵气 → 修为；不动钱包）。</summary>
    public long RefinedTotal { get; private set; }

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

    /// <summary>钱包入账（科目「溃散」——突破失败四成归还）。</summary>
    internal void RecordDissipate(long tick, string who, Qi amount)
    {
        DepositedTotal += amount.Strands;
        Push(new JournalEntry(tick, "溃散", who, "钱包", amount));
    }

    /// <summary>钱包入账（科目「阵亡」——战争死者的尸解归还：兽与修士皆全额，无战利品）。</summary>
    internal void RecordWarReturn(long tick, string who, Qi amount)
    {
        DepositedTotal += amount.Strands;
        Push(new JournalEntry(tick, "阵亡", who, "钱包", amount));
    }

    /// <summary>修士账户内转移（科目「炼化」——突破成功：灵气 → 修为，不动钱包）。</summary>
    internal void RecordRefine(long tick, string who, Qi amount)
    {
        RefinedTotal += amount.Strands;
        Push(new JournalEntry(tick, "炼化", who + "灵气", who + "修为", amount));
    }

    /// <summary>修士账户内转移（科目「碎灵晶」——捏碎灵晶引出封灵：持灵晶 → 灵气，
    /// 不动钱包也不动持有总数——只有枚数账在动）。</summary>
    internal void RecordCrush(long tick, string who, Qi amount)
        => Push(new JournalEntry(tick, "碎灵晶", who + "灵晶", who, amount));

    /// <summary>内部转账（不动钱包，只记流水——万物/修士之间的易主）。</summary>
    internal void RecordTransfer(long tick, string from, string to, Qi amount)
        => Push(new JournalEntry(tick, "易主", from, to, amount));

    /// <summary>跨区走账（科目「徙出」——封顶上行/游方离乡：修为随身，本区记出项）。
    /// 纯流水——不动钱包（灵气不出本区），累计数在 Region 的跨区项上。</summary>
    internal void RecordEmigrate(long tick, string who, string toRegion, Qi amount)
        => Push(new JournalEntry(tick, "徙出", who, "→" + toRegion, amount));

    /// <summary>跨区走账（科目「徙入」——新修士入册：随身的修为即本区进项）。</summary>
    internal void RecordImmigrate(long tick, string fromRegion, string who, Qi amount)
        => Push(new JournalEntry(tick, "徙入", "←" + fromRegion, who, amount));

    /// <summary>跨区走账（科目「商运」——v18 有对价：药上行、灵晶货款下行，两笔皆平价对价）。</summary>
    internal void RecordCaravan(long tick, string from, string to, Qi amount)
        => Push(new JournalEntry(tick, "商运", from, to, amount));

    /// <summary>跨区走账（科目「保护费」——v18 实物化：药、兽、灵晶以货之名逐级上行，
    /// 入上级坊市粮仓与库存；纯转移，不添一缕灵气）。</summary>
    internal void RecordLevy(long tick, string from, string to, Qi amount)
        => Push(new JournalEntry(tick, "保护费", from, to, amount));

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
        RefinedTotal = 0;
    }
}
