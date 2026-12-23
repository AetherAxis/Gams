using QiCycle.Domain.Common;
using QiCycle.Domain.Rules;


namespace QiCycle.Domain.Mortals;

/// <summary>
/// 修士（③ 中转容器）——天地灵气的搬运工：<b>不直接引地脉</b>（铁律，DESIGN.md 一·3），
/// 只能采灵药炼化为体内灵气；寿尽坐化，随身灵气＋已炼修为一并归还创世钱包。
///
/// 账户两格（DESIGN.md 2.2）：<see cref="Qi"/>（随身灵气——可花）与
/// <see cref="Invested"/>（已炼修为——锁定，只随坐化归还）。突破成功把灵气炼入修为
/// （账户内转移，不动钱包），失败则四成溃散归还钱包。天梯见本地规则：
/// 修为沿「需求＝base×1.35^层」逐层攀爬，<see cref="IsCapped"/>＝本地封顶
/// （筑基圆满——再往上要更大的天地，那是后续阶梯的徙出）。
///
/// 走账由聚合根执行：采集是「灵药 → 修士」的易主，突破炼化是账户内转移，
/// 坐化与溃散是「修士 → 钱包」的归还。速率小数攒够一缕才入账（整数账纪律）。
/// </summary>
public sealed class Cultivator
{
    public CultivatorId Id { get; }

    /// <summary>账本落款名（名册认人，重名按代次加注——账本另有编号）。</summary>
    public string LedgerName { get; }

    /// <summary>灵根（降生掷定，一生不移）。</summary>
    public SpiritRoot Root { get; private set; }

    /// <summary>随身灵气（采自灵药、尚未炼化，缕）。</summary>
    public Qi Qi { get; private set; }

    /// <summary>已炼修为（突破炼入、锁定至坐化，缕）。</summary>
    public Qi Invested { get; private set; }

    /// <summary>持有灵石（枚）——封灵恒定的实物，占灵气盘（每枚 StoneQi 缕计持有）；
    /// 坐化时随身传承（灵石是实物，人走了钱还在——DESIGN.md 2.7 遗产存续）。</summary>
    public int Stones { get; private set; }

    /// <summary>境界（天梯下标：0 炼气 · 1 筑基——空天梯局恒 0）。</summary>
    public int RealmIndex { get; private set; }

    /// <summary>层（境界内 0 起）。</summary>
    public int Layer { get; private set; }

    /// <summary>本地封顶（天梯之巅：修为到此为止，无层可破、无药可采）。</summary>
    public bool IsCapped { get; private set; }

    public long AgeInTicks { get; private set; }

    /// <summary>寿元（息，觉醒时掷定；大境界一成随之而宽）。</summary>
    public long LifespanInTicks { get; private set; }

    /// <summary>采集意愿余数（百万分之一缕）——攒够一缕才采。</summary>
    private long _harvestCarryMicro;

    /// <summary>突破尝试倒计时（息）——空天梯局不用。</summary>
    internal double BreakTimer { get; set; }

    /// <summary>本境界大境界门已掷次数（v16：一生限次；晋升新境界即清零重来）。</summary>
    public int GateAttempts { get; private set; }

    /// <summary>门后冷却（息——败者疗伤；只在尝试节律到点时检查并递减）。</summary>
    internal double GateCooldown { get; set; }

    /// <summary>束装盘桓倒计时（息；负 = 未起念）——封顶者徙出前的犹豫，
    /// 唯 World 的迁徙步可用。</summary>
    internal double LeaveTimer { get; set; } = -1.0;

    internal Cultivator(CultivatorId id, string ledgerName, SpiritRoot root, long lifespanInTicks)
    {
        Id = id;
        LedgerName = ledgerName;
        Root = root;
        LifespanInTicks = lifespanInTicks;
    }

    /// <summary>寿尽（该坐化了——灵气与修为全额归还，位子腾出）。</summary>
    public bool HasLivedOut() => AgeInTicks >= LifespanInTicks;

    internal void AgeOneTick() => AgeInTicks++;

    /// <summary>聚合根入账：采得的灵气入体（账面易主——战利品等「吸收」请走 Absorb）。</summary>
    internal void Receive(Qi amount) => Qi += amount;

    /// <summary>
    /// 吸收入体（杀兽即吞兽躯等载体直入口）：**当场进入炼化（修炼中）**——
    /// 蕴藏期满才转为可用灵气（2026-12-23 拍板「所有吸收灵气，都有一个炼化的时间」）；
    /// 蕴藏期间不计战力（正在炼化时兽又至，人没变强——时间瓶颈在战力上也成立）。
    /// </summary>
    internal void Absorb(Qi amount, long digestTicks)
    {
        if (amount.Strands <= 0) return;
        _digesting.Add((amount, AgeInTicks + digestTicks));
    }

    /// <summary>聚合根入账：付出随身灵气（播种等付出行为的出账口——与 Receive 对偶；
    /// 阶梯七垦·一：种苗从人付给田，劳动有来路也有去路）。</summary>
    internal void Spend(Qi amount) => Qi -= amount;

    private readonly List<string> _manuals = new();

    /// <summary>已习功法册（政·五买功法记名——知识不是灵气、不占盘不入账；
    /// 名册供技能实效查证：灵农诀在手，种田真的变快）。</summary>
    public IReadOnlyList<string> Manuals => _manuals;

    /// <summary>功法习得入册（坊市售书成功时记——买过就是学过，无重学）。</summary>
    internal void LearnManual(string name)
    {
        if (!_manuals.Contains(name)) _manuals.Add(name);
    }

    private readonly List<Pill> _pills = new();

    /// <summary>随身丹药（载体——蕴灵计入持有；丹是加工品：炼化快而全额，破境的钥匙）。</summary>
    public IReadOnlyList<Pill> Pills => _pills;

    /// <summary>丹药入手（坊市售丹——丹易主归修士随身携带）。</summary>
    internal void ReceivePill(Pill pill) => _pills.Add(pill);

    private readonly List<(Qi Amount, long DueAge)> _digesting = new();

    /// <summary>药力蕴藏（吃下未炼化——占盘但**不计战力、不计攒满**：修炼与闯门
    /// 只认已炼化灵气，药力在身未化等于没有；坐化/转世随全额归还，一缕不灭）。</summary>
    public Qi Digesting => Qi.Of(_digesting.Sum(d => d.Amount.Strands));

    /// <summary>
    /// 每息炼化步：到期笔转可用灵气（世界时序在年龄步后驱动）。
    /// 返回本息到账额（零 = 无笔到期）。
    /// </summary>
    internal Qi TickDigest()
    {
        if (_digesting.Count == 0) return Qi.Zero;
        long settled = 0;
        for (var i = _digesting.Count - 1; i >= 0; i--)
        {
            if (AgeInTicks < _digesting[i].DueAge) continue;
            settled += _digesting[i].Amount.Strands;
            Qi += _digesting[i].Amount;
            _digesting.RemoveAt(i);
        }
        return settled == 0 ? Qi.Zero : Qi.Of(settled);
    }

    /// <summary>
    /// 吃丹（丹 → 修士）：药力**蕴藏体内**、炼化期满**全额**转为可用灵气——
    /// 合炼把三味灵气装进易吸收的形态，故丹化得快（一年）且一分不损；
    /// 入口不退（吃下去就是吃下去了）。
    /// </summary>
    internal Qi EatPill(Pill pill, long digestTicks)
    {
        if (!_pills.Remove(pill)) return Qi.Zero;
        _digesting.Add((pill.Qi, AgeInTicks + digestTicks));
        return pill.Qi;
    }

    /// <summary>
    /// 吃生药（直接服用灵植原株）：**慢而半损**——生药是原料不是成品，
    /// 吃下余缕当场散佚（吃时即散）、转化份额**蕴藏**体内（原料难化，炼化期比丹长一倍），
    /// 期满才转为可用灵气（DESIGN 修士章「直接服用……转化率低」；最初期有点用，
    /// 正路是卖给镇里合炼成丹）。散佚归还不是修士的事——
    /// 由聚合根送回钱包（Cultivator 不持钱包引用）。
    /// </summary>
    internal (Qi Ingested, Qi Wasted) EatRawHerb(Qi herb, int conversionPercent, long digestTicks)
    {
        var percent = Math.Clamp(conversionPercent, 0, 100);
        var ingested = herb.Strands * percent / 100;
        var wasted = herb.Strands - ingested;
        Qi -= Qi.Of(herb.Strands);      // 整株吃下
        _digesting.Add((Qi.Of(ingested), AgeInTicks + digestTicks)); // 药力蕴藏——生药难化
        return (Qi.Of(ingested), Qi.Of(wasted));
    }

    /// <summary>突破成功：本层需求灵气炼入修为（聚合根已保证 Qi ≥ need）。</summary>
    internal void Refine(Qi need)
    {
        Qi -= need;
        Invested += need;
    }

    /// <summary>突破失败：四成灵气溃散（聚合根负责送回钱包）。</summary>
    internal void Dissipate(Qi amount) => Qi -= amount;

    /// <summary>层进一（聚合根随后裁决境界晋升或封顶）。</summary>
    internal void AdvanceLayer() => Layer++;

    /// <summary>大境界晋升：层归零，寿元抬至新境界上限（取 max）；
    /// 门限清零——新境界有新的门。</summary>
    internal void AdvanceRealm(long lifespanFloorTicks)
    {
        RealmIndex++;
        Layer = 0;
        GateAttempts = 0;
        GateCooldown = 0;
        HadGatePill = false;   // 新境界有新的门——新钥匙要新服
        LifespanInTicks = Math.Max(LifespanInTicks, lifespanFloorTicks);
    }

    /// <summary>门内掷过一次（v16 一生限次计数）。</summary>
    internal void SpendGateAttempt() => GateAttempts++;

    /// <summary>本境门丹已服（修·二两段式：服丹在先、破关在后——掷毕/晋升/转世即清；
    /// 生食攒满而未服丹，攒得再满也进不了门）。</summary>
    internal bool HadGatePill { get; set; }

    /// <summary>钉在最后一层、封顶（本地天梯之巅）。</summary>
    internal void MarkCapped(int lastLayer)
    {
        Layer = lastLayer;
        IsCapped = true;
    }

    /// <summary>解封（阶梯六：上级天地更宽——本地之巅只是上级半山。
    /// 唯 World 在「目的地确有更高境」时才可唤；否则至境坐化）。</summary>
    internal void UnmarkCapped() => IsCapped = false;

    /// <summary>坐化结算：随身灵气＋已炼修为＋**蕴藏药力**全额归还（聚合根送回钱包并销名；
    /// 持石不在此列——实物随身传承。药力未化不灭，只是人没了）。</summary>
    internal Qi TakeAll()
    {
        var total = Qi + Invested + Digesting;
        Qi = Qi.Zero;
        Invested = Qi.Zero;
        _digesting.Clear();
        _harvestCarryMicro = 0;
        return total;
    }

    /// <summary>挥镐入账：持石增加（枚——聚合根已从矿藏易主）。</summary>
    internal void ReceiveStones(int count) => Stones += count;

    /// <summary>随身灵石尽数取出（死亡结算「物品可以拿走」——决斗归胜者，兽噬则遗落原地）。</summary>
    internal int TakeStones()
    {
        var stones = Stones;
        Stones = 0;
        return stones;
    }

    /// <summary>付石入账：持石减少（枚——知识交易等，灵石易主给卖方/坊市，不走灵气账）。</summary>
    internal void SpendStones(int count) => Stones -= count;

    /// <summary>碎石入账：持石减少、封灵转入随身灵气（聚合根已按枚计账）。</summary>
    internal void CrushStones(int count, Qi sealedQi)
    {
        Stones -= count;
        Qi += Qi.Of(sealedQi.Strands * count);
    }

    /// <summary>
    /// 转世重修：修为与灵气归还后，境界归零、灵根重掷（资质是命，转世重掷——DESIGN.md 3.3）；
    /// 灵石随身传承（遗产存续）。寿元回凡人身板。
    /// </summary>
    internal void Rebirth(SpiritRoot newRoot, long lifespanInTicks)
    {
        RealmIndex = 0;
        Layer = 0;
        IsCapped = false;
        Qi = Qi.Zero;
        Invested = Qi.Zero;
        _harvestCarryMicro = 0;
        Root = newRoot;
        AgeInTicks = 0;
        LifespanInTicks = lifespanInTicks;
        GateAttempts = 0;   // 转世重修：新的命，新的门
        GateCooldown = 0;
        _digesting.Clear(); // 未化药力随前世归还（一缕不灭）
        HadGatePill = false;
    }

    /// <summary>
    /// 累加本息的采集意愿（百万分缕），返回攒够的整缕数——
    /// 「想要」而非「拿到」：灵田给不给、需求让不让，聚合根说了算。
    /// </summary>
    internal long AccumulateHarvestWant(long microPerTick)
    {
        _harvestCarryMicro += microPerTick;
        var whole = _harvestCarryMicro / Qi.MicroPerStrand;
        _harvestCarryMicro %= Qi.MicroPerStrand;
        return whole;
    }
}
