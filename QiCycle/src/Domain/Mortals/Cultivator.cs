using QiCycle.Content;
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

    /// <summary>层段（境界内三段：初期 0-2 层 · 中期 3-5 · 后期 6-8；跨境界续数——
    /// 炼气 0-2 · 筑基 3-5 · 金丹 6-8）：吸收效率的档位（对低阶药打折的依据）。</summary>
    public int Tier => RealmIndex * 3 + Layer / 3;

    /// <summary>修行已开脉（2026-12-25 十拍「吃了引气丹踏上修行路」——吐纳诀废止：开脉靠药不靠诀，
    /// 一服即成永久有效）。</summary>
    public bool HasStartedCultivation { get; private set; }

    /// <summary>服引气丹开脉（WildsWorld.EatPill 判名触发——「踏上修行路」）。</summary>
    internal void StartCultivation() => HasStartedCultivation = true;

    /// <summary>测试后门：直接开脉（造局用——跳过引气丹）。</summary>
    internal void StartCultivationForTest() => HasStartedCultivation = true;

    /// <summary>本地封顶（天梯之巅：修为到此为止，无层可破、无药可采）。</summary>
    public bool IsCapped { get; private set; }

    public long AgeInTicks { get; private set; }

    /// <summary>最近一次成交时的年龄（买卖触发劫修事件用——同息多笔只算一次）。</summary>
    public long LastTradeAge { get; private set; } = -1;

    /// <summary>
    /// 锁灵截止息（绘符代价——2026-12-24 拍板「类似受伤，但总灵气不变」）：
    /// 绘符后当期体内灵气不可动用——不闯门、不再绘符、战力不计随身灵气（只剩修为＋凡体血气）；
    /// **灵气账零转账**（总灵气一缕不少，锁的是「可用性」）；体力劳动与蕴藏炼化照走（生理过程不受锁）。
    /// 0＝未锁。
    /// </summary>
    public long QiLockedUntil { get; internal set; }

    /// <summary>聚合根标记：本息完成了一笔买卖（买货/卖货/买丹/买诀/挂单成交）。</summary>
    internal void MarkTrade() => LastTradeAge = AgeInTicks;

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
    /// 层段吸收效率（百分比整数）：**境界每高一段，对低阶药的吸收打对折**
    /// （2026-12-23 拍板「境界每高一层，对药物的吸收效率会打折扣」）——
    /// 药比人低 n 段效率 ×(折扣%)^n；药高于人（越级服药）不折——贵是经济的事，
    /// 天不打折。凡品（灵稻/生草/兽躯 grade 0）受层段折扣最深：灵稻只在初期顶用。
    /// </summary>
    internal int TierEfficiencyPercent(int grade, int tierDiscountPercent)
    {
        var eff = 100;
        for (var diff = Tier - grade; diff > 0; diff--) eff = eff * tierDiscountPercent / 100;
        return eff;
    }

    /// <summary>
    /// 蕴藏到期息（**炼化速度÷灵根倍率**——2026-12-23 拍板「炼化速度也加一个比例」：
    /// 「资质决定消化速度」的字面化——天品根半年化完一丹，伪根两年半才化完一味生药；
    /// 至少一息，凡根即原值）。时间比例不碰守恒账——快的不是灵气多，是化得快。
    /// </summary>
    private long DueAgeOf(long digestTicks)
        => AgeInTicks + Math.Max(1, (long)Math.Round(digestTicks / Root.Mult));

    /// <summary>
    /// 吸收入体（杀兽即吞兽躯等载体直入口）：**当场进入炼化（修炼中）**——
    /// 蕴藏期满才转为可用灵气（2026-12-23 拍板「所有吸收灵气，都有一个炼化的时间」）；
    /// 蕴藏期间不计战力（正在炼化时兽又至，人没变强——时间瓶颈在战力上也成立）。
    /// 兽躯是凡品（grade 0）野食——层段折扣同样适用：低阶妖兽的蕴灵养不动高段修士，
    /// 折扣掉的部分当场散佚归还天地（一缕不灭）。
    /// </summary>
    internal (Qi Ingested, Qi Wasted) Absorb(Qi amount, long digestTicks, int tierDiscountPercent)
    {
        var eff = TierEfficiencyPercent(0, tierDiscountPercent);
        var ingested = amount.Strands * eff / 100;
        var wasted = amount.Strands - ingested;
        if (ingested > 0) _digesting.Add((Qi.Of(ingested), DueAgeOf(digestTicks), null));
        return (Qi.Of(ingested), Qi.Of(wasted));
    }

    /// <summary>聚合根入账：付出随身灵气（播种等付出行为的出账口——与 Receive 对偶；
    /// 阶梯七垦·一：种苗从人付给田，劳动有来路也有去路）。</summary>
    internal void Spend(Qi amount)
    {
        Qi -= amount;
        TrimPillQiToQi();
    }

    private readonly List<string> _manuals = new();

    /// <summary>已习功法册（政·五买功法记名——知识不是灵气、不占盘不入账；
    /// 名册供技能实效查证：聚灵阵布田，种田真的变快）。</summary>
    public IReadOnlyList<string> Manuals => _manuals;

    private readonly List<string> _authoredManuals = new();

    /// <summary>自悟名册（涌·一涌现的技艺——**教权**所在：只有自悟者可传授；
    /// 买书/受业者可转用不可教——学生不成师，防链式传播稀释知识稀缺）。不入任何账。</summary>
    public IReadOnlyList<string> AuthoredManuals => _authoredManuals;

    /// <summary>自悟入册（涌·一涌现时刻记——与 LearnManual 同刻：悟出者既会也可教）。</summary>
    internal void AuthorManual(string name)
    {
        if (!_authoredManuals.Contains(name)) _authoredManuals.Add(name);
    }

    /// <summary>鬼修诀名（学得此诀即入鬼修一途——炼魂的前提；知识不入灵气账）。
    /// **自内容包读（content/manuals.yaml·ghost_manual，2026-12-25 二批并入）**——
    /// 与 EmergenceCatalog.GhostManualName 同源同包。万魂幡 2026-12-24 五拍回册（劫修持幡）。
    /// 十二拍（2026-12-25）诀谱清空：册中无此 id 时返回 null——入鬼修一途改走
    /// 用幡手艺满数（造幡 5 败＋用幡 3 败），名册比对容空册（休眠链路不崩）。</summary>
    public static string? GhostPathManualName =>
        ContentPack.Manuals.Manuals.Find(m => m.Id == "ghost_manual")?.Name;

    /// <summary>功法习得入册（坊市售书成功时记——买过就是学过，无重学）。</summary>
    internal void LearnManual(string name)
    {
        if (!_manuals.Contains(name)) _manuals.Add(name);
        // 十二拍：诀谱清空——鬼修诀不在册时无可比对（入鬼修一途走用幡手艺满数）
        if (GhostPathManualName is not null && name == GhostPathManualName)
            IsGhostCultivator = true;
    }

    private readonly List<Pill> _pills = new();

    // ── 手艺账（2026-12-25 九拍「知识的涌现靠失败积累、单人的」）：方名→已烧废次数。
    // 丹/器/阵方全公开，但掌握靠每人自己烧料试错（废料散归天＝学费）；不可传授、孤本无效。
    private readonly Dictionary<string, int> _craftFails = new();

    // 成功炼成账（2026-12-26 四艺规模效应）：0 败方（万魂幡造幡）须真炼成过一次才计作已掌握种类；
    // 其余方的成功亦记于此，用于「掌握的种类越多、同门下一方少败一次」的门类熟练折扣。
    private readonly HashSet<string> _craftSuccesses = new();

    /// <summary>手艺失败账（方名→已烧废次数——单人账，他人不共享）。</summary>
    internal int CraftFailsOf(string name) => _craftFails.GetValueOrDefault(name);

    /// <summary>记一次烧废（料已散归天——市废料池经聚合根结算）。</summary>
    internal void RegisterCraftFail(string name) => _craftFails[name] = CraftFailsOf(name) + 1;

    /// <summary>记一次成功炼成（该方由本人做出来过——掌握种类计数凭此累计）。</summary>
    internal void RegisterCraftSuccess(string name) => _craftSuccesses.Add(name);

    /// <summary>本人是否成功炼成过此方（与失败达到门槛的掌握判定互补）。</summary>
    internal bool HasCraftSuccess(string name) => _craftSuccesses.Contains(name);

    /// <summary>手艺掌握（失败满 mastery 即成——此后每炉必成）。</summary>
    internal bool IsCraftMastered(string name, int mastery) => mastery <= 0 || CraftFailsOf(name) >= mastery;

    /// <summary>测试后门：直接掌握（跳过烧料学习期——造局用；四艺折扣按已掌握种类计）。</summary>
    internal void MasterCraftForTest(string name)
    {
        _craftFails[name] = int.MaxValue;
        _craftSuccesses.Add(name);
    }

    /// <summary>随身丹药（载体——蕴灵计入持有；丹是加工品：炼化快而全额，破境的钥匙）。</summary>
    public IReadOnlyList<Pill> Pills => _pills;

    /// <summary>丹药入手（坊市售丹——丹易主归修士随身携带）。</summary>
    internal void ReceivePill(Pill pill) => _pills.Add(pill);

    /// <summary>丹离手（死亡结算——随身实物打包储物袋；袋被拾/舔走时丹易主）。</summary>
    internal bool TakePill(Pill pill) => _pills.Remove(pill);

    // ── 绘符 · 符笔（2026-12-25 拍板「一个符师只需要一个笔啊」——笔是耐久工具，一支终身可用；
    //    失败账直接扣材料，不磨笔）──
    /// <summary>笔之灵气（实物载体，占盘计入恒等式；0＝无笔）。笔认主，主亡笔灭——灵气并入随身结算。</summary>
    public Qi BrushQi { get; private set; }

    /// <summary>是否持笔（一支终身可用；不设耐用张数，不磨废）。</summary>
    public bool HasBrush => BrushQi.IsPositive;

    /// <summary>符笔入手（买笔装笔——笔之灵气自丹格并入笔格，同人身故账不动）。</summary>
    internal void EquipBrush(Qi qi) => BrushQi = qi;

    // ── 万魂幡 · 鬼修（2026-12-24 五拍「炼器里面加一个 万魂幡，然后劫修使用」）──
    private readonly List<Qi> _soulQi = new();

    /// <summary>是否持有万魂幡（摄魂载体——无幡不摄）。</summary>
    public bool HasSoulBanner { get; private set; }

    /// <summary>幡身本身之灵气（法器实物载体，占盘计入恒等式；0＝无幡）。人亡随 TakeAll 归天或归胜者。</summary>
    public Qi SoulBannerQi { get; private set; }

    /// <summary>是否鬼修（习得鬼修诀——非鬼修不炼魂）。</summary>
    public bool IsGhostCultivator { get; private set; }

    /// <summary>幡中魂魄数（一魂一条；独立于灵气缕数的魂数账）。</summary>
    public int Souls => _soulQi.Count;

    /// <summary>幡中残灵合计（占盘——计入灵气恒等式，不增一缕）。</summary>
    public Qi BannerQi => Qi.Of(_soulQi.Sum(q => q.Strands));

    /// <summary>得万魂幡（法器入手——自丹格并入幡格，摄魂的前提）。</summary>
    internal void EquipSoulBanner(Qi bannerQi)
    {
        HasSoulBanner = true;
        SoulBannerQi = bannerQi;
    }

    /// <summary>入鬼修一途（习得鬼修诀——炼魂的前提）。</summary>
    internal void EnableGhostPath() => IsGhostCultivator = true;

    /// <summary>摄魂：从亡者截取的一魂（连同其残灵）入幡——需持幡；一魂记一笔。</summary>
    internal void CaptureSoul(Qi carrierQi)
    {
        if (!HasSoulBanner) return;
        _soulQi.Add(carrierQi);
    }

    /// <summary>炼魂：化去幡中最早一魂，残灵全额转入随身灵气（账内易主，不增一缕）。</summary>
    internal Qi RefineOneSoul()
    {
        if (_soulQi.Count == 0) return Qi.Zero;
        var released = _soulQi[0];
        _soulQi.RemoveAt(0);
        Qi += released;
        return released;
    }

    private readonly List<(Qi Amount, long DueAge, string? PillName)> _digesting = new();

    /// <summary>丹气（可用、按来源记）：练气层进与破门须「每一缕灵气」来自对口来源——
    /// 1~3 层对口＝灵米/灵鱼肉/妖兽肉/辟谷丹（灵米、灵鱼肉、妖兽肉以名记生食所得；辟谷丹按丹名记），
    /// 4~6 层凝元丹、7~9 层固元丹、门丹筑基丹/九转金丹。吃别的东西不入此项，不可顶用。
    /// 随灵气花用/溃散按比例削记，死时清零。</summary>
    private readonly Dictionary<string, long> _pillQi = new();

    /// <summary>药力蕴藏（吃下未炼化——占盘但**不计战力、不计攒满**：修炼与闯门
    /// 只认已炼化灵气，药力在身未化等于没有；坐化/转世随全额归还，一缕不灭）。</summary>
    public Qi Digesting => Qi.Of(_digesting.Sum(d => d.Amount.Strands));

    /// <summary>可用丹气（指定丹名，已炼化入随身灵气并可作该层进/门之用）。</summary>
    public long PillQiStrandsOf(string pillName) => _pillQi.GetValueOrDefault(pillName);

    /// <summary>可用对口气（多个来源合计：1~3 层灵米/灵鱼肉/妖兽肉/辟谷丹、或单一层丹/门丹）。</summary>
    public long PillQiStrandsOfAny(IEnumerable<string> sourceNames)
    {
        long sum = 0;
        foreach (var name in sourceNames) sum += _pillQi.GetValueOrDefault(name);
        return sum;
    }

    /// <summary>蕴藏中丹气（指定丹名，尚未炼化——不计攒满）。</summary>
    public long DigestingPillStrandsOf(string pillName)
        => _digesting.Where(d => d.PillName == pillName).Sum(d => d.Amount.Strands);

    /// <summary>蕴藏中对口来源（多个来源合计，尚未炼化——不计攒满）。</summary>
    public long DigestingPillStrandsOfAny(IEnumerable<string> sourceNames)
    {
        long sum = 0;
        foreach (var name in sourceNames) sum += DigestingPillStrandsOf(name);
        return sum;
    }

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
            if (_digesting[i].PillName is { } pillName)
                _pillQi[pillName] = _pillQi.GetValueOrDefault(pillName) + _digesting[i].Amount.Strands;
            _digesting.RemoveAt(i);
        }
        return settled == 0 ? Qi.Zero : Qi.Of(settled);
    }

    /// <summary>
    /// 吃丹（丹 → 修士）：药力**蕴藏体内**、炼化期满转为可用灵气——
    /// 合炼把灵气装进易吸收的形态，故丹化得快（一年）且转化足；
    /// 入口不退（吃下去就是吃下去了）。**按丹的品阶折层段**：对口丹全额，
    /// 低丹高人打对折（折扣部分当场散佚归还天地）。
    /// </summary>
    internal (Qi Ingested, Qi Wasted) EatPill(Pill pill, long digestTicks, int tierDiscountPercent)
    {
        if (!_pills.Remove(pill)) return (Qi.Zero, Qi.Zero);
        var eff = TierEfficiencyPercent(pill.Grade, tierDiscountPercent);
        var ingested = pill.Qi.Strands * eff / 100;
        var wasted = pill.Qi.Strands - ingested;
        if (ingested > 0) _digesting.Add((Qi.Of(ingested), DueAgeOf(digestTicks), pill.Name));
        return (Qi.Of(ingested), Qi.Of(wasted));
    }

    /// <summary>
    /// 吃生药（直接服用灵植原株）：**慢而半损**——生药是原料不是成品（凡品 grade 0），
    /// 吃下余缕当场散佚（吃时即散）、转化份额再乘**层段折扣**（灵稻只在初期顶用）
    /// 后**蕴藏**体内（原料难化，炼化期比丹长一倍），期满才转为可用灵气
    /// （DESIGN 修士章「直接服用……转化率低」；最初期有点用，正路是卖给镇里合炼成丹）。
    /// 散佚归还不是修士的事——由聚合根送回钱包（Cultivator 不持钱包引用）。
    /// </summary>
    internal (Qi Ingested, Qi Wasted) EatRawHerb(Qi herb, int conversionPercent, long digestTicks, int tierDiscountPercent,
        string? sourceName = null)
    {
        var percent = Math.Clamp(conversionPercent, 0, 100);
        var eff = TierEfficiencyPercent(0, tierDiscountPercent);
        var ingested = herb.Strands * percent / 100 * eff / 100; // 生食转化 × 层段折扣
        var wasted = herb.Strands - ingested;
        Qi -= Qi.Of(herb.Strands);      // 整株吃下
        TrimPillQiToQi();
        if (ingested > 0) _digesting.Add((Qi.Of(ingested), DueAgeOf(digestTicks), sourceName)); // 药力蕴藏——生药难化；来源对口者按名记
        return (Qi.Of(ingested), Qi.Of(wasted));
    }

    /// <summary>突破成功：本层需求灵气炼入修为（聚合根已保证 Qi ≥ need）。</summary>
    internal void Refine(Qi need)
    {
        Qi -= need;
        Invested += need;
        TrimPillQiToQi();
    }

    /// <summary>层进/破门成功：只炼入对口丹气（2026-12-24 二拍严律——三层以后每一缕都须来自对口丹，吃别的不行）。</summary>
    internal void RefinePillQi(Qi need, string pillName)
    {
        Qi -= need;
        Invested += need;
        DeductPillQi(pillName, need.Strands);
        TrimPillQiToQi();
    }

    /// <summary>层进成功（多来源对口气：1~3 层灵米/灵鱼肉/妖兽肉/辟谷丹）——按来源次序销记，合计足额即炼入修为。</summary>
    internal void RefinePillQi(Qi need, IReadOnlyList<string> sourceNames)
    {
        Qi -= need;
        Invested += need;
        long left = need.Strands;
        foreach (var name in sourceNames)
        {
            if (left <= 0) break;
            var take = Math.Min(_pillQi.GetValueOrDefault(name), left);
            if (take <= 0) continue;
            DeductPillQi(name, take);
            left -= take;
        }
        TrimPillQiToQi();
    }

    /// <summary>破门失败：从攒份中溃散归天（同时销记对口丹气）。</summary>
    internal void DissipatePillQi(Qi amount, string pillName)
    {
        Qi -= amount;
        DeductPillQi(pillName, amount.Strands);
        TrimPillQiToQi();
    }

    private void DeductPillQi(string pillName, long strands)
    {
        if (strands <= 0) return;
        var remain = _pillQi.GetValueOrDefault(pillName) - strands;
        if (remain > 0) _pillQi[pillName] = remain;
        else _pillQi.Remove(pillName);
    }

    /// <summary>随身灵气被花用/溃散后，丹气记号不得超过剩余随身灵气（先削多的一笔）。</summary>
    private void TrimPillQiToQi()
    {
        long tagged = 0;
        foreach (var v in _pillQi.Values) tagged += v;
        var excess = tagged - Math.Max(0, Qi.Strands);
        while (excess > 0)
        {
            var key = _pillQi.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).First();
            var v = _pillQi[key];
            var cut = Math.Min(v, excess);
            if (v - cut > 0) _pillQi[key] = v - cut;
            else _pillQi.Remove(key);
            excess -= cut;
        }
    }

    /// <summary>突破失败：四成灵气溃散（聚合根负责送回钱包）。</summary>
    internal void Dissipate(Qi amount)
    {
        Qi -= amount;
        TrimPillQiToQi();
    }

    /// <summary>层进一（聚合根随后裁决境界晋升或封顶）。</summary>
    internal void AdvanceLayer() => Layer++;

    /// <summary>闯门败跌一层（2026-12-25 八拍「失败了相当于没吃，境界跌落是靠之前的层丹补」）：
    /// 位置回一层＋跌回层的已炼修为回吐（元气大伤——那层散了要重修：攒层需求＋层段层丹重掷进）。
    /// 修士身上的气不动（元气可再用于重修），层丹丹气在层进时已销——重爬须再吃层丹。</summary>
    internal void DropLayer(long lostStrands)
    {
        if (Layer == 0) return; // 境首层不跌（防御——闯门必在末层，末层非零）
        Layer--;
        Invested = Invested.Strands >= lostStrands
            ? Invested - Qi.Of(lostStrands)
            : Qi.Zero; // 修为回吐（该层炼入撤销——防御不穿底）
    }

    /// <summary>大境界晋升：层归零，寿元抬至新境界上限（取 max）；
    /// 门限清零——新境界有新的门。</summary>
    internal void AdvanceRealm(long lifespanFloorTicks)
    {
        RealmIndex++;
        Layer = 0;
        GateAttempts = 0;
        GateCooldown = 0;
        LifespanInTicks = Math.Max(LifespanInTicks, lifespanFloorTicks);
    }

    /// <summary>门内掷过一次（v16 一生限次计数）。</summary>
    internal void SpendGateAttempt() => GateAttempts++;

    /// <summary>钉在最后一层、封顶（本地天梯之巅）。</summary>
    internal void MarkCapped(int lastLayer)
    {
        Layer = lastLayer;
        IsCapped = true;
    }

    /// <summary>解封（阶梯六：上级天地更宽——本地之巅只是上级半山。
    /// 唯 World 在「目的地确有更高境」时才可唤；否则至境坐化）。</summary>
    internal void UnmarkCapped() => IsCapped = false;

    /// <summary>坐化结算：随身灵气＋已炼修为＋**蕴藏药力**＋笔之灵气全额归还（聚合根送回钱包并销名；
    /// 持石不在此列——实物随身传承。药力未化不灭，只是人没了。笔认主，主亡笔灭——灵气并入随身结算）。</summary>
    internal Qi TakeAll()
    {
        var total = Qi + Invested + Digesting + BannerQi + SoulBannerQi + BrushQi;
        Qi = Qi.Zero;
        Invested = Qi.Zero;
        _digesting.Clear();
        _pillQi.Clear();
        _soulQi.Clear();
        HasSoulBanner = false;
        SoulBannerQi = Qi.Zero;
        BrushQi = Qi.Zero;
        QiLockedUntil = 0;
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
        _pillQi.Clear();
        _soulQi.Clear();    // 幡中残魂随前世魂散
        HasSoulBanner = false;
        SoulBannerQi = Qi.Zero;
        BrushQi = Qi.Zero;  // 笔认主，主亡笔灭（转世不带旧笔）
        QiLockedUntil = 0;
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
