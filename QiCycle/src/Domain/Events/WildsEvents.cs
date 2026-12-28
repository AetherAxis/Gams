using QiCycle.Domain.Common;
using QiCycle.Domain.Mortals;

namespace QiCycle.Domain.Events;

/// <summary>荒·一：一株野草破土（散生——慢自生、限株，冷启动的活路）。</summary>
public sealed record WildsHerbSprouted(long Tick, int Grade) : IDomainEvent;

/// <summary>荒·一：整株采得（野草 → 采草人，易主不添一缕）。</summary>
public sealed record WildsHerbGathered(long Tick, CultivatorId GathererId, int Grade, Qi Qi) : IDomainEvent;

/// <summary>
/// 荒·二：一头兽游荡而至（蕴灵自钱包划入——威胁与资源是同一笔账）。
/// 开局波 <see cref="IsOpeningWave"/>＝true：冷启动第一息必至的饿兽（自走棋野怪波）。
/// </summary>
public sealed record WildsBeastArrived(long Tick, int Grade, Qi Qi, bool IsOpeningWave) : IDomainEvent;

/// <summary>荒·二：人毙兽（兽躯蕴灵易主为人——战利品，冷启动的第一笔进项）。</summary>
public sealed record WildsBeastSlain(long Tick, CultivatorId VictorId, int Grade, Qi Loot) : IDomainEvent;

/// <summary>荒·二：兽噬人（随身灵气＋修为转入兽腹——兽愈凶；装不下的溢出尸解归天。
/// 灵晶实物遗落原地——死亡结算总则「物品可以拿走」，兽不吃实物）。</summary>
public sealed record WildsCultivatorDevoured(long Tick, CultivatorId VictimId, int BeastGrade, Qi Absorbed, Qi Overflow, int StonesLeft, int VictimAgeAtDeath = 0, int VictimRealm = 0, int VictimLayer = 0) : IDomainEvent;

/// <summary>垦·一：一株种苗下田（人 → 田整株易主——播种是付出，不是收获；Crop＝品种——三村三味由此见账）。</summary>
public sealed record FarmCropPlanted(long Tick, CultivatorId FarmerId, string Crop, Qi Seed) : IDomainEvent;

/// <summary>垦·一：年收成（田 → 人整季易主：种苗蕴灵＋年增益——增益自钱包，翻倍收成）。</summary>
public sealed record FarmCropHarvested(long Tick, CultivatorId FarmerId, string Crop, Qi Harvest) : IDomainEvent;

/// <summary>垦·一：拒种（田已有主——下种即占、先占先得；要田去夺）。</summary>
public sealed record FarmPlantRejected(long Tick, CultivatorId FarmerId, string Reason) : IDomainEvent;

/// <summary>垦·二：一枚灵晶投工下井（人持灵晶 → 矿易主——投工是付出，不是收获）。</summary>
public sealed record MineStoneInvested(long Tick, CultivatorId MinerId, Qi SealedQi) : IDomainEvent;

/// <summary>垦·二：徒手起挖（百缕灵气为工本下井——人灵气 → 矿易主；灵晶无初值的劳动来路）。</summary>
public sealed record MineLabourInvested(long Tick, CultivatorId MinerId, Qi LabourQi) : IDomainEvent;

/// <summary>垦·二：年产出（矿 → 人整批易主：工灵晶封灵＋年增益——增益自钱包，翻倍产出；
/// 2026-12-28 灵石实物化：LingShi＝开脉深采铸出的灵石枚数（余缕折灵晶计入 Stones），浅挖恒 0）。</summary>
public sealed record MineStonesHarvested(long Tick, CultivatorId MinerId, int Stones, int LingShi = 0) : IDomainEvent;

/// <summary>田·四：兽波冲事实首领（额外一头直冲该地田最多者——枪打出头鸟，冲的是田账不是实力）。</summary>
public sealed record ChiefHuntArrived(long Tick, CultivatorId ChiefId, string Location, Qi Qi) : IDomainEvent;

/// <summary>兽潮至（2026-12-26 拍板——人口过档引潮：潮不认人、冲最弱；负向调节压人口逼防御）。</summary>
public sealed record BeastTideArrived(long Tick, string Location, int Population, int TideStage, Qi Qi) : IDomainEvent;

/// <summary>修·一：小层炼化成（随身灵气炼入修为、层进一——稳步，同境之内无门）。</summary>
public sealed record RealmLayerCultivated(long Tick, CultivatorId Id, string RealmName, int NewLayer, Qi Refined) : IDomainEvent;

/// <summary>
/// 修·二：大境界破成（末层对口门丹气炼入修为、境界晋升、寿元抬至新境上限——门已过）。
/// </summary>
public sealed record RealmGateBroken(long Tick, CultivatorId Id, string FromRealm, string ToRealm, Qi Refined) : IDomainEvent;

/// <summary>修·二：大境界破败（本层攒份六成溃散归还天地、对口门丹气同额销记、门后冷却开始、限次记一次）。</summary>
public sealed record RealmGateFailed(long Tick, CultivatorId Id, string Realm, Qi Dissipated, int AttemptNo) : IDomainEvent;

/// <summary>修·一·子：子门破成（同境段与段之间的门——如练气六层末破障丹门入七层）。</summary>
public sealed record SubGateBroken(long Tick, CultivatorId Id, string RealmName, int NewLayer, Qi Refined) : IDomainEvent;

/// <summary>修·一·子：子门破败（子门丹白吃、修为回吐六成留层、限次记一、冷却）。</summary>
public sealed record SubGateFailed(long Tick, CultivatorId Id, string RealmName, Qi Dissipated, int AttemptNo) : IDomainEvent;

/// <summary>
/// 药力炼化到账（丹/生药通用——蕴藏期满转可用灵气；「闭关一年，破关而出」的时点）。
/// </summary>
public sealed record WildsDigestSettled(long Tick, CultivatorId Id, Qi Settled) : IDomainEvent;

/// <summary>
/// 决斗（赌身家）：任何两人同地可斗——实力高者胜、败者身亡，随身尽归胜者
/// （灵气＋修为＋灵晶＋功法＋田——实物不经储物袋直拿；决斗是夺田的致死升级版）。
/// </summary>
public sealed record DuelSettled(long Tick, string Location, CultivatorId ChallengerId, CultivatorId DefenderId,
    CultivatorId WinnerId, CultivatorId LoserId, Qi Spoils, int Stones, int LoserAgeAtDeath = 0, int LoserRealm = 0, int LoserLayer = 0) : IDomainEvent;

/// <summary>
/// 劫修拦路：买卖成交后触发劫修事件——实力高者胜，败者身亡，胜者当场拾走败者储物袋
/// （灵晶/丹药；不夺功法不夺田）；败者灵气修为归还天地。RobberWon＝劫修得手；
/// Warded＝苦主灵符挡下（符化做功归天——空手而退，人袋两全）。
/// </summary>
public sealed record RobberyResolved(long Tick, CultivatorId RobberId, CultivatorId VictimId, string Location,
    bool RobberWon, int StonesLooted, int PillsLooted, bool Warded = false) : IDomainEvent;

/// <summary>
/// 万魂幡 · 摄魂（劫修持幡杀生）：幡主杀人/劫杀/猎兽时从亡者残灵中截取一魂入幡
/// （残灵 50 自死者灵气划入幡中，不增一缕）。
/// </summary>
public sealed record SoulCaptured(long Tick, CultivatorId KillerId, string Victim, Qi CarrierQi) : IDomainEvent;

/// <summary>
/// 万魂幡 · 炼魂：幡主化去幡中一魂，残灵全额转入随身灵气（幡中灵气 → 幡主随身灵气，账内易主）。
/// </summary>
public sealed record SoulRefined(long Tick, CultivatorId GhostId, Qi ReleasedQi) : IDomainEvent;

/// <summary>
/// 绘符（2026-12-24 拍板：灵符＝储能消耗品；2026-12-25 改为自己引灵）：绘符人以自身随身灵气
/// 引灵封入符身——符含灵气＝符身＋引灵；绘符人当期锁灵（类受伤，可用性暂锁）。
/// </summary>
public sealed record TalismanDrawn(long Tick, CultivatorId DrawerId, string Product, Qi CarrierQi, Qi DrawnQi) : IDomainEvent;

/// <summary>
/// 用符（消耗品做功）：灵气归天（挡兽袭轰退/挡拦路劫空手退——Warded 记所挡何事），
/// 符身报废、人一缕不得——**不是被吸收的**。
/// </summary>
public sealed record TalismanUsed(long Tick, CultivatorId UserId, string Product, Qi ReleasedQi, string Warded) : IDomainEvent;

/// <summary>
/// 死则袋律：坐化袋落（储物袋掉落原地——灵晶/丹药打包，12 息倒计时；归零消散全额归还钱包）。
/// </summary>
public sealed record DeathBagDropped(long Tick, CultivatorId OwnerId, string Location, int Stones, int Pills, int LingShi = 0) : IDomainEvent;

/// <summary>
/// 死则袋律：整袋拾取（计时内任何到达者可整袋拾取——先到先得；袋内封灵/蕴灵随人走）。
/// </summary>
public sealed record DeathBagTaken(long Tick, CultivatorId PickerId, CultivatorId OwnerId, int Stones, int Pills, int LingShi = 0) : IDomainEvent;

/// <summary>
/// 死则袋律：归零消散（倒计时归零无人捡——袋内封灵与蕴灵全额归还钱包，孤本湮灭；
/// 消失即回归，不是立马回归）。
/// </summary>
public sealed record DeathBagDissolved(long Tick, CultivatorId OwnerId, Qi Returned) : IDomainEvent;

/// <summary>
/// 死则袋律：兽舔袋（兽杀——袋挂兽身不计时；毙兽者连袋尽得）。
/// </summary>
public sealed record DeathBagLicked(long Tick, CultivatorId OwnerId, int Stones, int Pills, int LingShi = 0) : IDomainEvent;

/// <summary>
/// 防具保命（2026-12-28 拍板·器-防具位）：兽袭/劫遇战败时甲/盾护主——命在（袋照失，
/// 黑精盾兽袭例外人袋两全）；Versus 记所挡何事（兽袭/劫）。
/// </summary>
public sealed record WildsArmorSaved(long Tick, CultivatorId OwnerId, string Armor, string Versus) : IDomainEvent;

/// <summary>
/// 市·六：挂单撮合成一笔（喊价坊市——来人对扫，按先挂方价格结算；货与灵晶点对点易主，
/// 市只是喊价簿与场地）。挂单是纯意向：不锁货不锁金、人殁单消零残留。
/// </summary>
public sealed record OrderMatched(long Tick, CultivatorId BuyerId, CultivatorId SellerId, string Crop,
    long Units, int Stones, double PricePerUnit, Qi Strands, double PricePerStrand) : IDomainEvent;

/// <summary>
/// 市·六：功法孤本成交一笔（求购在先、悟者上架即对扫——按先挂方价格结算）：
/// 卖出即当场过户——对价点对点归在世上架者（Seller 非空）；上架者已殁则书留架
/// 成交、对价归死亡那条线＝回收（Seller 空——入坊市库存，不归任何活人）。
/// 习得记入买家名册——知识不入灵气账，只有灵晶枚数账在动。
/// </summary>
public sealed record ManualTraded(long Tick, CultivatorId Buyer, string ManualName, int Stones,
    CultivatorId? Seller) : IDomainEvent;

/// <summary>
/// 修·四：寿尽坐化（灵气＋已炼修为全额归还天地；位子悬空；灵晶实物遗落原地——枚数账体外，
/// 谁到谁拿是后续拾遗规则的事）。
/// </summary>
public sealed record WildsMortalPassedAway(long Tick, CultivatorId Id, string Name, string Location, Qi Returned, int StonesLeft, int AgeAtDeath = 0, string DeathBy = "", int DeathRealm = 0, int DeathLayer = 0) : IDomainEvent;

/// <summary>
/// 田·一：下种即占（无主田上播种者成为持有者——占有即产权，先占先得）。
/// </summary>
public sealed record PlotClaimed(long Tick, CultivatorId ClaimantId, string PlotName, string Location) : IDomainEvent;

/// <summary>
/// 田·二：夺田易主（实力高者胜——连株带苗带佃约随田走；同田有冷却）。
/// </summary>
public sealed record PlotSeized(long Tick, CultivatorId WinnerId, string PlotName, string Location) : IDomainEvent;

/// <summary>
/// 田·三：人死田荒（持有者身死名下田归无主池——佃约随之消散；决斗败者例外随胜者不走此事件）。
/// </summary>
public sealed record PlotReverted(long Tick, CultivatorId DeceasedId, string PlotName, string Location) : IDomainEvent;

/// <summary>
/// 田·五：雇佃成约（持有者雇人耕种——佃不掏本钱，收成佃五主五；佃约随田走）。
/// </summary>
public sealed record PlotTenanted(long Tick, CultivatorId HolderId, CultivatorId TenantId, string PlotName, string Location) : IDomainEvent;

/// <summary>
/// 涌·一：痛点生技艺——知识涌现（矿死人灵晶遗落→护山阵 · 人被妖兽杀→炼器诀 ·
/// 灵田之慢→聚灵阵 · 练气三层卡→凝元丹方）。悟出记**一人**名册（知识不白给，
/// 扩散靠上架售诀/传授）；一技一悟（技艺已在世，第二次痛点不再生）。
/// </summary>
public sealed record KnowledgeEmerged(long Tick, CultivatorId Id, string ManualName, string Pain) : IDomainEvent;

/// <summary>
/// 社·附庸：投靠成契（2026-12-24 自主拍板「直接全部干完」）——同地自愿投一主：
/// 一人一主、链各连各（非传递）、不互投。名分私契不立册，零对价零仪式。
/// </summary>
public sealed record VassalSworn(long Tick, CultivatorId VassalId, CultivatorId LiegeId) : IDomainEvent;

/// <summary>
/// 社·附庸：岁贡一成（每年岁首——身家一成取整点对点移灵晶，枚数账；
/// 身家不足 10 灵晶免贡：穷附庸不掏）。
/// </summary>
public sealed record VassalTributePaid(long Tick, CultivatorId VassalId, CultivatorId LiegeId, int Stones) : IDomainEvent;

/// <summary>
/// 市·六：传授（受业入册）——**自悟者**收徒：对价点对点（枚数账），书不出手
/// （孤本照旧在架/在身）；习者入名册（学会不会忘）。受业者**不可再教**（学生不成师）——
/// 教权只在自悟名册。成交即记买卖标记（收学费的老师是劫修眼里的肥羊）。
/// </summary>
public sealed record ManualTaught(long Tick, CultivatorId Teacher, CultivatorId Student, string ManualName, int Stones) : IDomainEvent;

/// <summary>
/// 三章·兽栏：捕获入栏（世界局接线）——猎户驯服活兽整头入栏：兽离野、蕴灵随兽易主
/// （**不杀不吞**——不走灵符/互保/阵，实力不及整笔不成）；兽舔之袋落地成本地无主袋。
/// </summary>
public sealed record BeastCapturedToPen(long Tick, CultivatorId HunterId, int Grade, Qi Stored, bool IsFarmHelper) : IDomainEvent;

/// <summary>
/// 三章·兽栏：改土沉淀（世界局接线）——灵肥施入药圃，土壤品阶推升一档（下→中→上，上品封顶）；
/// 肥是转移不是产出（肥池 → 土壤沉淀，皆载体持有），种苗上限随之升至中/上品（品阶的来路）。
/// </summary>
public sealed record PlotSoilImproved(long Tick, string PlotName, string Location, int NewGrade, Qi Applied) : IDomainEvent;

/// <summary>碎灵晶取灵：修士捏碎灵晶引出封灵（枚数账的「炼」——灵晶消亡，灵气入体）。</summary>
public sealed record StonesCrushed(long Tick, string Crusher, int Count, Qi Qi) : IDomainEvent;
