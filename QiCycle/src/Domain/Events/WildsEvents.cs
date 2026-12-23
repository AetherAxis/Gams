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
/// 灵石实物遗落原地——死亡结算总则「物品可以拿走」，兽不吃实物）。</summary>
public sealed record WildsCultivatorDevoured(long Tick, CultivatorId VictimId, int BeastGrade, Qi Absorbed, Qi Overflow, int StonesLeft) : IDomainEvent;

/// <summary>垦·一：一株种苗下田（人 → 田整株易主——播种是付出，不是收获；Crop＝品种——三村三味由此见账）。</summary>
public sealed record FarmCropPlanted(long Tick, CultivatorId FarmerId, string Crop, Qi Seed) : IDomainEvent;

/// <summary>垦·一：年收成（田 → 人整季易主：种苗蕴灵＋年增益——增益自钱包，翻倍收成）。</summary>
public sealed record FarmCropHarvested(long Tick, CultivatorId FarmerId, string Crop, Qi Harvest) : IDomainEvent;

/// <summary>垦·一 × 政·四：拒种（无契不种——地归村长，契是耕种权；种一块占一张）。</summary>
public sealed record FarmPlantRejected(long Tick, CultivatorId FarmerId, string Reason) : IDomainEvent;

/// <summary>市·一：自立为市长——位子自带（谁都可以当，与村长/镇长同构；市长的市随位开）。</summary>
public sealed record CityLordClaimed(long Tick, CultivatorId LordId, string Location) : IDomainEvent;

/// <summary>市·二：镇→市上行（市长的市向镇长的市收一船货——货上行、石下行，两笔对价同刻皆平）。</summary>
public sealed record CityTradeSettled(long Tick, string CityLocation, string TownLocation, Qi Goods, int Stones) : IDomainEvent;

/// <summary>垦·二：一枚灵石投工下井（人持石 → 矿易主——投工是付出，不是收获）。</summary>
public sealed record MineStoneInvested(long Tick, CultivatorId MinerId, Qi SealedQi) : IDomainEvent;

/// <summary>垦·二：徒手起挖（百缕灵气为工本下井——人灵气 → 矿易主；灵石无初值的劳动来路）。</summary>
public sealed record MineLabourInvested(long Tick, CultivatorId MinerId, Qi LabourQi) : IDomainEvent;

/// <summary>垦·二：年产出（矿 → 人整批易主：工石封灵＋年增益折枚——增益自钱包，翻倍产出）。</summary>
public sealed record MineStonesHarvested(long Tick, CultivatorId MinerId, int Stones) : IDomainEvent;

/// <summary>政·一：自立为王（聚落自然形成，名分自带——谁都可以当，位子立刻生效）。</summary>
public sealed record ChiefClaimed(long Tick, CultivatorId ChiefId, string Location) : IDomainEvent;

/// <summary>镇·一：自立为镇长（与村长同构——位子自带，镇长的市随位开）。</summary>
public sealed record MayorClaimed(long Tick, CultivatorId MayorId, string Location) : IDomainEvent;

/// <summary>镇·二：上行交易一船（镇长的市 ↔ 村长的市：货上行、石下行，两笔对价同刻皆平）。</summary>
public sealed record TownTradeSettled(long Tick, string TownLocation, string VillageLocation, Qi Goods, int Stones) : IDomainEvent;

/// <summary>政·一：兽波冲首领（额外一头直冲在位首领——位子是实的：领功法之权，也顶更强的兽祸）。</summary>
public sealed record ChiefHuntArrived(long Tick, CultivatorId ChiefId, string Location, Qi Qi) : IDomainEvent;

/// <summary>政·二：决斗挑战（实力高者胜——败者身亡，随身全数归胜者；灵石实物随胜者拿走）。</summary>
public sealed record ChiefChallengeSettled(long Tick, string Location, CultivatorId ChallengerId, CultivatorId ChiefId,
    CultivatorId WinnerId, CultivatorId LoserId, Qi Spoils, Qi Overflow, int SpoilsStones) : IDomainEvent;

/// <summary>修·一：小层炼化成（随身灵气炼入修为、层进一——稳步，同境之内无门）。</summary>
public sealed record RealmLayerCultivated(long Tick, CultivatorId Id, string RealmName, int NewLayer, Qi Refined) : IDomainEvent;

/// <summary>
/// 修·二：大境界破成（末层需求炼入修为、境界晋升、寿元抬至新境上限——丹已入口、门已过）。
/// </summary>
public sealed record RealmGateBroken(long Tick, CultivatorId Id, string FromRealm, string ToRealm, Qi Refined) : IDomainEvent;

/// <summary>修·二：大境界破败（本层攒份六成溃散归还天地、门后冷却开始、限次记一次）。</summary>
public sealed record RealmGateFailed(long Tick, CultivatorId Id, string Realm, Qi Dissipated, int AttemptNo) : IDomainEvent;

/// <summary>
/// 修·二：服下门丹（两段式第一段——药力蕴藏、闭关开始；丹入口不退，
/// 炼化期满才可掷门）。
/// </summary>
public sealed record GatePillTaken(long Tick, CultivatorId Id, string PillName, Qi Qi) : IDomainEvent;

/// <summary>
/// 药力炼化到账（丹/生药通用——蕴藏期满转可用灵气；「闭关一年，破关而出」的时点）。
/// </summary>
public sealed record WildsDigestSettled(long Tick, CultivatorId Id, Qi Settled) : IDomainEvent;

/// <summary>
/// 市·六：挂单撮合成一笔（喊价坊市——来人对扫，按先挂方价格结算；货与石点对点易主，
/// 市只是喊价簿与场地）。挂单是纯意向：不锁货不锁金、人殁单消零残留。
/// </summary>
public sealed record OrderMatched(long Tick, CultivatorId BuyerId, CultivatorId SellerId, string Crop,
    Qi Strands, int Stones, double PricePerStrand) : IDomainEvent;

/// <summary>
/// 市·六：功法孤本成交一笔（求购在先、悟者上架即对扫——按先挂方价格结算）：
/// 卖出即当场过户——对价点对点归在世上架者（Seller 非空）；上架者已殁则书留架
/// 成交、对价归死亡那条线＝回收（Seller 空——入坊市库存，不归任何活人）。
/// 习得记入买家名册——知识不入灵气账，只有灵石枚数账在动。
/// </summary>
public sealed record ManualTraded(long Tick, CultivatorId Buyer, string ManualName, int Stones,
    CultivatorId? Seller) : IDomainEvent;

/// <summary>
/// 修·四：寿尽坐化（灵气＋已炼修为全额归还天地；位子悬空；灵石实物遗落原地——枚数账体外，
/// 谁到谁拿是后续拾遗规则的事）。
/// </summary>
public sealed record WildsMortalPassedAway(long Tick, CultivatorId Id, string Name, string Location, Qi Returned, int StonesLeft) : IDomainEvent;

/// <summary>
/// 涌·一：痛点生技艺——知识涌现（矿死人石遗落→护矿阵 · 人被妖兽杀→炼器诀 ·
/// 灵田之慢→灵农诀 · 练气三层卡→凝元丹方）。悟出记**一人**名册（知识不白给，
/// 扩散靠上架售诀/传授）；一技一悟（技艺已在世，第二次痛点不再生）。
/// </summary>
public sealed record KnowledgeEmerged(long Tick, CultivatorId Id, string ManualName, string Pain) : IDomainEvent;
