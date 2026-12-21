using QiCycle.Domain.Common;

namespace QiCycle.Domain.Emergence;

/// <summary>
/// 自涌现实验中的一个低阶修士（只带生存与积累目标，不预置职业）。
/// 他的营生由规则下的选择决定：野采 → 攒够本钱后自己决定开荒/占矿 → 再决定建坊炼制。
/// </summary>
public sealed class EmergentAgent
{
    public int Id { get; }

    public bool Alive { get; internal set; } = true;

    /// <summary>随身灵气（可花、可投资、要扣口粮）。</summary>
    public Qi Qi { get; internal set; }

    /// <summary>手头生药（可换灵气，也可作炼制原料——仍是灵气载体，计入守恒）。</summary>
    public Qi RawHerbs { get; internal set; }

    public bool HasField { get; internal set; }
    public bool HasWorkshop { get; internal set; }

    /// <summary>所占矿脉剩余可采量（0 = 无矿/已枯竭）。</summary>
    public long MineRemainingQi { get; internal set; }
    public bool HasMine => MineRemainingQi > 0;

    public long WildTicksTotal { get; internal set; }
    public long FieldTicksTotal { get; internal set; }
    public long MineTicksTotal { get; internal set; }
    public long ProcessTicksTotal { get; internal set; }

    public long WildRawTotal { get; internal set; }
    public long FieldRawTotal { get; internal set; }
    public long MineQiTotal { get; internal set; }
    public long ProcessSalesTotal { get; internal set; }
    public long ProcessRevenueQiTotal { get; internal set; }
    public long StartupSpentQiTotal { get; internal set; }
    public long UpkeepPaidQiTotal { get; internal set; }

    public string LastAction { get; internal set; } = "未定";

    public Qi TotalWealth => Qi + RawHerbs;

    internal EmergentAgent(int id) => Id = id;
}

/// <summary>
/// 自涌现实验（约化模型）：不预置产业与职业，只给可做之事与成本/风险/收益，
/// 观察低阶修士群体能否自己长出「野采 → 种养 → 采掘/炼制」的产业分工。
///
/// 账的口径照旧：立账之盘 = 环境钱包 + 众修士（随身灵气＋生药）+ 外市成品库存 + 外市买家池。
/// 一切转移只在账内搬——
///   · 口粮/开荒/占矿/建坊投入：修士 → 环境钱包（不销毁、不新增）；
///   · 野采/种养/采矿产出：环境钱包 → 修士（受钱包余额钳制）；
///   · 炼制：生药 → 成品（成品蕴灵 ≤ 原料），售予外市：成品入外市库存、灵气自买家池入修士；
///   · 生药换灵气：修士账户内 1:1 折算（不动钱包）；
///   · 陨落/饿殍：随身灵气＋生药全额归还环境钱包。
/// 逐息误差必须为 0——涌现出来的产业，一缕灵气也不多。
/// </summary>
public sealed class EmergentEconomy
{
    private readonly EmergenceRules _rules;
    private readonly IRng _rng;
    private readonly List<EmergentAgent> _agents = new();

    private long _walletQi;
    private long _externalPoolQi;
    private long _externalInventoryQi;
    private int _freeFields;
    private int _freeMines;

    public EmergenceRules Rules => _rules;
    public long Tick { get; private set; }
    public long InitialTotalQi => _rules.InitialTotalQi;
    public long WalletQi => _walletQi;
    public long ExternalPoolQi => _externalPoolQi;
    public long ExternalInventoryQi => _externalInventoryQi;
    public IReadOnlyList<EmergentAgent> Agents => _agents;

    public long DeathsTotal { get; private set; }
    public long FreeFields => _freeFields;
    public long FreeMines => _freeMines;

    public long FirstFieldTick { get; private set; }
    public long FirstWorkshopTick { get; private set; }
    public long FirstMineTick { get; private set; }
    public long FieldClaimsTotal { get; private set; }
    public long MineClaimsTotal { get; private set; }
    public long WorkshopBuildsTotal { get; private set; }

    public long WildRawTotal { get; private set; }
    public long FieldRawTotal { get; private set; }
    public long MineQiTotal { get; private set; }
    public long WorkshopSalesTotal { get; private set; }
    public long WorkshopRevenueQiTotal { get; private set; }
    public long WorkshopOutputQiTotal { get; private set; }
    public long StartupInvestedTotal { get; private set; }
    public long UpkeepPaidTotal { get; private set; }
    public long RawToQiConvertedTotal { get; private set; }
    public long DepositReturnedTotal { get; private set; }

    public long MaxAuditError { get; private set; }

    public EmergentEconomy(EmergenceRules rules, IRng rng)
    {
        _rules = rules;
        _rng = rng;
        _freeFields = rules.MaxFields;
        _freeMines = rules.MaxMines;
        _walletQi = rules.InitialTotalQi - rules.ExternalBuyerPoolQi;
        _externalPoolQi = rules.ExternalBuyerPoolQi;

        for (var i = 0; i < rules.InitialAgents; i++)
        {
            var agent = new EmergentAgent(i + 1);
            var grant = Math.Min(rules.StartingAgentQi, _walletQi);
            _walletQi -= grant;
            agent.Qi = Qi.Of(grant);
            _agents.Add(agent);
        }

        AuditOrThrow();
    }

    /// <summary>演化一息：口粮 → 投资选择 → 生产/炼制 → 生药折灵气 → 核账。</summary>
    public void EvolveOneTick()
    {
        Tick++;
        StepUpkeep();
        StepInvest();
        StepProduce();
        StepSettleRaw();
        AuditOrThrow();
    }

    /// <summary>当前守恒误差：立账之盘 −（钱包＋修士持有＋外市库存＋外市买家池）。</summary>
    public long AuditError()
    {
        long sum = _walletQi + _externalPoolQi + _externalInventoryQi;
        foreach (var agent in _agents)
        {
            if (!agent.Alive) continue;
            sum += agent.Qi.Strands + agent.RawHerbs.Strands;
        }
        return InitialTotalQi - sum;
    }

    private void AuditOrThrow()
    {
        var err = AuditError();
        if (Math.Abs(err) > Math.Abs(MaxAuditError)) MaxAuditError = err;
        if (err != 0)
            throw new InvalidOperationException($"自涌现实验守恒被破：误差 {err}（第 {Tick} 息）");
    }

    // ---- 1. 口粮：活命是硬约束；交不起口粮者退出（随身全部归还环境） ----

    private void StepUpkeep()
    {
        var upkeep = _rules.UpkeepPerTick;
        foreach (var agent in _agents)
        {
            if (!agent.Alive) continue;

            if (agent.Qi.Strands < upkeep && agent.RawHerbs.IsPositive)
            {
                var swap = Math.Min(agent.RawHerbs.Strands, upkeep - agent.Qi.Strands);
                agent.RawHerbs -= Qi.Of(swap);
                agent.Qi += Qi.Of(swap);
                RawToQiConvertedTotal += swap;
            }

            if (agent.Qi.Strands < upkeep)
            {
                Die(agent, "饿殍");
                continue;
            }

            agent.Qi -= Qi.Of(upkeep);
            agent.UpkeepPaidQiTotal += upkeep;
            _walletQi += upkeep;
            UpkeepPaidTotal += upkeep;
        }
    }

    // ---- 2. 投资选择：没有任何人指派职业，谁攒够本钱、谁认为划算，谁自己转行 ----

    private void StepInvest()
    {
        var r = _rules;
        var wildMean = r.WildExpectedRawPerTick;

        foreach (var agent in _agents)
        {
            if (!agent.Alive) continue;

            // 第一产业内部：先看自己够不够得着更划算的那一项
            if (!agent.HasField && !agent.HasMine)
            {
                var canField = _freeFields > 0 && agent.Qi.Strands >= r.FieldStartupCost
                               && r.FieldYieldRawPerTick > wildMean;
                var canMine = _freeMines > 0 && agent.Qi.Strands >= r.MineStartupCost
                              && r.MineYieldQiPerTick > wildMean;
                var minePreferred = canMine && r.MineYieldQiPerTick > r.FieldYieldRawPerTick;

                if (minePreferred)
                {
                    ClaimMine(agent);
                }
                else if (canField)
                {
                    ClaimField(agent);
                }
                else if (canMine)
                {
                    ClaimMine(agent);
                }
            }

            // 第二产业：只有成品卖价高于原料价值、且外市还有足够需求时才值得建坊
            if (r.AllowProcessing && !agent.HasWorkshop
                && agent.Qi.Strands >= r.WorkshopStartupCost
                && r.WorkshopSalePriceQi > r.WorkshopInputRaw
                && _externalPoolQi >= Math.Max(r.WorkshopSalePriceQi, r.WorkshopMinRemainingDemandQi))
            {
                PayStartup(agent, r.WorkshopStartupCost);
                agent.HasWorkshop = true;
                WorkshopBuildsTotal++;
                if (FirstWorkshopTick == 0) FirstWorkshopTick = Tick;
            }
        }
    }

    private void ClaimField(EmergentAgent agent)
    {
        PayStartup(agent, _rules.FieldStartupCost);
        _freeFields--;
        agent.HasField = true;
        FieldClaimsTotal++;
        if (FirstFieldTick == 0) FirstFieldTick = Tick;
    }

    private void ClaimMine(EmergentAgent agent)
    {
        PayStartup(agent, _rules.MineStartupCost);
        _freeMines--;
        agent.MineRemainingQi = _rules.MineCapacityQi;
        MineClaimsTotal++;
        if (FirstMineTick == 0) FirstMineTick = Tick;
    }

    private void PayStartup(EmergentAgent agent, long cost)
    {
        agent.Qi -= Qi.Of(cost);
        agent.StartupSpentQiTotal += cost;
        _walletQi += cost;
        StartupInvestedTotal += cost;
    }

    // ---- 3. 生产：野采 / 种养 / 采掘 + 自愿炼制 ----

    private void StepProduce()
    {
        var r = _rules;
        foreach (var agent in _agents)
        {
            if (!agent.Alive) continue;

            if (agent.HasMine)
            {
                var take = Math.Min(Math.Min(r.MineYieldQiPerTick, agent.MineRemainingQi), _walletQi);
                if (take > 0)
                {
                    _walletQi -= take;
                    agent.Qi += Qi.Of(take);
                    agent.MineRemainingQi -= take;
                    agent.MineTicksTotal++;
                    agent.MineQiTotal += take;
                    MineQiTotal += take;
                    agent.LastAction = "采掘";
                }
                if (agent.MineRemainingQi <= 0)
                {
                    // 矿脉枯竭：资源耗尽，占地不再产出（不回收成新矿）
                    agent.MineRemainingQi = 0;
                }
            }
            else if (agent.HasField)
            {
                var draw = Math.Min(r.FieldYieldRawPerTick, _walletQi);
                if (draw > 0)
                {
                    _walletQi -= draw;
                    agent.RawHerbs += Qi.Of(draw);
                    agent.FieldTicksTotal++;
                    agent.FieldRawTotal += draw;
                    FieldRawTotal += draw;
                    agent.LastAction = "种养";
                }
            }
            else
            {
                agent.WildTicksTotal++;
                agent.LastAction = "野采";
                var roll = _rng.NextLong(1, 100);
                if (roll <= r.WildSuccessPercent)
                {
                    var yield = _rng.NextLong(r.WildMinYieldRaw, r.WildMaxYieldRaw);
                    var draw = Math.Min(yield, _walletQi);
                    if (draw > 0)
                    {
                        _walletQi -= draw;
                        agent.RawHerbs += Qi.Of(draw);
                        agent.WildRawTotal += draw;
                        WildRawTotal += draw;
                    }
                }

                // 野采有风险：遇险陨落，随身全部归还环境
                if (_rng.NextLong(1, 1000) <= r.WildDeathPermille)
                {
                    Die(agent, "野采遇险");
                    continue;
                }
            }

            // 炼制（第二产业）：耗生药出成品，售予外市——成品入外市库存、灵气自买家池入修士
            if (r.AllowProcessing && agent.HasWorkshop
                && agent.RawHerbs.Strands >= r.WorkshopInputRaw
                && _externalPoolQi >= r.WorkshopSalePriceQi
                && r.WorkshopSalePriceQi > 0)
            {
                var rawIn = r.WorkshopInputRaw;
                var product = Math.Min(r.WorkshopOutputQi, rawIn);
                var residue = rawIn - product;
                agent.RawHerbs -= Qi.Of(rawIn);
                agent.RawHerbs += Qi.Of(residue);

                _externalInventoryQi += product;
                _externalPoolQi -= r.WorkshopSalePriceQi;
                agent.Qi += Qi.Of(r.WorkshopSalePriceQi);
                WorkshopOutputQiTotal += product;
                WorkshopRevenueQiTotal += r.WorkshopSalePriceQi;
                WorkshopSalesTotal++;
                agent.ProcessSalesTotal++;
                agent.ProcessRevenueQiTotal += r.WorkshopSalePriceQi;
                agent.ProcessTicksTotal++;
                agent.LastAction = "炼制";
            }
        }
    }

    // ---- 4. 生药折灵气：不自建作坊的产出直接换成随身灵气（1:1，不外流） ----

    private void StepSettleRaw()
    {
        foreach (var agent in _agents)
        {
            if (!agent.Alive || agent.HasWorkshop) continue;
            if (!agent.RawHerbs.IsPositive) continue;
            RawToQiConvertedTotal += agent.RawHerbs.Strands;
            agent.Qi += agent.RawHerbs;
            agent.RawHerbs = Qi.Zero;
        }
    }

    private void Die(EmergentAgent agent, string reason)
    {
        var returned = agent.Qi.Strands + agent.RawHerbs.Strands;
        if (returned > 0)
        {
            _walletQi += returned;
            DepositReturnedTotal += returned;
        }
        agent.Qi = Qi.Zero;
        agent.RawHerbs = Qi.Zero;

        if (agent.HasField)
        {
            agent.HasField = false;
            _freeFields++;
        }
        if (agent.HasWorkshop) agent.HasWorkshop = false;
        if (agent.MineRemainingQi > 0)
        {
            agent.MineRemainingQi = 0;
            _freeMines++;
        }

        agent.Alive = false;
        agent.LastAction = reason;
        DeathsTotal++;
    }

    public EmergenceReport Snapshot()
    {
        int alive = 0, wild = 0, fields = 0, mines = 0, workshops = 0, transitioned = 0;
        long agentQi = 0, agentRaw = 0;
        foreach (var agent in _agents)
        {
            if (!agent.Alive) continue;
            alive++;
            agentQi += agent.Qi.Strands;
            agentRaw += agent.RawHerbs.Strands;
            if (agent.HasField) fields++;
            if (agent.HasMine) mines++;
            if (agent.HasWorkshop) workshops++;
            if (!agent.HasField && !agent.HasMine) wild++;
            if (agent.WildTicksTotal > 0 && (agent.HasField || agent.HasMine || agent.HasWorkshop))
                transitioned++;
        }

        return new EmergenceReport(
            Tick,
            _rules.InitialAgents,
            alive,
            DeathsTotal,
            wild,
            fields,
            mines,
            workshops,
            transitioned,
            FirstFieldTick,
            FirstMineTick,
            FirstWorkshopTick,
            FieldClaimsTotal,
            MineClaimsTotal,
            WorkshopBuildsTotal,
            WildRawTotal,
            FieldRawTotal,
            MineQiTotal,
            WorkshopSalesTotal,
            WorkshopRevenueQiTotal,
            WorkshopOutputQiTotal,
            StartupInvestedTotal,
            UpkeepPaidTotal,
            _externalPoolQi,
            _externalInventoryQi,
            agentQi,
            agentRaw,
            _walletQi,
            MaxAuditError,
            AuditError() == 0);
    }
}

/// <summary>自涌现实验一局的结果（观察指标——不是预设指标）。</summary>
public sealed record EmergenceReport(
    long Ticks,
    int InitialAgents,
    int AliveAgents,
    long DeathsTotal,
    int WildOnlyAgents,
    int FieldOwners,
    int MineOwners,
    int WorkshopOwners,
    int TransitionedFromWild,
    long FirstFieldTick,
    long FirstMineTick,
    long FirstWorkshopTick,
    long FieldClaimsTotal,
    long MineClaimsTotal,
    long WorkshopBuildsTotal,
    long WildRawTotal,
    long FieldRawTotal,
    long MineQiTotal,
    long WorkshopSalesTotal,
    long WorkshopRevenueQiTotal,
    long WorkshopOutputQiTotal,
    long StartupInvestedTotal,
    long UpkeepPaidTotal,
    long ExternalPoolRemainingQi,
    long ExternalInventoryQi,
    long AgentQiTotal,
    long AgentRawTotal,
    long WalletQi,
    long MaxAuditError,
    bool AuditPassed);
