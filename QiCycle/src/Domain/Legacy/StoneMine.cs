namespace QiCycle.Domain.Legacy;

/// <summary>
/// 灵石矿（② 万物·载体之仓储）——矿脉凝灵之处。
///
/// 矿里每枚灵石封灵恒定（标准成色，DESIGN.md 2.7）：凝石即「矿在按自己的节奏吸灵」
/// （钱包 → 矿藏，走账）；挖走即整枚易主（矿藏 → 修士持石，走易主账）。
/// 灵石不灭：凝出来多少枚，只能被修士<b>炼化</b>（碎石取灵）销去——
/// 枚数账（凝 − 炼 == 矿藏 + 修士持石）由此自洽。
/// </summary>
public sealed class StoneMine
{
    /// <summary>矿内现存灵石（枚）。</summary>
    public int Count { get; private set; }

    internal StoneMine(int seedCount) => Count = seedCount;

    /// <summary>矿脉凝出新石一枚（聚合根已自钱包划转封灵）。</summary>
    internal void CondenseOne() => Count++;

    /// <summary>修士挥镐：取走至多 n 枚，返回实取（矿空则 0）。</summary>
    internal int Take(int n)
    {
        var got = Math.Min(n, Count);
        Count -= got;
        return got;
    }
}
