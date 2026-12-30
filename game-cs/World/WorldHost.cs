#nullable enable
using System;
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
    internal Cultivator Player { get; private set; }
    private int _rebirthSeq;

    /// <summary>开局世界息（宿营推进的世界时钟·12 息＝一夜＝一「天」）。</summary>
    public long Tick => Session.Tick;
    public long Year => Tick / 12;

    public WorldHost(ulong seed = 7)
    {
        _sink = new StringWriter();
        Session = WildsSteadySim.WildsSimSession.Create(seed, fromZero: false, output: _sink);
        // v2 异步加载：预推分片由 GameShell._Process 驱动（每帧 120 息）——同步阻塞 → 流畅进度条
    }

    /// <summary>开局预推息数（台架标定·第 200 年丰水窗：钱包 120 万〔吃空-回血周期取丰水点——
    /// 吃空期资源冻结是世界的真实 hardship〕·丹架深水·生态成流）。</summary>
    private const long PreRunTicks = 2400;

    /// <summary>预推是否完成（完成前 GameShell 显示加载层）。</summary>
    public bool PreRunDone => PreRunAdvanced >= PreRunTicks;
    public long PreRunAdvanced { get; private set; }

    /// <summary>
    /// 推进一步预推（每帧调用）：市成立前推 12 息一步（等市）；市成后大步推进。
    /// 返回本步推进的息数。完成时自动降生玩家。
    /// </summary>
    public long PreRunStep()
    {
        if (PreRunDone) return 0;
        long step;
        if (Session.market == null && Session.Tick < 240)
            step = 12;   // 逐夜等市
        else
            step = Math.Min(120, PreRunTicks - PreRunAdvanced);   // 大步（每帧 120 息＝10 年）
        Session.StepTicks(step);
        PreRunAdvanced += step;
        if (PreRunDone)
            Player = World.BirthMortal("玩家·远来客", Home);
        return step;
    }

    /// <summary>预推进度（0~1）。</summary>
    public float PreRunProgress => (float)PreRunAdvanced / PreRunTicks;

    /// <summary>
    /// 远征（切片二·赶路一息）：BeginTick（世界演化——草长/兽来）→ 玩家回合（先手本息
    /// 新长成的草、新来窥地的兽）→ EndTick（众修行动收尾）。暂停世界里息间残渣全被
    /// 众修剥净——玩家行动必须入息内（「兽至一息窥地」的猎人窗口机制本就为此留的）。
    /// </summary>
    private string Excursion(Func<string> act)
    {
        if (!IsPlayerAlive) return DeadGuard();
        Session.BeginTick();
        var result = act();
        Session.EndTick();
        return result;
    }

    /// <summary>
    /// 野采卖钱（切片一主链路·远征一息）：猎林里对一株长成野粟交互——整株易主·满 100 缕
    /// 折一份「野粟」寄售上架（买家成交时全款归卖家——成交发生在宿营推进的夜里）。
    /// </summary>
    public string GatherAndConsignYeSu()
        => Excursion(() =>
        {
            if (Market == null) return "（无市时代——荒年自产自销，采草请走生食）";
            var herb = World.HerbsAt(Home).FirstOrDefault(h => h.Stored.Strands >= 100);
            if (herb == null) return "猎林里没有长成的野粟（幼草留着长——浅采留青）";
            var (gathered, units, _) = World.GatherHerbAndSell(Market, herb, Player);
            if (units <= 0)
                return $"采下一株（{gathered.Strands} 缕入体）——未满一份不成「野粟」，攒够再卖";
            return $"采下一株长成野粟：{units} 份寄售上架（含灵 {gathered.Strands} 缕·买家成交时 100 灵晶/份全归你）";
        });

    /// <summary>
    /// 宿营一夜：世界推 12 息——药力蕴藏、作物长熟、兽袭据点、NPC 干活、你的寄售可能成交。
    /// 返回「一夜之间发生了什么」（会话收集器新增内容＋自家小结）。
    /// </summary>
    public string Camp()
    {
        var stonesBefore = Player.LiquidStones;
        var qiBefore = IsPlayerAlive ? Player.Qi.Strands : 0;
        Session.StepTicks(12);
        var sb = new StringBuilder();
        sb.AppendLine($"── 宿营一夜（第 {Year} 年 · 世界息 {Tick}）──");
        if (!IsPlayerAlive)
        {
            sb.AppendLine($"  ⚠ 你没能熬过这一夜（兽袭择最弱·聚落互保亦未能救）——{DeathLine()}");
        }
        else
        {
            var sold = Player.LiquidStones - stonesBefore;
            if (sold > 0) sb.AppendLine($"  你的寄售成交：入账 {sold} 灵晶（货款分配表当笔全归卖家）");
            var digested = Player.Qi.Strands - qiBefore;
            if (digested > 0) sb.AppendLine($"  蕴藏到账：随身灵气 +{digested} 缕（杀兽即吞/服丹的炼化完成）");
            var yeSuLeft = Market?.GranaryUnitsOf(ChiefMarket.YeSuCrop) ?? 0;
            sb.AppendLine($"  你现有：{Player.LiquidStones} 灵晶 · 随身灵气 {Player.Qi.Strands} 缕 · 血气 {Player.BloodPower} · 野粟仓余 {yeSuLeft} 份");
        }
        sb.Append(DrainLog());
        return sb.ToString();
    }

    /// <summary>玩家生死（兽噬/夜袭致死走死则袋律——转世重开·世界不重置）。</summary>
    public bool IsPlayerAlive => World.Cultivators.Contains(Player);

    /// <summary>转世重开：新降生一位自由身修士（0 气 0 灵晶从野采再起——世界与账目照旧）。</summary>
    public string Rebirth()
    {
        Player = World.BirthMortal($"玩家·再来人{++_rebirthSeq}", Home);
        return $"转世：新降生「{Player.LedgerName}」（血气 {Player.BloodPower} · 0 灵晶——从野采再起）";
    }

    /// <summary>猎林兽情（远征一息·a 档表现：兽在账上——给情报再决策，打不打由玩家定）。</summary>
    public string BeastReport()
        => Excursion(() =>
        {
            var beasts = World.BeastsAt(Home).OrderBy(b => b.Stored.Strands).ToList();
            if (beasts.Count == 0) return "猎林静悄悄——游兽未至（每 20 息来一头）";
            var power = World.StrengthOf(Player);
            var verdict = power >= beasts[0].Stored.Strands
                ? $"**打得过**（战力 {power} ≥ 最弱兽蕴灵 {beasts[0].Stored.Strands}）"
                : $"**打不过**（战力 {power} < 最弱兽蕴灵 {beasts[0].Stored.Strands}）——强攻有性命之危（兽噬走死则袋律）";
            return $"猎林兽情：{beasts.Count} 头游兽（蕴灵 {string.Join("/", beasts.Select(b => b.Stored.Strands))}）· {verdict}"
                + $" · 你的战力 {power}（随身灵气 {Player.Qi.Strands}＋血气 {Player.BloodPower}）";
        });

    /// <summary>
    /// 猎杀最弱兽（远征一息·胜负只看实力）：兽胜＝噬人（随身打包成储物袋落回猎林——死则袋律：
    /// 先到先得·消散归钱包）；人胜＝杀兽即吞（蕴藏炼化）＋按物种掉落表分解兽料入体。
    /// </summary>
    public string HuntWeakest()
        => Excursion(() =>
        {
            var beasts = World.BeastsAt(Home).OrderBy(b => b.Stored.Strands).ToList();
            if (beasts.Count == 0) return "猎林无兽可猎";
            var target = beasts[0];
            var qiBefore = Player.Qi.Strands;
            var alive = World.HuntBeast(target, Player);
            if (!alive)
                return $"你扑向 {target.Stored.Strands} 缕蕴灵的游兽——反被噬！{DeathLine()}";
            var materials = Player.Qi.Strands - qiBefore; // 分解兽料入体（杀兽即吞的蕴藏另在炼化中）
            return $"猎杀成功：{target.Stored.Strands} 缕游兽毙于你手——杀兽即吞（蕴藏炼化·宿营推进中到账）"
                + (materials > 0 ? $"＋分解兽料入体 +{materials} 缕" : "（皮包骨——无整料可拆）");
        });

    /// <summary>买血气丹淬体（炼体是改造不是吸收：丹力归天·血气即刻上涨·不蕴藏不入灵气账）。</summary>
    public string BuyAndEatBloodQi()
    {
        if (!IsPlayerAlive) return DeadGuard();
        if (Market == null) return "（无市时代——无处买丹）";
        var pill = Market.BuyPill(Player, AlchemyRules.BloodQiPillName);
        if (pill == null) return "坊市无血气丹在架（或灵晶不足）";
        var (_, wasted) = World.EatPill(Player, pill);
        return $"服下血气丹：血气 {Player.BloodPower}（丹力 {wasted.Strands} 缕归天——淬的是肉身不是气脉）";
    }

    /// <summary>买口粮丹服下（对口丹全额——蕴藏 12 息，宿营推进中到账）。</summary>
    public string BuyAndEatRationPill()
    {
        if (!IsPlayerAlive) return DeadGuard();
        if (Market == null) return "（无市时代——无处买丹）";
        var pill = Market.BuyPill(Player, AlchemyRules.Standard.RationPillName);
        if (pill == null) return "坊市无口粮丹在架（或灵晶不足）";
        var (_, wasted) = World.EatPill(Player, pill);
        return $"服下{pill.Name}：蕴藏 {pill.Qi.Strands} 缕（12 息炼化——宿营推进中到账·损耗归天 {wasted.Strands} 缕）";
    }

    private static string DeadGuard() => "你已身死——「转世重开」再来（世界照旧运转·你的袋已落原地）";

    private static string DeathLine()
        => "你身死道消——随身打包成储物袋落回猎林（死则袋律：先到先得·消散归钱包）。转世重开即再入轮回";

    /// <summary>定点采草（远征一息·对着账上那一株——整株易主·满 100 缕折一份寄售）。</summary>
    public string GatherHerb(WildsCarrier herb)
        => Excursion(() =>
        {
            if (Market == null) return "（无市时代——采草请自食）";
            var (gathered, units, _) = World.GatherHerbAndSell(Market, herb, Player);
            if (units <= 0)
                return $"采下一株（{gathered.Strands} 缕入体）——未满一份不成「野粟」，攒够再卖";
            return $"采下长成野粟：{units} 份寄售上架（含灵 {gathered.Strands} 缕·买家成交时 100 灵晶/份全归你）";
        });

    /// <summary>定点猎兽（远征一息·对着账上那头——胜负只看实力·兽胜＝噬人走死则袋律）。</summary>
    public string HuntBeast(WildsCarrier beast)
        => Excursion(() =>
        {
            var qiBefore = Player.Qi.Strands;
            var alive = World.HuntBeast(beast, Player);
            if (!alive)
                return $"你扑向 {beast.Stored.Strands} 缕蕴灵的游兽——反被噬！{DeathLine()}";
            var materials = Player.Qi.Strands - qiBefore;
            return $"猎杀成功：{beast.Stored.Strands} 缕游兽毙于你手——杀兽即吞（蕴藏炼化·宿营推进中到账）"
                + (materials > 0 ? $"＋分解兽料入体 +{materials} 缕" : "（皮包骨——无整料可拆）");
        });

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
