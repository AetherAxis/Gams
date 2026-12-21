using QiCycle.Application.Rng;
using QiCycle.Domain.Emergence;
using Xunit;

namespace QiCycle.Tests;

/// <summary>
/// 自涌现实验（DESIGN.md 2.11 产业阶梯 / 2.12 底层分工）：
/// 不预置职业、不预置产业，只给可做之事与成本/风险/收益，观察低阶修士群体
/// 能否自己长出「野采 → 种养 → 采掘 / 炼制」的产业分工，并做反事实对照。
/// </summary>
public class EmergenceTests
{
    private static EmergenceReport Run(EmergenceRules rules, ulong seed, long ticks, out EmergentEconomy economy)
    {
        economy = new EmergentEconomy(rules, new SeededRng(seed));
        for (var t = 0; t < ticks; t++)
        {
            economy.EvolveOneTick();
            Assert.Equal(0, economy.AuditError());
            Assert.Equal(0, economy.MaxAuditError);
        }
        return economy.Snapshot();
    }

    [Fact]
    public void 无预设分工_野采种养炼制采掘自涌现_守恒逐息为零()
    {
        // 开局：没有任何田、矿、作坊，也没有被指派职业——所有人都是无产的野采者
        var initial = new EmergentEconomy(EmergenceRules.Standard, new SeededRng(7));
        var start = initial.Snapshot();
        Assert.Equal(0, start.FieldOwners);
        Assert.Equal(0, start.MineOwners);
        Assert.Equal(0, start.WorkshopOwners);
        Assert.Equal(start.InitialAgents, start.WildOnlyAgents);
        Assert.Equal(0, start.FirstFieldTick);
        Assert.Equal(0, start.FirstMineTick);
        Assert.Equal(0, start.FirstWorkshopTick);

        var report = Run(EmergenceRules.Standard, seed: 7, ticks: 300, out var economy);
        var agents = economy.Agents;

        // 没有谁被分配职业：所有后来有产业的人都先做过野采（自己攒够本钱转行）
        Assert.True(report.TransitionedFromWild > 0);
        Assert.All(agents.Where(a => a.HasField || a.HasWorkshop || a.HasMine),
            a => Assert.True(a.WildTicksTotal > 0));

        // 产业自己长出来，且先后顺序由本金与收益决定：先活下来的野采者开荒，再建坊/占矿
        Assert.True(report.FirstFieldTick > 0);
        Assert.True(report.FieldClaimsTotal > 0);
        Assert.True(report.FirstWorkshopTick > report.FirstFieldTick,
            $"作坊应在种养之后出现：田 {report.FirstFieldTick} · 坊 {report.FirstWorkshopTick}");
        Assert.True(report.WorkshopBuildsTotal > 0);
        Assert.True(report.FirstMineTick > 0);
        Assert.True(report.MineClaimsTotal > 0);
        Assert.True(report.WorkshopSalesTotal > 0);
        Assert.True(report.WorkshopRevenueQiTotal > 0);
        Assert.True(report.ExternalInventoryQi > 0);

        // 三类生产都在发生：野采（出身）、种养（成片底仓）、采掘（矿脉）、炼制（第二产业）
        Assert.True(report.WildRawTotal > 0);
        Assert.True(report.FieldRawTotal > report.WildRawTotal / 4); // 成片田成为主产出底仓
        Assert.True(report.MineQiTotal > 0);
        Assert.True(report.WorkshopOutputQiTotal > 0);

        // 守恒：整数账逐息为零（运行中已逐息断言）
        Assert.True(report.AuditPassed);
        Assert.Equal(0, report.MaxAuditError);
        Assert.Equal(economy.InitialTotalQi,
            report.WalletQi + report.AgentQiTotal + report.AgentRawTotal
            + report.ExternalPoolRemainingQi + report.ExternalInventoryQi);

        // 外市购买力有上限：溢价不是无限套利——买家池最终被买空、成品留在外市库存
        Assert.True(report.ExternalPoolRemainingQi <= EmergenceRules.Standard.WorkshopSalePriceQi);
        Assert.True(report.WorkshopSalesTotal * EmergenceRules.Standard.WorkshopSalePriceQi
                    + report.ExternalPoolRemainingQi == EmergenceRules.Standard.ExternalBuyerPoolQi);
    }

    [Fact]
    public void 反事实_无溢价则无人建坊_第一产业仍自发生长()
    {
        // 成品卖价等于原料价值：炼制没有附加值，不值得投本钱建坊
        var rules = EmergenceRules.Standard with
        {
            WorkshopSalePriceQi = EmergenceRules.Standard.WorkshopInputRaw,
        };
        var report = Run(rules, seed: 7, ticks: 300, out _);
        Assert.Equal(0, report.FirstWorkshopTick);
        Assert.Equal(0, report.WorkshopBuildsTotal);
        Assert.Equal(0, report.WorkshopOwners);
        Assert.Equal(0, report.WorkshopSalesTotal);
        Assert.True(report.FieldClaimsTotal > 0);
        Assert.True(report.MineClaimsTotal > 0);
        Assert.True(report.AuditPassed);
    }

    [Fact]
    public void 反事实_种养收益低于野采则无人开荒()
    {
        // 把成片田收益调到不如野采（期望 1.8 缕/息）：没人被指定去种田，自然也没人开荒
        var rules = EmergenceRules.Standard with
        {
            FieldYieldRawPerTick = 1,
            MaxMines = 0,
        };
        var report = Run(rules, seed: 7, ticks: 200, out _);
        Assert.Equal(0, report.FirstFieldTick);
        Assert.Equal(0, report.FieldClaimsTotal);
        Assert.Equal(0, report.FieldOwners);
        Assert.Equal(0, report.FieldRawTotal);
        Assert.True(report.WildRawTotal > 0);
        Assert.True(report.WildOnlyAgents > 0);
        Assert.True(report.AuditPassed);
    }

    [Fact]
    public void 反事实_野采风险越高_死亡越多_开荒越少()
    {
        var safe = Run(EmergenceRules.Standard, seed: 11, ticks: 200, out _);
        var riskyRules = EmergenceRules.Standard with
        {
            WildDeathPermille = 200, // 20%/息：野采九死一生
        };
        var risky = Run(riskyRules, seed: 11, ticks: 200, out _);

        Assert.True(risky.DeathsTotal > safe.DeathsTotal,
            $"高风险野采应死更多人：安全 {safe.DeathsTotal} · 高危 {risky.DeathsTotal}");
        Assert.True(risky.FieldClaimsTotal < safe.FieldClaimsTotal,
            $"高风险下更少人攒够本钱开荒：安全 {safe.FieldClaimsTotal} · 高危 {risky.FieldClaimsTotal}");
        Assert.True(risky.AuditPassed);
        Assert.True(safe.AuditPassed);
    }

    [Fact]
    public void 多种子_同样规则长出不同细节_但都守恒且无单一脚本()
    {
        var outcomes = new HashSet<(long MineTick, long WildRaw, long Deaths, long WorkshopBuilds)>();
        foreach (var seed in new ulong[] { 1, 7, 42, 2026 })
        {
            var report = Run(EmergenceRules.Standard, seed, 240, out _);
            Assert.True(report.AuditPassed, $"种子 {seed} 守恒失败");
            Assert.True(report.FieldClaimsTotal > 0, $"种子 {seed} 未出现种养");
            Assert.True(report.WorkshopBuildsTotal > 0, $"种子 {seed} 未出现炼制");
            Assert.True(report.FirstFieldTick > 0);
            outcomes.Add((report.FirstMineTick, report.WildRawTotal, report.DeathsTotal, report.WorkshopBuildsTotal));
        }

        // 同一套规则、不同种子：涌现的时点与规模不是写死的唯一剧本
        Assert.True(outcomes.Count > 1, "多种子的涌现细节不应完全相同");
    }
}
