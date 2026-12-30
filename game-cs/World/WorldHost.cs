#nullable enable
using System.IO;
using System.Linq;
using System.Text;
using QiCycle.Application.Sim;
using QiCycle.Domain.Mortals;
using QiCycle.Domain.Wilds;

namespace Gams.CsGame.World;

/// <summary>
/// 世界宿主（切片一·2026-12-30·docs/design/game-side/00-player-world-binding.md）——
/// 持 WildsSteadySim 会话驱动，落实拍板的 tick 策略：**玩家在场＝不推 tick（暂停）；
/// 宿营＝StepTicks(12)（一夜一「天」）**。玩家＝世界里的普通修士（BirthMortal 入册·
/// 不占代理席位——代理只驱席位持有者，玩家自由身）；全部动作走 QiCycle 公共 API——
/// 与 NPC 同一套规则，「换打法不改账」。会话打印走 StringWriter 收集器（宿营后当
/// 「一夜之间发生了什么」的传闻流呈现——a 档表现层的事件通道之一）。
/// </summary>
public sealed class WorldHost
{
    private const string Home = "聚居地";
    private readonly StringWriter _sink;
    internal WildsSteadySim.WildsSimSession Session { get; }
    internal WildsWorld World => Session.world;
    internal ChiefMarket? Market => Session.market;
    internal Cultivator Player { get; }

    /// <summary>开局世界息（宿营推进的世界时钟·12 息＝一夜＝一「天」）。</summary>
    public long Tick => Session.Tick;
    public long Year => Tick / 12;

    public WorldHost(ulong seed = 7)
    {
        _sink = new StringWriter();
        Session = WildsSteadySim.WildsSimSession.Create(seed, fromZero: false, output: _sink);
        // 开局口径：世界已运转至坊市开张（立市前无市可卖——预推至 market 就绪·上限 20 年，
        // 预推期的涌现叙事留在收集器里当开场播报）
        var guard = 0;
        while (Session.market == null && Session.Tick < 240 && guard++ < 20)
            Session.StepTicks(12);
        Player = World.BirthMortal("玩家·远来客", Home);
    }

    /// <summary>
    /// 野采卖钱（切片一主链路）：猎林里对一株长成野粟交互——整株易主·满 100 缕折一份
    /// 「野粟」寄售上架（买家成交时全款归卖家——成交发生在宿营推进的夜里）。
    /// 返回操作播报。
    /// </summary>
    public string GatherAndConsignYeSu()
    {
        if (Market == null) return "（无市时代——荒年自产自销，采草请走生食）";
        var herb = World.HerbsAt(Home).FirstOrDefault(h => h.Stored.Strands >= 100);
        if (herb == null) return "猎林里没有长成的野粟（幼草留着长——浅采留青）";
        var (gathered, units, paid) = World.GatherHerbAndSell(Market, herb, Player);
        if (units <= 0)
            return $"采下一株（{gathered.Strands} 缕入体）——未满一份不成「野粟」，攒够再卖";
        return $"采下一株长成野粟：{units} 份寄售上架（含灵 {gathered.Strands} 缕·买家成交时 100 灵晶/份全归你）";
    }

    /// <summary>
    /// 宿营一夜：世界推 12 息——药力蕴藏、作物长熟、兽袭据点、NPC 干活、你的寄售可能成交。
    /// 返回「一夜之间发生了什么」（会话收集器新增内容＋自家小结）。
    /// </summary>
    public string Camp()
    {
        var stonesBefore = Player.LiquidStones;
        Session.StepTicks(12);
        var sb = new StringBuilder();
        sb.AppendLine($"── 宿营一夜（第 {Year} 年 · 世界息 {Tick}）──");
        var sold = Player.LiquidStones - stonesBefore;
        if (sold > 0) sb.AppendLine($"  你的寄售成交：入账 {sold} 灵晶（货款分配表当笔全归卖家）");
        var yeSuLeft = Market?.GranaryUnitsOf(ChiefMarket.YeSuCrop) ?? 0;
        sb.AppendLine($"  你现有：{Player.LiquidStones} 灵晶 · 随身灵气 {Player.Qi.Strands} 缕 · 野粟仓余 {yeSuLeft} 份");
        sb.Append(DrainLog());
        return sb.ToString();
    }

    /// <summary>世界核账（玩家侧随时可验——恒等式分毫不差）。</summary>
    public string AuditLine()
        => $"恒等误差 {World.Audit().IdentityError}（任意时刻：立账之盘 == 钱包＋全部载体＋全部修士）";

    /// <summary>取出会话收集器里攒下的世界播报（窗计/势力涌现/夺市——a 档表现层的事件通道）。</summary>
    public string DrainLog()
    {
        var text = _sink.ToString();
        _sink.GetStringBuilder().Clear();
        return text.Length == 0 ? "" : text.TrimEnd() + "\n";
    }

    /// <summary>开场播报（预推期的世界叙事——立市涌现等）。</summary>
    public string OpeningLog()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"你来到聚居地（第 {Year} 年 · {World.Cultivators.Count} 位修士在世）"
            + (Market != null ? " · 坊市已开张" : " · 尚无坊市（荒年自产自销）"));
        sb.Append(DrainLog());
        return sb.ToString();
    }
}
