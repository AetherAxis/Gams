using QiCycle.Application.Rng;
using QiCycle.Domain.Common;
using QiCycle.Domain.Events;
using QiCycle.Domain.Wilds;

namespace QiCycle.Application.Sim;

/// <summary>
/// 荒野垦殖 · 稳态长局（实验编排，非世界规则——代理行为策略不入 DESIGN）。
/// 三组对照（骨架同 game/tests/steady_sim.gd，搬到新世界 WildsWorld）：
///   A 纯自然（无人）——预期「死水态」：草满自停、兽满驻留、钱包沉底（回零的温和版）；
///   B 一世扰动（开局降生 8 人、无补充）——人死全额归天，扰动后预期回死水；
///   C 人口再生产（人口低于 8 每 12 息降生一人）——循环是否自持：振荡还是死绝。
/// 代理行为极简（见株就采 → 采回即吃生药 50% → 每息试炼一层）——只编排已落地规则，不发明新机制。
/// </summary>
public static class WildsSteadySim
{
    private const long Pool = 100_000;      // 立账之盘（缕）
    private const int TargetPop = 8;        // C 组目标人口（实验参数）
    private const int WindowTicks = 1_200;  // 一窗 = 1200 息 = 100 年
    private const int RawHerbPercent = 50;  // 生药转化率（DESIGN 修士章：吃一半余散归天）

    public static int Run(ulong seed, long ticks)
    {
        Console.WriteLine("════════ 荒野垦殖 · 稳态长局 ════════");
        Console.WriteLine($"盘 {Qi.Of(Pool)} 缕 · {ticks} 息（{ticks / 12} 年）· 窗 {WindowTicks} 息（100 年）");
        var ok = true;
        ok &= RunGroup('A', "纯自然（无人）", seed, ticks, initialPop: 0, reproduce: false);
        ok &= RunGroup('B', "一世扰动（8 人 · 无补充）", seed ^ 0x9E37, ticks, initialPop: TargetPop, reproduce: false);
        ok &= RunGroup('C', "人口再生产（<8 每 12 息降生）", seed ^ 0x6F2A, ticks, initialPop: TargetPop, reproduce: true);
        Console.WriteLine(ok ? "════════ 全组账平 · 实验通过 ════════" : "════════ FAIL：账漂或判据不达 ════════");
        return ok ? 0 : 1;
    }

    private static bool RunGroup(char tag, string label, ulong seed, long ticks, int initialPop, bool reproduce)
    {
        var world = new WildsWorld(WildsRules.Standard, Qi.Of(Pool), new SeededRng(seed));
        var birthSeq = 0;
        for (var i = 0; i < initialPop; i++)
            world.BirthMortal($"初代{i + 1}");

        Console.WriteLine($"\n── {tag} · {label} ──");
        var errMax = 0L;
        long g0 = 0, s0 = 0, d0 = 0, p0 = 0;         // 组内窗口计数基线（采/杀/噬人/坐化）
        long layerTotal = 0, gateBroken = 0;           // 累计层进/破门（事件流统计）
        long popMin = long.MaxValue, popMax = 0;
        var windows = (int)(ticks / WindowTicks);

        for (var t = 1L; t <= ticks; t++)
        {
            world.EvolveOneTick();

            // 代理行为（快照遍历——兽袭/寿尽会在世界心跳里移人）
            foreach (var m in world.Cultivators.ToList())
            {
                if (world.Herbs.Count > 0)
                {
                    var gained = world.GatherHerb(world.Herbs[0], m);
                    if (gained.IsPositive)
                        world.EatRawHerb(m, gained, RawHerbPercent); // 采回即吃生药（转化率 50%）
                }
                world.Cultivate(m);
            }
            if (reproduce && world.Cultivators.Count < TargetPop && t % 12 == 0)
                world.BirthMortal($"第{++birthSeq}生");

            var err = world.Audit().IdentityError;
            errMax = Math.Max(errMax, Math.Abs(err));
            var pop = world.Cultivators.Count;
            popMin = Math.Min(popMin, pop);
            popMax = Math.Max(popMax, pop);

            if (t % WindowTicks == 0)
            {
                var w = (int)(t / WindowTicks);
                // 事件流：层进/破门计数（顺手清空队列防涨）
                foreach (var e in world.DequeueEvents())
                {
                    if (e is RealmLayerCultivated) layerTotal++;
                    else if (e is RealmGateBroken) gateBroken++;
                }
                Console.WriteLine($"  窗{w}: 人口 {pop} · 钱包 {world.WalletBalance.Strands}"
                    + $" · 草 {world.Herbs.Count} 株/{HerbQi(world)} 缕 · 兽 {world.Beasts.Count} 头/{BeastQi(world)} 缕"
                    + $" · 窗计 采 {world.HerbGatheredTotal - g0} · 杀 {world.BeastsSlainTotal - s0}"
                    + $" · 噬人 {world.DevouredTotal - d0} · 坐化 {world.PassedAwayTotal - p0}");
                Console.WriteLine($"        累计层进 {layerTotal} · 破门 {gateBroken} · 恒等误差 {err}");
                g0 = world.HerbGatheredTotal; s0 = world.BeastsSlainTotal;
                d0 = world.DevouredTotal; p0 = world.PassedAwayTotal;
            }
        }

        // 终判：账平是硬门槛；各组形态分类（生态学口径）
        var lastPop = world.Cultivators.Count;
        var flowing = world.HerbGatheredTotal - g0 + world.BeastsSlainTotal - s0
                    + world.DevouredTotal - d0 + world.PassedAwayTotal - p0 > 0;
        var form = tag switch
        {
            'A' when !flowing => "死水态（草满自停 · 兽满驻留 · 钱包沉底）",
            'B' when lastPop == 0 => "一世终局（归天完毕 · 回死水）",
            'C' when lastPop > 0 && flowing => $"活循环（人口 {popMin}~{popMax} 振荡）",
            _ => "未分类（见末窗数据）",
        };
        Console.WriteLine($"  终态：{form} · 末窗人口 {lastPop} · 误差峰值 {errMax}");
        var ok = errMax == 0;
        if (!ok) Console.WriteLine("  FAIL: 账本漂移");
        return ok;
    }

    private static long HerbQi(WildsWorld world)
    {
        long sum = 0;
        foreach (var h in world.Herbs) sum += h.Stored.Strands;
        return sum;
    }

    private static long BeastQi(WildsWorld world)
    {
        long sum = 0;
        foreach (var b in world.Beasts) sum += b.Stored.Strands;
        return sum;
    }
}
