#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using QiCycle.Application.Sim;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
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

    // v7 存档：种子＋玩家行动日志——世界由种子完全确定，按序重放即还原（确定性重放存档）
    private readonly List<SaveCommand> _commands = new();
    private List<SaveCommand>? _replay;
    private bool _replaying;
    private bool _replayDone;

    /// <summary>世界种子（存档正本）。</summary>
    public ulong Seed { get; }

    /// <summary>已记录的玩家行动（存档内容）。</summary>
    public IReadOnlyList<SaveCommand> Commands => _commands;

    /// <summary>待重放（读档恢复中）。</summary>
    public bool HasPendingReplay => _replay != null && !_replayDone;

    /// <summary>开局世界息（宿营推进的世界时钟·12 息＝一夜＝一「天」）。</summary>
    public long Tick => Session.Tick;
    public long Year => Tick / 12;

    public WorldHost(ulong seed = 7)
    {
        Seed = seed;
        _sink = new StringWriter();
        Session = WildsSteadySim.WildsSimSession.Create(seed, fromZero: false, output: _sink);
        // v2 异步加载：预推分片由 GameShell._Process 驱动（每帧 120 息）——同步阻塞 → 流畅进度条
    }

    /// <summary>读档构造：种子建世界，预推完成后调用 <see cref="ReplayPending"/> 重放行动日志。</summary>
    public WorldHost(SaveData save) : this(save.Seed)
    {
        AttachReplay(save);
    }

    /// <summary>
    /// 给尚未推演完/尚未玩过的世界挂上读档行动日志（后台预热世界同种子时直接复用，免重复预推）。
    /// 仅在 Commands 为空时调用（全新预热世界）。
    /// </summary>
    public void AttachReplay(SaveData save)
    {
        var history = save.Commands ?? new();
        _commands.Clear();
        foreach (var c in history)
            _commands.Add(new SaveCommand { Op = c.Op, A = c.A, S = c.S });
        _replay = history.Select(c => new SaveCommand { Op = c.Op, A = c.A, S = c.S }).ToList();
    }

    /// <summary>当前状态打包成存档。</summary>
    public SaveData BuildSave() => new()
    {
        Version = SaveSystem.CurrentVersion,
        Seed = Seed,
        Year = Year,
        Tick = Tick,
        Commands = _commands.Select(c => new SaveCommand { Op = c.Op, A = c.A, S = c.S }).ToList(),
    };

    /// <summary>
    /// 开局预推息数：220 息（第 18 年·约 2 秒）——第 6 年立市、三社皆已涌现（第 6/13/17 年）、
    /// 25/30 田有主、丹架成形；且停在世界仍有一头游兽（蕴灵 1100）的息，荒野可见妖兽；
    /// 原 240 息（第 20 年）停息世界兽栏为空（众修每息把来兽剥净）→ 荒野看不到妖兽。
    /// （旧口径为第 200 年 2400 息——预演约 80 秒，玩家反馈「新游戏卡/为何不直接进去」，
    /// 2026-12-30 缩为 220 息；要改此常量须 bump SaveSystem.CurrentVersion。）
    /// </summary>
    private const long PreRunTicks = 220;

    /// <summary>预推目标息数（存档/自检核对用）。</summary>
    public long PreRunTargetTicks => PreRunTicks;

    /// <summary>预推是否完成（完成前 GameShell 显示加载层）。后台预推线程完成后置 true（含玩家已降生）。</summary>
    public bool PreRunDone => Volatile.Read(ref _preRunReady);
    private bool _preRunReady;
    private long _preRunAdvanced;
    public long PreRunAdvanced => Interlocked.Read(ref _preRunAdvanced);

    /// <summary>后台预推线程是否已失败（异常信息见 PreRunError）。</summary>
    public Exception? PreRunError { get; private set; }

    /// <summary>预推是否正在后台线程运行。</summary>
    public bool PreRunRunning { get; private set; }

    /// <summary>预推目标年份（220 息 ≈ 第 18 年）。</summary>
    public int PreRunTargetYear => (int)(PreRunTicks / 12);

    /// <summary>预推当前推到的年份（线程安全，供加载层显示）。</summary>
    public int PreRunYear => (int)(PreRunAdvanced / 12);

    /// <summary>预推期坊市是否已开张（线程安全快照）。</summary>
    public bool PreRunMarketOpen => _preRunMarketOpen;
    private volatile bool _preRunMarketOpen;

    /// <summary>
    /// 推进一步预推：市成立前推 12 息一步（等市）；市成后大步推进。
    /// 返回本步推进的息数。完成时自动降生玩家。
    /// 同步循环（自检/无头）与 <see cref="StartPreRunBackground"/> 共用；只允许单线程驱动。
    /// </summary>
    public long PreRunStep()
    {
        if (PreRunDone) return 0;
        var advanced = PreRunAdvanced;
        long step;
        if (Session.market == null && Session.Tick < 240)
            step = 12;   // 逐夜等市
        else
            step = Math.Min(120, PreRunTicks - advanced);   // 大步（每帧 120 息＝10 年）
        Session.StepTicks(step);
        Interlocked.Exchange(ref _preRunAdvanced, advanced + step);
        _preRunMarketOpen = Session.market != null;
        if (advanced + step >= PreRunTicks)
        {
            Player = World.BirthMortal("玩家·远来客", Home);
            Volatile.Write(ref _preRunReady, true);   // 最后置位：UI 看到 true 时 Player 必已就绪
        }
        return step;
    }

    /// <summary>
    /// 在后台线程跑完整预推（不阻塞 UI 帧——加载层进度条平滑滚动、不卡顿）。
    /// 预推期间不要从其它线程访问 Worlds；完成后由 UI 线程接管（volatile 写提供可见性）。
    /// </summary>
    public void StartPreRunBackground()
    {
        if (PreRunRunning || PreRunDone) return;
        PreRunRunning = true;
        var task = new System.Threading.Tasks.Task(() =>
        {
            try
            {
                while (!PreRunDone) PreRunStep();
            }
            catch (Exception ex)
            {
                PreRunError = ex;
                Volatile.Write(ref _preRunReady, true);   // 解除等待；调用方检查 PreRunError
            }
            finally
            {
                PreRunRunning = false;
            }
        }, System.Threading.Tasks.TaskCreationOptions.LongRunning);
        task.Start();
    }

    /// <summary>预推进度（0~1）。</summary>
    public float PreRunProgress => (float)PreRunAdvanced / PreRunTicks;

    // ══════════ v7 存档：行动日志记录与重放 ══════════

    private void Rec(string op, long a = 0, string s = "")
    {
        if (_replaying) return;
        _commands.Add(new SaveCommand { Op = op, A = a, S = s });
    }

    private static long IndexOfCarrier(IReadOnlyList<WildsCarrier> list, WildsCarrier target)
    {
        for (var i = 0; i < list.Count; i++) if (ReferenceEquals(list[i], target)) return i;
        return -1;
    }

    private long IndexOfPlot(FarmPlot plot)
    {
        for (var i = 0; i < Plots.Count; i++) if (ReferenceEquals(Plots[i], plot)) return i;
        return -1;
    }

    private FarmPlot? PlotAt(long i) => i >= 0 && i < Plots.Count ? Plots[(int)i] : null;

    private Cultivator? BySerial(string s)
        => long.TryParse(s, out var serial) ? World.Cultivators.FirstOrDefault(m => m.Id.Serial == serial) : null;

    /// <summary>
    /// 读档重放：预推完成后按序把行动日志重放一遍（回放期不再记录）。
    /// 返回一条摘要（读档日志用）。
    /// </summary>
    public string ReplayPending()
    {
        if (_replay == null || _replayDone) return "";
        var pending = _replay;
        _replaying = true;
        var count = 0;
        try
        {
            foreach (var cmd in pending) { Apply(cmd); count++; }
        }
        finally
        {
            _replaying = false;
            _replayDone = true;
            _replay = null;
        }
        DrainLog(); // 丢掉重放期的世界播报（读档后不倒豆子）
        Session.tickerEvents.Clear();
        return $"读档完成：重放 {count} 条行动（第 {Year} 年）";
    }

    private void Apply(SaveCommand cmd)
    {
        switch (cmd.Op)
        {
            case "gather":
            {
                var hs = World.HerbsAt(Home);
                if (cmd.A >= 0 && cmd.A < hs.Count) GatherHerb(hs[(int)cmd.A]);
                break;
            }
            case "gather_yusu": GatherAndConsignYeSu(); break;
            case "gather_self":
            {
                var hs = World.HerbsAt(Home);
                if (cmd.A >= 0 && cmd.A < hs.Count) GatherHerbSelf(hs[(int)cmd.A]);
                break;
            }
            case "hunt":
            {
                var bs = World.BeastsAt(Home);
                if (cmd.A >= 0 && cmd.A < bs.Count) HuntBeast(bs[(int)cmd.A]);
                break;
            }
            case "huntweak": HuntWeakest(); break;
            case "beastreport": BeastReport(); break;
            case "camp": Camp(); break;
            case "buy_eat_blood": BuyAndEatBloodQi(); break;
            case "buy_eat_ration": BuyAndEatRationPill(); break;
            case "eat_pill": EatPillFromBag(cmd.S); break;
            case "rebirth": Rebirth(); break;
            case "plant": if (PlotAt(cmd.A) is { } p1) Plant(p1); break;
            case "harvest": if (PlotAt(cmd.A) is { } p2) Harvest(p2); break;
            case "seize": if (PlotAt(cmd.A) is { } p3) SeizePlot(p3); break;
            case "hire":
                if (PlotAt(cmd.A) is { } p4 && BySerial(cmd.S) is { } tenant) HireTenant(p4, tenant);
                break;
            case "cleartenant": if (PlotAt(cmd.A) is { } p5) ClearTenant(p5); break;
            case "swear": if (BySerial(cmd.S) is { } liege) SwearTo(liege); break;
            case "leave": LeaveLiege(); break;
            case "duel": if (BySerial(cmd.S) is { } foe) DuelWith(foe); break;
            case "buy_pill": BuyPill(cmd.S); break;
            case "craft":
            {
                var parts = cmd.S.Split('|', 2);
                if (parts.Length == 2) Craft(parts[0], parts[1]);
                break;
            }
            case "audit": AuditLine(); break;
            case "digmine": DigMine(); break;
            case "mine_labour": if (MineAt(cmd.A) is { } m1) InvestMineLabour(m1); break;
            case "mine_stone": if (MineAt(cmd.A) is { } m2) InvestMineStones(m2); break;
            case "mine_harvest": if (MineAt(cmd.A) is { } m3) HarvestMine(m3); break;
            case "fish_cast": CastRod(); break;
            case "fish_slaughter": SlaughterFish(); break;
            case "sell_goods": SellGoodsAtMarket(cmd.S, cmd.A); break;
        }
    }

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
    {
        if (CooldownGuard() is { } cd) return cd;
        Rec("gather_yusu");
        return Excursion(() =>
        {
            if (Market == null) return "（无市时代——荒年自产自销，采草请走生食）";
            var herb = World.HerbsAt(Home).FirstOrDefault(h => h.Stored.Strands >= 100);
            if (herb == null) return "猎林里没有长成的野粟（幼草留着长——浅采留青）";
            var (gathered, units, _) = World.GatherHerbAndSell(Market, herb, Player);
            if (units <= 0)
                return $"采下一株（{gathered.Strands} 缕入体）——未满一份不成「野粟」，攒够再卖";
            return $"采下一株长成野粟：{units} 份寄售上架（含灵 {gathered.Strands} 缕·买家成交时 100 灵晶/份全归你）";
        });
    }

    /// <summary>
    /// 荒·一·采【一岁一采】前置闸（v10·2026-12-31 拍板「去一次只能采一株」）：采过一株 12 恒息内
    /// 不得再采（与田一年一熟/矿一年一采同拍·防一人竭泽而渔）——被拒不耗息（Excursion 未起）。
    /// </summary>
    private string? CooldownGuard()
    {
        var left = World.WildGatherCooldownLeft(Player);
        return left > 0
            ? $"草息未定——一岁一采：刚采过一株，还差 {left} 息（宿营推进·与田一年一熟同拍——公地节律，防竭泽而渔）"
            : null;
    }

    /// <summary>
    /// 宿营一夜：世界推 12 息——药力蕴藏、作物长熟、兽袭据点、NPC 干活、你的寄售可能成交。
    /// 返回「一夜之间发生了什么」（会话收集器新增内容＋自家小结）。
    /// </summary>
    public string Camp()
    {
        Rec("camp");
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
        Rec("rebirth");
        Player = World.BirthMortal($"玩家·再来人{++_rebirthSeq}", Home);
        return $"转世：新降生「{Player.LedgerName}」（血气 {Player.BloodPower} · 0 灵晶——从野采再起）";
    }

    /// <summary>猎林兽情（远征一息·a 档表现：兽在账上——给情报再决策，打不打由玩家定）。
    /// v10 附草情：成株/将株株数（成株金环标识——野外采集的情报层）。</summary>
    public string BeastReport()
    {
        Rec("beastreport");
        return Excursion(() =>
        {
            var herbs = World.HerbsAt(Home);
            var mature = herbs.Count(h => h.Stored.Strands >= 100);
            var nearly = herbs.Count(h => h.Stored.Strands >= 90 && h.Stored.Strands < 100);
            var grass = $" · 草情：野草 {herbs.Count} 株（成株 {mature}·将熟 {nearly}——成株脚下金环，一岁一采）";
            var beasts = World.BeastsAt(Home).OrderBy(b => b.Stored.Strands).ToList();
            if (beasts.Count == 0) return "猎林静悄悄——游兽未至（每 20 息来一头）" + grass;
            var power = World.StrengthOf(Player);
            var verdict = power >= beasts[0].Stored.Strands
                ? $"**打得过**（战力 {power} ≥ 最弱兽蕴灵 {beasts[0].Stored.Strands}）"
                : $"**打不过**（战力 {power} < 最弱兽蕴灵 {beasts[0].Stored.Strands}）——强攻有性命之危（兽噬走死则袋律）";
            return $"猎林兽情：{beasts.Count} 头游兽（蕴灵 {string.Join("/", beasts.Select(b => b.Stored.Strands))}）· {verdict}"
                + $" · 你的战力 {power}（随身灵气 {Player.Qi.Strands}＋血气 {Player.BloodPower}）" + grass;
        });
    }

    /// <summary>
    /// 猎杀最弱兽（远征一息·胜负只看实力）：兽胜＝噬人（随身打包成储物袋落回猎林——死则袋律：
    /// 先到先得·消散归钱包）；人胜＝杀兽即吞（蕴藏炼化）＋按物种掉落表分解兽料入体。
    /// </summary>
    public string HuntWeakest()
    {
        Rec("huntweak");
        return Excursion(() =>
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
    }

    /// <summary>
    /// 采草自留（远征一息·对着账上那一株——整株易主全额入体）：NPC 野采自食走的同一条
    /// <see cref="WildsWorld.GatherHerb(WildsCarrier, Cultivator, string, bool)"/>——幼草也采得
    /// （自断留青：采光了幼草，这株没蓄满就没了）；不走市不折损。矿路冷启动的攒工本前置。
    /// </summary>
    public string GatherHerbSelf(WildsCarrier herb)
    {
        if (CooldownGuard() is { } cd) return cd;
        Rec("gather_self", IndexOfCarrier(World.HerbsAt(Home), herb));
        return Excursion(() =>
        {
            var strands = herb.Stored.Strands;
            var got = World.GatherHerb(herb, Player);
            if (!got.IsPositive)
                return "这株野草已不在了（入息被采或已消散）";
            return strands >= 100
                ? $"采下自留：{got.Strands} 缕全额入体（原株蓄灵 {strands} 缕——成株自食不出市，要换钱请走寄售）"
                : $"采下自留：{got.Strands} 缕全额入体（幼株 {strands} 缕·自断留青——蓄满 100 缕再采不亏）";
        });
    }

    // ══════════ v9 矿（矿路·与 NPC 矿工同一套领域 API：OpenMine/InvestLabour/InvestStone/HarvestAll） ══════════

    /// <summary>自掘矿洞上限（矿山图「可掘之处」共 6 处——与 MapsData.DigCells 对齐）。</summary>
    public const int MaxPlayerMines = 6;

    /// <summary>世界全部矿洞（在役＋自掘——创建序稳定，索引即存档行动日志锚）。</summary>
    public IReadOnlyList<StoneMine> Mines => World.Mines;

    private readonly List<StoneMine> _playerMines = new();

    /// <summary>
    /// 自掘矿洞（玩家掘的——无 NPC 席位绑定）：在役六洞各有矿工席位、年满即被先采
    /// （「谁采归谁」——投彼为他人作嫁）；自掘洞只有你来采。
    /// </summary>
    public IReadOnlyList<StoneMine> PlayerMines => _playerMines;

    private int IndexOfMine(StoneMine mine)
    {
        for (var i = 0; i < Mines.Count; i++) if (ReferenceEquals(Mines[i], mine)) return i;
        return -1;
    }

    private StoneMine? MineAt(long i) => i >= 0 && i < Mines.Count ? Mines[(int)i] : null;

    /// <summary>矿洞一行况（面板用）：名·丰度·井位·每枚工晶（封灵＋熟度倒计时）。</summary>
    public string MineSummary(StoneMine mine)
    {
        var sb = new StringBuilder();
        sb.Append($"{mine.Name}（丰 {mine.YieldPercent}% · 井 {mine.Shaft.Count}/{MineRules.Standard.ShaftCapacity} 枚）");
        foreach (var s in mine.Shaft)
        {
            var left = MineRules.Standard.SeasonTicks - (mine.Tick - s.InvestedTick);
            sb.Append($" ｜工晶 {s.SeedStrands} 缕·{(left <= 0 ? "已熟" : $"{left} 息后熟")}");
        }
        if (mine.Shaft.Count == 0) sb.Append(" ｜井空——可投工");
        return sb.ToString();
    }

    /// <summary>矿洞短标签（地图布景用）。</summary>
    public string MineTag(StoneMine mine)
    {
        var sb = new StringBuilder();
        sb.Append($"{mine.Name} · 工 {mine.Shaft.Count}/{MineRules.Standard.ShaftCapacity} · 丰 {mine.YieldPercent}%");
        foreach (var s in mine.Shaft)
        {
            var left = MineRules.Standard.SeasonTicks - (mine.Tick - s.InvestedTick);
            sb.Append(left <= 0 ? " · 有熟可采" : $" · {left}息熟");
        }
        return sb.ToString();
    }

    /// <summary>
    /// 自掘矿洞（旷野挖盖口径·远征一息）：同 sim 新拓轮换的 <see cref="WildsWorld.OpenMine"/>——
    /// 一锹一锹掘出一口洞（无 NPC 席位绑定，投工年满自采）；洞本身零灵气（矿是容器不是载体），
    /// 产出全看投工（矿不自凝——没人投工矿一缕不出）。
    /// </summary>
    public string DigMine()
    {
        Rec("digmine");
        return Excursion(() =>
        {
            if (_playerMines.Count >= MaxPlayerMines)
                return $"矿山可掘之处已尽（{MaxPlayerMines} 口·一洞同时 {MineRules.Standard.ShaftCapacity} 枚工晶）";
            var mine = World.OpenMine($"自掘矿洞{_playerMines.Count + 1}", Home);
            _playerMines.Add(mine);
            var seedQi = MineRules.Standard.SeedQiOf(Player.HasStartedCultivation);
            var mode = Player.HasStartedCultivation ? "深采" : "浅挖";
            return $"一锹一锹掘出矿洞：{mine.Name}（矿丰 {mine.YieldPercent}%）——{mode}工本 {seedQi} 缕/枚"
            + $"·年满 {MineRules.Standard.SeasonTicks} 息可采（宿营推进）·矿脉每采衰 1%（下限 25%）";
        });
    }

    /// <summary>
    /// 徒手投工（远征一息）：随身灵气下井为工晶——未开脉浅挖 10 缕/枚·开脉深采 100 缕/枚
    /// （投工门槛按身份自动取·年增益浅挖两倍/深采四倍×矿丰）。
    /// </summary>
    public string InvestMineLabour(StoneMine mine)
    {
        Rec("mine_labour", IndexOfMine(mine));
        return Excursion(() =>
        {
            var cap = MineRules.Standard.ShaftCapacity;
            if (mine.Shaft.Count >= cap)
                return $"{mine.Name} 井位已满（{cap} 枚同时）——年满采掘后再投";
            var seedQi = MineRules.Standard.SeedQiOf(Player.HasStartedCultivation);
            if (Player.Qi.Strands < seedQi)
                return $"灵气不足：{(Player.HasStartedCultivation ? "深采" : "浅挖")}工本 {seedQi} 缕（随身 {Player.Qi.Strands} 缕）"
                + "——采幼草自留攒气，或猎兽/服丹后再来";
            var labour = mine.InvestLabour(Player);
            if (labour <= 0) return $"{mine.Name} 投工不成";
            return $"徒手投工：{labour} 缕灵气下井为工晶（{mine.Name}）——{MineRules.Standard.SeasonTicks} 息年满采掘"
            + "（宿营推进·连本带增益入袋）";
        });
    }

    /// <summary>投晶下井（远征一息）：等值灵晶折工本（与徒手同构——晶在袋是钱，下井是矿种）。</summary>
    public string InvestMineStones(StoneMine mine)
    {
        Rec("mine_stone", IndexOfMine(mine));
        return Excursion(() =>
        {
            var cap = MineRules.Standard.ShaftCapacity;
            if (mine.Shaft.Count >= cap)
                return $"{mine.Name} 井位已满（{cap} 枚同时）——年满采掘后再投";
            var seedQi = MineRules.Standard.SeedQiOf(Player.HasStartedCultivation);
            var seedStones = Math.Max(1, seedQi / MineRules.Standard.StoneSealedQi);
            if (Player.LiquidStones < seedStones)
                return $"灵晶不足：工本 {seedStones} 灵晶（随身 {Player.LiquidStones}）——徒手投工走灵气（幼草自留攒）";
            var invested = mine.InvestStone(Player);
            if (invested <= 0) return $"{mine.Name} 投工不成";
            return $"投晶下井：{seedStones} 灵晶折工本（{mine.Name}）——{MineRules.Standard.SeasonTicks} 息年满采掘"
            + "（宿营推进·连本带增益入袋）";
        });
    }

    /// <summary>
    /// 年满采掘（远征一息）：熟晶整批易主归人（未熟不采——一年一采，急不来）。
    /// 浅挖全折灵晶（每枚封灵 1）；深采大块出灵石实物（1 灵石＝100 灵晶）·碎块折灵晶·矿尘入体。
    /// </summary>
    public string HarvestMine(StoneMine mine)
    {
        Rec("mine_harvest", IndexOfMine(mine));
        return Excursion(() =>
        {
            var ripe = mine.Shaft.Any(s => mine.Tick - s.InvestedTick >= MineRules.Standard.SeasonTicks);
            if (!ripe)
                return $"{mine.Name} 无熟晶（一年一采·{MineRules.Standard.SeasonTicks} 息——宿营推进待熟；急不来）";
            var stonesBefore = Player.Stones;
            var lingShiBefore = Player.LingShi;
            var qiBefore = Player.Qi.Strands;
            var total = mine.HarvestAll(Player);
            if (total <= 0) return $"{mine.Name} 采掘不成";
            var gotStones = Player.Stones - stonesBefore;
            var gotLingShi = Player.LingShi - lingShiBefore;
            var dust = Player.Qi.Strands - qiBefore;
            var sb = new StringBuilder();
            sb.Append($"采掘 {mine.Name}：入袋 {gotStones} 灵晶");
            if (gotLingShi > 0) sb.Append($"＋{gotLingShi} 灵石（实物·1 灵石＝100 灵晶）");
            if (dust > 0) sb.Append($"·矿尘入体 +{dust} 缕");
            sb.Append("（增益自钱包·矿脉衰 1%·下限 25%）");
            return sb.ToString();
        });
    }

    // ══════════ v11 渔（渔路·与 NPC 渔户同一套领域 API：FishPond.AddWildFish/SlaughterOne） ══════════

    /// <summary>鱼泽（世界一泽·共享天地钱包——捕而不杀·入泽自繁）。</summary>
    public FishPond? Pond => World.Pond;

    /// <summary>鱼泽一行况（面板/标签用）：尾数·群蕴灵·累计繁殖/宰取·潭容。</summary>
    public string PondSummary()
        => Pond is { } p
            ? $"鱼泽：{p.FishCount} 尾（群蕴灵 {p.FishStored.Strands} 缕 · 潭容 {FishPondRules.Default.PopCap}）"
              + $" · 累计繁殖 {p.BredTotal} 尾 · 宰取 {p.SlaughteredTotal} 尾"
            : "（此地无泽）";

    /// <summary>
    /// 下竿·野钓入泽（远征一息·捕而不杀）：鱼汛七季一至——与 NPC 渔户同一条确定性公式
    /// （(季＋修士序号) % 7＝0，镜像 WildFishery 15% 成数）；汛至则一尾灵鱼带籽入潭
    /// （零蕴灵——泽中自吸长大）；潭满不钓。空竿也是一息（走了就是走了）。
    /// </summary>
    public string CastRod()
    {
        Rec("fish_cast");
        return Excursion(() =>
        {
            var pond = Pond;
            if (pond == null) return "（此地无泽——无竿可下）";
            if (pond.FishCount >= FishPondRules.Default.PopCap)
                return $"潭满不钓（{pond.FishCount} 尾＝潭容 {FishPondRules.Default.PopCap}——繁殖引擎自己会满，汛再至也无竿可下）";
            var season = World.Tick / 12;
            var inSeason = (season + Player.Id.Serial) % 7;
            if (inSeason != 0)
            {
                var left = 7 - inSeason;
                return $"空竿——本季鱼汛未至（七季一至·还有 {left} 季·宿营推进；空竿也耗了一息）";
            }
            if (!pond.AddWildFish()) return "空竿——这尾脱钩了（潭满？）";
            return $"鱼汛至——一尾灵鱼上钩入泽（捕而不杀·零蕴灵入潭·泽中自吸长大）·潭中 {pond.FishCount} 尾"
                + "（季末群蕴灵 ≥200 则繁殖翻倍——鱼泽的引擎是繁殖不是野钓）";
        });
    }

    /// <summary>
    /// 捞大留小·宰一尾（远征一息·家养之宰）：灵鱼肉 1 份＋鱼骨（＝兽骨）1 根＝220 缕入体；
    /// 留种不断（至少一尾在泽续繁）。**竭泽自惩**：潭容 16＋蕴灵帽 1200＋留一尾——贪捞把潭
    /// 捞到 1 尾，引擎自毁（繁殖需 季末≥200——恢复以年计）。
    /// </summary>
    public string SlaughterFish()
    {
        Rec("fish_slaughter");
        return Excursion(() =>
        {
            var pond = Pond;
            if (pond == null) return "（此地无泽——无鱼可捞）";
            if (pond.FishCount <= 1 || pond.FishStored.Strands < FishPondRules.Default.SlaughterQi)
                return $"潭里无大鱼可捞（留小续繁：{pond.FishCount} 尾·群蕴灵 {pond.FishStored.Strands} 缕"
                + $"——蓄满 {FishPondRules.Default.SlaughterQi} 缕再来；季末 ≥200 才繁殖翻倍）";
            var got = pond.SlaughterOne(Player);
            if (!got.IsPositive) return "捞大留小不成（规则拒绝）";
            return $"捞大留小：宰一尾——灵鱼肉 1 份＋兽骨 1 根＝{got.Strands} 缕入体（可在坊市寄售换灵晶·自用养气即刻）"
            + $" · 潭中余 {pond.FishCount} 尾（蓄灵 {pond.FishStored.Strands} 缕——留种不断）";
        });
    }

    // ══════════ v12 坊市玩家侧卖（寄售——与 NPC 卖货同一条路：SellGoodsOrConsignInUnits） ══════════

    /// <summary>
    /// 坊市寄售（v12·玩家侧卖·即时事务不耗息）：随身灵气折货品寄售上架——货入粮仓代管、
    /// 记你的应收；买家成交那一刻全款归你（纯交易场所·市不垫灵晶不截留）；回款 FIFO 以年计
    /// （宿营推进的夜里成交）。平价：1 缕灵气＝1 灵晶——卖什么货都同价，差的是仓容与货架构成。
    /// </summary>
    public string SellGoodsAtMarket(string crop, long units = 1)
    {
        Rec("sell_goods", units, crop);
        if (!IsPlayerAlive) return DeadGuard();
        var market = Market;
        if (market == null) return "（坊市尚未开张——荒年自产自销）";
        var unit = GoodCatalog.Of(crop);
        var need = GoodCatalog.QiFor(crop, units);
        if (Player.Qi.Strands < need)
            return $"灵气不足：{crop} {units} {unit.Unit} 需 {need} 缕（随身 {Player.Qi.Strands} 缕）——收成/渔获/猎料先入体再来";
        var qiBefore = Player.Qi.Strands;
        var (sold, _) = market.SellGoodsOrConsignInUnits(Player, units, crop);
        if (sold <= 0)
            return $"{crop} 寄售不成（仓容已满——每品种 {ChiefMarket.GranaryCapPerCrop} 缕帽；余货自持下次再卖）";
        var outQi = qiBefore - Player.Qi.Strands;
        var inTransit = market.ConsignedStrandsOf(Player, crop);
        return $"寄售上架：{crop} {sold} {unit.Unit}（出灵 {outQi} 缕·平价 {sold * unit.QiPerUnit} 灵晶）"
            + $"——买家成交时全款归你（FIFO·回款以年计，宿营推进的夜里成交）"
            + $" · 你在途 {GoodCatalog.UnitsIn(crop, inTransit)} {unit.Unit}";
    }

    // ══════════ v13 道途（位置读数——道途页顶块；九门阶梯渲染在 UI/DaoPanel） ══════════

    /// <summary>
    /// 道途位置读数（v13·只读）：现在在哪＋下一道门缺什么（门丹/对口丹的架上实况与价）。
    /// 九门阶梯的完整渲染在 UI/DaoPanel（content 正本现场读）；此处只算「你的位置」——
    /// 不立任务不设脚本（靠涌现不靠预设）：只把已有的解锁阶梯照给玩家看。
    /// </summary>
    public string DaoPosition()
    {
        if (!IsPlayerAlive)
            return $"【现在】第 {Year} 年 · 已身死（袋落原地）——「转世重开」再入轮回\n【下一道门】转世后从野采再起（世界照旧运转·你的在途寄售还在架上）";
        var p = Player;
        var head = $"【现在】第 {Year} 年 · 灵晶 {p.LiquidStones} · 随身灵气 {p.Qi.Strands} 缕 · 血气 {p.BloodPower} · 战力 {World.StrengthOf(p)}"
            + $" · 灵根 {p.Root.Name}（×{p.Root.Mult}——资质只决定快慢，不是水龙头）";
        if (!p.HasStartedCultivation)
        {
            var pill = Gams.CsGame.Content.GameContent.Goods.FirstOrDefault(g => g.PillRole == "ignition");
            if (pill == null) return head + "\n【位置】凡体未开脉（开脉丹未入册——内容包缺 ignition 角色）";
            return head
                + "\n【位置】凡体未开脉——修行之门是一粒引气丹（吃了才踏上修行路，攒得再满也压不动层）"
                + $"\n【下一道门】{pill.Name}{PillLiveText(pill.Name)}——坊市买入服下即开脉；或丹房自炼（{pill.Origin}·学费照烧）"
                + "\n【过渡】血气丹 3 灵晶淬体（等门丹的中间站：血气 5→10 活过兽袭）"
                + "\n【钱从哪来】五路任走：野采寄售 · 猎兽卖料 · 自掘矿洞 · 鱼泽捞大留小 · 工坊学艺（全通）";
        }
        var realms = Gams.CsGame.Content.GameContent.Realms;
        var realm = realms[Math.Min(p.RealmIndex, realms.Count - 1)];
        var layerName = p.Layer < realm.LayerNames!.Count ? realm.LayerNames[p.Layer] : $"第{p.Layer + 1}层";
        var sb = new StringBuilder();
        sb.Append(head);
        sb.Append($"\n【位置】{realm.Name}·{layerName}（需求＝基数 {realm.Base} 缕 × 1.35^层——对口丹气一缕缕顶满，层进掷骰看成数 {realm.BreakChance:P0}）");
        var enter = p.Layer + 2;   // 下一层的「进入层号」（1 起）
        var stage = realm.StageList?.FirstOrDefault(s => enter >= s.FromEnter && enter <= s.ToEnter);
        var subGate = realm.StageList?.FirstOrDefault(s => s.SubGatePill.Length > 0 && p.Layer + 1 == s.ToEnter);
        if (subGate != null)
            sb.Append($"\n【子门】{layerName}末→下一段：{subGate.SubGatePill}{PillLiveText(subGate.SubGatePill)}——一粒开门（掷骰·败者疗伤）");
        else if (stage != null)
            sb.Append($"\n【下一层】入 {enter} 层对口：{string.Join("/", stage.Sources)}（生食半损 70%·丹食全额——口粮便宜丹快）");
        else if (p.Layer + 1 >= realm.Layers && realm.GatePill.Length > 0)
            sb.Append($"\n【下一道门】{realm.Name}圆满→下一境：{realm.GatePill}{PillLiveText(realm.GatePill)}"
                + $"（窗 {realm.GateWindow![0]}~{realm.GateWindow![1]} 岁·成数 {realm.GateChance:P0}·限 {realm.GateAttempts} 次·败散 {realm.GateFailDissipate:P0}）");
        else
            sb.Append($"\n【下一层】{realm.Name}末层圆满（本境无门——{(p.RealmIndex + 1 < realms.Count ? "下一境" : "人间至境")}）");
        return sb.ToString();
    }

    /// <summary>丹药实况一行（价·架上有无）——门丹/对口丹的「你缺什么」（道途页渲染用）。</summary>
    public string PillLiveText(string pillName)
    {
        var onShelf = Market?.PillShelf.FirstOrDefault(x => x.Name == pillName);
        var price = onShelf != null
            ? ChiefMarket.PriceOfPill(AlchemyRules.Standard, onShelf).ToString()
            : Gams.CsGame.Content.GameContent.Good(pillName) is { } g
                ? Gams.CsGame.Content.GameContent.PriceOf(g).ToString()
                : "？";
        var stock = Market?.PillShelf.Count(x => x.Name == pillName) ?? 0;
        return $"（价 {price} 灵晶·架上 {stock} 粒）";
    }

    /// <summary>买血气丹淬体（炼体是改造不是吸收：丹力归天·血气即刻上涨·不蕴藏不入灵气账）。</summary>
    public string BuyAndEatBloodQi()
    {
        Rec("buy_eat_blood");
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
        Rec("buy_eat_ration");
        if (!IsPlayerAlive) return DeadGuard();
        if (Market == null) return "（无市时代——无处买丹）";
        var pill = Market.BuyPill(Player, AlchemyRules.Standard.RationPillName);
        if (pill == null) return "坊市无口粮丹在架（或灵晶不足）";
        var (_, wasted) = World.EatPill(Player, pill);
        return $"服下{pill.Name}：蕴藏 {pill.Qi.Strands} 缕（12 息炼化——宿营推进中到账·损耗归天 {wasted.Strands} 缕）";
    }

    /// <summary>服下随身一粒丹（背包快捷服用·v8 缺口补齐）：走 World.EatPill——血气丹淬体·口粮丹蕴藏。</summary>
    public string EatPillFromBag(string name)
    {
        Rec("eat_pill", 0, name);
        if (!IsPlayerAlive) return DeadGuard();
        var pill = Player.Pills.FirstOrDefault(p => p.Name == name);
        if (pill == null) return $"随身无 {name}";
        var (ingested, wasted) = World.EatPill(Player, pill);
        return $"服下 {pill.Name}：蕴藏 {ingested.Strands} 缕（12 息炼化·宿营推进中到账）· 损耗归天 {wasted.Strands} 缕";
    }

    // ══════════ v8 传闻 ticker（领域事件只读出口 → 表现层） ══════════

    private string NameOf(CultivatorId id)
        => World.Cultivators.FirstOrDefault(m => m.Id == id)?.LedgerName ?? $"修士#{id.Serial}";

    /// <summary>
    /// 取走会话积攒的领域事件并翻成传闻行（最近 max 条；取后清空）。
    /// 事件由 WildsSteadySim.WildsSimSession 在逐息排水时顺带录一份（tickerEvents）——
    /// 只读出口，不参与领域统计与决策。
    /// </summary>
    public IReadOnlyList<string> DrainRumors(int max = 10)
    {
        var evs = Session.tickerEvents;
        if (evs.Count == 0) return Array.Empty<string>();
        var lines = new List<string>();
        for (var i = evs.Count - 1; i >= 0 && lines.Count < max; i--)
        {
            var line = FormatRumor(evs[i]);
            if (line != null) lines.Add(line);
        }
        evs.Clear();
        lines.Reverse();
        return lines;
    }

    private string? FormatRumor(IDomainEvent e) => e switch
    {
        DuelSettled ds => $"{NameOf(ds.WinnerId)} 决斗胜 {NameOf(ds.LoserId)}（{ds.Location}·得灵气 {ds.Spoils.Strands} 缕·灵晶 {ds.Stones} 枚）",
        PlotSeized ps => $"{NameOf(ps.WinnerId)} 夺田 {ps.PlotName}",
        PlotReverted pr => $"{NameOf(pr.DeceasedId)} 身故——{pr.PlotName} 回归无主",
        PlotTenanted pt => $"{NameOf(pt.HolderId)} 雇 {NameOf(pt.TenantId)} 佃种 {pt.PlotName}",
        PlotClaimed pc => $"{NameOf(pc.ClaimantId)} 占田 {pc.PlotName}（下种即占）",
        VassalSworn vs => $"{NameOf(vs.VassalId)} 投靠 {NameOf(vs.LiegeId)}",
        VassalTributePaid vt => $"{NameOf(vt.VassalId)} 向 {NameOf(vt.LiegeId)} 岁贡 {vt.Stones} 灵晶",
        RobberyResolved rr => rr.Warded
            ? $"{NameOf(rr.VictimId)} 灵符挡下劫修 {NameOf(rr.RobberId)}"
            : rr.RobberWon
                ? $"劫修 {NameOf(rr.RobberId)} 劫走 {NameOf(rr.VictimId)} {rr.StonesLooted} 灵晶·{rr.PillsLooted} 丹"
                : $"劫修 {NameOf(rr.RobberId)} 反被 {NameOf(rr.VictimId)} 所毙",
        WildsCultivatorDevoured dv => $"{NameOf(dv.VictimId)} 被 {dv.BeastGrade} 阶游兽所噬",
        WildsBeastSlain bs => $"{NameOf(bs.VictorId)} 猎杀 {bs.Grade} 阶游兽（得 {bs.Loot.Strands} 缕）",
        BeastTideArrived bt => $"兽潮袭 {bt.Location}（人口 {bt.Population}·{bt.TideStage} 档）",
        ChiefHuntArrived ch => $"兽王直冲 {ch.Location} 田主 {NameOf(ch.ChiefId)}",
        RealmGateBroken gb => $"{NameOf(gb.Id)} 破境 {gb.FromRealm}→{gb.ToRealm}",
        RealmGateFailed gf => $"{NameOf(gf.Id)} 破境 {gf.Realm} 失败（溃散 {gf.Dissipated.Strands} 缕）",
        WildsMortalPassedAway pa => $"{pa.Name} 坐化于 {pa.Location}（{pa.DeathBy}）",
        KnowledgeEmerged ke => $"技艺涌现：{ke.ManualName}（{NameOf(ke.Id)}）",
        DeathBagDropped dbd => $"{NameOf(dbd.OwnerId)} 遗袋落地 {dbd.Location}（{dbd.Stones} 灵晶·{dbd.Pills} 丹）",
        DeathBagTaken dbt => $"{NameOf(dbt.PickerId)} 拾得 {NameOf(dbt.OwnerId)} 的遗袋",
        DeathBagDissolved dbx => $"{NameOf(dbx.OwnerId)} 的遗袋无人拾取·消散归天（{dbx.Returned.Strands} 缕）",
        WildsArmorSaved wa => $"{wa.Armor} 护主：{NameOf(wa.OwnerId)} 挡下{wa.Versus}·保命",
        _ => null,
    };

    private static string DeadGuard() => "你已身死——「转世重开」再来（世界照旧运转·你的袋已落原地）";

    private static string DeathLine()
        => "你身死道消——随身打包成储物袋落回猎林（死则袋律：先到先得·消散归钱包）。转世重开即再入轮回";

    /// <summary>定点采草（远征一息·对着账上那一株——整株易主·满 100 缕折一份寄售）。</summary>
    public string GatherHerb(WildsCarrier herb)
    {
        if (CooldownGuard() is { } cd0) return cd0;
        Rec("gather", IndexOfCarrier(World.HerbsAt(Home), herb));
        return Excursion(() =>
        {
            if (Market == null) return "（无市时代——采草请自食）";
            var (gathered, units, _) = World.GatherHerbAndSell(Market, herb, Player);
            if (units <= 0)
                return gathered.Strands > 0
                    ? $"采下一株（{gathered.Strands} 缕入体）——未满一份不成「野粟」，攒够再卖"
                    : $"这株野草尚幼（蓄灵 {herb.Stored.Strands} 缕 / 100 缕成株）——入息再长一息，蓄满 100 缕方可采";
            return $"采下长成野粟：{units} 份寄售上架（含灵 {gathered.Strands} 缕·买家成交时 100 灵晶/份全归你）";
        });
    }

    /// <summary>定点猎兽（远征一息·对着账上那头——胜负只看实力·兽胜＝噬人走死则袋律）。</summary>
    public string HuntBeast(WildsCarrier beast)
    {
        Rec("hunt", IndexOfCarrier(World.BeastsAt(Home), beast));
        return Excursion(() =>
        {
            var qiBefore = Player.Qi.Strands;
            var alive = World.HuntBeast(beast, Player);
            if (!alive)
                return $"你扑向 {beast.Stored.Strands} 缕蕴灵的游兽——反被噬！{DeathLine()}";
            var materials = Player.Qi.Strands - qiBefore;
            return $"猎杀成功：{beast.Stored.Strands} 缕游兽毙于你手——杀兽即吞（蕴藏炼化·宿营推进中到账）"
                + (materials > 0 ? $"＋分解兽料入体 +{materials} 缕" : "（皮包骨——无整料可拆）");
        });
    }

    /// <summary>坊市买丹（v7 统一入口——记录进存档行动日志；返回买入结果文案）。</summary>
    public string BuyPill(string name)
    {
        Rec("buy_pill", 0, name);
        if (!IsPlayerAlive) return DeadGuard();
        var market = Market;
        if (market == null) return "（坊市尚未开张——荒年自产自销）";
        var pill = market.BuyPill(Player, name);
        return pill == null
            ? $"坊市：{name} 无货或灵晶不足"
            : $"买入 {pill.Name}（{pill.Qi.Strands} 缕·随身）——服下请在猎林行动后宿营蕴藏";
    }

    /// <summary>工坊合炼（v7 统一入口——记录进存档行动日志）：kind＝pill/good/array。</summary>
    public string Craft(string kind, string productName)
    {
        Rec("craft", 0, kind + "|" + productName);
        if (!IsPlayerAlive) return DeadGuard();
        var market = Market;
        if (market == null) return "（坊市未开张——无处开工）";
        Pill? result = kind switch
        {
            "pill" => market.CraftPill(Player, productName),
            "good" => market.CraftGood(Player, productName),
            "array" => market.CraftArray(Player, productName),
            _ => null,
        };
        return result != null
            ? $"炼成 {result.Name}（{result.Qi.Strands} 缕·{result.Grade}阶）——已上架（买家成交时工费全归你）"
            : $"{productName} 未成（缺味或未掌握——学费照烧：料废归天）";
    }

    // ══════════ v6 田与社（灵田 FarmPlot 系列＋Society 系列——全部走领域公共 API） ══════════

    /// <summary>聚居地灵田（世界账·与 NPC 农夫同一批田）。</summary>
    public IReadOnlyList<FarmPlot> Plots => Session.plots;

    /// <summary>田主（无主返回 null）。</summary>
    public Cultivator? HolderOf(FarmPlot plot)
        => plot.Holder is { } id ? World.Cultivators.FirstOrDefault(m => m.Id == id) : null;

    /// <summary>佃农（无佃返回 null）。</summary>
    public Cultivator? TenantOf(FarmPlot plot)
        => plot.Tenant is { } id ? World.Cultivators.FirstOrDefault(m => m.Id == id) : null;

    /// <summary>同地修士（聚居地一域——除玩家外全部在世修士；a 档纯背景，可投靠/决斗）。</summary>
    public IReadOnlyList<Cultivator> Neighbors
        => World.Cultivators.Where(m => m.Id != Player.Id).ToList();

    /// <summary>田况一行（面板展示用）。</summary>
    public string PlotSummary(FarmPlot plot)
    {
        var holder = HolderOf(plot);
        var tenant = TenantOf(plot);
        var unitQi = GoodCatalog.Of(plot.Crop).QiPerUnit;
        var capacity = FarmRules.Standard.PlotCapacity;
        var ripe = plot.Crops.Count(c => plot.Tick - c.PlantedTick >= c.SeasonTicks);
        var season = plot.HasSpiritGatherArray ? FarmRules.Standard.SkilledSeasonTicks : FarmRules.Standard.SeasonTicks;
        return $"{plot.Name}（{plot.Crop}·种苗 {unitQi} 缕/株·季 {season} 息）· 主 {holder?.LedgerName ?? "无主"}"
            + (tenant != null ? $" · 佃 {tenant.LedgerName}" : "")
            + $" · 株 {plot.Crops.Count}/{capacity}（熟 {ripe}）";
    }

    /// <summary>下种一株（田·一：下种即占——无主田播种即成主；有主田他人整笔不成；一年一熟）。</summary>
    public string Plant(FarmPlot plot)
    {
        Rec("plant", IndexOfPlot(plot));
        if (!IsPlayerAlive) return DeadGuard();
        var holder = HolderOf(plot);
        if (holder != null && holder.Id != Player.Id)
            return $"{plot.Name} 已有主（{holder.LedgerName}）——下种即占·先占先得；要田请走「夺田」";
        if (plot.Crops.Count >= FarmRules.Standard.PlotCapacity)
            return $"{plot.Name} 已满 {FarmRules.Standard.PlotCapacity} 株——先收成再下种";
        var unitQi = GoodCatalog.Of(plot.Crop).QiPerUnit;
        if (Player.Qi.Strands < unitQi)
            return $"灵气不足：{plot.Crop} 一株种苗需 {unitQi} 缕（随身 {Player.Qi.Strands} 缕）";
        var planted = plot.Plant(Player, Qi.Of(unitQi));
        if (planted.Strands <= 0) return $"{plot.Name} 下种不成";
        var season = plot.HasSpiritGatherArray ? FarmRules.Standard.SkilledSeasonTicks : FarmRules.Standard.SeasonTicks;
        var claimed = holder == null ? "（下种即占——此田归你）" : "";
        return $"在 {plot.Name} 下种 {plot.Crop} 一株：种苗 {planted.Strands} 缕入田{claimed}——{season} 息后成熟（宿营推进）";
    }

    /// <summary>收成（年满熟株全收：收成＝种苗＋年增益；有佃且佃收则佃五主五）。</summary>
    public string Harvest(FarmPlot plot)
    {
        Rec("harvest", IndexOfPlot(plot));
        if (!IsPlayerAlive) return DeadGuard();
        var before = Player.Qi.Strands;
        var got = plot.HarvestAll(Player);
        if (got.Strands <= 0)
        {
            var season = plot.HasSpiritGatherArray ? FarmRules.Standard.SkilledSeasonTicks : FarmRules.Standard.SeasonTicks;
            return $"{plot.Name} 无熟株（一季 {season} 息——宿营推进待熟；未熟不收）";
        }
        var delta = Player.Qi.Strands - before;
        var isTenant = plot.Tenant == Player.Id;
        return $"收成 {plot.Name} {plot.Crop}：入体 {delta} 缕（收成 {got.Strands} 缕"
            + (isTenant ? "·佃五主五：另一半归田主" : "") + "）";
    }

    /// <summary>夺田（田·二：同地挑战在位持有者·实力高者胜·夺产不夺命·连株带苗带佃约随田走·同田 12 息冷却）。</summary>
    public string SeizePlot(FarmPlot plot)
    {
        Rec("seize", IndexOfPlot(plot));
        if (!IsPlayerAlive) return DeadGuard();
        var holder = HolderOf(plot);
        if (plot.Holder == Player.Id) return $"{plot.Name} 本就是你的田";
        if (holder == null) return $"{plot.Name} 是无主田——下种即占（先占先得）";
        var myPower = World.StrengthOf(Player);
        var theirPower = World.StrengthOf(holder);
        if (World.SeizeLand(plot, Player))
            return $"夺田成功：{plot.Name} 易主归你（实力 {myPower} vs {holder.LedgerName} {theirPower}）——连株带苗带佃约随田走（夺产不夺命）";
        if (World.Tick - plot.LastSeizedTick < LandRules.Standard.SeizeCooldownTicks)
            return $"{plot.Name} 同田夺掠冷却中（{LandRules.Standard.SeizeCooldownTicks} 息一次）";
        return $"夺田不成：{holder.LedgerName} 实力 {theirPower} ≥ 你 {myPower}（夺产不夺命——人无恙，只是田不动）";
    }

    /// <summary>雇佃（田·五：只有田主可雇·佃五主五·佃约随田走）。</summary>
    public string HireTenant(FarmPlot plot, Cultivator tenant)
    {
        Rec("hire", IndexOfPlot(plot), tenant.Id.Serial.ToString());
        if (!IsPlayerAlive) return DeadGuard();
        if (plot.Holder != Player.Id) return $"只有田主可雇佃（{plot.Name} 不归你）";
        if (tenant.Id == Player.Id) return "不可自佃";
        if (!World.Cultivators.Contains(tenant)) return "荒野无此人";
        return World.HireTenant(plot, Player, tenant)
            ? $"雇佃：{tenant.LedgerName} 佃种 {plot.Name}（佃五主五——佃约随田走）"
            : "雇佃不成";
    }

    /// <summary>退佃（佃约清空——新主可续佃可换佃）。</summary>
    public string ClearTenant(FarmPlot plot)
    {
        Rec("cleartenant", IndexOfPlot(plot));
        if (!IsPlayerAlive) return DeadGuard();
        var tenant = TenantOf(plot);
        if (tenant == null) return $"{plot.Name} 本无佃约";
        return plot.ClearTenant(Player.Id)
            ? $"退佃：{tenant.LedgerName} 的佃约已清（{plot.Name}）"
            : "退佃不成（只有田主可退佃）";
    }

    /// <summary>投靠（社·附庸：同地投一主——一人一主·不互投·名分私契）。</summary>
    public string SwearTo(Cultivator liege)
    {
        Rec("swear", 0, liege.Id.Serial.ToString());
        if (!IsPlayerAlive) return DeadGuard();
        if (liege.Id == Player.Id) return "不可自投";
        if (!World.Cultivators.Contains(liege)) return "荒野无此人";
        var current = World.LiegeOf(Player);
        if (current != null) return $"你已投靠 {current.LedgerName}——一人一主（先请辞再改投）";
        return World.SwearVassal(Player, liege)
            ? $"投靠：你拜 {liege.LedgerName} 为主（岁首纳贡一成·主殁约自散）"
            : "投靠不成（不互投·一人一主）";
    }

    /// <summary>请辞（去留自由——零残留，主无追索）。</summary>
    public string LeaveLiege()
    {
        Rec("leave");
        if (!IsPlayerAlive) return DeadGuard();
        var liege = World.LiegeOf(Player);
        if (liege == null) return "你未投靠任何人";
        World.LeaveLiege(Player);
        return $"请辞：你与 {liege.LedgerName} 的附庸之约已解（零残留）";
    }

    /// <summary>决斗（赌命：同地两人实力高者胜·败者身亡·随身＋名下田尽归胜者——无骰无冷却）。</summary>
    public string DuelWith(Cultivator target)
    {
        Rec("duel", 0, target.Id.Serial.ToString());
        if (!IsPlayerAlive) return DeadGuard();
        if (target.Id == Player.Id) return "不可自斗";
        if (!World.Cultivators.Contains(target)) return "荒野无此人";
        var myPower = World.StrengthOf(Player);
        var theirPower = World.StrengthOf(target);
        var settled = World.Duel(Player, target);
        if (settled.WinnerId == Player.Id)
            return $"决斗胜：{target.LedgerName} 败亡（实力 {myPower} vs {theirPower}）"
                + $"——随身灵气 {settled.Spoils.Strands} 缕·灵晶 {settled.Stones} 枚·名下田尽归你";
        return $"决斗败：你败亡于 {target.LedgerName}（实力 {myPower} vs {theirPower}）"
            + "——随身尽归胜者、名下田随胜者走；「转世重开」再入轮回";
    }

    /// <summary>
    /// 世界核账（玩家侧随时可验——恒等式分毫不差）。
    /// 注意：World.Audit() 会先结算坊市挂账废料归天（有副作用·不是只读快照）——
    /// 因此记入存档行动日志（"audit"），保证读档重放逐位一致。
    /// </summary>
    public string AuditLine()
    {
        Rec("audit");
        return $"恒等误差 {World.Audit().IdentityError}（任意时刻：立账之盘 == 钱包＋全部载体＋全部修士）";
    }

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
